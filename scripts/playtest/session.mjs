// One session of the game on this machine: a development server that simulates 150 ms, a bot in a client build, and the
// Editor as the player. run-playtest.mjs plays scenarios in it, and play.mjs lets an agent play in it by hand.
import { spawn } from 'node:child_process';
import { createSocket } from 'node:dgram';
import { existsSync, openSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { sleep } from '../load-test/_lib.mjs';
import { projectRoot, runUnity, say, unityPipeline } from '../unity/_lib.mjs';

const roles = 'Unity.Multiplayer.Editor.EditorMultiplayerRolesManager.ActiveMultiplayerRoleMask';
const flags = 'Unity.Multiplayer.MultiplayerRoleFlags';
const mute = 'UnityEditor.EditorUtility.audioMasterMute';
const pollMilliseconds = 250;
export const defaultResolution = [1920, 1080];

export function evaluate(code) {
  return runUnity(['command', 'script', 'eval', '--code', code, '--project-path', projectRoot, '--result-only', '--no-banner']).stdout.trim();
}

// Asks until the answer is yes, and says whether it was before the time ran out or the reason to give up came.
export async function waitUntil(isTrue, seconds, hasGivenUp = () => false) {
  for (const end = performance.now() + 1000 * seconds; performance.now() < end; await sleep(pollMilliseconds)) {
    if (await isTrue()) {
      return true;
    }
    if (hasGivenUp()) {
      return false;
    }
  }
  return false;
}

// Reads the multiplayer role and the mute switch to put back after the session, and why it may not start: it opens the
// bootstrap scene, which drops unsaved changes without asking.
export function readEditorState() {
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
    return { problem: 'the Editor is in Play Mode. Stop it first (npm run play -- stop, if an agent left it playing).' };
  }
  const before = { role, isMuted: muted === 'True' };
  return { before, problem: unsaved ? `unsaved changes in ${unsaved}: the run opens another scene and would lose them. Save or discard them first.` : '' };
}

// Stops Play Mode and puts the multiplayer role and the sound back. Unity refuses to change the role until Play Mode has
// ended, so this asks again until it has. It blocks, so that a run stopped by a signal cannot go on meanwhile.
export function restoreEditor({ role, isMuted }) {
  const code =
    'if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) { UnityEditor.EditorApplication.isPlaying = false; return "stopping"; } ' +
    `${roles} = (${flags})${role}; ${mute} = ${isMuted}; return "restored";`;
  for (let attempt = 0; attempt < 80; attempt++) {
    if (evaluate(code).includes('restored')) {
      return;
    }
    Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, pollMilliseconds);
  }
  say('yellow', 'WARN  the Editor did not leave Play Mode: stop it yourself, then set its multiplayer role back from Client and unmute the Game view.');
}

// Without a window the Editor draws nothing until a Game view is open, and then at whatever size that view happens to have.
export function setResolution([width, height]) {
  return evaluate(
    'UnityEditor.PlayModeWindow.SetViewType(UnityEditor.PlayModeWindow.PlayModeViewTypes.GameView); ' +
      `if (UnityEngine.Application.isBatchMode) { UnityEditor.PlayModeWindow.SetCustomRenderingResolution(${width}, ${height}, "Playtest"); } return "";`
  );
}

// Plays as the client, because in the default role the Editor would also run the server's latency simulator and double the
// round trip. Silent, because a session is a test.
export async function enterPlayMode(resolution = defaultResolution) {
  setResolution(resolution);
  evaluate(
    `UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Bootstrap/Main.unity"); ${roles} = ${flags}.Client; ${mute} = true; UnityEditor.EditorApplication.isPlaying = true; return "";`
  );
  const isInArena =
    'var client = UnityEngine.Object.FindFirstObjectByType<ProjectS.Client.Core.ClientBootstrap>(); ' +
    'return UnityEditor.EditorApplication.isPlaying && client != null && client.OwnedCharacter != null;';
  return waitUntil(() => evaluate(isInArena) === 'true', 40);
}

export function markConsole() {
  return unityPipeline(['console', 'status']);
}

