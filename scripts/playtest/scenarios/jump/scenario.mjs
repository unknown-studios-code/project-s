import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { hitMeasures, milliseconds, percentile, restingHeightMeters, wanderingBot } from '../../recording.mjs';
import { limit, note, share } from '../../verdict.mjs';

const offGroundMeters = 0.03;
// How far the height and the time of a jump on screen may be from the config: smoothing and the tick take that much.
const heightTolerance = 0.1;
const airTimeTolerance = 0.1;
// The jump is predicted, so the server's 150 ms must not show in it.
const takeoffMilliseconds = 120;

// Every time a body on screen left the ground: when, for how long and how high. A flight the recording cuts is left out.
function findFlights(frames, height) {
  const flights = [];
  let start = null;
  frames.forEach((frame, index) => {
    const isUp = frame[height] - restingHeightMeters > offGroundMeters;
    // A body already in the air when the recording starts is a flight cut short.
    if (isUp && start === null && index > 0 && frames[index - 1][height] - restingHeightMeters <= offGroundMeters) {
      start = index;
    } else if (!isUp && start !== null) {
      const shown = frames.slice(start, index);
      flights.push({ t: shown[0].t, seconds: frame.t - shown[0].t, meters: Math.max(...shown.map((each) => each[height])) - restingHeightMeters, shown });
      start = null;
    }
  });
  return flights;
}

// How often the legs agree with the body: they show the jump while it is well off the ground, and not while it has stood
// on it for a while.
function legMeasures(who, frames, flights, height, legs) {
  const isDead = (frame) => (height === 'grY' ? frame.hp : frame.ohp) <= 0;
  const inAir = flights.flatMap(({ shown }) => shown.filter((frame) => frame[height] - restingHeightMeters > 0.2 && !isDead(frame)));
  const isLow = (frame) => frame[height] - restingHeightMeters <= offGroundMeters;
  const onGround = frames.filter((frame) => isLow(frame) && !flights.some(({ t, seconds }) => frame.t > t - 0.1 && frame.t < t + seconds + 0.1));
  return [
    share(`${who} legs in the air`, inAir.filter((frame) => frame[legs] === 1).length, inAir.length, 'frames in the air show the jump'),
    share(`${who} legs on the ground`, onGround.filter((frame) => frame[legs] === 0).length, onGround.length, 'frames on the ground do not'),
  ];
}

function measureJump(recording) {
  const { frames, events, config, folder } = recording;
  const { HeightMeters: height, AirTimeMilliseconds: airTime } = config.Movement.Jump;
  const forged = events.find(({ name }) => name === 'forge.start').t;
  const honest = frames.filter((frame) => frame.t < forged);
  const mine = findFlights(honest, 'grY');
  const others = findFlights(honest, 'oGrY');
  const isTrue = ({ meters, seconds }) => Math.abs(meters / height - 1) <= heightTolerance && Math.abs((1000 * seconds) / airTime - 1) <= airTimeTolerance;
  const seconds = (values) => `${milliseconds(percentile(values, 0.5))} (${milliseconds(Math.min(...values))} to ${milliseconds(Math.max(...values))})`;
  const meters = (values) => `${percentile(values, 0.5).toFixed(2)} m (${Math.min(...values).toFixed(2)} to ${Math.max(...values).toFixed(2)})`;
  const measures = [];
  for (const kind of ['standing', 'running']) {
    const presses = events.filter(({ name }) => name === `press.jump.${kind}`);
    const answers = presses.map(({ t }) => ({ t, flight: mine.find((flight) => flight.t > t && flight.t < t + 0.3) })).filter(({ flight }) => flight);
    measures.push(share(`${kind} jumps`, answers.length, presses.length, `presses while ${kind} jumped`));
    if (answers.length > 0) {
      const slowest = Math.round(1000 * Math.max(...answers.map(({ t, flight }) => flight.t - t)));
      measures.push(
        limit(`${kind} takeoff`, slowest, 'the slowest takeoff after the press, in ms', { maximum: takeoffMilliseconds }),
        note(
          `${kind} flight`,
          `off the ground after ${seconds(answers.map(({ t, flight }) => flight.t - t))}, up ${meters(answers.map(({ flight }) => flight.meters))}, for ${seconds(answers.map(({ flight }) => flight.seconds))}`
        )
      );
    }
  }
  measures.push(
    share('true flights', mine.filter(isTrue).length, mine.length, `of my jumps were ${height} m high and ${airTime} ms long, within 10%`),
    share('its true flights', others.filter(isTrue).length, others.length, "of the opponent's jumps were too"),
    ...legMeasures('my', honest, mine, 'grY', 'jump'),
    ...legMeasures('its', honest, others, 'oGrY', 'oJump')
  );

  const dodged = (place) => {
    const presses = events.filter(({ name }) => name === `press.dodge.${place}`);
    return [presses.filter(({ t }) => events.some((event) => event.name === 'me.dodge' && event.t >= t && event.t < t + 0.2)).length, presses.length];
  };
  measures.push(
    limit('air dodges', dodged('air')[0], 'presses of the dodge key in the air that dodged', { maximum: 0 }),
    share('ground dodges', ...dodged('ground'), 'presses of it after landing dodged'),
    ...hitMeasures({ ...recording, frames: honest }, (open) => open.grY - restingHeightMeters > 0.3)
  );

  // The control: a client that asks for a jump on every tick gets one jump per landing and the rest refused.
  const cheating = frames.filter((frame) => frame.t >= forged);
  const lines = readFileSync(join(folder, 'server.log'), 'utf8')
    .split('\n')
    .filter((line) => line.includes('Rejected '));
  const before = Number(events.find(({ name }) => name.startsWith('server.rejections.')).name.slice('server.rejections.'.length));
  const refused = lines.slice(before).filter((line) => line.includes('JumpFromWrongPhase')).length;
  const highest = Number((Math.max(...cheating.map((frame) => frame.grY)) - restingHeightMeters).toFixed(2));
  return [
    ...measures,
    limit('honest refusals', before, 'requests the server refused in honest play', { maximum: 0 }),
    limit('forged refusals', refused, 'forged jumps the server refused', { minimum: 1 }),
    limit('forged height', highest, 'the highest a cheating client got, in meters', { maximum: Number((height * (1 + heightTolerance)).toFixed(2)) }),
  ];
}

export const scenario = {
  about:
    'jump on the spot, out of a run and into swings, dodge in the air, and cheat: how high and how long, do air swings count, and does the server refuse the rest?',
  seconds: 52.5,
  bot: [...wanderingBot, '-botJumpChance', '0.2'],
  measure: measureJump,
};
