// Shared helpers for the load-test scripts in this folder; imported, never run directly.
// The server and the bots are Linux players, so they run on a Linux host: WSL2 on Windows, a Docker container on
// macOS, the machine itself on Linux. --host wsl|docker|local or PROJECT_S_LOAD_TEST_HOST overrides that choice.
// The WSL distribution comes from --distribution, else PROJECT_S_WSL_DISTRIBUTION, else Ubuntu, never the WSL
// default, which Docker Desktop may have taken. The container comes from --container, else
// PROJECT_S_DOCKER_CONTAINER, else project-s-load-test, and is created on first use.
import { spawn, spawnSync } from 'node:child_process';
import { appendFileSync, existsSync, mkdirSync, readdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs';
import { dirname, isAbsolute, join, posix, relative, resolve, sep } from 'node:path';
import { setTimeout as sleepFor } from 'node:timers/promises';
import { fileURLToPath, pathToFileURL } from 'node:url';

export const projectRoot = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
export const logFolder = join(projectRoot, 'Logs', 'load-test');
export const serverLogFile = join(logFolder, 'server.log');
export const serverPidFile = join(logFolder, 'server.pid');
export const botPidFile = join(logFolder, 'bots.pid');
export const serverExecutableName = 'project-s-server';
export const botExecutableName = 'project-s-bot';

// ClientBootstrap logs this line once a bot's connection has started.
const botConnectedLine = 'Bot connected to';

// The folder the scripts below are written to before the Linux host runs them; inside the repository, so every
// host sees it.
const hostScriptFolder = join(logFolder, 'host-scripts');

// The options every script takes to pick its Linux host.
export const hostOptions = {
  host: { type: 'string', default: '' },
  distribution: { type: 'string', default: '' },
  container: { type: 'string', default: '' },
};

export const sleep = sleepFor;

const useColor = Boolean(process.stdout.isTTY) && !process.env.NO_COLOR;
const colors = { red: 31, green: 32, yellow: 33, cyan: 36, gray: 90 };
let transcriptFile = '';

// Prints a line in a color: say('red', 'text'), or say('', 'text') for plain text. While a transcript runs, the line
// is also appended to it, without color.
export function say(color, text) {
  const code = colors[color];
  console.log(useColor && code ? `\u001b[${code}m${text}\u001b[0m` : text);
  if (transcriptFile) {
    appendFileSync(transcriptFile, `${text}\n`);
  }
}

// Prints a section header for script output.
export function header(text) {
  say('', '');
  say('cyan', `== ${text}`);
}

// Starts copying every say() line into a file, which starts empty.
export function startTranscript(path) {
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, '');
  transcriptFile = path;
}

// Stops the transcript.
export function stopTranscript() {
  transcriptFile = '';
}

// Loads the git-ignored .env at the project root, where this project keeps its tokens (env.example lists them), into
// process.env. A variable already set in the shell keeps its value. Returns whether the file exists.
export function loadProjectEnv() {
  const path = join(projectRoot, '.env');
  if (!existsSync(path)) {
    return false;
  }

  process.loadEnvFile(path);
  return true;
}

// Runs a script's main function when the file is the one Node was started with, then exits with its code. An error
// prints as a FAIL line and exits 1.
export function runWhenMain(moduleUrl, main) {
  if (!process.argv[1] || pathToFileURL(resolve(process.argv[1])).href !== moduleUrl) {
    return;
  }

  Promise.resolve()
    .then(() => main(process.argv.slice(2)))
    .then(
      (code) => process.exit(code ?? 0),
      (error) => {
        say('red', `FAIL  ${error instanceof Error ? error.message : error}`);
        process.exit(1);
      }
    );
}

