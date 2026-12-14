// Starts the Linux dedicated server build on the Linux host for a load test, in the background.
//
//   npm run load-test:server
//   npm run load-test:server -- --distribution Ubuntu-24.04
//   npm run load-test:server -- --build-folder Build/LinuxServer --config-path Assets/_Project/Data/Server/ServerConfig.json
//   npm run load-test:server -- --cores 0-1
//
// Build the LinuxServer profile into Build/LinuxServer/ first. The server runs headless and reads the
// ServerConfig.json the build step copied next to it, or --config-path. Its log goes to Logs/load-test/server.log,
// the file the metrics agent tails, and its process ID to Logs/load-test/server.pid; npm run load-test:stop stops it.
// --cores pins the server to a CPU list of the host (taskset -c). The host is WSL2, Docker or this machine (_lib.mjs).
// Exits 0 once the server process has started, or when one already runs.
import { mkdirSync, rmSync } from 'node:fs';
import {
  addCpuAffinity,
  getRunningPlayerIds,
  header,
  hostOptions,
  logFolder,
  parseOptions,
  readProcessIdFile,
  resolveHost,
  resolvePlayerExecutable,
  resolveProjectPath,
  runWhenMain,
  runWithPidFileScript,
  say,
  serverExecutableName,
  serverLogFile,
  serverPidFile,
  sleep,
  writeHostScript,
} from './_lib.mjs';

const startTimeoutSeconds = 15;

export const serverOptions = {
  buildFolder: { type: 'string', default: 'Build/LinuxServer' },
  configPath: { type: 'string', default: '' },
  cores: { type: 'string', default: '' },
};

// Starts the server on the host. Returns 0 once it runs, 1 when it did not start in time.
export async function startServer(host, { buildFolder, configPath, cores }) {
  header('load test -- start the server');

  const running = getRunningPlayerIds(host, readProcessIdFile(serverPidFile), serverExecutableName);
  if (running.length > 0) {
    say('green', `OK    the server already runs (process ${running[0]}).`);
    return 0;
  }

  const executable = resolvePlayerExecutable(resolveProjectPath(buildFolder), serverExecutableName);
  mkdirSync(logFolder, { recursive: true });
  rmSync(serverPidFile, { force: true });

  const command = [
    'bash',
    writeHostScript(host, 'run-with-pid-file.sh', runWithPidFileScript),
    host.path(serverPidFile),
    host.path(executable),
    '-batchmode',
    '-nographics',
    '-logFile',
    host.path(serverLogFile),
  ];
  if (configPath) {
    command.push('-serverConfig', host.path(resolveProjectPath(configPath)));
  }

  host.start(addCpuAffinity(host, cores, command));

  const deadline = Date.now() + startTimeoutSeconds * 1000;
  while (Date.now() < deadline) {
    const started = getRunningPlayerIds(host, readProcessIdFile(serverPidFile), serverExecutableName);
    if (started.length > 0) {
      say('green', `OK    the server runs in ${host.label} (process ${started[0]}); its log is ${serverLogFile}.`);
      return 0;
    }
    await sleep(500);
  }

  say('red', `FAIL  the server did not start within ${startTimeoutSeconds} s. Read ${serverLogFile}.`);
  return 1;
}

runWhenMain(import.meta.url, (argv) => {
  const options = parseOptions(argv, { ...serverOptions, ...hostOptions });
  return startServer(resolveHost(options), options);
});
