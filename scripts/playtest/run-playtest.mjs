// Plays a combat scenario by itself at the server's simulated latency, measures what a player would see, and prints it.
//
//   npm run playtest -- --scenario move     run, stop, strafe, turn and dodge: input delay and smoothness
//   npm run playtest -- --scenario chase    chase a moving bot and swing at it: do hits on screen count?
//   npm run playtest -- --scenario dodge    dodge a bot's swings after set reaction times: how late is too late?
//   npm run playtest -- --scenario shots    one swing, as a series of screenshots
//   npm run playtest -- --scenario dodge --windup-milliseconds 500
//
// Build the server first (npm run dev:server:build), and a client for the bot: the MacClient profile with Development
// Build on, into Build/MacClientDevelopment/project-s.app (--client names another executable). The Editor must be open
// and out of Play Mode: it plays as the client, with the multiplayer role set to Client for the run, because in the
// default role it would also run the server's latency simulator and double the round trip.
// --windup-milliseconds overrides Combat.BasicAttack.WindupMilliseconds for the run; the committed config is not touched.
// Exits 0 when the run finished; the numbers are for reading, not a pass or fail.
import { spawn } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { parseOptions, runWhenMain, sleep } from '../load-test/_lib.mjs';
import { header, projectRoot, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';
import { report } from './report.mjs';

const recorder = 'scripts/playtest/play-recorder.cs';
const roles = 'Unity.Multiplayer.Editor.EditorMultiplayerRolesManager.ActiveMultiplayerRoleMask';
const flags = 'Unity.Multiplayer.MultiplayerRoleFlags';
const wanderingBot = ['-botEngageMeters', '0.1', '-botWanderMeters', '12'];
const scenarios = {
  move: { seconds: 40, bot: wanderingBot },
  chase: { seconds: 75, bot: wanderingBot },
  dodge: { seconds: 100, bot: [] },
  shots: { seconds: 30, bot: [] },
};

function evaluate(code) {
  return runUnity(['command', 'script', 'eval', '--code', code, '--project-path', projectRoot, '--result-only', '--no-banner']).stdout.trim();
}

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
  processes.push(spawn(process.execPath, ['scripts/unity/run-server.mjs', '-serverConfig', path], { cwd: projectRoot, stdio: 'ignore' }));
  await sleep(4000);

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
  for (let second = 0; second < scenarios[scenario].seconds && !existsSync(frames); second++) {
    await sleep(1000);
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

  header(`playtest -- ${options.scenario}`);
  const folder = join(projectRoot, 'Logs/playtest', options.scenario);
  rmSync(folder, { recursive: true, force: true });
  mkdirSync(folder, { recursive: true });

  const processes = [];
  try {
    return await play(options.scenario, folder, options, processes);
  } finally {
    evaluate(`UnityEditor.EditorApplication.isPlaying = false; ${roles} = ${flags}.ClientAndServer; return "";`);
    processes.reverse().forEach((child) => child.kill('SIGTERM'));
  }
});