/** The errors the Editor's console got since the mark: a session may log none. */
export function readConsoleErrors(mark) {
  const since = mark ? ['--since', String(mark.cursor), '--since-session', mark.session] : [];
  const result = unityPipeline(['console', 'get'], ['--level', 'error', '--tail', '50', ...since]);
  if (result === null) {
    return ['the console could not be read'];
  }
  return (result.entries ?? []).map((entry) => String(entry.message ?? '').split('\n')[0]);
}

export function isPortFree(port) {
  return new Promise((resolve) => {
    const socket = createSocket('udp4');
    socket.once('error', () => resolve(false));
    socket.bind(port, () => socket.close(() => resolve(true)));
  });
}

export const hasStopped = (child) => child.exitCode !== null || child.signalCode !== null;

export function writeServerConfig(folder, windupMilliseconds = 0) {
  const config = JSON.parse(readFileSync(join(projectRoot, 'Assets/_Project/Data/Server/ServerConfig.json'), 'utf8'));
  // The metrics say when the server listens and who is in.
  config.Metrics.IsEnabled = true;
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

async function countPlayers(config) {
  try {
    const response = await fetch(`http://127.0.0.1:${config.Metrics.Port}/metrics`, { signal: AbortSignal.timeout(1000) });
    return Number(/^project_s_players (\d+)/m.exec(await response.text())?.[1] ?? 0);
  } catch {
    return -1;
  }
}

/** Stops the players of a session and waits until they are gone: a server on its way out still holds its ports. */
export async function stopPlayers(processes) {
  // The bots first: they log an error when their server goes away.
  const stopped = processes.splice(0).reverse();
  stopped.forEach((child) => child.kill('SIGTERM'));
  if (!(await waitUntil(() => stopped.every(hasStopped), 15))) {
    stopped.filter((child) => !hasStopped(child)).forEach((child) => child.kill('SIGKILL'));
  }
}

/** Starts the server and waits until it listens. Null when it did not. */
export async function startServer(folder, { path, config }, processes, spawnOptions = {}) {
  const output = openSync(join(folder, 'server.log'), 'w');
  const server = spawn(process.execPath, ['scripts/unity/run-server.mjs', '-serverConfig', path], {
    cwd: projectRoot,
    stdio: ['ignore', output, output],
    ...spawnOptions,
  });
  processes.push(server);
  const isListening = await waitUntil(
    async () => (await countPlayers(config)) >= 0,
    20,
    () => hasStopped(server)
  );
  return isListening ? server : null;
}

export const botLog = (folder, number = 1) => join(folder, number > 1 ? `bot-${number}.log` : 'bot.log');

/** Starts a bot in a small window and waits until the server counts it. Null when it never came in. */
export async function startBot(folder, { client, botArguments, seed, config, number = 1 }, processes, spawnOptions = {}) {
  const window = ['-screen-fullscreen', '0', '-screen-width', '480', '-screen-height', '300'];
  const log = ['-logFile', botLog(folder, number)];
  const bot = spawn(join(projectRoot, client), ['-bot', '-botSeed', `${seed}`, '-botDodgeChance', '0', ...botArguments, ...window, ...log], {
    cwd: projectRoot,
    stdio: 'ignore',
    ...spawnOptions,
  });
  processes.push(bot);
  const isIn = await waitUntil(
    async () => (await countPlayers(config)) >= number,
    30,
    () => hasStopped(bot)
  );
  return isIn ? bot : null;
}

/** Why the players cannot start, or nothing. */
export async function findStartProblem({ client, config }) {
  if (!existsSync(join(projectRoot, client))) {
    return `${client} is missing: npm run playtest:build.`;
  }
  const { Port: port } = config.Network;
  if ((await countPlayers(config)) >= 0) {
    return `another server answers on port ${config.Metrics.Port}. Stop it first (npm run play -- stop, npm run load-test:stop).`;
  }
  return (await isPortFree(port))
    ? ''
    : `UDP port ${port} is in use, so both clients would join that server instead. Stop it first (npm run dev:server, npm run play -- stop, or an earlier playtest).`;
}
