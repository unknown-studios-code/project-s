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

function reportMove(frames, events) {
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
}

function reportDodge(events, config) {
  const windup = config.Combat.BasicAttack.WindupMilliseconds / 1000;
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
}

export function report(scenario, folder, config) {
  const frames = readFrames(folder).filter((frame) => frame.t > settleSeconds);
  const events = readEvents(folder);
  reportCommon(frames, events);
  if (scenario === 'move') {
    reportMove(frames, events);
  } else if (scenario === 'chase') {
    reportChase(frames, events, config);
  } else if (scenario === 'dodge') {
    reportDodge(events, config);
  }
}
