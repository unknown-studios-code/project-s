// Builds the player's animations: Blender authors the clips on the character's skeleton, then the open Editor imports them
// and rebuilds the assets of Assets/_Project/Content/Characters/PlayerBase that belong to them, in place.
//
//   npm run content:player-animations
//
// Change a clip in clips.py, run this, then look at it in the Editor. It writes the clips (A_PlayerBase_*.anim), the
// Animator controller, its upper-body mask and the slash mesh, whose size comes from the hitbox in ServerConfig.json: run it
// again when Combat.BasicAttack changes its reach, radius or height. The controller is built anew every time, so its file
// changes even when nothing in it did.
// Needs the project open in the Editor, out of Play Mode, and Blender 5 (BLENDER_PATH names another executable).
// Exits 0 when every asset was written.
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, rmSync } from 'node:fs';
import { join } from 'node:path';
import { header, projectRoot, runUnity, say, unityEditorOpen } from '../unity/_lib.mjs';

const folder = 'scripts/player-animations';
const character = 'Assets/PolygonPrototype/Models/FixedScaleCharacters/Characters.fbx';
const output = join(projectRoot, 'Library/PlayerAnimations');
const defaultBlender = {
  darwin: '/Applications/Blender.app/Contents/MacOS/Blender',
  win32: 'C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe',
}[process.platform];
const blender = process.env.BLENDER_PATH ?? defaultBlender ?? 'blender';

function fail(message) {
  say('red', `FAIL  ${message}`);
  process.exit(1);
}

function authorClips() {
  header('blender -- author the clips');
  rmSync(output, { recursive: true, force: true });
  mkdirSync(output, { recursive: true });
  const script = join(projectRoot, folder, 'author-clips.py');
  const args = ['--background', '--factory-startup', '--python-exit-code', '1', '--python', script, '--', join(projectRoot, character), output];
  const { status, error, stdout, stderr } = spawnSync(blender, args, { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 });
  if (error) {
    fail(`could not start Blender at ${blender}. Set BLENDER_PATH to its executable.`);
  }
  if (status !== 0) {
    fail(`Blender stopped with an error:\n${stdout}\n${stderr}`);
  }
  for (const line of stdout.split('\n').filter((text) => /^(CLIP|WARN)/.test(text))) {
    say(line.startsWith('WARN') ? 'yellow' : '', line);
  }
}

function importClips() {
  header('unity -- import the clips and build the assets');
  const { ReachMeters, RadiusMeters, HeightMeters } = JSON.parse(
    readFileSync(join(projectRoot, 'Assets/_Project/Data/Server/ServerConfig.json'), 'utf8')
  ).Combat.BasicAttack;
  const { status, stdout } = runUnity([
    'command',
    'script',
    'run',
    '--file',
    `${folder}/import-clips.cs`,
    '--entry',
    'PlayerAnimationsImport.Run',
    '--args',
    JSON.stringify([output, ReachMeters, RadiusMeters, HeightMeters]),
    '--timeout',
    '300',
    '--project-path',
    projectRoot,
    '--no-banner',
  ]);
  if (status !== 0) {
    fail(`the import failed:\n${stdout}`);
  }
}

if (!unityEditorOpen()) {
  fail('open the project in the Unity Editor first: it imports the clips.');
}
if (!existsSync(join(projectRoot, character))) {
  fail(`${character} is missing.`);
}
authorClips();
importClips();
say('green', 'OK    the clips, the controller, its mask and the slash mesh are written.');
