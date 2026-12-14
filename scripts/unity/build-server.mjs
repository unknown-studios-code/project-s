// Builds the dedicated server for this operating system: MacServer, WindowsServer or LinuxServer, into
// Build/<profile>/. Development runs this native server (npm run dev:server); load tests and production use the Linux
// server (scripts/load-test/README.md).
//
//   npm run dev:server:build
//   npm run dev:server:build -- --release
//
// A development build by default, where FishNet's latency simulator applies Network.LatencySimulation (150 ms) for
// combat-feel testing; --release builds what players and the load tests would run, with no latency simulated.
// With the Editor open it compiles first, then builds there without changing the active build profile, so Play Mode
// keeps running as a client. With no Editor open it starts a batch-mode one for the build.
// Exits 0 when the build succeeded.
import { header, projectRoot, recompileGate, runUnity, say, unityEditorOpen } from './_lib.mjs';

const buildClass = 'ProjectS.Editor.Build.LocalServerBuild';
const unknown = process.argv.slice(2).filter((arg) => !/^-{1,2}release$/i.test(arg));
if (unknown.length > 0) {
  say('red', `FAIL  unknown argument ${unknown[0]}. The only option is --release.`);
  process.exit(1);
}
const kind = process.argv.length > 2 ? 'Release' : 'Development';
const buildTimeoutSeconds = 1800;

function buildInOpenEditor() {
  if (!recompileGate()) {
    return false;
  }

  header(`unity build -- ${kind.toLowerCase()} server for this machine`);
  const { stdout } = runUnity([
    'command',
    'script',
    'eval',
    '--code',
    `return ${buildClass}.TryBuild${kind}();`,
    '--timeout',
    `${buildTimeoutSeconds}`,
    '--project-path',
    projectRoot,
    '--result-only',
    '--no-banner',
  ]);
  return stdout.trim().split(/\r?\n/).pop() === 'true';
}

function buildInBatchEditor() {
  header(`unity build -- ${kind.toLowerCase()} server for this machine, in a batch-mode Editor`);
  const result = runUnity(['run', projectRoot, '--no-banner', '--', '-executeMethod', `${buildClass}.Build${kind}FromCommandLine`], { inherit: true });
  return result.status === 0;
}

const succeeded = unityEditorOpen() ? buildInOpenEditor() : buildInBatchEditor();
if (succeeded) {
  say('green', 'OK    the server is built. Run it with npm run dev:server.');
  process.exit(0);
}

say('red', 'FAIL  the server build failed. Read the Unity Console (npm run unity:console -- error) or the Editor log.');
process.exit(1);
