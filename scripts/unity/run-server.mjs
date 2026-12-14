// Runs this operating system's dedicated server build in the foreground, its log in this terminal; Ctrl+C stops it.
//
//   npm run dev:server
//   npm run dev:server -- -serverConfig path/to/ServerConfig.json
//
// Build it first with npm run dev:server:build. Arguments after -- go to the server. It reads the ServerConfig.json
// the build step copied into its build folder unless -serverConfig names another, and serves its metrics on
// http://127.0.0.1:9464/metrics when Metrics.IsEnabled is true. Clients connect from the Editor, Multiplayer Play
// Mode or a client build (-address, -port). Load tests run the Linux server instead (scripts/load-test/README.md).
import { spawn } from 'node:child_process';
import { existsSync, readdirSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { header, projectRoot, say } from './_lib.mjs';

// A macOS server is a folder, not an app bundle, holding an executable named after the product beside its Data folder.
function findMacExecutable(folder) {
  const candidates = existsSync(folder) ? readdirSync(folder).filter((name) => !name.includes('.') && statSync(join(folder, name)).isFile()) : [];
  return candidates.length === 1 ? join('Build/MacServer', candidates[0]) : 'Build/MacServer/<product name>';
}

const executables = {
  darwin: () => findMacExecutable(join(projectRoot, 'Build/MacServer')),
  win32: () => 'Build/WindowsServer/project-s-server.exe',
  linux: () => 'Build/LinuxServer/project-s-server.x86_64',
};

if (!executables[process.platform]) {
  say('red', `FAIL  no server build for ${process.platform}.`);
  process.exit(1);
}

const relativePath = executables[process.platform]();
const executable = join(projectRoot, relativePath);
if (!existsSync(executable)) {
  say('red', `FAIL  ${relativePath} is not built yet. Build it with npm run dev:server:build.`);
  process.exit(1);
}

header(`dev server -- ${relativePath}`);
// -logFile - sends the log to this terminal instead of the player's log folder.
const server = spawn(executable, ['-batchmode', '-nographics', '-logFile', '-', ...process.argv.slice(2)], { cwd: projectRoot, stdio: 'inherit' });

// An IL2CPP player ignores the SIGINT that Ctrl+C sends, so stop it with SIGTERM, as the load-test scripts do, and wait
// for it to exit rather than leave it behind.
for (const signal of ['SIGINT', 'SIGTERM']) {
  process.on(signal, () => server.kill('SIGTERM'));
}
server.on('error', (error) => {
  say('red', `FAIL  the server could not start: ${error.message}`);
  process.exit(1);
});
server.on('exit', (code, signal) => process.exit(code ?? (signal ? 130 : 1)));
