// Reads a playtest recording and measures it in the terms a player would use: what every scenario measures, and what more
// than one of them needs. A scenario's own measures are in its folder under scenarios/.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { findRespawns, limit, note, share, teleportMeters } from './verdict.mjs';

const ticksPerSecond = 30;
// Compiling the recorder freezes the Editor for most of a second, and its client then needs up to two more to catch up with
// the server, so nothing is played or measured before this.
export const settleSeconds = 3;
// A bot that only walks about, over the middle of the arena, and never comes for the player.
export const wanderingBot = ['-botEngageMeters', '0.1', '-botWanderMeters', '12'];
const bodyRadiusMeters = 0.35;
const bodyHeightMeters = 1.8;
// The health drop of a swing seen on this client shows from the hit to about half a second after it.
export const damageWindowSeconds = 0.6;
// The CharacterController rests its skin above the floor, and a body this far over that is off the ground.
export const restingHeightMeters = 0.08;
// Feedback that takes longer than this to begin does not belong to the hit any more, and all of it is over by then.
export const feedbackWindowSeconds = 0.5;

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

// What a scenario's report is given: the frames and events after the start, the server's config and where the files are.
export function readRecording(folder, config) {
  const frames = readFrames(folder).filter((frame) => frame.t > settleSeconds);
  return { frames, events: readEvents(folder), config, folder };
}

export const percentile = (values, share) => [...values].sort((a, b) => a - b)[Math.min(values.length - 1, Math.floor(share * values.length))];
export const milliseconds = (seconds) => `${Math.round(1000 * seconds)} ms`;
export const distance = (a, b, x, z) => Math.hypot(b[x] - a[x], b[z] - a[z]);
export const frameAt = (frames, time) => frames.find((frame) => frame.t >= time) ?? frames[frames.length - 1];

// The fastest thing in the game: a dodge covers its whole distance inside its invulnerability.
export const fastestMetersPerSecond = ({ Movement, Combat }) =>
  Math.max(Movement.SpeedMetersPerSecond, Combat.Dodge.DistanceMeters / (Combat.Dodge.InvulnerabilityMilliseconds / 1000));

// A speed is measured over this long, because one frame of a smoothed body is too short to give one.
const speedSeconds = 0.1;

// The fastest a body on screen went, in m/s. A respawn moves it, which is no speed.
function topSpeed(frames, x, z, isRespawning) {
  let fastest = { speed: 0, t: 0 };
  let last = 0;
  frames.forEach((frame, first) => {
    while (last < frames.length - 1 && frames[last].t - frame.t < speedSeconds) {
      last++;
    }
    // The end of the recording leaves less than that to measure over.
    if (frames[last].t - frame.t >= speedSeconds && last > first && !isRespawning(frame.t) && !isRespawning(frames[last].t)) {
      const speed = distance(frame, frames[last], x, z) / (frames[last].t - frame.t);
      fastest = speed > fastest.speed ? { speed, t: frame.t } : fastest;
    }
  });
  return fastest;
}

// Smoothing spreads a correction over many frames, so no single one shows it as a teleport, but the player sees the body fly.
// The measure is the teleport's own: a meter farther than anything in the game can go, here in a tenth of a second.
function speedMeasures({ frames, events, config }) {
  const maximum = Number((fastestMetersPerSecond(config) + teleportMeters / speedSeconds).toFixed(1));
  return [
    ['my top speed', 'me', 'grX', 'grZ'],
    ['its top speed', 'other', 'oGrX', 'oGrZ'],
  ].flatMap(([name, who, x, z]) => {
    const { speed, t } = topSpeed(frames, x, z, findRespawns(events, config, who));
    return [limit(name, Number(speed.toFixed(1)), 'the fastest the body went on screen, in m/s', { maximum }), note(`${name} at`, `${t.toFixed(2)} s`)];
  });
}

export function commonMeasures(recording) {
  const { frames } = recording;
  const steps = frames.slice(1).map((frame) => frame.dt);
  const roundTrip = percentile(
    frames.map((frame) => frame.rtt),
    0.5
  );
  return [
    note('frames', `${frames.length}, ${(1000 * percentile(steps, 0.5)).toFixed(1)} ms each, 1 in 100 over ${(1000 * percentile(steps, 0.99)).toFixed(1)} ms`),
    note('round trip', `${roundTrip} ms`),
    ...speedMeasures(recording),
  ];
}

