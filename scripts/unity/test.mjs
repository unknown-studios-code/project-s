// Runs the EditMode or PlayMode suite.
//
//   npm run unity:test:editmode                          -- the whole EditMode suite
//   npm run unity:test:playmode                          -- the whole PlayMode suite
//   npm run unity:test:editmode -- TestConventionTests   -- only tests whose name contains the filter
//
// With the project open in an Editor, the tests run inside it after a compile gate. With no Editor open,
// `unity test` starts a batch Editor and writes an NUnit report to Logs/. Exits 0 only when tests ran and
// none failed, was skipped or was inconclusive.
import { join } from 'node:path';
import { setTimeout as sleep } from 'node:timers/promises';
import { header, projectRoot, recompileGate, runUnity, say, unityEditorOpen, unityPipeline } from './_lib.mjs';

const POLL_SECONDS = 3;
const TIMEOUT_SECONDS = 600;
const MAX_POLLS = Math.ceil(TIMEOUT_SECONDS / POLL_SECONDS);

let mode = '';
let filter = '';
const argv = process.argv.slice(2);
for (let i = 0; i < argv.length; i++) {
  if (argv[i] === '--mode' || argv[i] === '-Mode') {
    mode = argv[++i] ?? '';
  } else if (argv[i] === '--filter' || argv[i] === '-Filter') {
    filter = argv[++i] ?? '';
  } else {
    filter = argv[i];
  }
}

if (mode !== 'EditMode' && mode !== 'PlayMode') {
  say('red', `FAIL  --mode must be EditMode or PlayMode, not '${mode}'.`);
  process.exit(1);
}

const scope = filter ? `${mode} -- filter '${filter}'` : mode;

if (!unityEditorOpen()) {
  header(`unity test -- ${scope} (batch Editor)`);

  const report = join(projectRoot, 'Logs', `TestResults-${mode}.xml`);
  const testArgs = ['test', projectRoot, '--mode', mode, '--output', report, '--no-banner'];
  if (filter) {
    testArgs.push('--filter', filter);
  }

  process.exit(runUnity(testArgs, { inherit: true }).status);
}

if (!recompileGate()) {
  say('red', `FAIL  refusing to run ${mode} tests against a project that does not compile.`);
  process.exit(1);
}

header(`unity test run -- ${scope} (open Editor)`);

const pipelineMode = mode === 'EditMode' ? 'editor' : 'playmode';
const filterArgs = filter
  ? ['--filter', filter, '--filter-type', 'TestName']
  : ['--filter', `ProjectS.Tests.${mode}`, '--filter-type', 'Assembly'];

// test status keeps the previous run's result, so remember it and ignore it until this run shows up.
const baseline = JSON.stringify(unityPipeline(['test', 'status'], ['--detail', 'failures']));

// An async dispatch prints nothing; its exit code is the only answer.
const dispatch = runUnity([
  'command',
  'test',
  'run',
  '--caller',
  'script',
  '--project-path',
  projectRoot,
  '--mode',
  pipelineMode,
  '--async-tests',
  'true',
  ...filterArgs,
  '--no-banner',
]);
if (dispatch.status !== 0) {
  say('red', `FAIL  the Editor did not accept the ${mode} run. Check 'unity status'.`);
  process.exit(1);
}

const started = performance.now();
let final = null;
let runObserved = false;

for (let i = 1; i <= MAX_POLLS; i++) {
  await sleep(POLL_SECONDS * 1000);

  // The Editor goes silent across the domain reload that entering Play Mode triggers.
  const status = unityPipeline(['test', 'status'], ['--detail', 'failures']);
  if (status === null) {
    continue;
  }

  if (!runObserved && JSON.stringify(status) === baseline) {
    continue;
  }
  runObserved = true;

  const state = status.status ?? '<none>';
  const elapsed = ((performance.now() - started) / 1000).toFixed(1).padStart(6);
  say('gray', `      [${elapsed}s] ${state}`);

  if (state === 'completed') {
    final = status;
    break;
  }
}

if (final === null) {
  say('red', `FAIL  the ${mode} run did not complete within ${TIMEOUT_SECONDS} seconds.`);
  console.log("      Check 'unity status' and whether the Editor is stuck in Play Mode.");
  process.exit(1);
}

const { total = 0, passed = 0, failed = 0, skipped = 0, inconclusive = 0 } = final.summary ?? {};

if (total <= 0) {
  say('red', filter ? `FAIL  no test matched '${filter}'.` : `FAIL  the ${mode} suite reported 0 tests -- it did not run.`);
  process.exit(1);
}

console.log(`      total=${total} passed=${passed} failed=${failed} skipped=${skipped} inconclusive=${inconclusive}`);

if (failed > 0 || inconclusive > 0 || skipped > 0) {
  console.log('');
  for (const test of final.results ?? []) {
    say('red', `FAIL  ${test.fullName}`);
    if (test.message) {
      say('gray', `      ${test.message}`);
    }
  }
  say('red', `FAIL  ${scope}: ${failed} failed, ${skipped} skipped, ${inconclusive} inconclusive of ${total}.`);
  process.exit(1);
}

say('green', `OK    ${scope}: ${passed}/${total} passed.`);
process.exit(0);
