// Lets an agent play the game by hand: it starts a server and bots, plays the character step by step, reads what the screen
// shows and takes pictures. For looking around and trying things no scenario covers; a claim that something works needs a
// scenario (npm run playtest).
//
//   npm run play -- start                          start a session: the server, one bot and the Editor as the player
//   npm run play -- start --bots 3 --bot-arguments "-botJumpChance 0.2" --resolution 1280x720
//   npm run play -- do "aim" "approach 5" "attack" "hold W+D 1.5"
//   npm run play -- state                          what is on screen, and what happened since the last look
//   npm run play -- capture after-the-dodge        a picture into Logs/play/
//   npm run play -- resolution 1280x720            the size of the screen, without a window only
//   npm run play -- language pt-BR                 the language of the texts
//   npm run play -- stop                           end it and put the Editor back
//
// Steps, done one after another:
//   hold <keys> <seconds>    hold W+LeftShift 0.5     keys are the names of UnityEngine.InputSystem.Key
//   tap <keys>               tap Space
//   down <keys>, up <keys>   a key that stays down while other steps run
//   attack                   the left mouse button, where the pointer is
//   aim                      turn the camera to the nearest character
//   approach <seconds>       run to the nearest character, for so long at most
//   turn <degrees>           turn the camera, to the right when positive
//   point <place>            move the pointer to an element by its name (state lists them), or to "x,y" in the picture
//   click <place>            point there and press; the character swings too, as it does for a player
//   type <text>              write it
//   wait <seconds>
//
// Build the players first (npm run playtest:build), and have the project open (npm run unity:batch:open). It is silent.
// do exits 1 when a step could not be done, and stop when the session logged an error.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { parseOptions, runWhenMain } from '../load-test/_lib.mjs';
import { header, projectRoot, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';
import { clientBuild, findStaleBuilds } from './builds.mjs';
import {
  botLog,
  defaultResolution,
  enterPlayMode,
  evaluate,
  findStartProblem,
  markConsole,
  readConsoleErrors,
  readEditorState,
  restoreEditor,
  setResolution,
  startBot,
  startServer,
  waitUntil,
  writeServerConfig,
} from './session.mjs';
import { readLogErrors } from './verdict.mjs';

const folder = join(projectRoot, 'Logs/play');
const sessionFile = join(folder, 'session.json');
const mostSecondsPerCall = 120;
const driver = 'UnityEngine.GameObject.Find("PlayDriver")';

const quote = (text) => JSON.stringify(text);

function readSession() {
  if (!existsSync(sessionFile)) {
    throw new Error('no session is running: npm run play -- start.');
  }
  return JSON.parse(readFileSync(sessionFile, 'utf8'));
}

function readSize(text) {
  const match = /^(\d{3,4})x(\d{3,4})$/.exec(text ?? '');
  if (!match) {
    throw new Error(`a resolution looks like 1920x1080 (got '${text}').`);
  }
  return [Number(match[1]), Number(match[2])];
}

function readState() {
  const answer = evaluate(`return ${driver}.GetComponent("PlayDriver").ToString();`);
  try {
    return JSON.parse(answer);
  } catch {
    throw new Error(`the player did not answer: ${answer || 'is the Editor still in Play Mode?'}`);
  }
}

function isRunning(id) {
  try {
    return process.kill(id, 0);
  } catch {
    return false;
  }
}

// The players outlive this process, so their numbers go into the session file. One that ended may have given its number away.
function stopPlayers(ids) {
  for (const id of [...ids].reverse()) {
    const isOurs =
      process.platform === 'win32' || /run-server\.mjs|project-s/.test(spawnSync('ps', ['-o', 'command=', '-p', `${id}`], { encoding: 'utf8' }).stdout);
    try {
      if (isOurs) {
        process.kill(id, 'SIGTERM');
      }
    } catch {
      // It has ended by itself.
    }
  }
  // A server on its way out still holds its ports, and the next session would find them taken.
  for (let attempt = 0; attempt < 40 && ids.some(isRunning); attempt++) {
    Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 250);
  }
}