// The moments a character lost health on this client. A respawn fills it instead.
export const healthDrops = (events, who, config) =>
  events.filter(({ name }) => name.startsWith(`${who}.health.`) && Number(name.slice(`${who}.health.`.length)) < config.Combat.MaximumHealth);

// How many of the hits gave each kind of feedback, and how long after the health dropped it began. A kind that was already
// going on when the hit landed is no answer to it and counts as missing.
export function hitFeedback(frames, hits, kinds) {
  const end = frames[frames.length - 1].t;
  const complete = hits.filter(({ t }) => t > frames[0].t && t + feedbackWindowSeconds < end);
  return Object.entries(kinds).flatMap(([name, isOn]) => {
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
    const lengths = answers.map(({ length }) => length);
    const timing = `begins after ${milliseconds(percentile(delays, 0.5))}, worst ${milliseconds(Math.max(...delays))}, lasts ${milliseconds(percentile(lengths, 0.5))}`;
    return [share(name, answers.length, complete.length, 'hits gave it'), ...(answers.length > 0 ? [note(`${name} time`, timing)] : [])];
  });
}

// The control: a swing that hit nobody must not be felt as a hit.
export function silentMisses(frames, misses, kinds) {
  const felt = misses.filter(({ from, to }) => frames.some((frame) => frame.t >= from && frame.t < to && Object.values(kinds).some((isOn) => isOn(frame))));
  return share('silent misses', misses.length - felt.length, misses.length, 'swings without a hit gave none of the feedback of one');
}

// The server's hitbox and a body are both upright capsules. This is how far apart in height their axes are, none when one
// reaches past the end of the other: a slash at the top of a jump passes over a head that stands close.
function heightBetween(frame, attack) {
  const axis = (feet, height, radius) => [feet + radius, feet + Math.max(radius, height - radius)];
  const [low, high] = axis(frame.grY, attack.HeightMeters, attack.RadiusMeters);
  const [otherLow, otherHigh] = axis(frame.oGrY, bodyHeightMeters, bodyRadiusMeters);
  return Math.max(0, otherLow - high, low - otherHigh);
}

// Compares the swings that touched the opponent on screen when their hitbox opened with those that did damage.
export function hitMeasures({ frames, events, config }, isCounted = () => true) {
  const attack = config.Combat.BasicAttack;
  const windup = windupSeconds(config);
  let touched = 0;
  let landed = 0;
  let unseen = 0;
  for (const swing of events.filter((event) => event.name === 'me.attack' && isJudged(frames, events, config, event))) {
    const aim = (frameAt(frames, swing.t).rootYaw * Math.PI) / 180;
    const open = frameAt(frames, swing.t + windup);
    if (!isCounted(open)) {
      continue;
    }
    const center = { x: open.rootX + attack.ReachMeters * Math.sin(aim), z: open.rootZ + attack.ReachMeters * Math.cos(aim) };
    const sideways = Math.hypot(open.oGrX - center.x, open.oGrZ - center.z);
    const isTouching = Math.hypot(sideways, heightBetween(open, attack)) <= attack.RadiusMeters + bodyRadiusMeters;
    const hasLanded = events.some(({ t, name }) => name.startsWith('other.health') && t > swing.t + windup && t < swing.t + windup + damageWindowSeconds);
    if (open.ohp > 0 && isTouching) {
      touched++;
      landed += hasLanded ? 1 : 0;
    } else if (open.ohp > 0 && hasLanded) {
      unseen++;
    }
  }
  return [
    share('hits', landed, touched, 'swings that touched the opponent on screen did damage'),
    share('seen hits', landed, landed + unseen, 'swings that did damage touched it on screen'),
  ];
}

export const windupSeconds = (config) => Math.ceil((config.Combat.BasicAttack.WindupMilliseconds * ticksPerSecond) / 1000) / ticksPerSecond;

// Left out: a swing the recording ends before the answer to, and one that started at a body whose owner respawned before
// the hit, which the server ignores on purpose.
export function isJudged(frames, events, config, { t }) {
  const answer = t + windupSeconds(config) + damageWindowSeconds;
  return answer < frames[frames.length - 1].t && !events.some((event) => event.name === 'other.health.100' && event.t > t && event.t < answer);
}
