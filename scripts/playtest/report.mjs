// Reads a playtest recording and prints it in the terms a player would use. run-playtest.mjs calls it.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { say } from '../unity/_lib.mjs';

const ticksPerSecond = 30;
// The recorder plays nothing before this: SettleSeconds in play-recorder.cs.
const settleSeconds = 1.5;
const bodyRadiusMeters = 0.35;
// The health drop of a swing seen on this client shows from the hit to about half a second after it.
const damageWindowSeconds = 0.6;
// A foot stands on the ground while the bone at its ball is this close to it.
const plantedHeightMeters = 0.02;
// How long the character has run one way before a step counts as a step of that run.
const settledSeconds = 0.2;
const directions = ['forward', 'right', 'backward', 'left'];
// What a player feels of a hit, as each frame of the recording shows it: the pose of either body stands still, the camera
// is away from its orbit, or the body that was hit makes a sound.
const feedback = {
  chase: {
    'my pause': (frame) => frame.pose === 0,
    'its pause': (frame) => frame.oPose === 0,
    'camera shake': (frame) => frame.shake > 0.001,
    'impact sound': (frame) => frame.oSound === 1,
  },
  dodge: {
    'my pause': (frame) => frame.pose === 0,
    'camera shake': (frame) => frame.shake > 0.001,
    'impact sound': (frame) => frame.sound === 1,
  },
};
// Feedback that takes longer than this to begin does not belong to the hit any more, and all of it is over by then.
const feedbackWindowSeconds = 0.5;

function readFrames(folder) {
  const [head, ...lines] = readFileSync(join(folder, 'frames.csv'), 'utf8').trim().split('\n');
  const names = head.trim().split(',');
  return lines.map((line) => {
    const cells = line.split(',');
    return Object.fromEntries(names.map((name, index) => [name, name === 'keys' ? cells[index] : Number(cells[index])]));
  });
}

function readEvents(folder) {
  const text = readFileSync(join(folder, 'events.csv'), 'utf8').trim();
  return text.split('\n').map((line) => {
    const [time, , ...name] = line.trim().split(',');
    return { t: Number(time), name: name.join(',') };
  });
}

const percentile = (values, share) => [...values].sort((a, b) => a - b)[Math.min(values.length - 1, Math.floor(share * values.length))];
const milliseconds = (seconds) => `${Math.round(1000 * seconds)} ms`;
const distance = (a, b, x, z) => Math.hypot(b[x] - a[x], b[z] - a[z]);
const frameAt = (frames, time) => frames.find((frame) => frame.t >= time) ?? frames[frames.length - 1];

// A step of more than a meter in one frame: a teleport on screen, unless the character respawned.
function countJumps(frames, x, z) {
  return frames.slice(1).filter((frame, index) => distance(frames[index], frame, x, z) > 1).length;
}

function reportCommon(frames, events) {
  const steps = frames.slice(1).map((frame) => frame.dt);
  const respawns = (who) => events.filter((event) => event.name === `${who}.health.100`).length;
  say(
    '',
    `      frames         ${frames.length}, ${(1000 * percentile(steps, 0.5)).toFixed(1)} ms each, 1 in 100 over ${(1000 * percentile(steps, 0.99)).toFixed(1)} ms`
  );
  say(
    '',
    `      round trip     ${percentile(
      frames.map((frame) => frame.rtt),
      0.5
    )} ms`
  );
  say('', `      my snaps       ${countJumps(frames, 'rootX', 'rootZ')} jumps over 1 m, ${respawns('me')} respawns`);
  say('', `      opponent snaps ${countJumps(frames, 'oRootX', 'oRootZ')} jumps over 1 m, ${respawns('other')} respawns`);
}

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

