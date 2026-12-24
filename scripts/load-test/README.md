# Load tests

These scripts run the M0 bot load tests (`.claude/rules/unity-testing.md` Rule 14) on a developer machine: the Linux dedicated server and up to 200 headless bot clients on a Linux host, at 150 ms of latency, for load steps and a 60-minute run. Grafana Alloy sends the server, process and host metrics to Grafana Cloud (`ops/grafana/README.md`), and the step script reads what it needs for its stop rules from the server's own `/metrics` and from `/proc`. They run by hand, never in the pull request checks. They are Node scripts, so the same commands work on Windows, macOS and Linux. For everyday development, run the server native to your system instead (`npm run dev:server:build`, then `npm run dev:server`); the load tests measure the Linux server production runs.

| Command                                 | What it does                                                                            |
| :-------------------------------------- | :-------------------------------------------------------------------------------------- |
| `npm run load-test:steps`               | Runs the load steps: server, bots per step, settle, hold, stop at the first failed step |
| `npm run load-test:server`              | Starts the server in the background (`--cores` pins it)                                 |
| `npm run load-test:bots -- --count <n>` | Starts n bots (`--append` adds them to the bots already running, `--cores` pins them)   |
| `npm run load-test:status`              | Counts the bots still connected                                                         |
| `npm run load-test:stop`                | Stops the bots, then the server                                                         |
| `npm run ops:alloy`                     | Runs Alloy in the foreground                                                            |

Options are written `--kebab-case`; the PowerShell-style `-PascalCase` names of the earlier scripts are accepted too. Everything writes to `Logs/load-test/`: `server.log`, `bot-001.log` and on, `bots-launcher.log`, and `load-steps.log`, the step script's whole output.

## Linux host

The server and the bots are Linux players, so they run on a Linux host, picked by the operating system. `--host wsl|docker|local` or `PROJECT_S_LOAD_TEST_HOST` picks another.

| Machine | Host                                                                                                        | Use it for                                   |
| :------ | :---------------------------------------------------------------------------------------------------------- | :------------------------------------------- |
| Windows | WSL2, the distribution named `Ubuntu`, or the one `--distribution` or `PROJECT_S_WSL_DISTRIBUTION` names    | The M0 numbers                               |
| Linux   | The machine itself (`--host local`); `tc` runs through `sudo -n`, so run `sudo -v` first when netem is used | The M0 numbers                               |
| macOS   | A Docker container, `project-s-load-test`, or the one `--container` or `PROJECT_S_DOCKER_CONTAINER` names   | Local arm64 estimates, with the arm64 server |

On WSL the scripts never use the WSL default distribution, which Docker Desktop may have taken. On macOS the first command creates the container from `ubuntu:24.04` with `curl`, `iproute2` and `procps`, the repository mounted at `/project-s` and the `NET_ADMIN` capability for `tc`; it then sleeps until stopped, so the players it runs survive between commands. Remove it with `docker rm -f project-s-load-test` to have it created again. The Linux players are x86_64 only (Unity has no arm64 client player), so on an Apple silicon Mac the container is `linux/amd64` and Docker emulates it with Rosetta. The players are IL2CPP builds, which Rosetta runs; a Mono player crashes there at startup, in its JIT. They run slower than they would natively.

On an Apple silicon Mac, measure the server natively instead: build the `LinuxServerArm64` profile (Linux, ARM64 architecture, Dedicated Server) into `Build/LinuxServerArm64/project-s-server.arm64` and pass `--build-folder Build/LinuxServerArm64` to `load-test:server`, or `--server-build-folder Build/LinuxServerArm64` to `load-test:steps`. The scripts then start the server in a second container, `project-s-load-test-server` (`linux/arm64`), that joins the network and the process list of the players' container, so the bots reach it on `127.0.0.1`, netem on `lo` delays both, and Alloy, `ps` and `kill` in the players' container see it. The scripts create it again when the players' container restarts. Only the bots stay emulated, and the step script labels the numbers local arm64 estimates. They differ from an x86_64 VPS more than a Windows or Linux run does, the bots' memory (about 185 to 240 MB each, emulated) sets how many steps fit in Docker Desktop's memory limit, and `taskset` pins virtual CPUs that macOS moves between performance and efficiency cores, so the numbers are noisier.

## Prerequisites

Once per machine.

