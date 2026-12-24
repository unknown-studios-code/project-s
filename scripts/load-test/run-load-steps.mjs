// Runs the M0 load steps on the Linux host: starts the dedicated server, adds bots up to each step, lets them settle,
// holds the step, and stops at the first step that fails.
//
//   npm run load-test:steps
//   npm run load-test:steps -- --steps 50,100,150,200 --settle-minutes 2 --step-minutes 10
//   npm run load-test:steps -- --server-cores 0-3 --bot-cores 4-11 --netem-delay-milliseconds 75
//   npm run load-test:steps -- --steps 150 --settle-minutes 10 --step-minutes 50
//   npm run load-test:steps -- --server-build-folder Build/LinuxServerArm64
//
// scripts/load-test/README.md is the run guide: build LinuxServer and LinuxBotClient and start Alloy first. A step
// fails when more than 5% of its bots are not connected, when the server stops, or when less than 10% of the host's
// memory is available, and does not start when its new bots would leave less than that. Each step prints its windows in UTC, to read the Grafana dashboard over, and what this script
// reads itself from the server's /metrics and from /proc. --server-cores and --bot-cores pin the server and the bots
// to CPU lists of the host (taskset -c). --netem-delay-milliseconds delays every packet on the host's loopback as
// root, so the round trip between bots and server grows by twice the value. The bots, the server and the delay are
// removed at the end, Ctrl+C included; the output is kept in Logs/load-test/load-steps.log. --server-build-folder
// picks the server build: on an Apple silicon Mac, Build/LinuxServerArm64 runs the server natively.
// Exits 0 when every step passes, 1 when a step fails or the run cannot start.
import { spawnSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { cpus, release, totalmem, type } from 'node:os';
import { join } from 'node:path';
import {
  botExecutableName,
  botPidFile,
  getBotStatus,
  getRunningPlayerIds,
  header,
  hostOptions,
  isArm64Player,
  logFolder,
  parseOptions,
  projectRoot,
  readProcessIdFile,
  resolveHost,
  resolvePlayerExecutable,
  resolveProjectPath,
  runWhenMain,
  say,
  serverExecutableName,
  serverLogFile,
  serverPidFile,
  sleep,
  startTranscript,
  stopTranscript,
  testCpuList,
  writeHostScript,
} from './_lib.mjs';
import { startBots } from './start-bots.mjs';
import { startServer } from './start-server.mjs';
import { stopBots } from './stop-bots.mjs';
import { stopServer } from './stop-server.mjs';

// The server's longest-tick gauge covers a 5-second window (Metrics.MaxWindowSeconds), so a sample every 5 seconds
// reads most windows.
const pollSeconds = 5;
const progressSeconds = 60;
const metricsTimeoutSeconds = 60;
const maximumLostRatio = 0.05;
const minimumAvailableMemoryRatio = 0.1;
const interruptedFailure = 'stopped by Ctrl+C.';
// What a bot is taken to use before any runs to measure: the least one has used, emulated on an Apple silicon Mac.
const assumedBotKib = 185 * 1024;
// netem holds 1000 delayed packets by default and drops the rest. 200 bots and the server exchange about 12,000
// packets a second over lo, about 900 of them in flight at 75 ms, so the queue gets room for bursts.
const netemPacketLimit = 100000;
const transcriptFile = join(logFolder, 'load-steps.log');

// Runs inside the Linux host. Prints one load-test sample as "name value" lines, the Prometheus text format the
// server's own metrics use: the time, the host's memory, the server's resident memory while the server runs, then the
// server's /metrics. A part that cannot be read is left out and the caller decides what its absence means, so the
// script does not stop at the first error.
//   read-load-sample.sh <metrics port> <server process ID> <server executable name>
const sampleScript = `#!/usr/bin/env bash
set -uo pipefail

metrics_port=$1
server_pid=$2
server_name=$3

echo "load_test_time_seconds $(date +%s.%N)"

awk '$1 == "MemTotal:" { print "load_test_host_memory_total_kibibytes", $2 }
     $1 == "MemAvailable:" { print "load_test_host_memory_available_kibibytes", $2 }' /proc/meminfo

# The command line check keeps a reused process ID from being read as the server.
if process=$(ps -o rss=,args= -p "$server_pid") && [[ $process == *"/$server_name.x86_64"* || $process == *"/$server_name.arm64"* ]]; then
    read -r resident _ <<<"$process"
    echo "load_test_server_resident_kibibytes $resident"
fi

curl --silent --fail --max-time 4 "http://127.0.0.1:$metrics_port/metrics"
`;

const runOptions = {
  // A text list, such as 50,100,150,200.
  steps: { type: 'string', default: '50,100,150,200' },
  settleMinutes: { type: 'number', min: 0, max: 1440, default: 2 },
  stepMinutes: { type: 'number', min: 0.1, max: 1440, default: 10 },
  serverCores: { type: 'string', default: '' },
  botCores: { type: 'string', default: '' },
  netemDelayMilliseconds: { type: 'int', min: 0, max: 5000, default: 0 },
  configPath: { type: 'string', default: '' },
  serverBuildFolder: { type: 'string', default: 'Build/LinuxServer' },
  metricsPort: { type: 'int', min: 1, max: 65535, default: 9464 },
};

// The bot counts in --steps: whole numbers from 1 to 1000, each above the one before.
function parseStepList(text) {
  const counts = text.split(/[,\s]+/).filter(Boolean);
  let previous = 0;
  for (const count of counts) {
    if (!/^\d{1,4}$/.test(count) || Number(count) > 1000 || Number(count) <= previous) {
      throw new Error(`--steps takes bot counts from 1 to 1000, each above the one before, such as 50,100,150,200 (got '${text}').`);
    }
    previous = Number(count);
  }
  if (counts.length === 0) {
    throw new Error('--steps needs at least one bot count, such as 50,100,150,200.');
  }
  return counts.map(Number);
}

// A number with fixed decimals, or n/a when it could not be measured.
function formatNumber(value, decimals = 1) {
  return value === null || value === undefined || !Number.isFinite(value) ? 'n/a' : value.toFixed(decimals);
}

// A Unix time in seconds as UTC, the form Grafana's absolute time range takes with the dashboard set to UTC.
function formatUtcTime(unixSeconds) {
  if (unixSeconds === null || unixSeconds === undefined) {
    return 'n/a';
  }
  return `${new Date(Math.round(unixSeconds * 1000)).toISOString().slice(0, 19).replace('T', ' ')} UTC`;
}

function average(values) {
  return values.length > 0 ? values.reduce((sum, value) => sum + value, 0) / values.length : null;
}

// Prints rows of objects as a table with a column per key, each as wide as its widest cell.
function formatTable(rows) {
  const keys = Object.keys(rows[0]);
  const widths = keys.map((key) => Math.max(key.length, ...rows.map((row) => String(row[key]).length)));
  const line = (cells) => cells.map((cell, index) => String(cell).padEnd(widths[index])).join(' ');
  return [line(keys), line(widths.map((width) => '-'.repeat(width))), ...rows.map((row) => line(keys.map((key) => row[key])))].join('\n');
}

class LoadSteps {
  constructor(host, options) {
    this.host = host;
    this.options = options;
    this.steps = parseStepList(options.steps);
    this.configuredTickRate = null;
    this.serverStarted = false;
    this.botsStarted = false;
    this.delayAdded = false;
    this.baselineUsedKib = null;
    this.interrupted = false;
    this.cleaning = null;
  }

  // One sample: the time, memory and server metrics from the sample script, each metric summed over its labels, and
  // the connected bots. A value that could not be read is null: no server memory means the server no longer runs, no
  // ticks means its metrics endpoint did not answer.
  readSample() {
    const [serverId = 0] = readProcessIdFile(serverPidFile);
    const { stdout } = this.host.exec(['bash', this.samplePath, `${this.options.metricsPort}`, `${serverId}`, serverExecutableName]);

    const values = new Map();
    for (const line of stdout.split(/\r?\n/)) {
      const match = /^([A-Za-z_:][A-Za-z0-9_:]*)(\{[^}]*\})?\s+(\S+)$/.exec(line.trim());
      const number = match ? Number(match[3]) : NaN;
      if (match && !Number.isNaN(number)) {
        values.set(match[1], number + (values.get(match[1]) ?? 0));
      }
    }

    const value = (name) => values.get(name) ?? null;
    const hasMetrics = values.has('project_s_ticks_total');
    return {
      time: value('load_test_time_seconds'),
      hostTotalKib: value('load_test_host_memory_total_kibibytes'),
      hostAvailableKib: value('load_test_host_memory_available_kibibytes'),
      serverResidentKib: value('load_test_server_resident_kibibytes'),
      players: value('project_s_players'),
      ticks: value('project_s_ticks_total'),
      tickRateHertz: value('project_s_tick_rate_configured_hertz'),
      tickSecondsSum: value('project_s_tick_duration_seconds_sum'),
      tickSecondsMax: value('project_s_tick_duration_seconds_max'),
      rejections: hasMetrics ? (value('project_s_request_rejections_total') ?? 0) : null,
      sentBytes: value('project_s_network_sent_bytes_total'),
      receivedBytes: value('project_s_network_received_bytes_total'),
      botsConnected: getBotStatus(this.host).connected,
    };
  }

  // The share of the host's memory still available, or null when /proc/meminfo could not be read.
  static availableMemoryRatio(sample) {
    return sample.hostTotalKib && sample.hostAvailableKib !== null ? sample.hostAvailableKib / sample.hostTotalKib : null;
  }

  // The host memory in use, or null when /proc/meminfo could not be read.
  static usedMemoryKib(sample) {
    return sample.hostTotalKib && sample.hostAvailableKib !== null ? sample.hostTotalKib - sample.hostAvailableKib : null;
  }

  // Why adding count bots would leave less than 10% of the host's memory available, or '' when they fit. Each new bot is
  // taken to use what the running bots use on average (the memory in use now, less what was in use before the first bot,
  // over the connected bots), or assumedBotKib when none runs yet. Checking before the bots start keeps the host's
  // out-of-memory killer from stopping the server, which it picks first as the largest process.
  memoryShortfall(count) {
    const sample = this.readSample();
    const used = LoadSteps.usedMemoryKib(sample);
    if (used === null || this.baselineUsedKib === null) {
      return '';
    }

    const perBotKib = sample.botsConnected > 0 ? Math.max(0, used - this.baselineUsedKib) / sample.botsConnected : assumedBotKib;
    const availableAfter = (sample.hostAvailableKib - count * perBotKib) / sample.hostTotalKib;
    if (availableAfter >= minimumAvailableMemoryRatio) {
      return '';
    }
    return (
      `${count} more bots at about ${formatNumber(perBotKib / 1024, 0)} MB each would leave ` +
      `${formatNumber(Math.max(0, 100 * availableAfter), 0)}% of the host's memory available, under 10%: ` +
      'this host cannot run the step, so the cap it measures is the last step that held, if any.'
    );
  }

  // Real ticks per second between two samples with metrics.
  static tickRate(from, to) {
    return (to.ticks - from.ticks) / (to.time - from.time);
  }

  // Why the step fails at this sample, or '' while it holds.
  stepFailure(sample, target) {
    if (this.interrupted) {
      return interruptedFailure;
    }
    if (sample.time === null) {
      return `${this.host.label} did not answer: the host returned no sample.`;
    }
    if (sample.serverResidentKib === null) {
      return `the server no longer runs. Read ${serverLogFile}.`;
    }

    const available = LoadSteps.availableMemoryRatio(sample);
    if (available !== null && available < minimumAvailableMemoryRatio) {
      return `only ${formatNumber(100 * available)}% of the host's memory is available, under 10%.`;
    }

    const lost = target - sample.botsConnected;
    if (lost > target * maximumLostRatio) {
      return `${lost} of ${target} bots are not connected, more than 5%. Read the bot logs in ${logFolder}.`;
    }
    return '';
  }

  // Samples every pollSeconds for seconds, the first sample at once, adding each to samples and printing progress
  // every minute. Returns why the step failed, or '' when it held.
  async watchStep(target, seconds, samples) {
    const start = Date.now();
    let nextProgress = 0;
    let previous = null;
    for (;;) {
      const sample = this.readSample();
      samples.push(sample);
      const failure = this.stepFailure(sample, target);
      if (failure) {
        return failure;
      }

      const elapsed = (Date.now() - start) / 1000;
      if (elapsed >= nextProgress) {
        const tickRate = previous && sample.ticks !== null ? LoadSteps.tickRate(previous, sample) : null;
        const available = LoadSteps.availableMemoryRatio(sample);
        say(
          '',
          `      ${formatUtcTime(sample.time)}  ${sample.botsConnected} of ${target} bots connected, ${formatNumber(sample.players, 0)} players, ` +
            `${formatNumber(tickRate)} ticks/s, ${formatNumber(available === null ? null : 100 * available, 0)}% memory available`
        );
        nextProgress += progressSeconds;
      }

      if (sample.ticks !== null) {
        previous = sample;
      }

      const remaining = seconds - (Date.now() - start) / 1000;
      if (remaining <= 0 || this.interrupted) {
        return '';
      }
      await sleep(1000 * Math.min(pollSeconds, remaining));
    }
  }

  // Prints the step's windows and numbers and returns its row of the results table. The steady numbers come from the
  // hold's samples with metrics: rates from the counter deltas between its first and last sample, the tick rate
  // minimum over each 5-second interval, the longest tick from the sampled windows.
  measureStep(number, target, startTime, stepSamples, holdSamples, failure) {
    const last = stepSamples[stepSamples.length - 1];
    const hold = holdSamples.filter((sample) => sample.ticks !== null && sample.time !== null);
    let players = null;
    let tickRateMin = null;
    let tickRateAverage = null;
    let tickAverage = null;
    let tickMax = null;
    let rejections = null;
    let sent = null;
    let received = null;
    if (hold.length >= 2) {
      const first = hold[0];
      const end = hold[hold.length - 1];
      const seconds = end.time - first.time;
      const ticks = end.ticks - first.ticks;
      players = average(hold.map((sample) => sample.players ?? 0));
      tickRateMin = Math.min(...hold.slice(1).map((sample, index) => LoadSteps.tickRate(hold[index], sample)));
      tickRateAverage = ticks / seconds;
      tickAverage = ticks > 0 ? (1000 * (end.tickSecondsSum - first.tickSecondsSum)) / ticks : null;
      tickMax = 1000 * Math.max(...hold.map((sample) => sample.tickSecondsMax ?? 0));
      rejections = end.rejections - first.rejections;
      if (players > 0) {
        sent = (end.sentBytes - first.sentBytes) / seconds / players;
        received = (end.receivedBytes - first.receivedBytes) / seconds / players;
      }
    }

    const resident = holdSamples.filter((sample) => sample.serverResidentKib !== null);
    const residentStart = resident.length > 0 ? resident[0].serverResidentKib / 1024 : null;
    const residentEnd = resident.length > 0 ? resident[resident.length - 1].serverResidentKib / 1024 : null;
    const growth = residentStart > 0 ? (100 * (residentEnd - residentStart)) / residentStart : null;

    const availableRatios = stepSamples.map(LoadSteps.availableMemoryRatio).filter((ratio) => ratio !== null);
    const availableMin = availableRatios.length > 0 ? 100 * Math.min(...availableRatios) : null;
    const hostUsed = last.hostTotalKib ? (last.hostTotalKib - last.hostAvailableKib) / 1024 : null;
    const configured = last.tickRateHertz ?? this.configuredTickRate;
    const halfInterval = configured ? 500 / configured : null;
    const holdStart = holdSamples.length > 0 ? formatUtcTime(holdSamples[0].time) : 'not reached';
    const holdEnd = holdSamples.length > 0 ? formatUtcTime(holdSamples[holdSamples.length - 1].time) : 'not reached';
    const lost = target - last.botsConnected;

    say('', `      step window    ${formatUtcTime(startTime)} to ${formatUtcTime(last.time)}, from the first bot added`);
    say('', `      hold window    ${holdStart} to ${holdEnd}, the steady part to read the dashboard over`);
    say('', `      bots           ${last.botsConnected} of ${target} connected, ${lost} lost; ${formatNumber(last.players, 0)} players on the server`);
    say('', `      tick rate      min ${formatNumber(tickRateMin)} / avg ${formatNumber(tickRateAverage)} per second (configured ${formatNumber(configured, 0)})`);
    say('', `      tick duration  avg ${formatNumber(tickAverage, 2)} / max ${formatNumber(tickMax, 2)} ms (half the tick interval is ${formatNumber(halfInterval, 2)} ms)`);
    say('', `      rejections     ${formatNumber(rejections, 0)} in the hold, ${formatNumber(last.rejections, 0)} since the server started`);
    say('', `      bandwidth      ${formatNumber(sent, 0)} B/s sent, ${formatNumber(received, 0)} B/s received per player`);
    say(
      '',
      `      server memory  ${formatNumber(residentStart, 0)} MB resident at the hold start, ${formatNumber(residentEnd, 0)} MB at its end (${formatNumber(growth)}% change)`
    );
    say('', `      host memory    ${formatNumber(hostUsed, 0)} MB used at the end, ${formatNumber(availableMin, 0)}% available at the lowest`);
    if (failure) {
      say('red', `FAIL  step ${number} (${target} bots): ${failure}`);
    } else {
      say('green', `OK    step ${number} held ${target} bots.`);
    }

    return {
      Bots: target,
      Lost: lost,
      Players: formatNumber(players, 0),
      'Tick/s min': formatNumber(tickRateMin),
      'Tick/s avg': formatNumber(tickRateAverage),
      'Tick ms avg': formatNumber(tickAverage, 2),
      'Tick ms max': formatNumber(tickMax, 2),
      Rejections: formatNumber(rejections, 0),
      'Sent B/s/player': formatNumber(sent, 0),
      'Recv B/s/player': formatNumber(received, 0),
      'Server MB': formatNumber(residentEnd, 0),
      'Host used MB': formatNumber(hostUsed, 0),
      'Hold start': holdStart,
      'Hold end': holdEnd,
      Result: failure ? 'FAIL' : 'OK',
    };
  }

  // Runs tc on the host as root (wsl --user root or docker exec --user root, so no password is asked; sudo -n on
  // Linux), printing the command first.
  loopbackQdisc(args) {
    say('', `      ${this.host.shown(['tc', ...args], { root: true })}`);
    const answer = this.host.exec(['tc', ...args], { root: true });
    return { succeeded: answer.status === 0, answer: `${answer.stdout}${answer.stderr}`.trim() };
  }

  // True when a command is on the host's PATH.
  hasCommand(name) {
    return this.host.exec(['sh', '-c', `command -v ${name}`]).status === 0;
  }

  // Prints what the results record about the run: commit, machine, host, core assignment, latency and steps.
  writeRunRecord(sample) {
    const { options } = this;
    const git = (args) => spawnSync('git', ['-C', projectRoot, ...args], { encoding: 'utf8' }).stdout ?? '';
    const commit = git(['rev-parse', 'HEAD']).trim();
    const changed = git(['status', '--porcelain']).trim() !== '';
    const processors = cpus();
    const hostCpus = this.host.exec(['nproc']).stdout.trim();
    const latency =
      options.netemDelayMilliseconds > 0
        ? `netem delays every packet on lo by ${options.netemDelayMilliseconds} ms: ${2 * options.netemDelayMilliseconds} ms round trip`
        : 'none added by this script (a release server build has no FishNet latency simulator)';

    header('load test -- run record');
    say('', `      commit         ${commit}${changed ? ', with uncommitted changes' : ''}`);
    say('', `      machine        ${processors[0]?.model.trim() ?? 'unknown'}, ${processors.length} threads, ${formatNumber(totalmem() / 1024 ** 3)} GB; ${type()} ${release()}`);
    say('', `      host           ${this.host.description}: ${hostCpus} CPUs, ${formatNumber(sample.hostTotalKib / 1024, 0)} MB`);
    say('', `      server cores   ${options.serverCores || 'not pinned'}`);
    say('', `      bot cores      ${options.botCores || 'not pinned'}`);
    say('', `      latency        ${latency}`);
    say('', `      steps          ${this.steps.join(', ')} bots; settle ${options.settleMinutes} min, hold ${options.stepMinutes} min each`);
    if (this.host.kind === 'docker' && process.arch === 'arm64') {
      const executable = resolvePlayerExecutable(resolveProjectPath(options.serverBuildFolder), serverExecutableName);
      if (isArm64Player(executable)) {
        say('yellow', 'NOTE  the arm64 server runs natively and the x86_64 bots emulated on this Mac: label the numbers as local arm64 estimates.');
      } else {
        say('yellow', 'WARN  the x86_64 server runs emulated on this arm64 Mac: build LinuxServerArm64 and pass --server-build-folder Build/LinuxServerArm64 for numbers.');
      }
    }
  }

  // Checks that nothing from an earlier run is left and that the host has what the run needs. Returns the reason the
  // run cannot start, or ''.
  runPrerequisite() {
    const { host, options } = this;
    const server = getRunningPlayerIds(host, readProcessIdFile(serverPidFile), serverExecutableName);
    const bots = getRunningPlayerIds(host, readProcessIdFile(botPidFile), botExecutableName);
    if (server.length > 0 || bots.length > 0) {
      return 'a server or bots from an earlier run still run. Stop them first: npm run load-test:stop';
    }

    for (const cpuList of [options.serverCores, options.botCores].filter(Boolean)) {
      const problem = testCpuList(host, cpuList);
      if (problem) {
        return problem;
      }
    }

    if (!this.hasCommand('curl')) {
      return `curl is not installed in ${host.label}, and the script reads the server's metrics with it: sudo apt-get install curl`;
    }

    const hasTc = this.hasCommand('tc');
    if (options.netemDelayMilliseconds > 0 && !hasTc) {
      return `tc is not installed in ${host.label}, and --netem-delay-milliseconds needs it: sudo apt-get install iproute2`;
    }

    if (hasTc && options.netemDelayMilliseconds === 0 && host.exec(['tc', 'qdisc', 'show', 'dev', 'lo']).stdout.includes('netem')) {
      return `lo still has a netem delay from an earlier run. Remove it first: ${host.shown(['tc', 'qdisc', 'del', 'dev', 'lo', 'root'], { root: true })}`;
    }
    return '';
  }

  // The run itself, from the checks to the results table. Returns the exit code.
  async run() {
    const { options } = this;
    header(`load test -- steps of ${this.steps.join(', ')} bots`);

    const problem = this.runPrerequisite();
    if (problem) {
      say('red', `FAIL  ${problem}`);
      return 1;
    }

    this.writeRunRecord(this.readSample());

    if (options.netemDelayMilliseconds > 0) {
      header(`load test -- delay the loopback by ${options.netemDelayMilliseconds} ms`);
      const delay = this.loopbackQdisc(['qdisc', 'replace', 'dev', 'lo', 'root', 'netem', 'delay', `${options.netemDelayMilliseconds}ms`, 'limit', `${netemPacketLimit}`]);
      if (!delay.succeeded) {
        say('red', `FAIL  tc refused the delay: ${delay.answer}`);
        say('', '      "Specified qdisc kind is unknown" means the host kernel has no netem: use a development server build');
        say('', '      instead (scripts/load-test/README.md, Latency).');
        return 1;
      }
      this.delayAdded = true;
      say('green', `OK    every packet on lo waits ${options.netemDelayMilliseconds} ms.`);
    }

    this.serverStarted = true;
    if ((await startServer(this.host, { buildFolder: options.serverBuildFolder, configPath: options.configPath, cores: options.serverCores })) !== 0) {
      return 1;
    }

    const deadline = Date.now() + metricsTimeoutSeconds * 1000;
    let sample;
    do {
      await sleep(1000);
      sample = this.readSample();
    } while (sample.ticks === null && sample.serverResidentKib !== null && Date.now() < deadline);

    if (sample.ticks === null) {
      say(
        'red',
        `FAIL  the server's metrics did not answer on 127.0.0.1:${options.metricsPort} within ${metricsTimeoutSeconds} s. ` +
          `Check Metrics.IsEnabled and Metrics.Port in its ServerConfig.json, and ${serverLogFile}.`
      );
      return 1;
    }
    this.configuredTickRate = sample.tickRateHertz;
    this.baselineUsedKib = LoadSteps.usedMemoryKib(sample);
    say('green', `OK    the server publishes its metrics; its configured tick rate is ${formatNumber(sample.tickRateHertz, 0)} per second.`);

    const records = [];
    let failure = '';
    let unstartedStep = null;
    for (let index = 0; index < this.steps.length && !failure; index++) {
      const target = this.steps[index];
      header(`load test -- step ${index + 1} of ${this.steps.length}: ${target} bots`);
      const startTime = Date.now() / 1000;

      // Bots lost in an earlier step are replaced, so each step starts with its full count.
      this.botsStarted = true;
      const toAdd = target - getBotStatus(this.host).connected;
      failure = toAdd > 0 ? this.memoryShortfall(toAdd) : '';
      if (this.interrupted) {
        // The clean-up is under way and has stopped the bots, so none may start any more.
        failure = interruptedFailure;
      }
      if (failure) {
        say('red', `FAIL  step ${index + 1} (${target} bots) did not start: ${failure}`);
        unstartedStep = { number: index + 1, bots: target };
        break;
      }
      if (toAdd > 0) {
        await startBots(this.host, {
          count: toAdd,
          address: '127.0.0.1',
          port: 7770,
          seedBase: 0,
          staggerMilliseconds: 500,
          connectTimeoutSeconds: 60,
          buildFolder: 'Build/LinuxBotClient',
          append: index > 0,
          cores: options.botCores,
        });
      }

      const stepSamples = [];
      const holdSamples = [];
      say('', `      settling for ${options.settleMinutes} min`);
      failure = await this.watchStep(target, options.settleMinutes * 60, stepSamples);
      if (!failure) {
        say('', `      holding for ${options.stepMinutes} min`);
        failure = await this.watchStep(target, options.stepMinutes * 60, holdSamples);
        stepSamples.push(...holdSamples);
      }

      records.push(this.measureStep(index + 1, target, startTime, stepSamples, holdSamples, failure));
    }

    header('load test -- results');
    if (records.length > 0) {
      say('', formatTable(records));
    }
    if (failure) {
      const stopped = unstartedStep ?? { number: records.length, bots: records[records.length - 1].Bots };
      say('red', `FAIL  stopped at step ${stopped.number} of ${this.steps.length}, ${stopped.bots} bots: ${failure}`);
      return 1;
    }

    say('green', `OK    every step held, up to ${this.steps[this.steps.length - 1]} bots.`);
    return 0;
  }

  // Stops what the run started and removes the delay. Runs once, at the end or on Ctrl+C; both wait for the same run.
  cleanUp() {
    this.cleaning ??= this.removeWhatRunStarted();
    return this.cleaning;
  }

  async removeWhatRunStarted() {
    if (this.botsStarted) {
      await stopBots(this.host).catch((error) => say('yellow', `WARN  the bots may still run (${error.message}): npm run load-test:stop`));
    }
    if (this.serverStarted) {
      await stopServer(this.host).catch((error) => say('yellow', `WARN  the server may still run (${error.message}): npm run load-test:stop`));
    }
    if (this.delayAdded) {
      header('load test -- remove the loopback delay');
      const removal = this.loopbackQdisc(['qdisc', 'del', 'dev', 'lo', 'root']);
      if (removal.succeeded) {
        say('green', 'OK    lo has no delay.');
      } else {
        say('yellow', `WARN  lo may still delay every packet (${removal.answer}): run the command above by hand.`);
      }
    }

    say('', `      This output is in ${transcriptFile}.`);
    stopTranscript();
  }
}

runWhenMain(import.meta.url, async (argv) => {
  const options = parseOptions(argv, { ...runOptions, ...hostOptions });
  parseStepList(options.steps);
  const host = resolveHost(options);

  mkdirSync(logFolder, { recursive: true });
  startTranscript(transcriptFile);
  const run = new LoadSteps(host, options);
  run.samplePath = writeHostScript(host, 'read-load-sample.sh', sampleScript);

  process.once('SIGINT', () => {
    say('yellow', 'WARN  stopped by Ctrl+C; cleaning up.');
    run.interrupted = true;
    run.cleanUp().finally(() => process.exit(130));
  });

  try {
    return await run.run();
  } catch (error) {
    say('red', `FAIL  ${error.message}`);
    return 1;
  } finally {
    await run.cleanUp();
  }
});