// How long after the hitbox opened on this screen the blade crossed the front of the character; negative when it was early.
// Null for a swing that never opened it: refused, or cancelled by a dodge or a death.
function strikeDelay(frames, swing, seconds) {
  const shown = frames.filter((frame) => frame.t >= swing.t && frame.t < swing.t + seconds);
  const opening = shown.find((frame) => frame.slash === 1);
  // The strike comes from the right to the left. The guard before it can sway over the front too, so the crossing closest to
  // the opening is the strike.
  const delays = shown
    .filter((frame, index) => index > 0 && shown[index - 1].blade > 0 && frame.blade <= 0 && shown[index - 1].blade - frame.blade < 180)
    .map((frame) => frame.t - (opening?.t ?? 0))
    .sort((a, b) => Math.abs(a) - Math.abs(b));
  return opening && delays.length > 0 ? delays[0] : null;
}

function reportStrikes(frames, swings, seconds) {
  const delays = swings.map((swing) => strikeDelay(frames, swing, seconds)).filter((delay) => delay !== null);
  if (delays.length === 0) {
    say('red', '      strike         no swing opened its hitbox on screen');
    return;
  }
  const worst = delays.reduce((a, b) => (Math.abs(b) > Math.abs(a) ? b : a));
  const median = percentile(delays, 0.5);
  say('', `      strike         the blade crosses the front ${milliseconds(median)} after the hitbox opens, worst ${milliseconds(worst)}, in ${delays.length} swings`);
}

// The moments a character lost health on this client. A respawn fills it instead.
const healthDrops = (events, who, config) =>
  events.filter(({ name }) => name.startsWith(`${who}.health.`) && Number(name.slice(`${who}.health.`.length)) < config.Combat.MaximumHealth);

// How many of the hits gave each kind of feedback, how long after the health dropped it began and how long it lasted. A
// kind that was already going on when the hit landed is no answer to it and counts as missing.
function reportHitFeedback(frames, hits, kinds) {
  const end = frames[frames.length - 1].t;
  const complete = hits.filter(({ t }) => t > frames[0].t && t + feedbackWindowSeconds < end);
  for (const [name, isOn] of Object.entries(kinds)) {
    const answers = complete.flatMap(({ t }) => {
      const first = frames.findIndex((frame) => frame.t >= t);
      const shown = frames.slice(first).filter((frame) => frame.t < t + feedbackWindowSeconds);
      const begin = shown.findIndex(isOn);
      if (begin < 0 || (begin === 0 && isOn(frames[first - 1]))) {
        return [];
      }
      // To the last frame that shows it: a shaking camera passes through its place more than once.
      const over = Math.min(shown.findLastIndex(isOn) + 1, shown.length - 1);
      return [{ delay: shown[begin].t - t, length: shown[over].t - shown[begin].t }];
    });
    const delays = answers.map(({ delay }) => delay);
    const timing =
      answers.length > 0
        ? `, begins after ${milliseconds(percentile(delays, 0.5))}, worst ${milliseconds(Math.max(...delays))}, lasts ${milliseconds(
            percentile(
              answers.map(({ length }) => length),
              0.5
            )
          )}`
        : '';
    say('', `      ${name.padEnd(14)} on ${answers.length} of ${complete.length} hits${timing}`);
  }
}

// The control: a swing that hit nobody must not be felt as a hit.
function reportSilentMisses(frames, misses, kinds) {
  const felt = misses.filter(({ from, to }) => frames.some((frame) => frame.t >= from && frame.t < to && Object.values(kinds).some((isOn) => isOn(frame))));
  say(felt.length > 0 ? 'red' : '', `      misses         ${felt.length} of ${misses.length} swings without a hit paused, shook or sounded like one`);
}