async function start(argv) {
  const options = parseOptions(argv, {
    bots: { type: 'int', min: 0, max: 5, default: 1 },
    botArguments: { type: 'string', default: '' },
    resolution: { type: 'string', default: defaultResolution.join('x') },
    seed: { type: 'int', min: 0, max: 1000000, default: 5 },
  });
  if (existsSync(sessionFile)) {
    throw new Error('a session is already running: npm run play -- stop.');
  }
  if (!unityEditorOpen()) {
    throw new Error('no Editor has the project open: npm run unity:batch:open.');
  }
  const stale = findStaleBuilds();
  if (stale.length > 0) {
    throw new Error(`the ${stale.join(' and the ')} build is older than the code: npm run playtest:build.`);
  }
  const resolution = readSize(options.resolution);
  const { before, problem } = readEditorState();
  mkdirSync(folder, { recursive: true });
  const settings = writeServerConfig(folder);
  const { executable: client } = clientBuild;
  const reason = problem || (await findStartProblem({ client, config: settings.config }));
  if (reason) {
    throw new Error(reason);
  }

  const processes = [];
  const mark = markConsole();
  const save = () => writeFileSync(sessionFile, JSON.stringify({ before, mark, resolution, bots: options.bots, players: processes.map(({ pid }) => pid) }));
  const spawnOptions = { detached: true };
  const steps = [
    ['the server did not start', () => startServer(folder, settings, processes, spawnOptions)],
    ...Array.from({ length: options.bots }, (_, index) => [
      `bot ${index + 1} did not connect`,
      () =>
        startBot(
          folder,
          { client, botArguments: options.botArguments.split(' ').filter(Boolean), seed: options.seed + index, config: settings.config, number: index + 1 },
          processes,
          spawnOptions
        ),
    ]),
    ['the client did not get into the arena', () => enterPlayMode(resolution)],
    [
      'the player did not start',
      () => {
        const file = join(projectRoot, 'scripts/playtest/play-driver.cs');
        return (
          runUnity(['command', 'script', 'run', '--file', file, '--entry', 'PlayDriverEntry.Start', '--project-path', projectRoot, '--no-banner']).status === 0
        );
      },
    ],
  ];
  for (const [failure, run] of steps) {
    const isDone = await run();
    save();
    if (!isDone) {
      stop();
      throw new Error(`${failure}. Read the logs in ${folder}.`);
    }
  }
  // The driver's first frame, so that the first look shows everybody.
  await waitUntil(() => evaluate(`return ${driver} != null && UnityEngine.Time.timeSinceLevelLoad > 1f;`) === 'true', 10);
  say('green', 'OK    the session runs. End it with npm run play -- stop.');
  console.log(readState());
  return 0;
}

async function perform(steps) {
  readSession();
  if (steps.length === 0) {
    throw new Error('say at least one step.');
  }
  evaluate(`${driver}.SendMessage("Do", ${quote(steps.join(';'))}); return "";`);
  // Each look empties the list of events, so what every look saw is kept.
  const events = [];
  let state = '';
  const isDone = await waitUntil(() => {
    state = readState();
    events.push(...(state.match(/^event.*\n/gm) ?? []));
    return /^doing\s+nothing/m.test(state);
  }, mostSecondsPerCall);
  console.log(state.replace(/^event.*\n/gm, '') + events.join(''));
  return isDone && !events.some((event) => event.includes('cannot do')) ? 0 : 1;
}

function capture([name = 'view']) {
  const { resolution } = readSession();
  const path = join(folder, `${name.replace(/[^\w-]/g, '-')}.png`);
  const [width, height] = resolution;
  const args = [
    'command',
    'capture',
    'game_view',
    '--output-path',
    path,
    '--width',
    `${width}`,
    '--height',
    `${height}`,
    '--project-path',
    projectRoot,
    '--no-banner',
  ];
  if (runUnity(args).status !== 0) {
    throw new Error('the picture was not taken.');
  }
  say('green', `OK    ${path}`);
  return 0;
}

function changeResolution([size]) {
  const session = readSession();
  const resolution = readSize(size);
  setResolution(resolution);
  writeFileSync(sessionFile, JSON.stringify({ ...session, resolution }));
  say('green', `OK    the screen is ${size}.`);
  return 0;
}

function changeLanguage([code = '']) {
  readSession();
  // Asked of the project first: the Localization package logs errors when it is used without any language.
  const answer = evaluate(
    'if (UnityEditor.AssetDatabase.FindAssets("t:UnityEngine.Localization.Locale").Length == 0) { return "none"; } ' +
      'var locales = UnityEngine.Localization.Settings.LocalizationSettings.AvailableLocales.Locales; ' +
      `var locale = locales.Find(each => each.Identifier.Code == ${quote(code)}); ` +
      'if (locale == null) { return string.Join(", ", locales); } ' +
      'UnityEngine.Localization.Settings.LocalizationSettings.SelectedLocale = locale; return "changed";'
  );
  if (!answer.includes('changed')) {
    throw new Error(`the project has no language '${code}'. It has: ${answer}.`);
  }
  say('green', `OK    the texts are in ${code}.`);
  return 0;
}

function stop() {
  if (!existsSync(sessionFile)) {
    say('green', 'OK    no session is running.');
    return 0;
  }
  const { before, mark, players, bots } = readSession();
  const errors = [
    ...readConsoleErrors(mark).map((message) => `client: ${message}`),
    ...readLogErrors(join(folder, 'server.log')).map((message) => `server: ${message}`),
    ...Array.from({ length: bots }, (_, index) => readLogErrors(botLog(folder, index + 1)).map((message) => `bot ${index + 1}: ${message}`)).flat(),
  ];
  stopPlayers(players);
  restoreEditor(before);
  rmSync(sessionFile);
  errors.forEach((message) => say('red', `ERROR ${message}`));
  say(
    errors.length > 0 ? 'red' : 'green',
    errors.length > 0 ? `FAIL  the session logged ${errors.length} error(s).` : 'OK    the session is over and logged no error.'
  );
  return errors.length > 0 ? 1 : 0;
}

const actions = {
  start,
  do: perform,
  state: () => {
    readSession();
    console.log(readState());
    return 0;
  },
  capture,
  resolution: changeResolution,
  language: changeLanguage,
  stop,
};

runWhenMain(import.meta.url, ([name, ...rest]) => {
  if (!actions[name]) {
    header('play');
    throw new Error(`say one of ${Object.keys(actions).join(', ')}. The top of scripts/playtest/play.mjs explains them.`);
  }
  return actions[name](rest);
});
