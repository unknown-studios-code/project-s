// Starts load-test bots on the Linux host, then reports how many connected to the server.
//
//   npm run load-test:bots -- --count 10
//   npm run load-test:bots -- --count 50 --address 127.0.0.1 --port 7770 --seed-base 100 --stagger-milliseconds 250
//   npm run load-test:bots -- --count 50 --append --cores 2-11
//
// Build the LinuxBotClient profile into Build/LinuxBotClient/ first, and start the server (npm run load-test:server).
// Each bot is a headless client (-batchmode -nographics -bot) with its own seed, --seed-base + its number from 1, and
// its own log, Logs/load-test/bot-001.log and on; their process IDs go to Logs/load-test/bots.pid. A bot never
// reconnects: one that loses its connection quits, and get-bot-status.mjs counts the ones still connected.
// --append adds the bots to the ones already running, numbered on from the last bot started, as run-load-steps.mjs
// does at each step; without it, bots still running refuse the start. --cores pins the bots to a CPU list of the host
// (taskset -c). The host is WSL2, Docker or this machine (_lib.mjs).
// Exits 0 once every bot has connected, 1 when some have not within the timeout.
import { mkdirSync, readdirSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import {
  addCpuAffinity,
  botExecutableName,
  botLauncherName,
  botPidFile,
  getBotStatus,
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
  say,
  sleep,
  writeHostScript,
} from './_lib.mjs';

const pollSeconds = 2;

// Runs inside the Linux host: one headless client process per bot, started a stagger apart so they do not all connect
// at once. Bot i (from <first bot>) plays with seed <seed base> + i, logs to <log folder>/bot-<iii>.log, and its
// process ID goes into the pid file as "<pid> <i>". The pid file starts empty when the first bot is 1 and grows
// otherwise. It then waits for every bot it started to exit, which keeps a WSL distribution running. SIGTERM ends it
// between two bots, never between starting one and writing its process ID down.
//   start-bots.sh <executable> <log folder> <pid file> <count> <address> <port> <seed base> <stagger ms> <first bot>
const launcherScript = `#!/usr/bin/env bash
set -euo pipefail

executable=$1
log_folder=$2
pid_file=$3
count=$4
address=$5
port=$6
seed_base=$7
stagger_ms=$8
first_bot=$9

exec >>"$log_folder/bots-launcher.log" 2>&1

stagger_seconds=$(printf '%d.%03d' "$((stagger_ms / 1000))" "$((stagger_ms % 1000))")
last_bot=$((first_bot + count - 1))
if ((first_bot == 1)); then
    : >"$pid_file"
fi

is_stopping=false
trap 'is_stopping=true' TERM

for ((i = first_bot; i <= last_bot; i++)); do
    if [[ $is_stopping == true ]]; then
        echo "Stopped before bot $i of $last_bot."
        exit 0
    fi

    seed=$((seed_base + i))
    log_file=$(printf '%s/bot-%03d.log' "$log_folder" "$i")
    "$executable" -batchmode -nographics -logFile "$log_file" \\
        -bot -botSeed "$seed" -address "$address" -port "$port" </dev/null &
    echo "$! $i" >>"$pid_file"
    echo "Started bot $i (process $!, seed $seed)."

    if ((i < last_bot)); then
        # A signal interrupts wait, but would let a sleep in the foreground finish first.
        sleep "$stagger_seconds" &
        wait "$!" || true
    fi
done

# The signal ends this wait too, while the bots still run.
if [[ $is_stopping == false ]] && wait; then
    echo "Every bot this launcher started has exited."
fi
`;

export const botOptions = {
  count: { type: 'int', min: 1, max: 1000, required: true, default: '' },
  address: { type: 'string', default: '127.0.0.1' },
  port: { type: 'int', min: 1, max: 65535, default: 7770 },
  seedBase: { type: 'int', min: 0, max: 1000000, default: 0 },
  staggerMilliseconds: { type: 'int', min: 0, max: 60000, default: 500 },
  connectTimeoutSeconds: { type: 'int', min: 1, max: 3600, default: 60 },
  buildFolder: { type: 'string', default: 'Build/LinuxBotClient' },
  append: { type: 'flag' },
  cores: { type: 'string', default: '' },
};

// Starts the bots on the host. Returns 0 once every expected bot is connected, 1 otherwise.
export async function startBots(host, { count, address, port, seedBase, staggerMilliseconds, connectTimeoutSeconds, buildFolder, append, cores }) {
  header(`load test -- start ${count} bots against ${address}:${port}`);

  const running = getRunningPlayerIds(host, readProcessIdFile(botPidFile), botExecutableName);
  if (running.length > 0 && !append) {
    say('red', `FAIL  ${running.length} bots from the last start still run. Stop them first: npm run load-test:stop`);
    return 1;
  }

  const executable = resolvePlayerExecutable(resolveProjectPath(buildFolder), botExecutableName);
  mkdirSync(logFolder, { recursive: true });

  // The connected count covers every bot in bots.pid, so an appended start waits for the ones already connected too.
  let firstBot = 1;
  let expected = count;
  if (append) {
    const before = getBotStatus(host);
    firstBot = before.started + 1;
    expected = before.connected + count;
  } else {
    for (const name of readdirSync(logFolder).filter((file) => /^bot-.*\.log$/.test(file) || file === 'bots-launcher.log')) {
      rmSync(join(logFolder, name), { force: true });
    }
    rmSync(botPidFile, { force: true });
  }

  const command = [
    'bash',
    writeHostScript(host, botLauncherName, launcherScript),
    host.path(executable),
    host.path(logFolder),
    host.path(botPidFile),
    `${count}`,
    address,
    `${port}`,
    `${seedBase}`,
    `${staggerMilliseconds}`,
    `${firstBot}`,
  ];
  host.start(addCpuAffinity(host, cores, command));

  // Every bot gets the timeout from its own start, so the deadline grows with the stagger.
  const deadline = Date.now() + staggerMilliseconds * (count - 1) + connectTimeoutSeconds * 1000;
  let status = getBotStatus(host);
  while (status.connected < expected && Date.now() < deadline) {
    await sleep(pollSeconds * 1000);
    status = getBotStatus(host);
    say('', `      ${status.connected} of ${expected} bots connected (${status.started} started, ${status.running} running)`);
  }

  if (status.connected >= expected) {
    say('green', `OK    ${status.connected} of ${expected} bots connected. Logs: ${logFolder}`);
    return 0;
  }

  say('red', `FAIL  ${status.connected} of ${expected} bots connected. Read the bot logs in ${logFolder}.`);
  return 1;
}

runWhenMain(import.meta.url, (argv) => {
  const options = parseOptions(argv, { ...botOptions, ...hostOptions });
  return startBots(resolveHost(options), options);
});
