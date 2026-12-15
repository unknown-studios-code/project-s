// Runs Grafana Alloy on the Linux host with ops/grafana/alloy/config.alloy, in the foreground; Ctrl+C stops it.
//
//   npm run ops:alloy
//   npm run ops:alloy -- --distribution Ubuntu-24.04
//   npm run ops:alloy -- --server-log Logs/load-test/server.log
//
// Alloy scrapes the dedicated server's /metrics, the host and the server and bot processes, tails the server log and
// pushes everything to Grafana Cloud. Install Alloy on the host first (ops/grafana/README.md). The Grafana Cloud URLs,
// users and token are read from the variables below, set in the project's .env (.env.example) or the shell, and
// handed to the host for this run only (WSLENV for WSL, docker exec --env by name for Docker); this script never
// prints or writes them. Alloy keeps its state in /var/tmp/project-s-alloy.
import { header, hostOptions, loadProjectEnv, parseOptions, projectRoot, resolveHost, resolveProjectPath, runWhenMain, say } from './_lib.mjs';

const configPath = 'ops/grafana/alloy/config.alloy';
const storagePath = '/var/tmp/project-s-alloy';
const requiredVariables = ['GRAFANA_CLOUD_PROMETHEUS_URL', 'GRAFANA_CLOUD_PROMETHEUS_USER', 'GRAFANA_CLOUD_LOKI_URL', 'GRAFANA_CLOUD_LOKI_USER', 'GRAFANA_CLOUD_API_TOKEN'];
const optionalVariables = ['PROJECT_S_HOST', 'PROJECT_S_ENVIRONMENT'];

runWhenMain(import.meta.url, (argv) => {
  const options = parseOptions(argv, { serverLog: { type: 'string', default: 'Logs/load-test/server.log' }, ...hostOptions });
  header('ops -- run Grafana Alloy');
  loadProjectEnv();

  const missing = requiredVariables.filter((key) => !process.env[key]);
  if (missing.length > 0) {
    say('red', `FAIL  set these variables in .env or the shell first (ops/grafana/README.md): ${missing.join(', ')}.`);
    return 1;
  }

  const host = resolveHost(options);
  if (host.exec(['sh', '-c', 'command -v alloy']).status !== 0) {
    say('red', `FAIL  alloy is not installed in ${host.label}. Install it as ops/grafana/README.md says.`);
    return 1;
  }

  process.env.PROJECT_S_SERVER_LOG = host.path(resolveProjectPath(options.serverLog));
  say('', `Alloy runs in ${host.label}; its UI is http://127.0.0.1:12345 on that host. The server log is ${process.env.PROJECT_S_SERVER_LOG}.`);

  return host.foreground(['alloy', 'run', host.path(resolveProjectPath(configPath)), `--storage.path=${storagePath}`], {
    cwd: host.path(projectRoot),
    forward: [...requiredVariables, ...optionalVariables, 'PROJECT_S_SERVER_LOG'],
  });
});
