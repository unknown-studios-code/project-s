// Stops the load-test server listed in Logs/load-test/server.pid. Succeeds when none runs.
//
//   node scripts/load-test/stop-server.mjs
//
// npm run load-test:stop runs this after stop-bots.mjs.
// The server gets SIGTERM, then SIGKILL if it still runs after a grace period. Only a process that still runs the
// project-s-server executable is stopped, so a process ID the system has reused is left alone.
import { rmSync } from 'node:fs';
import { header, hostOptions, parseOptions, readProcessIdFile, resolveHost, runWhenMain, say, serverExecutableName, serverPidFile, stopPlayers } from './_lib.mjs';

// Stops the server on the host. Returns 0.
export async function stopServer(host) {
  header('load test -- stop the server');
  const stopped = await stopPlayers(host, readProcessIdFile(serverPidFile), serverExecutableName);
  rmSync(serverPidFile, { force: true });
  say('green', `OK    ${stopped > 0 ? 'stopped the server.' : 'no server was running.'}`);
  return 0;
}

runWhenMain(import.meta.url, (argv) => stopServer(resolveHost(parseOptions(argv, hostOptions))));
