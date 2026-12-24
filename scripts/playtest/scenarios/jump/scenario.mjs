import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { milliseconds, percentile, reportHits, restingHeightMeters, wanderingBot } from '../../recording.mjs';
import { say } from '../../../unity/_lib.mjs';

const offGroundMeters = 0.03;

// Every time a body on screen left the ground: when, for how long and how high. A flight the recording cuts is left out.
function findFlights(frames, height) {
  const flights = [];
  let start = null;
  frames.forEach((frame, index) => {
    const isUp = frame[height] - restingHeightMeters > offGroundMeters;
    if (isUp && start === null && index > 0) {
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
function reportLegs(who, frames, flights, height, legs) {
  const isDead = (frame) => (height === 'grY' ? frame.hp : frame.ohp) <= 0;
  const inAir = flights.flatMap(({ shown }) => shown.filter((frame) => frame[height] - restingHeightMeters > 0.2 && !isDead(frame)));
  const isLow = (frame) => frame[height] - restingHeightMeters <= offGroundMeters;
  const onGround = frames.filter((frame) => isLow(frame) && !flights.some(({ t, seconds }) => frame.t > t - 0.1 && frame.t < t + seconds + 0.1));
  const share = (part, whole) => `${((100 * part.length) / Math.max(1, whole.length)).toFixed(1)}%`;
  const right = inAir.filter((frame) => frame[legs] === 1);
  const wrong = onGround.filter((frame) => frame[legs] === 1);
  say('', `      ${who.padEnd(14)} show the jump in ${share(right, inAir)} of the frames in the air and in ${share(wrong, onGround)} of those on the ground`);
}

function reportJump(frames, events, config, folder) {
  const { HeightMeters: height, AirTimeMilliseconds: airTime } = config.Movement.Jump;
  const forged = events.find(({ name }) => name === 'forge.start').t;
  const honest = frames.filter((frame) => frame.t < forged);
  const mine = findFlights(honest, 'grY');
  const others = findFlights(honest, 'oGrY');
  const seconds = (values) => `${milliseconds(percentile(values, 0.5))} (${milliseconds(Math.min(...values))} to ${milliseconds(Math.max(...values))})`;
  const meters = (values) => `${percentile(values, 0.5).toFixed(2)} m (${Math.min(...values).toFixed(2)} to ${Math.max(...values).toFixed(2)})`;
  say('', `      config         ${height} m high, ${airTime} ms in the air`);
  for (const kind of ['standing', 'running']) {
    const presses = events.filter(({ name }) => name === `press.jump.${kind}`);
    const answers = presses.map(({ t }) => ({ t, flight: mine.find((flight) => flight.t > t && flight.t < t + 0.3) })).filter(({ flight }) => flight);
    say(answers.length < presses.length ? 'red' : '', `      ${kind.padEnd(14)} ${answers.length} of ${presses.length} presses jumped`);
    if (answers.length > 0) {
      say('', `        off the ground after ${seconds(answers.map(({ t, flight }) => flight.t - t))}`);
      say('', `        up ${meters(answers.map(({ flight }) => flight.meters))}, for ${seconds(answers.map(({ flight }) => flight.seconds))}`);
    }
  }
  if (others.length > 0) {
    say('', `      opponent       ${others.length} jumps, up ${meters(others.map((flight) => flight.meters))}, for ${seconds(others.map((flight) => flight.seconds))}`);
  }
  reportLegs('my legs', honest, mine, 'grY', 'jump');
  reportLegs('its legs', honest, others, 'oGrY', 'oJump');

  for (const [place, expected] of [
    ['air', 0],
    ['ground', 1],
  ]) {
    const presses = events.filter(({ name }) => name === `press.dodge.${place}`);
    const started = presses.filter(({ t }) => events.some((event) => event.name === 'me.dodge' && event.t >= t && event.t < t + 0.2));
    const isRight = started.length === expected * presses.length;
    say(isRight ? '' : 'red', `      dodge          ${started.length} of ${presses.length} presses ${place === 'air' ? 'in the air' : 'on the ground'} dodged`);
  }

  say('', '      swings that opened in the air:');
  reportHits(honest, events, config, (open) => open.grY - restingHeightMeters > 0.3);

  // The control: a client that asks for a jump on every tick gets one jump per landing and the rest refused.
  const cheating = frames.filter((frame) => frame.t >= forged);
  const lines = readFileSync(join(folder, 'server.log'), 'utf8').split('\n').filter((line) => line.includes('Rejected '));
  const before = Number(events.find(({ name }) => name.startsWith('server.rejections.')).name.slice('server.rejections.'.length));
  const refused = lines.slice(before).filter((line) => line.includes('JumpFromWrongPhase')).length;
  say(before > 0 ? 'red' : '', `      rejections     ${before} in honest play`);
  say(refused === 0 ? 'red' : '', `      cheating       ${refused} forged jumps refused, never over ${(Math.max(...cheating.map((frame) => frame.grY)) - restingHeightMeters).toFixed(2)} m`);
}

export const scenario = {
  about: 'jump on the spot, out of a run and into swings, dodge in the air, and cheat: how high and how long, do air swings count, and does the server refuse the rest?',
  seconds: 52.5,
  bot: [...wanderingBot, '-botJumpChance', '0.2'],
  report: ({ frames, events, config, folder }) => reportJump(frames, events, config, folder),
};
