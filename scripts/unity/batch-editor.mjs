// Opens and closes the project in an Editor without a window, for work nobody watches: an agent's run cannot be disturbed
// by a click, and the scripts that talk to an open Editor work with it unchanged.
//
//   npm run unity:batch:open     open it, or keep the one that is open
//   npm run unity:batch:close    close it
//
// An Editor with a window on the project is closed first, but only when nothing in it is unsaved and it is not in Play Mode,
// so two never have the project open. Closing leaves an Editor with a window alone. On macOS the computer stays awake for as
// long as the Editor runs.
import { spawn } from 'node:child_process';
import { projectRoot, runUnity, say } from './_lib.mjs';

const openTimeoutSeconds = 900;
const closeTimeoutSeconds = 60;

function findEditor() {
  const { stdout } = runUnity(['status', '--project-path', projectRoot, '--format', 'json', '--no-banner']);
  try {
    return JSON.parse(stdout).data?.instances?.[0] ?? null;
  } catch {
    return null;
  }
}

function keepAwake({ pid }) {
  if (process.platform === 'darwin') {
    spawn('caffeinate', ['-i', '-w', `${pid}`], { detached: true, stdio: 'ignore' }).unref();
  }
}

// The assets, settings and open prefab that hold changes nobody saved, as text: empty when there are none. Imported files
// (shaders, themes) and the prefab list that FishNet writes are marked changed by the Editor itself, and nobody edits them.
function findUnsaved() {
  const code =
    'var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage(); ' +
    'var unsaved = System.Linq.Enumerable.ToList(System.Linq.Enumerable.Distinct(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(' +
    'UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.Object>(), each => UnityEditor.EditorUtility.IsPersistent(each) && UnityEditor.EditorUtility.IsDirty(each) && (UnityEditor.AssetDatabase.IsNativeAsset(each) || UnityEditor.AssetDatabase.GetAssetPath(each).StartsWith("ProjectSettings/"))), ' +
    'each => UnityEditor.AssetDatabase.GetAssetPath(each)))); ' +
    'unsaved.RemoveAll(path => !path.StartsWith("Assets/") && !path.StartsWith("ProjectSettings/") || path == "Assets/_Project/Settings/Networking/NetworkPrefabObjects.asset"); ' +
    'if (stage != null && stage.scene.isDirty) { unsaved.Add(stage.assetPath); } return "unsaved:" + string.Join(", ", unsaved);';
  const { stdout } = runUnity(['command', 'script', 'eval', '--code', code, '--project-path', projectRoot, '--result-only', '--no-banner']);
  return /unsaved:(.*?)"?\s*$/.exec(stdout)?.[1] ?? 'the Editor did not say which';
}

function closeWindowedEditor() {
  const { stdout } = runUnity(['command', 'editor', 'status', '--project-path', projectRoot, '--format', 'json', '--no-banner']);
  if (!/"playMode":\s*"stopped"/.test(stdout)) {
    say('red', 'FAIL  the project is open in an Editor that is in Play Mode or does not answer. Stop it, then try again.');
    return false;
  }
  // unity close asks about scenes only, and it leaves without saving anything else.
  const unsaved = findUnsaved();
  if (unsaved !== '') {
    say('red', `FAIL  the project is open in an Editor with unsaved changes: ${unsaved}. Save or discard them, then try again.`);
    return false;
  }
  if (runUnity(['close', projectRoot, '--if-saved', '--timeout', `${closeTimeoutSeconds}`, '--no-banner'], { inherit: true }).status !== 0) {
    say('red', 'FAIL  the Editor that has the project open did not close: it holds unsaved changes. Save or discard them, then try again.');
    return false;
  }
  return true;
}

function open() {
  const editor = findEditor();
  if (editor?.batchmode) {
    say('green', 'OK    the project is already open without a window.');
    return true;
  }
  if (editor && !closeWindowedEditor()) {
    return false;
  }
  const args = ['open', projectRoot, '--batchmode', '--until-ready', '--timeout', `${openTimeoutSeconds}`, '--no-banner'];
  const opened = runUnity(args, { inherit: true }).status === 0 ? findEditor() : null;
  if (!opened) {
    say('red', 'FAIL  the Editor did not open. Read its log (~/Library/Logs/Unity/Editor.log on macOS).');
    return false;
  }
  keepAwake(opened);
  say('green', 'OK    the project is open without a window. Close it with npm run unity:batch:close.');
  return true;
}

function close() {
  const editor = findEditor();
  if (!editor?.batchmode) {
    say('green', 'OK    no Editor without a window has the project open.');
    return true;
  }
  if (runUnity(['close', projectRoot, '--timeout', `${closeTimeoutSeconds}`, '--no-banner'], { inherit: true }).status !== 0) {
    say('red', 'FAIL  the Editor did not close.');
    return false;
  }
  say('green', 'OK    the Editor is closed.');
  return true;
}

const actions = { open, close };
const action = actions[process.argv[2]];
if (!action || process.argv.length > 3) {
  say('red', 'FAIL  say open or close.');
  process.exit(1);
}
process.exit(action() ? 0 : 1);