function reportChase(frames, events, config) {
  const attack = config.Combat.BasicAttack;
  const windup = Math.ceil((attack.WindupMilliseconds * ticksPerSecond) / 1000) / ticksPerSecond;
  let touched = 0;
  let landed = 0;
  let unseen = 0;

  // Left out: a swing the recording ends before the answer to, and one that started at a body whose owner respawned
  // before the hit, which the server ignores on purpose.
  const end = frames[frames.length - 1].t;
  const isJudged = ({ t }) =>
    t + windup + damageWindowSeconds < end && !events.some((event) => event.name === 'other.health.100' && event.t > t && event.t < t + windup + damageWindowSeconds);

  for (const swing of events.filter((event) => event.name === 'me.attack' && isJudged(event))) {
    const aim = (frameAt(frames, swing.t).rootYaw * Math.PI) / 180;
    const open = frameAt(frames, swing.t + windup);
    const center = { x: open.rootX + attack.ReachMeters * Math.sin(aim), z: open.rootZ + attack.ReachMeters * Math.cos(aim) };
    const isTouching = Math.hypot(open.oGrX - center.x, open.oGrZ - center.z) <= attack.RadiusMeters + bodyRadiusMeters;
    const hasLanded = events.some(({ t, name }) => name.startsWith('other.health') && t > swing.t + windup && t < swing.t + windup + damageWindowSeconds);
    if (open.ohp > 0 && isTouching) {
      touched++;
      landed += hasLanded ? 1 : 0;
    } else if (open.ohp > 0 && hasLanded) {
      unseen++;
    }
  }

  say('', `      hits           ${landed} of ${touched} swings that touched the opponent on screen did damage`);
  say('', `      ghost hits     ${unseen} swings did damage without touching it on screen`);
  reportStrikes(
    frames,
    events.filter((event) => event.name === 'me.attack'),
    windup + Math.ceil((attack.ActiveMilliseconds * ticksPerSecond) / 1000) / ticksPerSecond + 0.1
  );

  const drops = [...healthDrops(events, 'other', config), ...healthDrops(events, 'me', config)];
  // The opponent's own swing makes it sound too, so a miss while it swings tells nothing.
  const misses = events
    .filter((event) => event.name === 'me.attack' && isJudged(event))
    .map(({ t }) => ({ from: t + windup, to: t + windup + damageWindowSeconds }))
    .filter(({ from, to }) => !drops.some(({ t }) => t > from - feedbackWindowSeconds && t < to))
    .filter(({ from, to }) => !events.some(({ t, name }) => name === 'other.attack' && t > from - 1 && t < to));
  reportHitFeedback(frames, healthDrops(events, 'other', config), feedback.chase);
  reportSilentMisses(frames, misses, feedback.chase);
}

function reportDodge(frames, events, config) {
  const windup = config.Combat.BasicAttack.WindupMilliseconds / 1000;
  const drops = healthDrops(events, 'me', config);
  const byDelay = new Map();
  for (const swing of events.filter((event) => event.name.startsWith('swing.delay.'))) {
    const delay = Number(swing.name.slice('swing.delay.'.length));
    const wasHit = events.some(({ t, name }) => /^me\.health\.(?!100$)/.test(name) && t > swing.t + 0.05 && t < swing.t + windup + 0.35);
    const row = byDelay.get(delay) ?? { swings: 0, hits: 0 };
    byDelay.set(delay, { swings: row.swings + 1, hits: row.hits + (wasHit ? 1 : 0) });
  }

  say('', `      windup         ${config.Combat.BasicAttack.WindupMilliseconds} ms, invulnerable for ${config.Combat.Dodge.InvulnerabilityMilliseconds} ms`);
  for (const [delay, { swings, hits }] of [...byDelay].sort((a, b) => a[0] - b[0])) {
    say('', `      ${delay < 0 ? 'no dodge      ' : `after ${milliseconds(delay)}`.padEnd(14)} avoided ${swings - hits} of ${swings}`);
  }

  // From the moment the swing can hit, so the last of an earlier hit's feedback is over.
  const avoided = events
    .filter((event) => event.name.startsWith('swing.delay.'))
    .map(({ t }) => ({ from: t + windup, to: t + windup + 0.35 }))
    .filter(({ from, to }) => to < frames[frames.length - 1].t && !drops.some(({ t }) => t > from - feedbackWindowSeconds && t < to));
  reportHitFeedback(frames, drops, feedback.dodge);
  reportSilentMisses(frames, avoided, feedback.dodge);
}

export function report(scenario, folder, config) {
  const frames = readFrames(folder).filter((frame) => frame.t > settleSeconds);
  const events = readEvents(folder);
  reportCommon(frames, events);
  if (scenario === 'move') {
    reportMove(frames, events, config);
  } else if (scenario === 'chase') {
    reportChase(frames, events, config);
  } else if (scenario === 'dodge') {
    reportDodge(frames, events, config);
  }
}
