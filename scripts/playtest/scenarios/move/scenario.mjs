import { distance, milliseconds, percentile, wanderingBot } from '../../recording.mjs';
import { say } from '../../../unity/_lib.mjs';

// A foot stands on the ground while the bone at its ball is this close to it.
const plantedHeightMeters = 0.02;
// How long the character has run one way before a step counts as a step of that run.
const settledSeconds = 0.2;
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

function reportFeet(frames, config) {
  const slips = ['lf', 'rf'].flatMap((foot) => footSlips(frames, foot, config.Movement.SpeedMetersPerSecond));
  for (const direction of directions) {
    const steps = slips.filter((step) => step.direction === direction).map((step) => step.slip);
    const summary = steps.length > 0 ? `median ${percentile(steps, 0.5).toFixed(1)} cm, worst ${Math.max(...steps).toFixed(1)} cm` : 'no whole step at full speed';
    say('', `      foot slip      ${direction.padEnd(8)} ${steps.length} steps, ${summary}`);
  }
}

function reportMove(frames, events, config) {
  for (const { t, name } of events.filter((event) => /^key\.W\./.test(event.name))) {
    const isDown = name.endsWith('.down');
    const start = frames.findIndex((frame) => frame.t >= t);
    const moved = frames.findIndex((frame, index) => {
      const later = frames[index + 8];
      const speed = later ? distance(frame, later, 'grX', 'grZ') / (later.t - frame.t) : 0;
      return index >= start && later && (isDown ? speed > 1 : speed < 0.2);
    });
    const action = isDown ? 'press' : 'release';
    if (moved < 0) {
      say('red', `      ${action} W        the character never ${isDown ? 'moved' : 'stopped'}`);
    } else {
      say('', `      ${action} W        the character ${isDown ? 'moves' : 'stops'} after ${milliseconds(frames[moved].t - t)}`);
    }
  }
  reportFeet(frames, config);
}

export const scenario = {
  about: 'run, stop, strafe, turn and dodge: input delay, smoothness and foot slip',
  seconds: 22,
  bot: wanderingBot,
  report: ({ frames, events, config }) => reportMove(frames, events, config),
};
