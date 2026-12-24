// Stops the load-test bots listed in Logs/load-test/bots.pid. Succeeds when none run.
//
//   node scripts/load-test/stop-bots.mjs
//
// npm run load-test:stop runs this, then stop-server.mjs.
// The launcher that starts the bots is stopped first, or it would go on starting the ones still to come. Each process gets
// SIGTERM, then SIGKILL if it still runs after a grace period. A bot is stopped only while its process still runs the
// project-s-bot executable, so a process ID the system has reused is left alone.
import { rmSync } from 'node:fs';
import { botExecutableName, botPidFile, header, hostOptions, parseOptions, readProcessIdFile, resolveHost, runWhenMain, say, stopBotLaunchers, stopPlayers } from './_lib.mjs';

// Stops the bots on the host. Returns 0.
export async function stopBots(host) {
  header('load test -- stop the bots');
  await stopBotLaunchers(host);
  // Read only now: the launcher adds a line for every bot it starts.
  const stopped = await stopPlayers(host, readProcessIdFile(botPidFile), botExecutableName);
  rmSync(botPidFile, { force: true });
  say('green', `OK    stopped ${stopped} bots.`);
  return 0;
}

runWhenMain(import.meta.url, (argv) => stopBots(resolveHost(parseOptions(argv, hostOptions))));