1. **The Linux host.**
   - **Windows:** `wsl --install -d Ubuntu`, then inside it `sudo apt-get update && sudo apt-get install -y curl iproute2` (`curl` reads the server's metrics, `tc` adds the latency).
   - **Linux:** `sudo apt-get install -y curl iproute2`.
   - **macOS:** Docker Desktop, running. The container installs its own packages.
2. **WSL2 limits** (Windows). Set the memory and processors the Linux VM may use in `%UserProfile%\.wslconfig`, leaving some for Windows, then `wsl --shutdown` so they apply. For example, on a 20-thread machine with 32 GB:

   ```ini
   [wsl2]
   memory=24GB
   processors=16
   ```

   Check them with `wsl -d Ubuntu --exec nproc` and `wsl -d Ubuntu --exec free -m`, and record them with the results. On macOS, Docker Desktop's **Settings > Resources** sets the same limits.

3. **Unity modules.** In Unity Hub, add **Linux Build Support (IL2CPP)** and **Linux Dedicated Server Build Support** to the project's Editor version.
4. **Grafana.** Set up Grafana Cloud, the environment variables, Alloy on the Linux host and the dashboard as `ops/grafana/README.md` says.

## Latency

The GDD's combat target is 150 ms of round trip, but a release server build simulates none: FishNet compiles its latency simulator only under `UNITY_EDITOR || DEVELOPMENT_BUILD`, so `Network.LatencySimulation` in `ServerConfig.json` does nothing there. Pick one of these and use the same for every run:

- **netem on the loopback (recommended).** `--netem-delay-milliseconds 75` delays every packet on the host's `lo` by 75 ms. Bots and server talk over `lo`, so each packet waits once and the round trip grows by 150 ms; Alloy's scrapes wait too, which does them no harm. The server stays a release build, so its CPU numbers are the real ones. The script runs `tc` as root (`wsl --user root` or `docker exec --user root`, so no password is asked; `sudo -n` on Linux), prints each command, raises netem's packet queue so 200 bots do not overflow it, and removes the delay at the end, Ctrl+C included. If the script was killed before that, remove it by hand: `wsl -d Ubuntu --user root --exec tc qdisc del dev lo root`, `docker exec --user root project-s-load-test tc qdisc del dev lo root` or `sudo tc qdisc del dev lo root`. The script refuses to start while `lo` still has a delay it did not ask for. If `tc` answers `Specified qdisc kind is unknown`, the host's kernel has no netem: use the other option.
- **A development server build.** Tick **Development Build** in the `LinuxServer` build profile, and FishNet's simulator applies `Network.LatencySimulation` (150 ms, `IsEnabled` true). Development builds run extra checks, so the server's CPU and memory come out higher than a release build's: say so next to the results.

Never both at once: the delays add up.

## Core assignment

`--server-cores` and `--bot-cores` pin the server and the bots to CPU lists of the host (`taskset -c`, CPUs `0` to `nproc - 1`), so the bots cannot take the server's cores. Give the server the cores it should be measured on, for example as many as the planned VPS has, and the bots the rest: with 16 processors, `--server-cores 0-3 --bot-cores 4-15`. On WSL and Docker the pinning works inside the VM only; the machine still schedules the VM's processors on any physical core, so close heavy programs during a run. The script checks both lists before it starts anything.

## Running

In this order, on one commit.

1. **Builds.** Build the `LinuxServer` profile into `Build/LinuxServer/` (on an Apple silicon Mac, `LinuxServerArm64` into `Build/LinuxServerArm64/`) and the `LinuxBotClient` profile into `Build/LinuxBotClient/`, each with its profile active (built from another active platform, IL2CPP reports no Linux sysroot), both release builds of the same commit with nothing uncommitted, and `Metrics.IsEnabled` true in `ServerConfig.json`. The step script prints the commit it runs from; it must be the one built.
2. **Alloy.** `npm run ops:alloy` in a second terminal, left running for every run.
3. **Smoke check.** `npm run load-test:server`, then `npm run load-test:bots -- --count 2`. In Grafana **Explore**, `namedprocess_namegroup_num_procs{groupname=~"project-s-server|project-s-bot"}` returns one series per group (1 and 2), and every dashboard panel shows data. Then `npm run load-test:stop`.
4. **Steps.**

   ```powershell
   npm run load-test:steps -- --server-cores 0-3 --bot-cores 4-15 --netem-delay-milliseconds 75
   ```

   | Parameter                    | Default               | Meaning                                                            |
   | :--------------------------- | :-------------------- | :----------------------------------------------------------------- |
   | `--steps`                    | `50,100,150,200`      | Bot counts, each above the one before                              |
   | `--settle-minutes`           | `2`                   | Wait after the step's bots are added, before the hold              |
   | `--step-minutes`             | `10`                  | The hold: the steady part the numbers are read over                |
   | `--server-cores`             | not pinned            | The server's CPU list                                              |
   | `--bot-cores`                | not pinned            | The bots' CPU list                                                 |
   | `--netem-delay-milliseconds` | `0` (none)            | Delay per packet on `lo`; the round trip grows by twice the value  |
   | `--server-build-folder`      | `Build/LinuxServer`   | The server build; `Build/LinuxServerArm64` on an Apple silicon Mac |
   | `--config-path`              | the build's copy      | Another `ServerConfig.json` for the server                         |
   | `--metrics-port`             | `9464`                | `Metrics.Port` in the server config                                |
   | `--host`                     | by system             | `wsl`, `docker` or `local` (Linux host)                            |
   | `--distribution`             | `Ubuntu`              | The WSL distribution                                               |
   | `--container`                | `project-s-load-test` | The Docker container                                               |

   The script prints the run record (commit, machine, host, cores, latency), starts the server and waits for its metrics, then for each step adds bots until the step's count is connected (bots lost in an earlier step are replaced), settles, holds, and prints the step's block. It samples every 5 seconds and stops at the first step where more than 5% of its bots are not connected, the server no longer runs, or less than 10% of the host's memory is available, and prints the step and the reason. Before a step adds bots, it estimates each new bot's memory from the bots already running (185 MB each before the first one) and does not start the step when they would leave less than 10% available: otherwise the host's out-of-memory killer stops the server, its largest process, before the step can fail on its own. At the end it prints the results table, stops the bots and the server and removes the latency. It exits 0 when every step held.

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
| Host memory used MB              | The script's `Host used MB`, the host's total less its available memory (the **Host memory** panel)                                                                                             |
| Sent / Received B/s per player   | The script's `Sent B/s/player` and `Recv B/s/player`, the server's byte counters over the hold ÷ `Players` (the **Server bandwidth per player** panel)                                          |
| Tick rate (min / avg)            | The script's `Tick/s min`, the slowest 5-second interval, and `Tick/s avg`, the tick counter over the hold (the **Tick rate** panel)                                                            |
| Tick ms (avg / max)              | The script's `Tick ms avg`, from the duration counters over the hold. For the maximum use `max_over_time(project_s_tick_duration_seconds_max[<hold>])`: the script's sampling can miss a window |
| Rejections                       | The script's `Rejections` over the hold; should be 0 with bots (the **Request rejections** panel names the request and reason)                                                                  |
| Bots lost                        | The script's `Lost`                                                                                                                                                                             |

Record with the results: the run record the script prints, the `.wslconfig` values, and the latency option used.

## Instance cap

The cap is the highest step where the real tick rate stays at the configured rate (30 per second) and the average tick stays under half the tick interval (16.7 ms); each block prints both next to their limits. State which reached its limit first:

- **The server**, when the tick rate or the tick duration broke while the machine had room.
- **The machine**, when the run stopped on memory or a step did not start for lack of it, or the **Host CPU** panel sat near the host's processor count, or the bots' cores were saturated (**Process CPU**, `project-s-bot`) so bots fell behind or dropped. The cap is then "at least" the last step that held.

## 60-minute run

At the cap, or at the machine's limit, with the same cores and latency as the steps:

```bash
npm run load-test:steps -- --steps <cap> --settle-minutes 10 --step-minutes 50 --server-cores 0-3 --bot-cores 4-15 --netem-delay-milliseconds 75
```

The bots play 60 minutes: the settle is minutes 0 to 10 and the hold minutes 10 to 60. The run passes when:

- **No crash**: the step ends OK (the script fails the step when the server stops).
- **No bots lost**: `Lost` is 0. The stop rule allows 5%, so check the number itself.
- **Tick rate at the configured rate for the whole run**: the **Tick rate** panel stays at 30 over the hour, and the script's `Tick/s min` is within a tick of it (a 5-second interval can count one tick more or less).
- **Server memory stable**: the script's `server memory` line gives the resident memory at minute 10 and minute 60; the change is within 10%.

If memory grows, take two Memory Profiler snapshots of a development server build, at minutes 10 and 60, and attach them to a new task. A run with new results also checks the two alert thresholds in `ops/grafana/alerts/` (`ops/grafana/README.md`, Alert rules).

## After the runs

- The pull request holds the results table, a Grafana screenshot of each step's hold and of the 60-minute run, the instance cap with its rule and what reached its limit first, the run record, and the combat feel verdict from the dodge task.
- A performance problem the runs find becomes its own task. If one is fixed before the final run, the pull request gives the numbers before and after.
- Write the results into GDD chapters 16 and 19 through `/update-gdd`, marked as local estimates, with a São Paulo VPS run pending before Early Access.
