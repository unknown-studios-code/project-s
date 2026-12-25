// Which code the player builds of a playtest were made from. The server and the bot are builds, so after a change to the
// code they would play the old game against the new one, and pass or fail for the wrong reason.
import { createHash } from 'node:crypto';
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { projectRoot } from '../unity/_lib.mjs';

const stampFile = join(projectRoot, 'Build/playtest-builds.json');
export const recordingFolder = join(projectRoot, 'Logs/playtest');
export const historyFile = join(projectRoot, 'Logs/playtest/history.jsonl');
const gameFolders = ['Assets/_Project', 'Assets/FishNet.Config.XML', 'Packages', 'ProjectSettings'];
const workFolders = [...gameFolders, 'scripts'];
// No build holds the tests, and a playtest gives the server its config when it starts. The client build leaves out the server's
// code; the server build does hold the client's.
const leftOut = {
  server: /^Assets\/_Project\/(Scripts\/Tests|Data\/Server)\//,
  client: /^Assets\/_Project\/(Scripts\/(Tests|Server)|Data\/Server)\//,
};
const clientBuilds = {
  darwin: {
    profile: 'MacClient',
    output: 'Build/MacClientDevelopment/project-s.app',
    executable: 'Build/MacClientDevelopment/project-s.app/Contents/MacOS/project-s',
  },
  win32: { profile: 'WindowsClient', output: 'Build/WindowsClientDevelopment/project-s.exe', executable: 'Build/WindowsClientDevelopment/project-s.exe' },
};

export const clientBuild = clientBuilds[process.platform];
export const sides = Object.keys(leftOut);

function git(args, input) {
  const { status, stdout } = spawnSync('git', args, { cwd: projectRoot, input, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });
  if (status !== 0) {
    throw new Error(`git ${args[0]} failed.`);
  }
  return stdout;
}

function digest(entries) {
  const all = createHash('sha256');
  entries
    .map(([file, hash]) => `${file} ${hash}\n`)
    .sort()
    .forEach((line) => all.update(line));
  return all.digest('hex').slice(0, 16);
}

// The files as they are now, committed or not, so checking a change and then committing it keeps what was proven. The hashes
// are the ones git gives the committed files.
function hashFiles(folders, isLeftOut) {
  const files = git(['ls-files', '-z', '--cached', '--others', '--exclude-standard', '--deduplicate', '--', ...folders])
    .split('\0')
    .filter((file) => file && !isLeftOut?.test(file) && existsSync(join(projectRoot, file)));
  const hashes = git(['hash-object', '--stdin-paths'], files.join('\n')).trim().split('\n');
  return digest(files.map((file, index) => [file, hashes[index]]));
}

export const hashGame = (side) => hashFiles(gameFolders, leftOut[side]);

/** Names what a playtest result is a proof of: the game's code and config, and the playtest that judged them. */
export const hashProof = () => hashFiles([...gameFolders, 'scripts/playtest'], /^Assets\/_Project\/Scripts\/Tests\//);

/** Names the work a review, a check or a test is about: the proof above and everything that is tested or scripted. */
export const hashWork = () => hashFiles(workFolders);

/** What hashWork gives in a clean checkout of a commit. */
export function hashCommittedWork(commit) {
  const lines = git(['ls-tree', '-r', '-z', '--full-tree', commit, '--', ...workFolders])
    .split('\0')
    .filter(Boolean);
  return digest(
    lines.map((line) => {
      const [information, file] = line.split('\t');
      return [file, information.split(' ')[2]];
    })
  );
}

const readStamps = () => (existsSync(stampFile) ? JSON.parse(readFileSync(stampFile, 'utf8')) : {});

export function stampBuild(side, hash) {
  writeFileSync(stampFile, `${JSON.stringify({ ...readStamps(), [side]: hash }, null, 2)}\n`);
}

/** The sides whose build is missing or was made from other code than the project holds now. */
export function findStaleBuilds() {
  const stamps = readStamps();
  return sides.filter((side) => stamps[side] !== hashGame(side) || (side === 'client' && !existsSync(join(projectRoot, clientBuild.executable))));
}
