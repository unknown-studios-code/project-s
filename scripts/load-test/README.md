# Load tests

These scripts run the M0 bot load tests (`.claude/rules/unity-testing.md` Rule 14) on a developer machine: the Linux dedicated server and up to 200 headless bot clients under WSL2, at 150 ms of latency, for load steps and a 60-minute run. Grafana Alloy sends the server, process and host metrics to Grafana Cloud (`ops/grafana/README.md`), and the step script reads what it needs for its stop rules from the server's own `/metrics` and from `/proc`. They run by hand, never in the pull request checks.

| Command                                                      | What it does                                                                            |
| :----------------------------------------------------------- | :-------------------------------------------------------------------------------------- |
| `npm run load-test:steps`                                    | Runs the load steps: server, bots per step, settle, hold, stop at the first failed step |
| `npm run load-test:server`                                   | Starts the server in the background (`-Cores` pins it)                                  |
| `npm run load-test:bots -- -Count <n>`                       | Starts n bots (`-Append` adds them to the bots already running, `-Cores` pins them)     |
| `pwsh -NoProfile -File scripts/load-test/get-bot-status.ps1` | Counts the bots still connected                                                         |
| `npm run load-test:stop`                                     | Stops the bots, then the server                                                         |
| `npm run ops:alloy`                                          | Runs Alloy in the foreground                                                            |

Everything writes to `Logs/load-test/`: `server.log`, `bot-001.log` and on, `bots-launcher.log`, and `load-steps.log`, the step script's whole output.

## Prerequisites

Once per machine.

