# Grafana Cloud for the dedicated server

The dedicated server serves its own metrics on `http://127.0.0.1:9464/metrics` (`ServerMetricsEndpoint`). Grafana Alloy, on the same Linux host, scrapes them, adds the host's CPU, memory and network and the CPU and memory of the server and bot processes, tails the server log, and pushes everything to a Grafana Cloud Free stack. The dashboard and the alert rules live here as files, so any stack can import them.

| File                                | What it is                                                                                       |
| :---------------------------------- | :----------------------------------------------------------------------------------------------- |
| `alloy/config.alloy`                | The Alloy pipeline: scrapes, exporters, log tail, remote write. Credentials come from env vars   |
| `dashboards/server-overview.json`   | The "Project S - Server overview" dashboard, with the Prometheus and Loki data sources as inputs |
| `alerts/server-metrics-rules.yaml`  | Alert rules on metrics (Prometheus rule-file format, imported as Grafana-managed rules)          |
| `alerts/server-log-rules.yaml`      | Alert rule on error lines in Loki (same format, LogQL)                                           |
| `alerts/grafana-managed-rules.yaml` | The rules as the load tests' stack runs them, exported from Grafana Cloud                        |

No credential, token or webhook URL is ever written to this folder or anywhere in the repository. The contact point lives only in Grafana Cloud.

## What the server exports

| Metric                                                 | Type    | Meaning                                                 |
| :----------------------------------------------------- | :------ | :------------------------------------------------------ |
| `project_s_network_sent_bytes_total`                   | counter | Bytes the server sent, all connections together         |
| `project_s_network_received_bytes_total`               | counter | Bytes the server received                               |
| `project_s_players`                                    | gauge   | Connected clients                                       |
| `project_s_ticks_total`                                | counter | Ticks run; its rate is the real tick rate               |
| `project_s_tick_rate_configured_hertz`                 | gauge   | Tick rate set on the `TimeManager`                      |
| `project_s_tick_duration_seconds_sum`, `_count`        | summary | Time spent in ticks, for the average                    |
| `project_s_tick_duration_seconds_max`                  | gauge   | Longest tick in the last completed window               |
| `project_s_request_rejections_total{request, reason}`  | counter | Refused requests, by request type and reason            |
| `project_s_hits_total{outcome="landed" or "absorbed"}` | counter | Resolved hits, landed or absorbed by the target's dodge |

The bytes are FishNet's messages as the server hands them to the transport, without the transport's own headers. No label carries a `CharacterId`, an `AccountId`, a connection ID or a name. The `Metrics` section of `Assets/_Project/Data/Server/ServerConfig.json` turns the endpoint on (`IsEnabled`), sets its port (`Port`, 9464) and the window of the longest tick (`MaxWindowSeconds`, 5, the scrape interval). When the port is taken, the server logs an error and runs on without metrics.

Alloy's process exporter adds `namedprocess_namegroup_*` series for the groups `project-s-server` and `project-s-bot`, and its unix exporter adds the host's `node_*` series. Every series and log line carries `host` and `environment` labels.

## Setup

Steps 1 to 4 happen once per developer machine or server host.

### 1. Account and stack

1. Create a Grafana Cloud Free account at <https://grafana.com>.
2. Create a stack in the **sa-east-1** region (São Paulo), the region closest to the players.

### 2. Access token

In the Grafana Cloud portal, under **Security > Access policies**, create a policy for the stack with the scopes **metrics:write** and **logs:write** and nothing else, then create a token for it. The token is shown once: keep it in your password manager.

### 3. Environment variables

Put them in `.env` at the project root, the git-ignored file where this project keeps its tokens: copy the template with `cp env.example .env`, fill in the values, and make it readable by you only with `chmod 600 .env`. A variable already set in the shell wins over `.env`, so exporting them from the shell profile works too. The stack's **Details** page in the Grafana Cloud portal lists each URL and user under Prometheus and Loki. The template is `env.example` rather than `.env.example`, because the push ruleset (`.github/rulesets/push-rulesets/01-sensitive-files-protection.json`) refuses any path starting with `.env`.

