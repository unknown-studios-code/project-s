// Reports how many load-test bots are still connected: running, with their connection in their log.
//
//   npm run load-test:status
//
// A bot that loses its connection quits, so a bot that has dropped out no longer counts. Exits 0 when every started
// bot is connected, 1 otherwise.
import { getBotStatus, hostOptions, parseOptions, resolveHost, runWhenMain, say } from './_lib.mjs';

runWhenMain(import.meta.url, (argv) => {
  const status = getBotStatus(resolveHost(parseOptions(argv, hostOptions)));
  if (status.started > 0 && status.connected === status.started) {
    say('green', `OK    ${status.connected} of ${status.started} bots connected.`);
    return 0;
  }

  say('red', `FAIL  ${status.connected} of ${status.started} bots connected (${status.running} running).`);
  return 1;
});