1. **Ubuntu under WSL2.** `wsl --install -d Ubuntu`. The scripts use the distribution named `Ubuntu`, or the one `PROJECT_S_WSL_DISTRIBUTION` or `-Distribution` names, never the WSL default, which Docker Desktop may have taken. Inside it: `sudo apt-get update && sudo apt-get install -y curl iproute2` (`curl` reads the server's metrics, `tc` adds the latency).
2. **WSL2 limits.** Set the memory and processors the Linux VM may use in `%UserProfile%\.wslconfig`, leaving some for Windows, then `wsl --shutdown` so they apply. For example, on a 20-thread machine with 32 GB:

   ```ini
   [wsl2]
   memory=24GB
   processors=16
   ```

   Check them with `wsl -d Ubuntu --exec nproc` and `wsl -d Ubuntu --exec free -m`, and record them with the results.

3. **Unity modules.** In Unity Hub, add **Linux Build Support (Mono)** and **Linux Dedicated Server Build Support** to the project's Editor version.
4. **Grafana.** Set up Grafana Cloud, the environment variables, Alloy inside the distribution and the dashboard as `ops/grafana/README.md` says.

## Latency

The GDD's combat target is 150 ms of round trip, but a release server build simulates none: FishNet compiles its latency simulator only under `UNITY_EDITOR || DEVELOPMENT_BUILD`, so `Network.LatencySimulation` in `ServerConfig.json` does nothing there. Pick one of these and use the same for every run:

- **netem on the loopback (recommended).** `-NetemDelayMilliseconds 75` delays every packet on the distribution's `lo` by 75 ms. Bots and server talk over `lo`, so each packet waits once and the round trip grows by 150 ms; Alloy's scrapes wait too, which does them no harm. The server stays a release build, so its CPU numbers are the real ones. The script runs `tc` as root through `wsl --user root` (no sudo password), prints each command, raises netem's packet queue so 200 bots do not overflow it, and removes the delay at the end. If the script was killed before that, remove it by hand: `wsl -d Ubuntu --user root --exec tc qdisc del dev lo root`. The script refuses to start while `lo` still has a delay it did not ask for. If `tc` answers `Specified qdisc kind is unknown`, the WSL kernel has no netem: use the other option.
- **A development server build.** Tick **Development Build** in the `LinuxServer` build profile, and FishNet's simulator applies `Network.LatencySimulation` (150 ms, `IsEnabled` true). Development builds run extra checks, so the server's CPU and memory come out higher than a release build's: say so next to the results.

Never both at once: the delays add up.

## Core assignment

`-ServerCores` and `-BotCores` pin the server and the bots to CPU lists of the distribution (`taskset -c`, CPUs `0` to `nproc - 1`), so the bots cannot take the server's cores. Give the server the cores it should be measured on, for example as many as the planned VPS has, and the bots the rest: with 16 processors, `-ServerCores 0-3 -BotCores 4-15`. The pinning works inside the VM only; Windows still schedules the VM's processors on any physical core, so close heavy Windows programs during a run. The script checks both lists before it starts anything.

## Running

In this order, on one commit.

1. **Builds.** Build the `LinuxServer` profile into `Build/LinuxServer/` and the `LinuxBotClient` profile into `Build/LinuxBotClient/`, both release builds of the same commit with nothing uncommitted, and `Metrics.IsEnabled` true in `ServerConfig.json`. The step script prints the commit it runs from; it must be the one built.
2. **Alloy.** `npm run ops:alloy` in a second terminal, left running for every run.
3. **Smoke check.** `npm run load-test:server`, then `npm run load-test:bots -- -Count 2`. In Grafana **Explore**, `namedprocess_namegroup_num_procs{groupname=~"project-s-server|project-s-bot"}` returns one series per group (1 and 2), and every dashboard panel shows data. Then `npm run load-test:stop`.
4. **Steps.**

   ```powershell
   npm run load-test:steps -- -ServerCores 0-3 -BotCores 4-15 -NetemDelayMilliseconds 75
   ```

   | Parameter                 | Default          | Meaning                                                           |
   | :------------------------ | :--------------- | :---------------------------------------------------------------- |
   | `-Steps`                  | `50,100,150,200` | Bot counts, each above the one before                             |
   | `-SettleMinutes`          | `2`              | Wait after the step's bots are added, before the hold             |
   | `-StepMinutes`            | `10`             | The hold: the steady part the numbers are read over               |
   | `-ServerCores`            | not pinned       | The server's CPU list                                             |
   | `-BotCores`               | not pinned       | The bots' CPU list                                                |
   | `-NetemDelayMilliseconds` | `0` (none)       | Delay per packet on `lo`; the round trip grows by twice the value |
   | `-ConfigPath`             | the build's copy | Another `ServerConfig.json` for the server                        |
   | `-MetricsPort`            | `9464`           | `Metrics.Port` in the server config                               |
   | `-Distribution`           | `Ubuntu`         | The WSL distribution                                              |

   The script prints the run record (commit, machine, distribution, cores, latency), starts the server and waits for its metrics, then for each step adds bots until the step's count is connected (bots lost in an earlier step are replaced), settles, holds, and prints the step's block. It samples every 5 seconds and stops at the first step where more than 5% of its bots are not connected, the server no longer runs, or less than 10% of the distribution's memory is available, and prints the step and the reason. At the end it prints the results table, stops the bots and the server and removes the latency. It exits 0 when every step held.

5. **Numbers and the instance cap**, below.
6. **The 60-minute run**, below.

## Reading the numbers

Each step's block gives two UTC windows: the step, from the first bot added, and the hold, the steady part. Set the dashboard's time zone to UTC and its time range to the hold window to read and screenshot a step. In **Explore**, an instant query at the hold's end time with `<hold>` set to the hold's length (`10m` by default) gives an average or maximum over the hold; add `host="<name>"` to each selector when the stack has more than one host.

| Results column                   | Where it comes from                                                                                                                                                                             |
| :------------------------------- | :---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Bots                             | The step                                                                                                                                                                                        |
| Server CPU cores (avg / max)     | `avg_over_time(sum(rate(namedprocess_namegroup_cpu_seconds_total{groupname="project-s-server"}[1m]))[<hold>:15s])`, and `max_over_time` of the same                                             |
| Server CPU millicores per player | The average cores × 1000 ÷ the script's `Players`                                                                                                                                               |
| Server resident memory MB        | The script's `Server MB`, resident at the hold's end (the **Process resident memory** panel, `project-s-server`)                                                                                |
| Server memory MB per player      | Server resident memory ÷ `Players`                                                                                                                                                              |
| Host memory used MB              | The script's `Host used MB`, the distribution's total less its available memory (the **Host memory** panel)                                                                                     |
| Sent / Received B/s per player   | The script's `Sent B/s/player` and `Recv B/s/player`, the server's byte counters over the hold ÷ `Players` (the **Server bandwidth per player** panel)                                          |
| Tick rate (min / avg)            | The script's `Tick/s min`, the slowest 5-second interval, and `Tick/s avg`, the tick counter over the hold (the **Tick rate** panel)                                                            |
| Tick ms (avg / max)              | The script's `Tick ms avg`, from the duration counters over the hold. For the maximum use `max_over_time(project_s_tick_duration_seconds_max[<hold>])`: the script's sampling can miss a window |
| Rejections                       | The script's `Rejections` over the hold; should be 0 with bots (the **Request rejections** panel names the request and reason)                                                                  |
| Bots lost                        | The script's `Lost`                                                                                                                                                                             |

Record with the results: the run record the script prints, the `.wslconfig` values, and the latency option used.

## Instance cap

The cap is the highest step where the real tick rate stays at the configured rate (30 per second) and the average tick stays under half the tick interval (16.7 ms); each block prints both next to their limits. State which reached its limit first:

- **The server**, when the tick rate or the tick duration broke while the machine had room.
- **The machine**, when the run stopped on memory, or the **Host CPU** panel sat near the distribution's processor count, or the bots' cores were saturated (**Process CPU**, `project-s-bot`) so bots fell behind or dropped. The cap is then "at least" the last step that held.

## 60-minute run

At the cap, or at the machine's limit, with the same cores and latency as the steps:

```powershell
npm run load-test:steps -- -Steps <cap> -SettleMinutes 10 -StepMinutes 50 -ServerCores 0-3 -BotCores 4-15 -NetemDelayMilliseconds 75
```

The bots play 60 minutes: the settle is minutes 0 to 10 and the hold minutes 10 to 60. The run passes when:

- **No crash**: the step ends OK (the script fails the step when the server stops).
- **No bots lost**: `Lost` is 0. The stop rule allows 5%, so check the number itself.
- **Tick rate at the configured rate for the whole run**: the **Tick rate** panel stays at 30 over the hour, and the script's `Tick/s min` is within a tick of it (a 5-second interval can count one tick more or less).
- **Server memory stable**: the script's `server memory` line gives the resident memory at minute 10 and minute 60; the change is within 10%.

If memory grows, take two Memory Profiler snapshots of a development server build, at minutes 10 and 60, and attach them to a new task. This run also sets the two PLACEHOLDER alert thresholds in `ops/grafana/alerts/` (`ops/grafana/README.md`, Alert rules).

## After the runs

- The pull request holds the results table, a Grafana screenshot of each step's hold and of the 60-minute run, the instance cap with its rule and what reached its limit first, the run record, and the combat feel verdict from the dodge task.
- A performance problem the runs find becomes its own task. If one is fixed before the final run, the pull request gives the numbers before and after.
- Write the results into GDD chapters 16 and 19 through `/update-gdd`, marked as local estimates, with a São Paulo VPS run pending before Early Access.