| Variable                        | Value                                                            |
| :------------------------------ | :--------------------------------------------------------------- |
| `GRAFANA_CLOUD_PROMETHEUS_URL`  | The Prometheus remote write endpoint, ending in `/api/prom/push` |
| `GRAFANA_CLOUD_PROMETHEUS_USER` | The Prometheus user (a number)                                   |
| `GRAFANA_CLOUD_LOKI_URL`        | The Loki push endpoint, ending in `/loki/api/v1/push`            |
| `GRAFANA_CLOUD_LOKI_USER`       | The Loki user (a number)                                         |
| `GRAFANA_CLOUD_API_TOKEN`       | The access policy token from step 2                              |
| `PROJECT_S_HOST` (optional)     | The `host` label; defaults to the Linux host name                |
| `PROJECT_S_ENVIRONMENT` (opt.)  | The `environment` label; defaults to `load-test`                 |

`npm run ops:alloy` reads `.env`, then hands the variables to the load-test Linux host for its run only (through `WSLENV` for WSL, `docker exec --env` by name for the Docker container) and never prints them. On a Linux host where Alloy runs as a service, put them in the service's environment file (`/etc/default/alloy`), readable by root only.

### 4. Install Alloy

Alloy is a local tool, installed on the host and never part of a build. On the load tests' Linux host (`scripts/load-test/README.md`, Linux host: the WSL2 distribution, the Docker container or the machine itself), install it from Grafana's package repository, as <https://grafana.com/docs/alloy/latest/set-up/install/linux/> describes:

In the Docker container, open a root shell first with `docker exec --user root -it project-s-load-test bash`, run `apt-get install -y wget gpg`, and drop `sudo` from the commands. Recreating the container drops Alloy with it.

```bash
sudo mkdir -p /etc/apt/keyrings/
wget -q -O - https://apt.grafana.com/gpg.key | gpg --dearmor | sudo tee /etc/apt/keyrings/grafana.gpg > /dev/null
echo "deb [signed-by=/etc/apt/keyrings/grafana.gpg] https://apt.grafana.com stable main" | sudo tee /etc/apt/sources.list.d/grafana.list
sudo apt-get update && sudo apt-get install alloy
```

On a developer machine, leave the package's `alloy` service stopped (`sudo systemctl disable --now alloy` when systemd runs): `npm run ops:alloy` starts Alloy with this folder's config instead.

## Running

1. Build the `LinuxServer` profile into `Build/LinuxServer/`, then `npm run load-test:server`.
2. `npm run ops:alloy` in a second terminal. It runs Alloy in the foreground (Ctrl+C stops it), tails `Logs/load-test/server.log` (`-- --server-log <path>` changes it) and serves Alloy's own UI on <http://127.0.0.1:12345> on the host (reachable from Windows through WSL's localhost forwarding; in the container, read it with `docker exec project-s-load-test curl -s http://127.0.0.1:12345/-/ready`), where every component should be healthy.
3. Check the endpoint by hand on the host: `wsl -d Ubuntu --exec curl -s http://127.0.0.1:9464/metrics`, `docker exec project-s-load-test curl -s http://127.0.0.1:9464/metrics`, or `curl -s http://127.0.0.1:9464/metrics` on Linux.
4. Start the clients (two for the first check, `npm run load-test:bots` for the load steps).

## Dashboard

In the stack's Grafana, **Dashboards > New > Import**, upload `dashboards/server-overview.json`, and pick the stack's Prometheus data source (`grafanacloud-<stack>-prom`) and Loki data source (`grafanacloud-<stack>-logs`) for the two inputs. The `host` variable filters every panel. Each query's **Min step** is its scrape interval in `alloy/config.alloy` (5 s for the server's own metrics, 15 s for the host and the processes): without it Grafana assumes 60 s and averages every rate over 4 minutes, which hides short spikes and shows a server that just started as slow.

## Contact point

In **Alerting > Notification configuration > Contact points**, create a contact point named `project-s-ops`. The stack used for the load tests sends Email, through Grafana Cloud's built-in mail sender, to the developer's work address; Telegram (bot token and chat ID) or Discord (webhook URL) work the same way. Click **Test**, check the notification arrives, then save. Then, in **Notification policies**, edit the **Default policy** (**More > Edit**) and set its default contact point to `project-s-ops`. The address, bot token or webhook URL stays in Grafana Cloud, never in this repository.

## Alert rules

The rules are kept in the Prometheus rule-file format, because a Grafana Cloud stack cannot read Grafana's provisioning files, while its importer turns Prometheus rule files into Grafana-managed rules:

1. **Alerting > Alert rules > More > Import alert rules** (Import to Grafana-managed rules), source **Prometheus YAML file**, file `alerts/server-metrics-rules.yaml`, target data source `grafanacloud-<stack>-prom`. Under **Additional settings**, create the target folder `Project S` with **New folder**, and turn **Pause imported alerting rules** off: the importer pauses rules by default, and a paused rule never fires.
2. The importer offers only Prometheus data sources, so create the rule in `alerts/server-log-rules.yaml` by hand with **New alert rule**:
   - Name `ProjectSServerErrorLines`; data source `grafanacloud-<stack>-logs`, query in **Code** mode as the file's `expr` without `> 0`; alert condition **Is above** `0`.
   - Folder `Project S`, labels `service=project-s-server` and `severity=warning`, a new evaluation group `project-s-server-logs` every `1m`, pending period **None**.
   - Under **Configure no data and error handling**, set **Alert state if no data** to **Normal**. A healthy server writes no error lines, so the query returns nothing, and Grafana's default No Data state would notify on every evaluation.
   - Contact point `project-s-ops`, and the file's summary and description, with `{{ $values.A.Value }}` in place of `{{ $value }}`: in a rule made by hand, `$value` prints every query's result with its labels instead of the count.

   Loading it with `cortextool rules load --backend=loki` against the stack's Grafana also works, as <https://grafana.com/docs/grafana-cloud/alerting-and-irm/alerting/alerting-rules/alerting-migration/> describes.

3. In **Alert rules**, the 7 rules read **Normal** while the server and Alloy run. The importer puts its 6 in a subfolder named after the file (`Project S/server-metrics-rules.yaml`), beside the one made by hand in `Project S`.

| Rule                           | Fires when                                                                                                  |
| :----------------------------- | :---------------------------------------------------------------------------------------------------------- |
| `ProjectSTickRateLow`          | The real tick rate stays below 95% of the configured rate for 2 minutes                                     |
| `ProjectSTickDurationHigh`     | The average tick stays above half the tick interval for 5 minutes                                           |
| `ProjectSHostMemoryLow`        | Less than 10% of the host's memory stays available for 5 minutes                                            |
| `ProjectSServerMemoryGrowing`  | The server's resident memory grows faster than 16 KiB/s over 30 minutes, once one process has run that long |
| `ProjectSServerMetricsMissing` | No data: `project_s_ticks_total` has no sample for 5 minutes (server or endpoint down)                      |
| `ProjectSHostMetricsMissing`   | No data: `node_cpu_seconds_total` has no sample for 5 minutes (host or Alloy down)                          |
| `ProjectSServerErrorLines`     | Any error line in 5 minutes                                                                                 |

The two no-data rules use `absent_over_time`, so they fire on their own result rather than on Grafana's no-data state; the imported rules stay normal when a query returns nothing, and the log rule does once its no-data state is set to Normal as above. They watch one host: with several hosts, add a rule per `host`. They also fire, and notify every 4 hours, for as long as the server or Alloy is off, so on a developer machine silence them between runs: **Alerting > Silences > Create silence**, matcher `alertname =~ ProjectS.*MetricsMissing`, and expire the silence before a load test. PJST-47's 60-minute run at 100 players set the two thresholds: the server grew at most 2.2 KB/s once running, and wrote no error line. PJST-61 adds the rule on `project_s_telemetry_events_dropped_total`.

The error rule counts lines Alloy labels `level="error"`. A player's log has no severity, so the label comes from the line's words (`alloy/config.alloy`), and the server starts its own errors with `Error: ` (`ServerErrorLogger`) to be counted.

After changing a rule in the stack, export all of them (**Alert rules > More > Export all Grafana rules**, YAML) over `alerts/grafana-managed-rules.yaml`, keeping its header, and the dashboard (**Share > Export > Export for sharing externally**) over `dashboards/server-overview.json`, so the repository holds what the stack runs. Check the exported files name the contact point only and carry no token or URL before committing them.

## Checking it works

- Every dashboard panel shows data with two clients connected, the process panels included.
- The server's log lines reach Loki: `{service="project-s-server"}` in **Explore**. They name characters by `CharacterId` only, never by name or IP address.
- The contact point's test notification arrives.
- Stopping Alloy for 5 minutes fires `ProjectSHostMetricsMissing` and `ProjectSServerMetricsMissing`.
