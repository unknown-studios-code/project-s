// Reads the open Editor's console.
//
//   npm run unity:console:mark     -- remember where the console is now
//   npm run unity:console          -- show what was logged since that mark
//   npm run unity:console -- error -- errors only
//   npm run unity:console -- log   -- everything, including plain logs
//   npm run unity:console -- error 200
//
// Arguments: level (log|warn|error, default warn), then tail count (default 25). Exits 1 when the entries
// read hold an error, exception or assert. Without a mark it reads the whole buffer, older entries included.
import { existsSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { header, say, unityEditorOpen, unityPipeline } from './_lib.mjs';

let level = 'warn';
let tail = '25';
let mark = false;
const positional = [];
const argv = process.argv.slice(2);
for (let i = 0; i < argv.length; i++) {
  if (argv[i] === '--mark' || argv[i] === '-Mark') {
    mark = true;
  } else if (argv[i] === '--level' || argv[i] === '-Level') {
    level = argv[++i] ?? '';
  } else if (argv[i] === '--tail' || argv[i] === '-Tail') {
    tail = argv[++i] ?? '';
  } else {
    positional.push(argv[i]);
  }
}
if (positional.length > 0) {
  level = positional[0];
}
if (positional.length > 1) {
  tail = positional[1];
}

if (!['log', 'warn', 'error'].includes(level)) {
  say('red', `FAIL  level must be log, warn or error, not '${level}'.`);
  process.exit(1);
}

const tailCount = /^\d+$/.test(tail) ? Number(tail) : NaN;
if (!(tailCount >= 1 && tailCount <= 1000)) {
  say('red', `FAIL  tail must be a number from 1 to 1000, not '${tail}'.`);
  process.exit(1);
}

const cursorFile = join(tmpdir(), 'project-s-unity-console.cursor');

if (!unityEditorOpen()) {
  say('red', 'FAIL  no Editor has this project open. Open it first with `unity open .`.');
  process.exit(1);
}

if (mark) {
  header('unity console -- mark');

  const status = unityPipeline(['console', 'status']);
  if (status === null) {
    say('red', 'FAIL  could not read the console position.');
    process.exit(1);
  }

  writeFileSync(cursorFile, `${status.session} ${status.cursor}\n`, 'ascii');
  say('green', `OK    marked at seq ${status.cursor}.`);
  console.log('      Everything logged from here on is what `npm run unity:console` will show.');
  process.exit(0);
}

const readArgs = ['--level', level, '--tail', String(tailCount)];
let scope = `last ${tailCount} entries`;
let hasMark = false;

if (existsSync(cursorFile)) {
  const parts = readFileSync(cursorFile, 'utf8').trim().split(' ');
  if (parts.length === 2 && /^\d+$/.test(parts[1])) {
    readArgs.push('--since', parts[1], '--since-session', parts[0]);
    scope = `since seq ${parts[1]}`;
    hasMark = true;
  }
}

header(`unity console -- level '${level}', ${scope}`);

let result = unityPipeline(['console', 'get'], readArgs);
if (result === null && hasMark) {
  say('gray', '      The mark belongs to an earlier Editor session; reading the whole buffer instead.');
  rmSync(cursorFile, { force: true });
  scope = `last ${tailCount} entries`;
  hasMark = false;
  result = unityPipeline(['console', 'get'], ['--level', level, '--tail', String(tailCount)]);
}

if (result === null) {
  say('red', 'FAIL  could not read the console.');
  process.exit(1);
}

if (!hasMark) {
  say('gray', '      No mark set, so this is the whole buffer, not your change.');
  say('gray', '      Run `npm run unity:console:mark` first for an exit code you can trust.');
}

const entries = result.entries ?? [];

if (entries.length === 0) {
  say('green', `OK    nothing at level '${level}' ${scope}.`);
  process.exit(0);
}

let errorCount = 0;
let warnCount = 0;

for (const entry of entries) {
  const entryLevel = String(entry.level ?? '').toLowerCase();
  const head = String(entry.message ?? '').split('\n')[0];

  if (/error|exception|assert/.test(entryLevel)) {
    errorCount++;
    say('red', `ERROR ${head}`);
    const frame = String(entry.stackTrace ?? '')
      .split('\n')
      .find((line) => line.trim());
    if (frame) {
      say('gray', `      ${frame.trim()}`);
    }
  } else if (/warn/.test(entryLevel)) {
    warnCount++;
    say('yellow', `WARN  ${head}`);
  } else {
    say('gray', `      ${head}`);
  }
}

console.log('');

if (errorCount > 0) {
  say('red', `FAIL  ${errorCount} error(s), ${warnCount} warning(s) ${scope}.`);
  process.exit(1);
}

say('green', `OK    no errors; ${warnCount} warning(s) ${scope}.`);
process.exit(0);
