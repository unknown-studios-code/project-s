// Shared helpers for the scripts in this folder; imported, never run directly.
// Needs Node and the Unity CLI (`unity`) on PATH. Runs the same on macOS, Windows and Linux.
import { spawnSync } from 'node:child_process';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

export const projectRoot = resolve(dirname(fileURLToPath(import.meta.url)), '../..');

const useColor = Boolean(process.stdout.isTTY) && !process.env.NO_COLOR;
const colors = { red: 31, green: 32, yellow: 33, cyan: 36, gray: 90 };

// Prints a line in a color: say('red', 'text'); an unknown color prints plain text.
export function say(color, text) {
  const code = colors[color];
  console.log(useColor && code ? `\u001b[${code}m${text}\u001b[0m` : text);
}

// Prints a section header for script output.
export function header(text) {
  console.log('');
  say('cyan', `== ${text}`);
}

// Quotes an argument for cmd.exe, which runs `unity` when it is a .cmd shim on Windows.
function quoteForCmd(arg) {
  return /^[\w\-./:\\=]+$/.test(arg) ? arg : `"${arg.replace(/"/g, '""')}"`;
}

// Runs the Unity CLI. inherit: true streams its output; otherwise stdout is captured and stderr dropped.
export function runUnity(args, { inherit = false } = {}) {
  const isWindows = process.platform === 'win32';
  const result = spawnSync(isWindows ? ['unity', ...args].map(quoteForCmd).join(' ') : 'unity', isWindows ? [] : args, {
    shell: isWindows,
    encoding: 'utf8',
    maxBuffer: 64 * 1024 * 1024,
    stdio: inherit ? 'inherit' : ['ignore', 'pipe', 'ignore'],
  });
  return { status: result.error ? 1 : (result.status ?? 1), stdout: result.stdout ?? '' };
}

function parseObject(text) {
  try {
    const value = JSON.parse(text);
    return value !== null && typeof value === 'object' && !Array.isArray(value) ? value : null;
  } catch {
    return null;
  }
}

// Runs a `unity command` against the open Editor and returns its JSON output as an object, or null.
export function unityPipeline(command, args = []) {
  const { stdout } = runUnity([
    'command',
    ...command,
    '--caller',
    'script',
    '--project-path',
    projectRoot,
    ...args,
    '--format',
    'json',
    '--no-banner',
  ]);
  return parseObject(stdout);
}

// True when an Editor has this project open and is ready for commands.
export function unityEditorOpen() {
  const status = parseObject(runUnity(['status', '--project-path', projectRoot, '--format', 'json', '--no-banner']).stdout);
  const instances = status?.success ? (status.data?.instances ?? []) : [];
  return instances.length > 0 && instances[0].state === 'ready';
}

// A test run against a broken compile would execute the previously built assemblies, so every
// test run passes this gate first.
export function recompileGate() {
  header('unity recompile');

  if (runUnity(['recompile', projectRoot, '--no-banner'], { inherit: true }).status !== 0) {
    say('red', 'FAIL  the project does not compile.');
    return false;
  }

  return true;
}
