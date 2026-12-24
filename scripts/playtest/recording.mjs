// Reads a playtest recording and measures it in the terms a player would use: what every scenario prints, and what more than
// one of them needs. A scenario's own numbers are in its folder under scenarios/.
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { say } from '../unity/_lib.mjs';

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

// A step of more than a meter in one frame: a teleport on screen, unless the character respawned.
function countJumps(frames, x, z) {
  return frames.slice(1).filter((frame, index) => distance(frames[index], frame, x, z) > 1).length;
}

export function reportCommon(frames, events) {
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

// The moments a character lost health on this client. A respawn fills it instead.
export const healthDrops = (events, who, config) =>
  events.filter(({ name }) => name.startsWith(`${who}.health.`) && Number(name.slice(`${who}.health.`.length)) < config.Combat.MaximumHealth);

// How many of the hits gave each kind of feedback, how long after the health dropped it began and how long it lasted. A
// kind that was already going on when the hit landed is no answer to it and counts as missing.
export function reportHitFeedback(frames, hits, kinds) {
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
export function reportSilentMisses(frames, misses, kinds) {
  const felt = misses.filter(({ from, to }) => frames.some((frame) => frame.t >= from && frame.t < to && Object.values(kinds).some((isOn) => isOn(frame))));
  say(felt.length > 0 ? 'red' : '', `      misses         ${felt.length} of ${misses.length} swings without a hit paused, shook or sounded like one`);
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
export function reportHits(frames, events, config, isCounted) {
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

  say('', `      hits           ${landed} of ${touched} swings that touched the opponent on screen did damage`);
  say('', `      ghost hits     ${unseen} swings did damage without touching it on screen`);
}

export const windupSeconds = (config) => Math.ceil((config.Combat.BasicAttack.WindupMilliseconds * ticksPerSecond) / 1000) / ticksPerSecond;

// Left out: a swing the recording ends before the answer to, and one that started at a body whose owner respawned before
// the hit, which the server ignores on purpose.
export function isJudged(frames, events, config, { t }) {
  const answer = t + windupSeconds(config) + damageWindowSeconds;
  return answer < frames[frames.length - 1].t && !events.some((event) => event.name === 'other.health.100' && event.t > t && event.t < answer);
}
