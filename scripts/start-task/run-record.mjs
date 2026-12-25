// Keeps the record of a /start-task run. The lead calls it; the Stop hook (scripts/claude-hooks/keep-run-going.mjs) reads it.
//
//   npm run task:record -- begin PJSS-2 PJST-22 PJST-23      start the run of a goal with its tasks, or take it up again
//   npm run task:record -- show                              where every task stands
//   npm run task:record -- pass PJST-22 planned --evidence "..."
//   npm run task:record -- pass PJST-22 fails-first --scenario stamina      reads that scenario's failed result
//   npm run task:record -- pass PJST-22 checks                              runs the checks and both suites itself
//   npm run task:record -- pass PJST-22 playtest                            reads every scenario's result
//   npm run task:record -- pass PJST-22 merged --pull-request 14            asks GitHub, about the code that was proven
//   npm run task:record -- pass PJST-22 verified|architecture|reviewed|notion --evidence "..."
//   npm run task:record -- note PJST-22 "..."                a decision, a rejected candidate, a question answered
//   npm run task:record -- park PJST-22 --question "..."     wait for the developer; the other tasks go on
//   npm run task:record -- resume PJST-22 --answer "..."
//   npm run task:record -- add PJST-31                       a task that came up on the way
//   npm run task:record -- finish                            every task is delivered
//   npm run task:record -- stop --said "..."                 the developer's own words that end the run
//
// Several tasks of one unit pass together: pass PJST-22,PJST-23 merged ...
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { runWhenMain } from '../load-test/_lib.mjs';
import { hashCommittedWork, hashProof, hashWork, historyFile, recordingFolder } from '../playtest/builds.mjs';
import { header, projectRoot, recompileGate, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';
import { findOpenWork, gates, isDelivered, openGates, readRecord, writeRecord } from './record.mjs';

const session = process.env.CLAUDE_CODE_SESSION_ID ?? '';
const shortestEvidence = 20;
const taskPattern = /^PJST-\d+$/;
const goalPattern = /^PJS[EST]-\d+$/;
// Everything npm run check does after its compile. None of them needs another, or the Editor, so they run beside the tests.
const checks = ['csharpier', 'dotnet', 'prettier', 'uss', 'source', 'assets', 'spell'].map((name) => `check:${name}`);
const suites = ['unity:test:editmode', 'unity:test:playmode'];

function parse(argv) {
  const words = [];
  const options = {};
  for (let index = 0; index < argv.length; index++) {
    const option = /^--([a-z-]+)$/.exec(argv[index])?.[1];
    if (!option) {
      words.push(argv[index]);
      continue;
    }
    options[option] = argv[++index] ?? '';
  }
  return { words, options };
}

function readRunning() {
  const record = readRecord();
  if (record?.status !== 'running') {
    throw new Error('no run is going on: npm run task:record -- begin <goal> <tasks>.');
  }
  return record;
}

function readTasks(record, list = '') {
  const ids = list.split(',').filter(Boolean);
  const unknown = ids.filter((id) => !record.tasks[id]);
  if (ids.length === 0 || unknown.length > 0) {
    throw new Error(`name a task of this run (${Object.keys(record.tasks).join(', ')}), not '${list}'.`);
  }
  return ids;
}

function describe(text, what) {
  if ((text ?? '').trim().length < shortestEvidence) {
    throw new Error(`${what} says what was seen, in a sentence.`);
  }
  return text.trim();
}

const newTask = () => ({ passed: {}, notes: [], question: '' });

function begin([goal, ...tasks]) {
  if (!goalPattern.test(goal ?? '') || tasks.some((task) => !taskPattern.test(task))) {
    throw new Error('say begin <PJSE-n, PJSS-n or PJST-n> <PJST-n of every task>.');
  }
  const ids = tasks.length > 0 ? tasks : [goal];
  if (!ids.every((id) => taskPattern.test(id))) {
    throw new Error('name the tasks of the run too.');
  }
  const earlier = readRecord();
  const isRunning = earlier?.status === 'running';
  const isNewGoal = isRunning && !earlier.goal.split(', ').includes(goal);
  const isWaiting = isRunning && Object.values(earlier.tasks).every((task) => task.question || isDelivered(task));
  if (isNewGoal && !isWaiting) {
    throw new Error(`the run of ${earlier.goal} has not ended, and one runs at a time. Take it up again with begin <its goal>, or end it.`);
  }
  const record = isRunning ? earlier : { goal, status: 'running', startedAt: new Date().toISOString(), tasks: {} };
  if (isNewGoal) {
    // What waits for the developer stays in the record, so that an answer still finds it.
    record.goal = `${earlier.goal}, ${goal}`;
  }
  ids.forEach((id) => (record.tasks[id] ??= newTask()));
  writeRecord({ ...record, session });
  say('green', `OK    ${isRunning ? 'took up' : 'started'} the run of ${goal}.`);
  return show();
}

function add([id]) {
  const record = readRunning();
  if (!taskPattern.test(id ?? '')) {
    throw new Error('say add <PJST-n>.');
  }
  record.tasks[id] ??= newTask();
  writeRecord(record);
  return show();
}

function show() {
  const record = readRecord();
  if (!record) {
    say('', '      no run has been recorded.');
    return 0;
  }
  header(`run of ${record.goal}: ${record.status}`);
  const work = hashWork();
  for (const [id, task] of Object.entries(record.tasks)) {
    const open = new Set(openGates(task, work).map(({ name }) => name));
    const states = gates.map(({ name }) => `${open.has(name) ? (task.passed[name] ? 'again ' : 'open  ') : 'passed'} ${name}`);
    say(open.size === 0 ? 'green' : '', `${id}${task.question ? `  waits for the developer: ${task.question}` : ''}`);
    states.forEach((state) => say('', `      ${state}`));
    task.notes.forEach(({ text }) => say('gray', `      note   ${text}`));
  }
  return 0;
}

const run = (script) =>
  new Promise((resolve) => {
    const child = spawn('npm', ['run', '--silent', script], { cwd: projectRoot, shell: process.platform === 'win32' });
    let output = '';
    child.stdout.on('data', (data) => (output += data));
    child.stderr.on('data', (data) => (output += data));
    child.on('close', (code) => resolve({ script, hasPassed: code === 0, output }));
  });

// The suites share the Editor, so they run one after the other, beside the checks that do not need it.
async function runSuites() {
  const results = [];
  for (const suite of suites) {
    results.push(await run(suite));
  }
  return results;
}

async function proveChecks() {
  if (!unityEditorOpen()) {
    throw new Error('no Editor has the project open: npm run unity:batch:open.');
  }
  if (!recompileGate()) {
    throw new Error('the project does not compile.');
  }
  header('checks and both suites');
  const [suiteResults, ...checkResults] = await Promise.all([runSuites(), ...checks.map(run)]);
  const results = [...checkResults, ...suiteResults];
  for (const { script, hasPassed, output } of results) {
    say(hasPassed ? 'green' : 'red', `${hasPassed ? 'OK   ' : 'FAIL '} ${script}`);
    if (!hasPassed) {
      console.log(output.trim());
    }
  }
  const failed = results.filter(({ hasPassed }) => !hasPassed);
  if (failed.length > 0) {
    throw new Error(`${failed.map(({ script }) => script).join(', ')} failed.`);
  }
  const counts = suiteResults.map(({ output }) => /OK\s+(\w+): (\d+\/\d+ passed)/.exec(output)?.slice(1).join(' ')).filter(Boolean);
  return `${checks.length} checks passed; ${counts.join(', ')}`;
}

const readResult = (scenario) => {
  const file = join(recordingFolder, scenario, 'results.json');
  return existsSync(file) ? JSON.parse(readFileSync(file, 'utf8')) : null;
};

// The scenarios that failed with exactly this code before they passed with it.
function findFlaky(proof) {
  const verdicts = existsSync(historyFile)
    ? readFileSync(historyFile, 'utf8')
        .trim()
        .split('\n')
        .map((line) => JSON.parse(line))
    : [];
  return [...new Set(verdicts.filter((each) => each.proof === proof && each.verdict === 'failed').map(({ scenario }) => scenario))];
}

async function provePlaytest({ evidence }) {
  const proof = hashProof();
  const folder = join(projectRoot, 'scripts/playtest/scenarios');
  const names = readdirSync(folder, { withFileTypes: true }).filter((entry) => entry.isDirectory());
  const judged = [];
  for (const { name } of names) {
    const { scenario } = await import(pathToFileURL(join(folder, name, 'scenario.mjs')).href);
    if (scenario.isJudged !== false) {
      judged.push(name);
    }
  }
  const missing = judged.filter((name) => {
    const result = readResult(name);
    return result?.verdict !== 'passed' || result.proof !== proof;
  });
  if (missing.length > 0) {
    throw new Error(`these have not passed with the code as it is: npm run playtest -- --scenario ${missing.join(',')}.`);
  }
  const flaky = findFlaky(proof).filter((name) => judged.includes(name));
  if (flaky.length > 0 && !evidence) {
    throw new Error(
      `${flaky.join(', ')} also failed with this code, and passing on another try is no pass. Find out why and fix it. ` +
        'When the cause was outside the game, say what it was: --evidence "...".'
    );
  }
  const explained = flaky.length > 0 ? `; ${flaky.join(', ')} failed once with the same code: ${describe(evidence, '--evidence')}` : '';
  return `${judged.join(', ')} passed over three runs${explained}`;
}

function proveFailsFirst({ scenario, evidence }) {
  if (!scenario) {
    return describe(evidence, '--evidence (the test that failed first, or why nothing could)');
  }
  const result = readResult(scenario);
  if (result?.verdict !== 'failed') {
    throw new Error(`${scenario} has not failed: a scenario that passes without the code it is for proves nothing.`);
  }
  if (result.proof !== hashProof()) {
    throw new Error(`${scenario} failed with other code than this: npm run playtest -- --scenario ${scenario}.`);
  }
  // With too few runs a share is still open, not failed.
  const missed = result.measures.filter(({ kind, isPassed }) => !isPassed && (kind === 'limit' || result.isComplete)).map(({ name }) => name);
  if (missed.length === 0) {
    throw new Error(`${scenario} broke down before it measured anything: ${result.alarms.map(({ alarm }) => alarm).join('; ')}.`);
  }
  return `${scenario} failed first: ${missed.join(', ')}`;
}

// The pull request has to be the one of these tasks, and hold the very code that passed: what else came to main since is not
// this run's.
function proveMerge(options, ids, record) {
  const number = options['pull-request'] ?? '';
  const { stdout } = spawnSync('gh', ['pr', 'view', number, '--json', 'state,url,mergedAt,headRefName,headRefOid,commits'], {
    cwd: projectRoot,
    encoding: 'utf8',
  });
  const { state, url, mergedAt, headRefName, headRefOid, commits } = /^\d+$/.test(number) && stdout ? JSON.parse(stdout) : {};
  if (state !== 'MERGED') {
    throw new Error(`GitHub reports pull request '${number}' as ${state ?? 'unknown'}, not merged.`);
  }
  const text = [headRefName, ...commits.flatMap(({ messageHeadline, messageBody }) => [messageHeadline, messageBody])].join('\n');
  const foreign = ids.filter((id) => !new RegExp(`\\b${id}\\b`).test(text));
  if (foreign.length > 0) {
    throw new Error(`pull request ${number} (${headRefName}) says nothing about ${foreign.join(', ')}.`);
  }
  // GitHub keeps the commits of a pull request after it deletes the branch.
  spawnSync('git', ['fetch', '--quiet', 'origin', `refs/pull/${number}/head`], { cwd: projectRoot });
  const merged = hashCommittedWork(headRefOid);
  const open = ids.flatMap((id) =>
    openGates(record.tasks[id], merged)
      .filter(({ isAboutWork }) => isAboutWork)
      .map((each) => `${id} ${each.name}`)
  );
  if (open.length > 0) {
    throw new Error(`the merged code is not what was proven. Open: ${open.join(', ')}.`);
  }
  return `${url} merged at ${mergedAt}`;
}

const proofs = {
  'fails-first': proveFailsFirst,
  checks: proveChecks,
  playtest: provePlaytest,
  merged: proveMerge,
};

async function pass([list, name], options) {
  const gate = gates.find((each) => each.name === name);
  if (!gate) {
    throw new Error(`the gates are ${gates.map((each) => each.name).join(', ')}.`);
  }
  const ids = readTasks(readRunning(), list);
  const work = hashWork();
  const evidence = await (proofs[name] ? proofs[name](options, ids, readRunning()) : describe(options.evidence, '--evidence'));
  if (gate.isAboutWork && hashWork() !== work) {
    throw new Error('the code changed while it was being checked. Do it again.');
  }
  // Read again: a proof takes minutes, and the record may have changed meanwhile.
  const record = readRunning();
  ids.forEach((id) => (record.tasks[id].passed[name] = { evidence, work, at: new Date().toISOString() }));
  writeRecord(record);
  say('green', `OK    ${ids.join(', ')} passed ${name}: ${evidence}`);
  return 0;
}

function change(id, edit) {
  const record = readRunning();
  readTasks(record, id).forEach((each) => edit(record.tasks[each]));
  writeRecord(record);
  return 0;
}

const note = ([id, ...words]) => change(id, (task) => task.notes.push({ text: words.join(' '), at: new Date().toISOString() }));

const park = ([id], { question }) => change(id, (task) => (task.question = describe(question, '--question')));

const resume = ([id], { answer }) =>
  change(id, (task) => {
    task.notes.push({ text: `asked: ${task.question} Answered: ${answer ?? ''}`, at: new Date().toISOString() });
    task.question = '';
  });

function finish() {
  const record = readRunning();
  const work = hashWork();
  const open = Object.entries(record.tasks).filter(([, task]) => task.question || openGates(task, work).length > 0);
  if (open.length > 0) {
    throw new Error(`${open.map(([id]) => id).join(', ')} is not delivered.`);
  }
  if (existsSync(join(projectRoot, 'Logs/play/session.json'))) {
    throw new Error('a session of the game is still running: npm run play -- stop.');
  }
  const { stdout } = runUnity(['status', '--project-path', projectRoot, '--format', 'json', '--no-banner']);
  if (/"batchmode":\s*true/.test(stdout)) {
    throw new Error('the Editor without a window is still open: npm run unity:batch:close.');
  }
  writeRecord({ ...record, status: 'finished', endedAt: new Date().toISOString() });
  say('green', `OK    the run of ${record.goal} is finished.`);
  return 0;
}

function stop(_, { said }) {
  const record = readRunning();
  writeRecord({ ...record, status: 'stopped', said: describe(`the developer said: ${said ?? ''}`, '--said'), endedAt: new Date().toISOString() });
  say('yellow', `      the run of ${record.goal} is stopped. Left open:`);
  findOpenWork(record).forEach((line) => say('', `      ${line}`));
  return 0;
}

const actions = { begin, add, show, pass, note, park, resume, finish, stop };

runWhenMain(import.meta.url, ([name, ...rest]) => {
  if (!actions[name]) {
    throw new Error(`say one of ${Object.keys(actions).join(', ')}. The top of scripts/start-task/run-record.mjs explains them.`);
  }
  const { words, options } = parse(rest);
  return actions[name](words, options);
});
