// Plays combat scenarios by itself at the server's simulated latency, measures what a player would see, and says whether
// each one passed.
//
//   npm run playtest                                   list the scenarios and what each one answers
//   npm run playtest -- --all                          play every judged scenario three times: the verdict on the game
//   npm run playtest -- --scenario chase               play one, or several as chase,dodge
//   npm run playtest -- --scenario chase --runs 1      play it once, to look: it can fail but not pass
//   npm run playtest -- --scenario chase --check       only compile its play.cs, in the open Editor; needs no builds
//   npm run playtest -- --scenario chase --judge       judge the last recording again, after a change to its measures
//   npm run playtest -- --scenario random --seed 41    play the random player's games again
//   npm run playtest -- --scenario dodge --windup-milliseconds 500
//
// A scenario is a folder under scenarios/: play.cs presses the keys, and scenario.mjs says how long it plays, against which
// bot, and what it measures. A new folder is a new scenario; nothing else names it. verdict.mjs says what passes.
//
// Build the players first (npm run playtest:build); a build older than the code stops the run. An Editor must have the
// project open, out of Play Mode and without unsaved scene changes, with a window or without one (npm run unity:batch:open).
// It plays as the client, with the multiplayer role set to Client for the run. The run is silent: it mutes the Editor, and
// the bot's client plays no sound. Ctrl+C stops the run and puts the Editor back as the end of a run does.
// --windup-milliseconds overrides Combat.BasicAttack.WindupMilliseconds for the run; the committed config is not touched.
//
// Exits 0 when every scenario passed, 1 when one failed, and 2 when nothing failed but there were too few runs to pass.
// Logs/playtest/<scenario>/results.json holds the verdict and the hash of the code it is about.
import { spawnSync } from 'node:child_process';
import { appendFileSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { parseOptions, runWhenMain, sleep } from '../load-test/_lib.mjs';
import { header, projectRoot, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';
import { clientBuild, findStaleBuilds, hashProof, historyFile, recordingFolder } from './builds.mjs';
import { commonMeasures, readRecording, settleSeconds } from './recording.mjs';
import {
  enterPlayMode,
  findStartProblem,
  hasStopped,
  markConsole,
  readConsoleErrors,
  readEditorState,
  restoreEditor,
  startBot,
  startServer,
  stopPlayers,
  waitUntil,
  writeServerConfig,
} from './session.mjs';
import { findAlarms, findVoid, judge, runsPerVerdict } from './verdict.mjs';

const scenarioFolder = join(projectRoot, 'scripts/playtest/scenarios');
// How much longer than its scenario a run may take: the recorder compiles, waits for the client to settle and writes its files.
const spareSeconds = 25;
// What starting and ending a session adds to a run.
const sessionSeconds = 12;
// A run on a disturbed machine proves nothing and is played again, this many times over the whole scenario.
const mostVoidRuns = 2;
const exitCodes = { passed: 0, failed: 1, incomplete: 2 };
const colors = { passed: 'green', failed: 'red', incomplete: 'yellow' };

const scenarioNames = () =>
  readdirSync(scenarioFolder, { withFileTypes: true })
    .filter((entry) => entry.isDirectory())
    .map((entry) => entry.name)
    .sort();
const loadScenario = async (name) => ({ name, isJudged: true, ...(await import(pathToFileURL(join(scenarioFolder, name, 'scenario.mjs')).href)).scenario });

// The Editor compiles one file, so the recorder and what it plays are written into one.
function writeRecorder(name, folder) {
  const parts = [join(projectRoot, 'scripts/playtest/play-recorder.cs'), join(scenarioFolder, name, 'play.cs')];
  const path = join(folder, 'recorder.cs');
  writeFileSync(path, parts.map((part) => readFileSync(part, 'utf8')).join('\n'));
  return path;
}

// Compiles the recorder with the scenario and runs nothing. A recording from an earlier run stays.
function checkScenario(name) {
  const folder = join(recordingFolder, name);
  mkdirSync(folder, { recursive: true });
  const { stdout } = runUnity([
    'command',
    'script',
    'run',
    '--file',
    writeRecorder(name, folder),
    '--dry-run',
    'true',
    '--project-path',
    projectRoot,
    '--no-banner',
  ]);
  const hasPassed = /diagnostics: \[\]/.test(stdout);
  say(hasPassed ? 'green' : 'red', hasPassed ? `OK    ${name} compiles.` : `FAIL  ${name} does not compile:\n${stdout}`);
  return hasPassed;
}

// Judges what a run recorded.
function measureRun(scenario, number, folder, consoleErrors) {
  const recording = readRecording(folder, JSON.parse(readFileSync(join(folder, 'server-config.json'), 'utf8')));
  const voidReason = findVoid(recording);
  return {
    number,
    folder,
    voidReason,
    consoleErrors,
    alarms: voidReason ? [] : findAlarms(recording, consoleErrors),
    measures: voidReason ? [] : [...commonMeasures(recording), ...scenario.measure(recording)],
  };
}

// Plays one run in a session of its own. A run that breaks down is a failure of the game until it is explained.
async function play(scenario, number, options, processes) {
  const folder = join(recordingFolder, scenario.name, `run-${number}`);
  mkdirSync(folder, { recursive: true });
  const seed = options.seed + number - 1;
  const settings = writeServerConfig(folder, options.windupMilliseconds);
  const broken = (alarm) => ({ number, folder, voidReason: '', consoleErrors: [], alarms: [alarm], measures: [] });
  const problem = await findStartProblem({ client: options.client, config: settings.config });
  if (problem) {
    return broken(problem);
  }

  const mark = markConsole();
  const server = await startServer(folder, settings, processes);
  if (!server) {
    return broken(`the server did not start. Read ${join(folder, 'server.log')}.`);
  }
  if (!(await startBot(folder, { client: options.client, botArguments: scenario.bot, seed, config: settings.config }, processes))) {
    return broken(`the bot did not connect. Read ${join(folder, 'bot.log')}.`);
  }
  if (!(await enterPlayMode())) {
    return broken(['the client did not get into the arena.', ...readConsoleErrors(mark)].join(' '));
  }

  const started = runUnity([
    'command',
    'script',
    'run',
    '--file',
    writeRecorder(scenario.name, folder),
    '--entry',
    'PlayRecorderEntry.Start',
    '--args',
    JSON.stringify([folder, settleSeconds, scenario.seconds, seed]),
    '--project-path',
    projectRoot,
    '--no-banner',
  ]);
  if (started.status !== 0) {
    return broken('the recorder did not start: npm run playtest -- --scenario <name> --check says why.');
  }

  // Nothing asks the Editor anything while it plays, so that the recording holds the game's own pace.
  const frames = join(folder, 'frames.csv');
  const hasFinished = await waitUntil(
    () => existsSync(frames),
    scenario.seconds + spareSeconds,
    () => hasStopped(server)
  );
  const consoleErrors = readConsoleErrors(mark);
  if (!hasFinished) {
    const reason = hasStopped(server) ? 'the server stopped during the run' : 'the scenario did not finish';
    return broken([`${reason}. Read the logs in ${folder}.`, ...consoleErrors].join(' '));
  }
  writeFileSync(join(folder, 'console-errors.json'), JSON.stringify(consoleErrors));
  return measureRun(scenario, number, folder, consoleErrors);
}

function printResult(scenario, { verdict, isComplete, measures, alarms }, runs) {
  header(`playtest -- ${scenario.name}`);
  for (const { kind, name, isPassed, text, runs: values } of measures) {
    const shown = kind === 'note' ? values.join(' | ') : `${text}  [${values.join(' ')}]`;
    // Too few runs leave a share open, not failed.
    const hasFailed = !isPassed && (kind === 'limit' || isComplete);
    say(hasFailed ? 'red' : '', `${hasFailed ? 'FAIL  ' : isPassed ? '      ' : '?     '}${name.padEnd(22)} ${shown}`);
  }
  for (const { run, alarm } of alarms) {
    say('red', `ALARM run ${run}: ${alarm}`);
  }
  for (const run of runs.filter(({ voidReason }) => voidReason)) {
    say('yellow', `VOID  run ${run.number}: ${run.voidReason}`);
  }
  const counted = runs.length - runs.filter(({ voidReason }) => voidReason).length;
  const reason = verdict === 'incomplete' ? `: ${counted} run(s) that count, and a verdict needs ${runsPerVerdict}` : '';
  say(colors[verdict], `${verdict.toUpperCase().padEnd(10)} ${scenario.name}${reason}. The recordings are in ${join(recordingFolder, scenario.name)}.`);
}

function conclude(scenario, runs, proof) {
  const result = judge(runs);
  const commit = spawnSync('git', ['rev-parse', 'HEAD'], { cwd: projectRoot, encoding: 'utf8' }).stdout.trim();
  const summary = {
    scenario: scenario.name,
    ...result,
    proof,
    commit,
    finishedAt: new Date().toISOString(),
    runs: runs.map(({ number, folder, voidReason }) => ({ number, folder, voidReason })),
  };
  writeFileSync(join(recordingFolder, scenario.name, 'results.json'), `${JSON.stringify(summary, null, 2)}\n`);
  // Every verdict stays here, so that playing again until it passes shows.
  appendFileSync(historyFile, `${JSON.stringify({ scenario: scenario.name, verdict: result.verdict, proof, at: summary.finishedAt })}\n`);
  printResult(scenario, result, runs);
  return result.verdict;
}

// Judges the recordings of the last run again. What they prove is the code they were recorded with, which this keeps.
function judgeAgain(scenario) {
  const folder = join(recordingFolder, scenario.name);
  const file = join(folder, 'results.json');
  if (!existsSync(file)) {
    throw new Error(`${scenario.name} has no recording to judge.`);
  }
  const earlier = JSON.parse(readFileSync(file, 'utf8'));
  const runs = earlier.runs
    .filter((run) => existsSync(join(run.folder, 'frames.csv')))
    .map((run) => measureRun(scenario, run.number, run.folder, JSON.parse(readFileSync(join(run.folder, 'console-errors.json'), 'utf8'))));
  return conclude(scenario, runs, `${earlier.proof} judged again`);
}

async function playScenario(scenario, options, proof, processes, before) {
  rmSync(join(recordingFolder, scenario.name), { recursive: true, force: true });
  const runs = [];
  const isEnough = () => runs.filter(({ voidReason }) => !voidReason).length >= options.runs || runs.length >= options.runs + mostVoidRuns;
  for (let number = 1; !isEnough(); number++) {
    say('gray', `      ${scenario.name}, run ${number}...`);
    try {
      runs.push(await play(scenario, number, options, processes));
    } finally {
      await stopPlayers(processes);
      restoreEditor(before);
    }
  }
  // A verdict on code that changed under the runs is about neither version.
  return conclude(scenario, runs, proof === hashProof() || proof.includes(' ') ? proof : 'the code changed while it was played');
}

async function chooseScenarios({ scenario, all }) {
  const scenarios = await Promise.all(scenarioNames().map(loadScenario));
  if (all) {
    return scenarios.filter(({ isJudged }) => isJudged);
  }
  const wanted = scenario.split(',').filter(Boolean);
  const unknown = wanted.filter((name) => !scenarios.some((each) => each.name === name));
  if (wanted.length === 0 || unknown.length > 0) {
    header('playtest scenarios');
    scenarios.forEach(({ name, about }) => say('', `      ${name.padEnd(8)} ${about}`));
    if (unknown.length > 0) {
      throw new Error(`no scenario '${unknown.join("', '")}'.`);
    }
  }
  return wanted.map((name) => scenarios.find((each) => each.name === name));
}

runWhenMain(import.meta.url, async (argv) => {
  const spec = {
    scenario: { type: 'string', default: '' },
    all: { type: 'flag' },
    runs: { type: 'int', min: 1, max: 10, default: runsPerVerdict },
    check: { type: 'flag' },
    judge: { type: 'flag' },
    seed: { type: 'int', min: 0, max: 1000000, default: 5 },
    windupMilliseconds: { type: 'int', min: 0, max: 5000, default: 0 },
    client: { type: 'string', default: clientBuild?.executable ?? '' },
  };
  const options = parseOptions(argv, spec);
  const scenarios = await chooseScenarios(options);
  if (scenarios.length === 0) {
    return 0;
  }
  const worst = (verdicts) => (verdicts.includes('failed') ? 'failed' : verdicts.includes('incomplete') ? 'incomplete' : 'passed');
  if (options.judge) {
    return exitCodes[worst(scenarios.map(judgeAgain))];
  }
  if (!unityEditorOpen()) {
    say('red', 'FAIL  no Editor has the project open, and it plays the scenario: npm run unity:batch:open.');
    return 1;
  }
  if (options.check) {
    return scenarios.map(({ name }) => checkScenario(name)).every(Boolean) ? 0 : 1;
  }

  const stale = findStaleBuilds();
  if (stale.length > 0) {
    say('red', `FAIL  the ${stale.join(' and the ')} build is older than the code: npm run playtest:build.`);
    return 1;
  }
  const { before, problem } = readEditorState();
  if (problem) {
    say('red', `FAIL  ${problem}`);
    return 1;
  }

  const processes = [];
  // Node ends on a signal without running a finally. The handler stays on, because npm passes Ctrl+C on too and a second
  // signal with no handler would end the clean-up half way.
  for (const signal of ['SIGINT', 'SIGTERM']) {
    process.on(signal, () => {
      processes.reverse().forEach((child) => child.kill('SIGTERM'));
      restoreEditor(before);
      process.exit(130);
    });
  }

  // Only the game as it ships proves something about it: not one with another windup, another client or a chosen seed.
  const isAsShipped = ['windupMilliseconds', 'client', 'seed'].every((name) => options[name] === spec[name].default);
  const minutes = Math.ceil((options.runs * scenarios.reduce((sum, { seconds }) => sum + seconds + sessionSeconds, 0)) / 60);
  say('gray', `      about ${minutes} minute(s)`);
  const proof = isAsShipped ? hashProof() : 'played with other settings';
  const verdicts = [];
  for (const scenario of scenarios) {
    verdicts.push(await playScenario(scenario, options, proof, processes, before));
    await sleep(500);
  }
  if (scenarios.length > 1) {
    header('playtest');
    scenarios.forEach(({ name }, index) => say(colors[verdicts[index]], `${verdicts[index].toUpperCase().padEnd(10)} ${name}`));
  }
  return exitCodes[worst(verdicts)];
});
