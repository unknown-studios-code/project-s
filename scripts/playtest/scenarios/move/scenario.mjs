import { distance, percentile, wanderingBot } from '../../recording.mjs';
import { limit, note, share } from '../../verdict.mjs';

// A foot stands on the ground while the bone at its ball is this close to it.
const plantedHeightMeters = 0.02;
// How long the character has run one way before a step counts as a step of that run.
const settledSeconds = 0.2;
// A foot that slides farther than this while it stands is seen to skate.
const slipCentimeters = 10;
// Movement is predicted, so the server's 150 ms must not show: a tick to send the key, one to simulate it and the smoothing.
const answerMilliseconds = 120;
const directions = ['forward', 'right', 'backward', 'left'];

// The way the character runs relative to its facing, or null while it is not at full speed. Measured over a tenth of a
// second, because one frame of the smoothed body is too short to give a speed.
function runningDirection(frames, index, speedMetersPerSecond) {
  let [first, last] = [index, index];
  while (first > 0 && frames[index].t - frames[first].t < 0.05) {
    first--;
  }
  while (last < frames.length - 1 && frames[last].t - frames[index].t < 0.05) {
    last++;
  }
  const [before, after] = [frames[first], frames[last]];
  const speed = distance(before, after, 'grX', 'grZ') / (after.t - before.t);
  if (Math.abs(speed / speedMetersPerSecond - 1) > 0.05) {
    return null;
  }
  const bearing = (Math.atan2(after.grX - before.grX, after.grZ - before.grZ) * 180) / Math.PI - frames[index].grYaw;
  return directions[((Math.round(bearing / 90) % 4) + 4) % 4];
}

// How far a foot moves over the ground between landing and lifting, in centimeters, for each step taken at full speed in a
// direction the character has already run in for a moment. A step that starts, stops or turns slides by nature: the
// character changes its speed at once, and legs cannot.
function footSlips(frames, foot, speedMetersPerSecond) {
  const slips = [];
  let landing = null;
  let slip = 0;
  frames.forEach((frame, index) => {
    if (frame[`${foot}Y`] - frame.grY < plantedHeightMeters) {
      landing ??= index;
      slip = Math.max(slip, 100 * distance(frames[landing], frame, `${foot}X`, `${foot}Z`));
      return;
    }
    if (landing !== null) {
      const start = frames.findIndex(({ t }) => t > frames[landing].t - settledSeconds);
      const ways = new Set(frames.slice(start, index).map((_, offset) => runningDirection(frames, start + offset, speedMetersPerSecond)));
      const [direction] = ways;
      if (ways.size === 1 && direction !== null) {
        slips.push({ direction, slip });
      }
    }
    landing = null;
    slip = 0;
  });
  return slips;
}

function feetMeasures(frames, config) {
  const slips = ['lf', 'rf'].flatMap((foot) => footSlips(frames, foot, config.Movement.SpeedMetersPerSecond));
  return [
    share('planted feet', slips.filter(({ slip }) => slip <= slipCentimeters).length, slips.length, `steps at full speed slid ${slipCentimeters} cm or less`),
    ...directions.map((direction) => {
      const steps = slips.filter((step) => step.direction === direction).map((step) => step.slip);
      const summary = steps.length > 0 ? `median ${percentile(steps, 0.5).toFixed(1)} cm, worst ${Math.max(...steps).toFixed(1)} cm` : 'no whole step';
      return note(`slip ${direction}`, `${steps.length} steps, ${summary}`);
    }),
  ];
}

// How long the body on screen took to move after a press of W, or to stand still after its release: the slowest, in milliseconds.
function slowestAnswer(frames, events, isDown) {
  const answers = events
    .filter(({ name }) => name === (isDown ? 'key.W.down' : 'key.W.up'))
    .map(({ t }) => {
      const start = frames.findIndex((frame) => frame.t >= t);
      const answer = frames.findIndex((frame, index) => {
        const later = frames[index + 8];
        const speed = later ? distance(frame, later, 'grX', 'grZ') / (later.t - frame.t) : 0;
        return index >= start && later && (isDown ? speed > 1 : speed < 0.2);
      });
      return answer < 0 ? Infinity : Math.round(1000 * (frames[answer].t - t));
    });
  return answers.length > 0 ? Math.max(...answers) : Infinity;
}

function measureMove({ frames, events, config }) {
  const dodges = events.filter(({ name }) => name === 'key.LeftShift.down');
  const answered = dodges.filter(({ t }) => events.some((event) => event.name === 'me.dodge' && event.t >= t && event.t < t + 0.2));
  return [
    limit('start', slowestAnswer(frames, events, true), 'the slowest start after pressing W, in ms', { maximum: answerMilliseconds }),
    limit('stop', slowestAnswer(frames, events, false), 'the slowest stop after releasing W, in ms', { maximum: answerMilliseconds }),
    share('dodges', answered.length, dodges.length, 'presses of the dodge key dodged'),
    ...feetMeasures(frames, config),
  ];
}

export const scenario = {
  about: 'run, stop, strafe, turn and dodge: input delay, smoothness and foot slip',
  seconds: 22,
  bot: wanderingBot,
  measure: measureMove,
};
