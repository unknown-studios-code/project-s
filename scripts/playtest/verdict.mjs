// Decides whether a playtest passed. A scenario measures each run and returns measures of three kinds:
//   share   how many tries came out right, out of how many. Added up over the runs, it must be over 90%.
//   limit   a value with a minimum, a maximum or both. It must hold in every run.
//   note    something to read, with no say in the verdict.
// What no run may show, in any scenario, is an alarm: it fails the playtest at its first occurrence.
//
// The limits are the design's, not the machine's: never raise one to make a run pass. A number that misses is a bug in the
// game or in the scenario, and the recording says which.
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { distance, fastestMetersPerSecond, percentile } from './recording.mjs';

// What a share must be over, and how many runs of the same scenario a verdict needs: one session differs from the next.
const requiredShare = 0.9;
export const runsPerVerdict = 3;
// Near a timing limit one try says yes and the next says no, so a share of fewer tries than this says nothing.
const leastTries = 5;
// A body on screen that moves this much farther in one frame than anything in the game can go was moved, not played.
export const teleportMeters = 1;
// How long after its health is full again a body may still jump to its spawn point.
const respawnSeconds = 0.5;
// The simulated round trip is 150 ms. Twice that means the Editor also ran as a server, and nothing measured counts.
const roundTripMilliseconds = [120, 220];

export const share = (name, passed, total, about, { least = leastTries } = {}) => ({ kind: 'share', name, passed, total, about, least });
export const limit = (name, value, about, { minimum = -Infinity, maximum = Infinity } = {}) => ({ kind: 'limit', name, value, about, minimum, maximum });
export const note = (name, about) => ({ kind: 'note', name, about });

// Whether a body on screen may be on its way to its spawn point: its health is full again before it gets there.
export function findRespawns(events, config, who) {
  const respawns = events.filter(({ name }) => name === `${who}.health.${config.Combat.MaximumHealth}`);
  return (t) => respawns.some((respawn) => t > respawn.t - respawnSeconds && t < respawn.t + respawnSeconds);
}

// The times a body on screen jumped to another place, except to its spawn point after a respawn.
export function findTeleports(frames, events, config, who, x, z) {
  const isRespawning = findRespawns(events, config, who);
  return frames
    .slice(1)
    .filter((frame, index) => distance(frames[index], frame, x, z) > teleportMeters + fastestMetersPerSecond(config) * frame.dt && !isRespawning(frame.t));
}

// The errors a player build wrote to its log. The log carries no severity, and a build leaves Debug.LogError out of the stack
// trace, so the text tells: ServerErrorLogger starts with "Error: ", and FishNet's and Unity's own errors name their method.
export function readLogErrors(path) {
  if (!existsSync(path)) {
    return [`${path} is missing`];
  }
  const lines = readFileSync(path, 'utf8').split('\n');
  return lines.flatMap((line, index) => {
    if (/^([\w.]*Exception\b|Error: )/.test(line)) {
      return [line.trim()];
    }
    if (!/:(Internal)?Log(Error|Assertion|Exception)\b/.test(line)) {
      return [];
    }
    // Back to the message the trace belongs to.
    let first = index;
    while (first > 0 && /:\w+\s?\(.*\)/.test(lines[first])) {
      first--;
    }
    return /^([\w.]*Exception\b|Error: )/.test(lines[first]) ? [] : [lines[first].trim()];
  });
}