function toKebab(name) {
  return name.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`);
}

// Reads options into an object. spec maps camelCase names to { type: 'string' | 'int' | 'number' | 'flag', default,
// min, max, required }. Each option is matched without case or hyphens, so --netem-delay-milliseconds 75,
// --netemDelayMilliseconds=75 and -NetemDelayMilliseconds 75 are the same. A flag takes no value. Throws on an
// unknown option, a missing value or a number out of range.
export function parseOptions(argv, spec) {
  const names = new Map(Object.keys(spec).map((name) => [name.toLowerCase(), name]));
  const options = Object.fromEntries(Object.entries(spec).map(([name, rule]) => [name, rule.default ?? (rule.type === 'flag' ? false : '')]));

  for (let index = 0; index < argv.length; index++) {
    const match = /^--?([A-Za-z][\w-]*)(?:=(.*))?$/s.exec(argv[index]);
    const name = match && names.get(match[1].replace(/-/g, '').toLowerCase());
    if (!name) {
      throw new Error(`Unknown argument '${argv[index]}'. Options: ${Object.keys(spec).map((key) => `--${toKebab(key)}`).join(', ')}.`);
    }

    const rule = spec[name];
    if (rule.type === 'flag') {
      options[name] = match[2] === undefined || !/^(false|0)$/i.test(match[2]);
      continue;
    }

    let value = match[2];
    if (value === undefined) {
      if (index + 1 >= argv.length) {
        throw new Error(`--${toKebab(name)} needs a value.`);
      }
      value = argv[++index];
    }

    if (rule.type === 'int' || rule.type === 'number') {
      const number = Number(value);
      const isWhole = rule.type === 'number' || Number.isInteger(number);
      if (value.trim() === '' || !Number.isFinite(number) || !isWhole || number < rule.min || number > rule.max) {
        const kind = rule.type === 'int' ? 'a whole number' : 'a number';
        throw new Error(`--${toKebab(name)} takes ${kind} from ${rule.min} to ${rule.max} (got '${value}').`);
      }
      options[name] = number;
    } else {
      options[name] = value;
    }
  }

  for (const [name, rule] of Object.entries(spec)) {
    if (rule.required && options[name] === '') {
      throw new Error(`--${toKebab(name)} is required.`);
    }
  }

  return options;
}

// Runs a program and waits: { status, stdout, stderr }. A program that cannot start has status 127.
function run(program, args, { env, inherit = false } = {}) {
  const result = spawnSync(program, args, {
    encoding: 'utf8',
    env,
    maxBuffer: 64 * 1024 * 1024,
    stdio: inherit ? 'inherit' : ['ignore', 'pipe', 'pipe'],
    windowsHide: true,
  });
  if (result.error) {
    return { status: 127, stdout: '', stderr: result.error.message, missing: result.error.code === 'ENOENT' };
  }
  return { status: result.status ?? 1, stdout: result.stdout ?? '', stderr: result.stderr ?? '' };
}

// Starts a program that outlives this script, with no window and no output.
function startDetached(program, args, { env } = {}) {
  const child = spawn(program, args, { detached: true, env, stdio: 'ignore', windowsHide: true });
  child.on('error', () => {});
  child.unref();
}

function wslHost(distribution) {
  const name = distribution || process.env.PROJECT_S_WSL_DISTRIBUTION || 'Ubuntu';
  // wsl.exe writes UTF-16 to a pipe unless told otherwise.
  const env = { ...process.env, WSL_UTF8: '1' };
  const listed = run('wsl.exe', ['--list', '--quiet'], { env });
  if (listed.missing) {
    throw new Error('wsl.exe was not found. Install WSL2 and a Linux distribution: wsl --install -d Ubuntu');
  }

  const installed = listed.stdout
    .split(/\r?\n/)
    .map((line) => line.replace(/\0/g, '').trim())
    .filter(Boolean);
  if (!installed.includes(name)) {
    throw new Error(
      `WSL has no distribution named '${name}' (installed: ${installed.join(', ')}). Install one with 'wsl --install -d Ubuntu', or pass --distribution <name> or set PROJECT_S_WSL_DISTRIBUTION.`
    );
  }

  const prefix = (root) => ['-d', name, ...(root ? ['--user', 'root'] : []), '--exec'];
  const paths = new Map();
  return {
    kind: 'wsl',
    label: name,
    description: `the WSL distribution ${name}`,
    exec: (args, { root = false } = {}) => run('wsl.exe', [...prefix(root), ...args], { env }),
    start: (args) => startDetached('wsl.exe', [...prefix(false), ...args], { env }),
    shown: (args, { root = false } = {}) => `wsl -d ${name}${root ? ' --user root' : ''} --exec ${args.join(' ')}`,
    path(localPath) {
      if (!paths.has(localPath)) {
        const answer = run('wsl.exe', [...prefix(false), 'wslpath', '-a', localPath.replace(/\\/g, '/')], { env });
        const linuxPath = answer.stdout.split(/\r?\n/)[0].trim();
        if (answer.status !== 0 || !linuxPath) {
          throw new Error(`WSL could not translate the path ${localPath}.`);
        }
        paths.set(localPath, linuxPath);
      }
      return paths.get(localPath);
    },
    // Runs a command in the foreground in a folder, handing the named environment variables to WSL for this run only
    // (WSLENV); their values are never printed.
    foreground(args, { cwd, forward = [] }) {
      const shared = [process.env.WSLENV, ...forward.filter((key) => process.env[key]).map((key) => `${key}/u`)].filter(Boolean);
      return run('wsl.exe', ['-d', name, '--cd', cwd, '--exec', ...args], { env: { ...env, WSLENV: shared.join(':') }, inherit: true }).status;
    },
  };
}

// The container sees the repository at this path, and nothing else of the Mac.
const containerProjectPath = '/project-s';
// The Linux players are x86_64 (Unity has no arm64 client player), so the container is too: on an Apple silicon Mac
// Docker emulates it. The arm64 server runs natively in a second container (ensureServerContainer).
const containerPlatform = 'linux/amd64';
const containerImage = 'ubuntu:24.04';
const containerPackages = ['ca-certificates', 'curl', 'iproute2', 'procps'];

// Creates and starts the container on first use: Ubuntu with the repository mounted and NET_ADMIN for tc. It sleeps until stopped, keeping the players it runs alive between scripts.
function ensureContainer(name) {
  const docker = run('docker', ['version', '--format', '{{.Server.Version}}']);
  if (docker.missing) {
    throw new Error('docker was not found. Install Docker Desktop, or pass --host wsl|local.');
  }
  if (docker.status !== 0) {
    throw new Error(`Docker does not answer (${docker.stderr.trim()}). Start Docker Desktop and retry.`);
  }

  const state = run('docker', ['inspect', '--format', '{{.State.Running}}', name]);
  if (state.status === 0) {
    if (state.stdout.trim() !== 'true' && run('docker', ['start', name]).status !== 0) {
      throw new Error(`The container ${name} exists but does not start. Remove it with 'docker rm -f ${name}' to have it created again.`);
    }
    return;
  }

  header(`load test -- create the Docker container ${name}`);
  const created = run(
    'docker',
    [
      'run',
      '--detach',
      '--name',
      name,
      '--platform',
      containerPlatform,
      '--init',
      '--cap-add',
      'NET_ADMIN',
      '--volume',
      `${projectRoot}:${containerProjectPath}`,
      '--workdir',
      containerProjectPath,
      containerImage,
      'sleep',
      'infinity',
    ],
    { inherit: true }
  );
  if (created.status !== 0) {
    run('docker', ['rm', '--force', name]);
    throw new Error(`docker run could not create the container ${name}.`);
  }

  const install = `apt-get update -qq && DEBIAN_FRONTEND=noninteractive apt-get install -y -qq --no-install-recommends ${containerPackages.join(' ')}`;
  say('', `      installing ${containerPackages.join(', ')}`);
  const installed = run('docker', ['exec', '--user', 'root', name, 'sh', '-c', install]);
  if (installed.status !== 0) {
    run('docker', ['rm', '--force', name]);
    throw new Error(`The container ${name} could not install ${containerPackages.join(', ')}, so it was removed: ${installed.stderr.trim()}`);
  }
  say('green', `OK    the container ${name} runs ${containerImage} (${containerPlatform}) with the repository at ${containerProjectPath}.`);
}

// The arm64 server container joins the network and the process list of the players' container, so the bots reach
// the server on 127.0.0.1, netem on lo delays both, and Alloy, ps and kill in the players' container see the server.
const serverContainerPlatform = 'linux/arm64';

// Creates the arm64 server container next to the players' container, or creates it again when the players' container
// restarted after it, since it would then share namespaces that no longer exist. It sleeps until stopped.
function ensureServerContainer(playersContainer) {
  const name = `${playersContainer}-server`;
  const state = (container) => {
    const [running, startedAt] = run('docker', ['inspect', '--format', '{{.State.Running}} {{.State.StartedAt}}', container]).stdout.trim().split(' ');
    return { running: running === 'true', startedAt: Date.parse(startedAt) };
  };
  const server = state(name);
  if (server.running && server.startedAt > state(playersContainer).startedAt) {
    return name;
  }

  run('docker', ['rm', '--force', name]);
  header(`load test -- create the arm64 server container ${name}`);
  const created = run(
    'docker',
    [
      'run',
      '--detach',
      '--name',
      name,
      '--platform',
      serverContainerPlatform,
      '--init',
      '--network',
      `container:${playersContainer}`,
      '--pid',
      `container:${playersContainer}`,
      '--volume',
      `${projectRoot}:${containerProjectPath}`,
      '--workdir',
      containerProjectPath,
      containerImage,
      'sleep',
      'infinity',
    ],
    { inherit: true }
  );
  if (created.status !== 0) {
    run('docker', ['rm', '--force', name]);
    throw new Error(`docker run could not create the arm64 server container ${name}.`);
  }
  say('green', `OK    the container ${name} runs ${containerImage} (${serverContainerPlatform}) in the network and process list of ${playersContainer}.`);
  return name;
}

function dockerHost(container) {
  const name = container || process.env.PROJECT_S_DOCKER_CONTAINER || 'project-s-load-test';
  ensureContainer(name);
  const prefix = (root) => ['exec', ...(root ? ['--user', 'root'] : []), name];
  return {
    kind: 'docker',
    label: name,
    description: `the Docker container ${name}`,
    exec: (args, { root = false } = {}) => run('docker', [...prefix(root), ...args]),
    start(args) {
      const started = run('docker', ['exec', '--detach', name, ...args]);
      if (started.status !== 0) {
        throw new Error(`docker exec could not start ${args[0]} in ${name}: ${started.stderr.trim()}`);
      }
    },
    // Starts an arm64 player natively, in the server container that shares this container's network and processes.
    startArm64(args) {
      const serverContainer = ensureServerContainer(name);
      const started = run('docker', ['exec', '--detach', serverContainer, ...args]);
      if (started.status !== 0) {
        throw new Error(`docker exec could not start ${args[0]} in ${serverContainer}: ${started.stderr.trim()}`);
      }
    },
    shown: (args, { root = false } = {}) => `docker exec${root ? ' --user root' : ''} ${name} ${args.join(' ')}`,
    path(localPath) {
      const inside = relative(projectRoot, resolve(localPath));
      if (inside.startsWith('..') || isAbsolute(inside)) {
        throw new Error(`${localPath} is outside the repository, the only folder the container ${name} sees.`);
      }
      return posix.join(containerProjectPath, ...inside.split(sep));
    },
    // Runs a command in the foreground in a folder, passing the named environment variables by name, so docker reads
    // their values from this process and nothing prints them.
    foreground(args, { cwd, forward = [] }) {
      const terminal = process.stdin.isTTY ? ['--interactive', '--tty'] : ['--interactive'];
      const variables = forward.filter((key) => process.env[key]).flatMap((key) => ['--env', key]);
      return run('docker', ['exec', ...terminal, '--workdir', cwd, ...variables, name, ...args], { inherit: true }).status;
    },
  };
}

function localHost() {
  return {
    kind: 'local',
    label: 'this machine',
    description: 'this machine',
    // Root runs through sudo -n, which refuses rather than asks: run sudo -v first.
    exec: (args, { root = false } = {}) => (root ? run('sudo', ['-n', ...args]) : run(args[0], args.slice(1))),
    start: (args) => startDetached(args[0], args.slice(1)),
    shown: (args, { root = false } = {}) => `${root ? 'sudo ' : ''}${args.join(' ')}`,
    path: (localPath) => resolve(localPath),
    foreground: (args, { cwd }) => spawnSync(args[0], args.slice(1), { cwd, stdio: 'inherit' }).status ?? 1,
  };
}

// The Linux host the players run on, after checking it is there.
export function resolveHost({ host = '', distribution = '', container = '' } = {}) {
  const kind = host || process.env.PROJECT_S_LOAD_TEST_HOST || { win32: 'wsl', darwin: 'docker' }[process.platform] || 'local';
  switch (kind) {
    case 'wsl':
      return wslHost(distribution);
    case 'docker':
      return dockerHost(container);
    case 'local':
      if (process.platform !== 'linux') {
        throw new Error('--host local runs the Linux players on this machine, which needs Linux. Use --host wsl on Windows or --host docker.');
      }
      return localHost();
    default:
      throw new Error(`--host takes wsl, docker or local (got '${kind}').`);
  }
}

// The script that starts the bots, one after another; stop-bots.mjs finds it by this name.
export const botLauncherName = 'start-bots.sh';

// Writes a bash script where the host can read it and returns its path on the host. The scripts run inside the Linux
// host, which has bash but maybe not Node.
export function writeHostScript(host, name, text) {
  mkdirSync(hostScriptFolder, { recursive: true });
  const path = join(hostScriptFolder, name);
  writeFileSync(path, text.replace(/\r\n/g, '\n'));
  return host.path(path);
}

// Writes this process's ID to a file, then becomes the given command, so the file names the command's process.
//   run-with-pid-file.sh <pid file> <command> [arguments...]
export const runWithPidFileScript = `#!/usr/bin/env bash
set -euo pipefail

pid_file=$1
shift

echo "$$" >"$pid_file"
exec "$@"
`;

// A path from an option, relative to the repository root unless it is absolute.
export function resolveProjectPath(path) {
  return resolve(projectRoot, path);
}

// The file name endings of a Linux player: .x86_64 for every player, .arm64 for the arm64 server, which an Apple
// silicon Mac runs natively in Docker (LinuxServerArm64 build profile).
const playerExtensions = ['.x86_64', '.arm64'];

// The Linux player in a build folder, named <name>.x86_64 or <name>.arm64. Unity names a player after the product
// (project-s.x86_64) unless the build path names it, and the metrics agent tells the server from the bots by executable
// name, so a single player under another name is renamed, with its _Data folder, which must keep the executable's name.
export function resolvePlayerExecutable(buildFolder, name) {
  for (const extension of playerExtensions) {
    const expected = join(buildFolder, `${name}${extension}`);
    if (existsSync(expected)) {
      return expected;
    }
  }

  const players = existsSync(buildFolder)
    ? readdirSync(buildFolder, { withFileTypes: true }).filter((entry) => entry.isFile() && playerExtensions.some((extension) => entry.name.endsWith(extension)))
    : [];
  if (players.length !== 1) {
    throw new Error(`No Linux player in ${buildFolder}: build it there first (expected ${name}.x86_64 or ${name}.arm64, or one such player to rename; found ${players.length}).`);
  }

  const extension = playerExtensions.find((ending) => players[0].name.endsWith(ending));
  const expected = join(buildFolder, `${name}${extension}`);
  const baseName = players[0].name.slice(0, -extension.length);
  renameSync(join(buildFolder, `${baseName}_Data`), join(buildFolder, `${name}_Data`));
  renameSync(join(buildFolder, players[0].name), expected);
  say('', `Renamed ${players[0].name} to ${name}${extension}, and its _Data folder with it.`);
  return expected;
}

// Whether a player executable is an arm64 build, which a Docker host starts in its arm64 server container.
export function isArm64Player(executable) {
  return executable.endsWith('.arm64');
}

// Why taskset on the host refuses a CPU list such as 0-1 or 2-11, or '' when it accepts the list.
export function testCpuList(host, cpuList) {
  const answer = host.exec(['taskset', '-c', cpuList, 'true']);
  if (answer.status === 0) {
    return '';
  }
  return `taskset in ${host.label} refused the CPU list '${cpuList}' (${`${answer.stdout}${answer.stderr}`.trim()}). Use CPUs from 0 to nproc - 1, such as 0-1 or 2-11.`;
}

// The command behind a taskset prefix that pins it, and every process it starts, to a CPU list such as 0-1 or 2-11;
// the command unchanged when the list is empty. The list is checked first, so a wrong one fails here rather than in a
// process nobody watches.
export function addCpuAffinity(host, cpuList, command) {
  if (!cpuList) {
    return command;
  }

  const problem = testCpuList(host, cpuList);
  if (problem) {
    throw new Error(problem);
  }
  return ['taskset', '-c', cpuList, ...command];
}

// The process IDs a pid file lists, one per line, first on the line.
export function readProcessIdFile(path) {
  if (!existsSync(path)) {
    return [];
  }
  return readFileSync(path, 'utf8')
    .split(/\r?\n/)
    .map((line) => line.trim().split(/\s+/)[0])
    .filter((field) => /^\d+$/.test(field))
    .map(Number);
}

// The IDs among processIds that still run the named executable. The check on the command line keeps a reused ID from
// being taken for a bot or the server; the process name is no help, as Linux cuts it to 15 characters.
export function getRunningPlayerIds(host, processIds, name) {
  if (processIds.length === 0) {
    return [];
  }

  const { stdout } = host.exec(['ps', '-o', 'pid=,args=', '-p', processIds.join(',')]);
  return stdout
    .split(/\r?\n/)
    .map((line) => /^\s*(\d+)\s+(.*)$/.exec(line))
    .filter((fields) => fields && playerExtensions.some((extension) => fields[2].includes(`/${name}${extension}`)))
    .map((fields) => Number(fields[1]));
}

// The IDs of the processes on the host that run this repository's bot launcher, one for each start whose bots still run.
// Every process is looked at, because no file names a launcher that has just started.
function getRunningLauncherIds(host) {
  const script = host.path(join(hostScriptFolder, botLauncherName));
  const { stdout } = host.exec(['ps', '-eo', 'pid=,args=']);
  return stdout
    .split(/\r?\n/)
    .map((line) => /^\s*(\d+)\s+(.*)$/.exec(line))
    .filter((fields) => fields && fields[2].includes(script))
    .map((fields) => Number(fields[1]));
}

// Sends SIGTERM to the processes that getRunning finds, then SIGKILL to any it still finds after the grace period.
// Returns how many it found at first.
async function stopProcesses(host, getRunning, graceSeconds = 10) {
  const running = getRunning();
  if (running.length === 0) {
    return 0;
  }

  host.exec(['kill', '-TERM', ...running.map(String)]);
  const deadline = Date.now() + graceSeconds * 1000;
  while (Date.now() < deadline && getRunning().length > 0) {
    await sleep(500);
  }

  const remaining = getRunning();
  if (remaining.length > 0) {
    host.exec(['kill', '-KILL', ...remaining.map(String)]);
  }
  return running.length;
}

// Stops the players among processIds that still run the named executable. Returns how many ran.
export function stopPlayers(host, processIds, name) {
  return stopProcesses(host, () => getRunningPlayerIds(host, processIds, name));
}

// Stops the launchers that may still be starting bots. Returns how many ran.
export function stopBotLaunchers(host) {
  return stopProcesses(host, () => getRunningLauncherIds(host));
}

// The log of bot number index, such as Logs/load-test/bot-007.log.
export function botLogFile(index) {
  return join(logFolder, `bot-${String(index).padStart(3, '0')}.log`);
}

// How many bots from bots.pid were started, still run, and still run with their connection in their log.
export function getBotStatus(host) {
  const started = existsSync(botPidFile)
    ? readFileSync(botPidFile, 'utf8')
        .split(/\r?\n/)
        .map((line) => /^\s*(\d+)\s+(\d+)\s*$/.exec(line))
        .filter(Boolean)
        .map((fields) => ({ processId: Number(fields[1]), index: Number(fields[2]) }))
    : [];

  const running = new Set(getRunningPlayerIds(host, started.map((bot) => bot.processId), botExecutableName));
  const connected = started.filter(({ processId, index }) => {
    const log = botLogFile(index);
    return running.has(processId) && existsSync(log) && readFileSync(log, 'utf8').includes(botConnectedLine);
  }).length;

  return { started: started.length, running: running.size, connected };
}
