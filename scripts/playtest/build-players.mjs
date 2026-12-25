// Builds what a playtest plays against: the dedicated server and the development client the bot runs in.
//
//   npm run playtest:build              build what is older than the code
//   npm run playtest:build -- --all     build both
//
// A change to server code leaves the client build as good as it was. A client build rewrites tracked settings; those that were
// unchanged before it are put back.
import { spawnSync } from 'node:child_process';
import { parseOptions, runWhenMain } from '../load-test/_lib.mjs';
import { header, projectRoot, recompileGate, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';
import { evaluate } from './session.mjs';
import { clientBuild, findStaleBuilds, hashGame, sides, stampBuild } from './builds.mjs';

const rewrittenByABuild = ['Assets/_Project/Settings', 'Assets/FishNet.Config.XML', 'ProjectSettings'];
const buildTimeoutSeconds = 1500;

const git = (args) => spawnSync('git', args, { cwd: projectRoot, encoding: 'utf8' }).stdout;
const changedSettings = () =>
  git(['diff', '--name-only', '-z', '--', ...rewrittenByABuild])
    .split('\0')
    .filter(Boolean);

function buildServer() {
  return spawnSync(process.execPath, ['scripts/unity/build-server.mjs'], { cwd: projectRoot, stdio: 'inherit' }).status === 0;
}

// A build ends with the Editor compiling for its own profile again, and it builds nothing meanwhile.
function buildClient() {
  if (!recompileGate()) {
    return false;
  }
  header('unity build -- development client for the bot');
  const code =
    `var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Build.Profile.BuildProfile>("Assets/_Project/Settings/Build Profiles/${clientBuild.profile}.asset"); ` +
    `var options = new UnityEditor.BuildPlayerWithProfileOptions { buildProfile = profile, locationPathName = "${clientBuild.output}", options = UnityEditor.BuildOptions.Development }; ` +
    'return UnityEditor.BuildPipeline.BuildPlayer(options).summary.result.ToString();';
  const { stdout } = runUnity([
    'command',
    'script',
    'eval',
    '--code',
    code,
    '--timeout',
    `${buildTimeoutSeconds}`,
    '--project-path',
    projectRoot,
    '--result-only',
    '--no-banner',
  ]);
  return stdout.includes('Succeeded');
}

// The Editor writes what a build changed when it next saves, so it saves first and then reads the files as they were.
function restoreSettings(changedBefore) {
  recompileGate();
  evaluate('UnityEditor.AssetDatabase.SaveAssets(); return "";');
  const rewritten = changedSettings().filter((file) => !changedBefore.has(file));
  if (rewritten.length > 0) {
    git(['restore', '--', ...rewritten]);
    evaluate('UnityEditor.AssetDatabase.Refresh(); return "";');
  }
}

const builders = { server: buildServer, client: buildClient };

runWhenMain(import.meta.url, (argv) => {
  const { all } = parseOptions(argv, { all: { type: 'flag' } });
  if (!clientBuild) {
    say('red', `FAIL  no client build for ${process.platform}.`);
    return 1;
  }
  if (!unityEditorOpen()) {
    say('red', 'FAIL  open the project first: npm run unity:batch:open.');
    return 1;
  }

  const stale = all ? sides : findStaleBuilds();
  if (stale.length === 0) {
    say('green', 'OK    both builds are made from the code as it is.');
    return 0;
  }

  const changedBefore = new Set(changedSettings());
  // What the project holds before the build: the build itself rewrites settings.
  const hashes = Object.fromEntries(stale.map((side) => [side, hashGame(side)]));
  const built = stale.filter((side) => builders[side]());
  restoreSettings(changedBefore);
  built.forEach((side) => stampBuild(side, hashes[side]));
  const failed = stale.filter((side) => !built.includes(side));
  if (failed.length > 0) {
    say('red', `FAIL  the ${failed.join(' and the ')} build failed. Read the Unity Console (npm run unity:console -- error).`);
    return 1;
  }
  say('green', `OK    built the ${built.join(' and the ')}.`);
  return 0;
});