/** What went wrong in a run whatever it played: each entry fails the playtest. */
export function findAlarms({ frames, events, config, folder }, consoleErrors) {
  const alarms = consoleErrors.map((message) => `the client logged an error: ${message}`);
  for (const [who, log] of [
    ['server', 'server.log'],
    ['bot', 'bot.log'],
  ]) {
    alarms.push(...readLogErrors(join(folder, log)).map((message) => `the ${who} logged an error: ${message}`));
  }
  for (const [who, label, x, z] of [
    ['me', 'my character', 'grX', 'grZ'],
    ['other', 'the opponent', 'oGrX', 'oGrZ'],
  ]) {
    const teleports = findTeleports(frames, events, config, who, x, z);
    if (teleports.length > 0) {
      const times = teleports.slice(0, 5).map(({ t }) => `${t.toFixed(2)} s`);
      alarms.push(`${label} teleported without a respawn, in ${teleports.length} frames: ${times.join(', ')}${teleports.length > times.length ? '...' : ''}`);
    }
  }
  for (const [label, height] of [
    ['my character', 'grY'],
    ['the opponent', 'oGrY'],
  ]) {
    const lost = frames.find((frame) => !(frame[height] > -0.5));
    if (lost) {
      alarms.push(`${label} left the arena through the floor at ${lost.t.toFixed(2)} s`);
    }
  }
  return alarms;
}

/** Why a run proves nothing, or nothing when it counts. */
export function findVoid({ frames }) {
  if (frames.length === 0) {
    return 'the recording holds no frames';
  }
  const roundTrip = percentile(
    frames.map((frame) => frame.rtt),
    0.5
  );
  const [low, high] = roundTripMilliseconds;
  return roundTrip < low || roundTrip > high ? `the round trip was ${roundTrip} ms, and the game is judged at 150 ms` : '';
}

const percent = (passed, total) => `${((100 * passed) / Math.max(1, total)).toFixed(0)}%`;

function judgeMeasure(name, runs) {
  const found = runs.map((run) => run.measures.find((measure) => measure.name === name));
  const [{ kind, about, least, minimum, maximum }] = found.filter(Boolean);
  const isInEveryRun = found.every(Boolean);
  if (kind === 'share') {
    const [passed, total] = ['passed', 'total'].map((key) => found.reduce((sum, measure) => sum + (measure?.[key] ?? 0), 0));
    const isEnough = total >= least;
    return {
      kind,
      name,
      about,
      passed,
      total,
      isPassed: isEnough && passed / total > requiredShare,
      text: `${passed} of ${total} ${about} (${percent(passed, total)}${isEnough ? '' : `, and it needs ${least} tries`})`,
      runs: found.map((measure) => (measure ? `${measure.passed}/${measure.total}` : '-')),
    };
  }
  if (kind === 'limit') {
    const bounds = [Number.isFinite(minimum) ? `at least ${minimum}` : '', Number.isFinite(maximum) ? `at most ${maximum}` : ''].filter(Boolean).join(' and ');
    return {
      kind,
      name,
      about,
      minimum: Number.isFinite(minimum) ? minimum : undefined,
      maximum: Number.isFinite(maximum) ? maximum : undefined,
      isPassed: isInEveryRun && found.every(({ value }) => value >= minimum && value <= maximum),
      text: `${about}, ${bounds}`,
      runs: found.map((measure) => (measure ? String(measure.value) : '-')),
    };
  }
  return { kind, name, about, isPassed: true, text: '', runs: found.map((measure) => measure?.about ?? '-') };
}

/**
 * Judges the runs of one scenario together.
 * passed: every measure and no alarm, over enough runs. failed: something is wrong, whatever the number of runs.
 * incomplete: too few runs that count to say either.
 */
export function judge(runs) {
  const counted = runs.filter((run) => !run.voidReason);
  const names = [...new Set(counted.flatMap((run) => run.measures.map((measure) => measure.name)))];
  const measures = names.map((name) => judgeMeasure(name, counted));
  const alarms = counted.flatMap((run) => run.alarms.map((alarm) => ({ run: run.number, alarm })));
  const isComplete = counted.length >= runsPerVerdict;
  // A share is only judged over enough runs; a limit has already been broken by the one run that broke it.
  const hasFailed = alarms.length > 0 || measures.some(({ kind, isPassed }) => !isPassed && (isComplete || kind === 'limit'));
  return { verdict: hasFailed ? 'failed' : isComplete ? 'passed' : 'incomplete', isComplete, measures, alarms };
}
