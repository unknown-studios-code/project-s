// Plays a combat scenario by itself at the server's simulated latency, measures what a player would see, and prints it.
//
//   npm run playtest                        list the scenarios and what each one answers
//   npm run playtest -- --scenario chase    play one
//   npm run playtest -- --scenario chase --check    only compile its play.cs, in the open Editor; needs no builds
//   npm run playtest -- --scenario dodge --windup-milliseconds 500
//
// A scenario is a folder under scenarios/: play.cs presses the keys, and scenario.mjs says how long it plays, against which
// bot, and which numbers it prints. A new folder is a new scenario; nothing else names it.
//
// Build the server first (npm run dev:server:build), and a client for the bot: the MacClient profile with Development
// Build on, into Build/MacClientDevelopment/project-s.app (--client names another executable). The Editor must be open,
// out of Play Mode and without unsaved scene changes: it plays as the client, with the multiplayer role set to Client
// for the run, because in the default role it would also run the server's latency simulator and double the round trip.
// The run is silent: it mutes the Editor, and the bot's client plays no sound.
// Ctrl+C stops the run and puts the Editor back as the end of a run does.
// --windup-milliseconds overrides Combat.BasicAttack.WindupMilliseconds for the run; the committed config is not touched.
// Exits 0 when the run finished; the numbers are for reading, not a pass or fail.
import { spawn } from 'node:child_process';
import { createSocket } from 'node:dgram';
import { existsSync, mkdirSync, openSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { pathToFileURL } from 'node:url';
import { parseOptions, runWhenMain, sleep } from '../load-test/_lib.mjs';
import { header, projectRoot, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';
import { readRecording, reportCommon, settleSeconds } from './recording.mjs';

const scenarioFolder = join(projectRoot, 'scripts/playtest/scenarios');
const roles = 'Unity.Multiplayer.Editor.EditorMultiplayerRolesManager.ActiveMultiplayerRoleMask';
const flags = 'Unity.Multiplayer.MultiplayerRoleFlags';
const mute = 'UnityEditor.EditorUtility.audioMasterMute';
// How much longer than its scenario a run may take: the recorder compiles, waits for the client to settle and writes its files.
const spareSeconds = 25;

const scenarioNames = () =>
  readdirSync(scenarioFolder, { withFileTypes: true })
    .filter((entry) => entry.isDirectory())
    .map((entry) => entry.name)
    .sort();
const loadScenario = async (name) => (await import(pathToFileURL(join(scenarioFolder, name, 'scenario.mjs')).href)).scenario;

// The Editor compiles one file, so the recorder and what it plays are written into one.
function writeRecorder(name, folder) {
  const parts = [join(projectRoot, 'scripts/playtest/play-recorder.cs'), join(scenarioFolder, name, 'play.cs')];
  const path = join(folder, 'recorder.cs');
  writeFileSync(path, parts.map((part) => readFileSync(part, 'utf8')).join('\n'));
  return path;
}

function evaluate(code) {
  return runUnity(['command', 'script', 'eval', '--code', code, '--project-path', projectRoot, '--result-only', '--no-banner']).stdout.trim();
}

// Reads the multiplayer role and the mute switch to put back after the run, and why the run may not start: it opens the
// bootstrap scene, which drops unsaved changes without asking.
function readEditorState() {
  const answer = evaluate(
    'var unsaved = new System.Collections.Generic.List<string>(); ' +
      'for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++) { ' +
      'var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i); if (scene.isDirty) { unsaved.Add(scene.name.Length > 0 ? scene.name : "Untitled"); } } ' +
      `return (int)${roles} + ":" + ${mute} + ":" + UnityEditor.EditorApplication.isPlaying + ":" + string.Join(", ", unsaved);`
  );
  const match = /^"?(-?\d+):(True|False):(True|False):(.*?)"?$/.exec(answer);
  if (!match) {
    return { problem: 'the Editor did not answer. Close any dialog it shows and wait for it to finish compiling.' };
  }

  const [, role, muted, isPlaying, unsaved] = match;
  if (isPlaying === 'True') {
    return { problem: 'the Editor is in Play Mode. Stop it first.' };
  }
  const before = { role, isMuted: muted === 'True' };
  return { before, problem: unsaved ? `unsaved changes in ${unsaved}: the run opens another scene and would lose them. Save or discard them first.` : '' };
}

// Stops Play Mode and puts the multiplayer role and the sound back. Unity refuses to change the role until Play Mode has
// ended, so this asks again until it has. It blocks, so that a run stopped by a signal cannot go on meanwhile.
function restoreEditor({ role, isMuted }) {
  const code =
    'if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) { UnityEditor.EditorApplication.isPlaying = false; return "stopping"; } ' +
    `${roles} = (${flags})${role}; ${mute} = ${isMuted}; return "restored";`;
  for (let attempt = 0; attempt < 40; attempt++) {
    if (evaluate(code).includes('restored')) {
      return;
    }
    Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 500);
  }
  say('yellow', 'WARN  the Editor did not leave Play Mode: stop it yourself, then set its multiplayer role back from Client and unmute the Game view.');
}

function isPortFree(port) {
  return new Promise((resolve) => {
    const socket = createSocket('udp4');
    socket.once('error', () => resolve(false));
    socket.bind(port, () => socket.close(() => resolve(true)));
  });
}

// Compiles the recorder with the scenario and runs nothing. A recording from an earlier run stays.
function checkScenario(name, folder) {
  mkdirSync(folder, { recursive: true });
  const { stdout } = runUnity(['command', 'script', 'run', '--file', writeRecorder(name, folder), '--dry-run', 'true', '--project-path', projectRoot, '--no-banner']);
  const hasPassed = /diagnostics: \[\]/.test(stdout);
  say(hasPassed ? 'green' : 'red', hasPassed ? `OK    ${name} compiles.` : `FAIL  ${name} does not compile:\n${stdout}`);
  return hasPassed ? 0 : 1;
}

const hasStopped = (child) => child.exitCode !== null || child.signalCode !== null;

function writeServerConfig(folder, windupMilliseconds) {
  const config = JSON.parse(readFileSync(join(projectRoot, 'Assets/_Project/Data/Server/ServerConfig.json'), 'utf8'));
  if (windupMilliseconds > 0) {
    // The server refuses a cooldown shorter than the swing, so the gap after the swing stays what it was.
    const attack = config.Combat.BasicAttack;
    attack.CooldownMilliseconds += Math.max(0, windupMilliseconds - attack.WindupMilliseconds);
    attack.WindupMilliseconds = windupMilliseconds;
  }
  const path = join(folder, 'server-config.json');
  writeFileSync(path, JSON.stringify(config, null, 2));
  return { path, config };
}

async function play(name, folder, options, processes) {
  const scenario = await loadScenario(name);
  const { path, config } = writeServerConfig(folder, options.windupMilliseconds);
  const { Port: port } = config.Network;
  if (!(await isPortFree(port))) {
    say('red', `FAIL  UDP port ${port} is in use, so both clients would join that server instead. Stop it first (npm run dev:server, or an earlier playtest).`);
    return 1;
  }

  const serverLog = join(folder, 'server.log');
  const serverOutput = openSync(serverLog, 'w');
  const server = spawn(process.execPath, ['scripts/unity/run-server.mjs', '-serverConfig', path], {
    cwd: projectRoot,
    stdio: ['ignore', serverOutput, serverOutput],
  });
  processes.push(server);
  await sleep(4000);
  if (hasStopped(server)) {
    say('red', `FAIL  the server did not start. Read ${serverLog}.`);
    return 1;
  }

  const window = ['-screen-fullscreen', '0', '-screen-width', '480', '-screen-height', '300'];
  const bot = ['-bot', '-botSeed', '5', '-botDodgeChance', '0', ...scenario.bot, ...window];
  processes.push(spawn(join(projectRoot, options.client), bot, { cwd: projectRoot, stdio: 'ignore' }));

  evaluate(
    `UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Bootstrap/Main.unity"); ${roles} = ${flags}.Client; ${mute} = true; UnityEditor.EditorApplication.isPlaying = true; return "";`
  );
  await sleep(9000);

  const started = runUnity([
    'command',
    'script',
    'run',
    '--file',
    writeRecorder(name, folder),
    '--entry',
    'PlayRecorderEntry.Start',
    '--args',
    JSON.stringify([folder, settleSeconds, scenario.seconds]),
    '--project-path',
    projectRoot,
    '--no-banner',
  ]);
  if (started.status !== 0) {
    say('red', 'FAIL  the recorder did not start. Read the Unity Console (npm run unity:console -- error).');
    return 1;
  }

  const frames = join(folder, 'frames.csv');
  for (let second = 0; second < scenario.seconds + spareSeconds && !existsSync(frames) && !hasStopped(server); second++) {
    await sleep(1000);
  }
  if (hasStopped(server)) {
    say('red', `FAIL  the server stopped during the run. Read ${serverLog}.`);
    return 1;
  }
  if (!existsSync(frames)) {
    say('red', 'FAIL  the scenario did not finish: check that both the Editor and the bot connected.');
    return 1;
  }

  const recording = readRecording(folder, config);
  reportCommon(recording.frames, recording.events);
  scenario.report(recording);
  say('', `      The recording is in ${folder}.`);
  return 0;
}

runWhenMain(import.meta.url, async (argv) => {
  const options = parseOptions(argv, {
    scenario: { type: 'string', default: '' },
    check: { type: 'flag' },
    windupMilliseconds: { type: 'int', min: 0, max: 5000, default: 0 },
    client: { type: 'string', default: 'Build/MacClientDevelopment/project-s.app/Contents/MacOS/project-s' },
  });
  if (!scenarioNames().includes(options.scenario)) {
    header('playtest scenarios');
    for (const name of scenarioNames()) {
      say('', `      ${name.padEnd(8)} ${(await loadScenario(name)).about}`);
    }
    if (options.scenario) {
      say('red', `FAIL  no scenario '${options.scenario}'.`);
    }
    return options.scenario ? 1 : 0;
  }
  if (!unityEditorOpen()) {
    say('red', 'FAIL  open the project in the Unity Editor first: it plays the scenario.');
    return 1;
  }

  const folder = join(projectRoot, 'Logs/playtest', options.scenario);
  if (options.check) {
    return checkScenario(options.scenario, folder);
  }

  if (!existsSync(join(projectRoot, options.client))) {
    say('red', `FAIL  ${options.client} is missing: build a development client first (see the top of this script).`);
    return 1;
  }

  const { before, problem } = readEditorState();
  if (problem) {
    say('red', `FAIL  ${problem}`);
    return 1;
  }

  header(`playtest -- ${options.scenario}`);
  rmSync(folder, { recursive: true, force: true });
  mkdirSync(folder, { recursive: true });

  const processes = [];
  const cleanUp = () => {
    processes.reverse().forEach((child) => child.kill('SIGTERM'));
    restoreEditor(before);
  };

  // Node ends on a signal without running the finally below. The handler stays on, because npm passes Ctrl+C on too and a
  // second signal with no handler would end the clean-up half way.
  for (const signal of ['SIGINT', 'SIGTERM']) {
    process.on(signal, () => {
      cleanUp();
      process.exit(130);
    });
  }

  try {
    return await play(options.scenario, folder, options, processes);
  } finally {
    cleanUp();
  }
});
