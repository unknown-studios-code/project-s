// Plays a combat scenario by itself at the server's simulated latency, measures what a player would see, and prints it.
//
//   npm run playtest -- --scenario move     run, stop, strafe, turn and dodge: input delay, smoothness and foot slip
//   npm run playtest -- --scenario chase    chase a moving bot and swing at it: do hits on screen count, does the blade
//                                           strike when they do, and are they felt (pause, camera shake, sound)?
//   npm run playtest -- --scenario dodge    dodge a bot's swings after set reaction times: how late is too late, and is a
//                                           hit felt while a dodged one is not?
//   npm run playtest -- --scenario jump     jump on the spot, out of a run and into swings, dodge in the air, and cheat: how
//                                           high and how long, do air swings count, and does the server refuse the rest?
//   npm run playtest -- --scenario cover    let a bot swing through a pillar, swing back through it, then fight in the
//                                           open: does the pillar protect both, and do the same swings hit without it?
//   npm run playtest -- --scenario shots    one swing, as a series of screenshots
//   npm run playtest -- --scenario dodge --windup-milliseconds 500
//
// Build the server first (npm run dev:server:build), and a client for the bot: the MacClient profile with Development
// Build on, into Build/MacClientDevelopment/project-s.app (--client names another executable). The Editor must be open,
// out of Play Mode and without unsaved scene changes: it plays as the client, with the multiplayer role set to Client
// for the run, because in the default role it would also run the server's latency simulator and double the round trip.
// Ctrl+C stops the run and puts the Editor back as the end of a run does.
// --windup-milliseconds overrides Combat.BasicAttack.WindupMilliseconds for the run; the committed config is not touched.
// Exits 0 when the run finished; the numbers are for reading, not a pass or fail.
import { spawn } from 'node:child_process';
import { createSocket } from 'node:dgram';
import { existsSync, mkdirSync, openSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { parseOptions, runWhenMain, sleep } from '../load-test/_lib.mjs';
import { header, projectRoot, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';
import { report } from './report.mjs';

const recorder = 'scripts/playtest/play-recorder.cs';
const roles = 'Unity.Multiplayer.Editor.EditorMultiplayerRolesManager.ActiveMultiplayerRoleMask';
const flags = 'Unity.Multiplayer.MultiplayerRoleFlags';
const wanderingBot = ['-botEngageMeters', '0.1', '-botWanderMeters', '12'];
const scenarios = {
  move: { seconds: 47, bot: wanderingBot },
  chase: { seconds: 75, bot: wanderingBot },
  dodge: { seconds: 100, bot: [] },
  jump: { seconds: 78, bot: [...wanderingBot, '-botJumpChance', '0.2'] },
  // Against the pillar the bodies stand 2.5 m apart, so the bot has to swing from a little farther than it does by itself.
  cover: { seconds: 56, bot: ['-botReachMeters', '2.8'] },
  shots: { seconds: 30, bot: [] },
};

function evaluate(code) {
  return runUnity(['command', 'script', 'eval', '--code', code, '--project-path', projectRoot, '--result-only', '--no-banner']).stdout.trim();
}

// Reads the multiplayer role to put back after the run, and why the run may not start: it opens the bootstrap scene, which
// drops unsaved changes without asking.
function readEditorState() {
  const answer = evaluate(
    'var unsaved = new System.Collections.Generic.List<string>(); ' +
      'for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++) { ' +
      'var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i); if (scene.isDirty) { unsaved.Add(scene.name.Length > 0 ? scene.name : "Untitled"); } } ' +
      `return (int)${roles} + ":" + UnityEditor.EditorApplication.isPlaying + ":" + string.Join(", ", unsaved);`
  );
  const match = /^"?(-?\d+):(True|False):(.*?)"?$/.exec(answer);
  if (!match) {
    return { problem: 'the Editor did not answer. Close any dialog it shows and wait for it to finish compiling.' };
  }

  const [, role, isPlaying, unsaved] = match;
  if (isPlaying === 'True') {
    return { problem: 'the Editor is in Play Mode. Stop it first.' };
  }
  return { role, problem: unsaved ? `unsaved changes in ${unsaved}: the run opens another scene and would lose them. Save or discard them first.` : '' };
}

// Stops Play Mode and puts the multiplayer role back. Unity refuses to change the role until Play Mode has ended, so this
// asks again until it has. It blocks, so that a run stopped by a signal cannot go on meanwhile.
function restoreEditor(role) {
  const code =
    'if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) { UnityEditor.EditorApplication.isPlaying = false; return "stopping"; } ' +
    `${roles} = (${flags})${role}; return "restored";`;
  for (let attempt = 0; attempt < 40; attempt++) {
    if (evaluate(code).includes('restored')) {
      return;
    }
    Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 500);
  }
  say('yellow', 'WARN  the Editor did not leave Play Mode: stop it yourself, then set its multiplayer role back from Client.');
}

function isPortFree(port) {
  return new Promise((resolve) => {
    const socket = createSocket('udp4');
    socket.once('error', () => resolve(false));
    socket.bind(port, () => socket.close(() => resolve(true)));
  });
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

async function play(scenario, folder, options, processes) {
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
  const bot = ['-bot', '-botSeed', '5', '-botDodgeChance', '0', ...scenarios[scenario].bot, ...window];
  processes.push(spawn(join(projectRoot, options.client), bot, { cwd: projectRoot, stdio: 'ignore' }));

  evaluate(
    `UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Bootstrap/Main.unity"); ${roles} = ${flags}.Client; UnityEditor.EditorApplication.isPlaying = true; return "";`
  );
  await sleep(9000);

  const started = runUnity([
    'command',
    'script',
    'run',
    '--file',
    recorder,
    '--entry',
    'PlayRecorderEntry.Start',
    '--args',
    JSON.stringify([scenario]),
    '--project-path',
    projectRoot,
    '--no-banner',
  ]);
  if (started.status !== 0) {
    say('red', 'FAIL  the recorder did not start. Read the Unity Console (npm run unity:console -- error).');
    return 1;
  }

  const frames = join(folder, 'frames.csv');
  for (let second = 0; second < scenarios[scenario].seconds && !existsSync(frames) && !hasStopped(server); second++) {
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

  report(scenario, folder, config);
  say('', `      The recording is in ${folder}.`);
  return 0;
}

runWhenMain(import.meta.url, async (argv) => {
  const options = parseOptions(argv, {
    scenario: { type: 'string', required: true },
    windupMilliseconds: { type: 'int', min: 0, max: 5000, default: 0 },
    client: { type: 'string', default: 'Build/MacClientDevelopment/project-s.app/Contents/MacOS/project-s' },
  });
  if (!Object.hasOwn(scenarios, options.scenario)) {
    say('red', `FAIL  no scenario '${options.scenario}'. Pick one of ${Object.keys(scenarios).join(', ')}.`);
    return 1;
  }
  if (!existsSync(join(projectRoot, options.client))) {
    say('red', `FAIL  ${options.client} is missing: build a development client first (see the top of this script).`);
    return 1;
  }
  if (!unityEditorOpen()) {
    say('red', 'FAIL  open the project in the Unity Editor first: it plays the scenario.');
    return 1;
  }

  const { role, problem } = readEditorState();
  if (problem) {
    say('red', `FAIL  ${problem}`);
    return 1;
  }

  header(`playtest -- ${options.scenario}`);
  const folder = join(projectRoot, 'Logs/playtest', options.scenario);
  rmSync(folder, { recursive: true, force: true });
  mkdirSync(folder, { recursive: true });

  const processes = [];
  const cleanUp = () => {
    processes.reverse().forEach((child) => child.kill('SIGTERM'));
    restoreEditor(role);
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
