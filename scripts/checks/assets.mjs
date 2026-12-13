// Asset and file-name checks. Run by `npm run check:assets`, `npm run check` and the CI Format Check.
// Each finding prints the path and what to change; any finding exits with code 1.
//   testMetaPairing      every file and folder under Assets has its .meta, and no .meta is orphaned
//   testLfsStorage       binary files go through Git LFS, and LFS files are real pointers
//   testContentNames     names under Assets/_Project follow .claude/rules/file-naming.md
//   testRepositoryNames  files and folders outside the Unity folders are kebab-case
import { spawnSync } from 'node:child_process';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const projectRoot = resolve(dirname(fileURLToPath(import.meta.url)), '../..');

// Name lists compare without case; name patterns are case-sensitive.
const pascalName = /^[A-Z][A-Za-z0-9]*([._][A-Z0-9][A-Za-z0-9]*)*$/;
const allowedFolderNames = new Set(['_project', 'build profiles']);
const fixedFileNames = new Set(['csc.rsp', 'link.xml']);
const contentPrefixes = {
  '.mat': ['M_'],
  '.prefab': ['PF_'],
  '.anim': ['A_'],
  '.controller': ['AC_'],
  '.mask': ['AM_'],
  '.shader': ['SH_'],
  '.shadergraph': ['SG_'],
  '.vfx': ['VFX_'],
  '.fbx': ['SM_', 'SK_'],
  '.blend': ['SM_', 'SK_'],
  '.obj': ['SM_', 'SK_'],
  '.png': ['T_', 'UI_', 'ICO_'],
  '.tga': ['T_', 'UI_', 'ICO_'],
  '.psd': ['T_', 'UI_', 'ICO_'],
  '.jpg': ['T_', 'UI_', 'ICO_'],
  '.exr': ['T_', 'UI_', 'ICO_'],
  '.tif': ['T_', 'UI_', 'ICO_'],
};
const audioExtensions = new Set(['.wav', '.ogg', '.mp3', '.aif', '.aiff', '.flac']);
const audioPrefixes = { music: 'MUS_', sfx: 'SFX_', vo: 'VO_' };
const textureSuffixes = /_(BaseColor|Normal|Mask|Emission|Ramp)$/;
const audioFolder = 'Assets/_Project/Content/Audio/';
const uxmlFolder = 'Assets/_Project/Content/UI/UXML/';
const ussFolder = 'Assets/_Project/Content/UI/USS/';
const uiDebugFolder = 'Assets/_Project/Content/UI/Debug/';
const kebabName = /^[._]?[a-z0-9]+([-.][a-z0-9]+)*$/;
const toolFileNames = new Set(
  [
    'README.md',
    'CLAUDE.md',
    'AGENTS.md',
    'SKILL.md',
    'CODEOWNERS',
    'LICENSE',
    'Directory.Build.props',
    'Directory.Build.targets',
    'CodeMetricsConfig.txt',
  ].map((name) => name.toLowerCase()),
);
const toolFilePattern = /^BannedSymbols(\.[A-Z][A-Za-z]*)*\.txt$/;
const unityFolders = /^(Assets|Packages|ProjectSettings|UserSettings)\//i;

let findings = 0;

function finding(path, message) {
  console.log(`${path}: ${message}`);
  findings++;
}

// Runs git in the project root. Returns its exit code and output lines; stderr joins them when asked.
function git(args, { withStderr = false } = {}) {
  const result = spawnSync('git', args, { cwd: projectRoot, encoding: 'utf8', maxBuffer: 256 * 1024 * 1024 });
  if (result.error) {
    throw result.error;
  }
  const output = withStderr ? `${result.stdout}${result.stderr}` : result.stdout;
  const lines = output.split('\n').map((line) => line.replace(/\r$/, ''));
  if (lines.at(-1) === '') {
    lines.pop();
  }
  return { status: result.status, lines };
}

const byNameIgnoringCase = (a, b) => {
  const [lowerA, lowerB] = [a.toLowerCase(), b.toLowerCase()];
  if (lowerA !== lowerB) {
    return lowerA < lowerB ? -1 : 1;
  }
  return a < b ? -1 : a > b ? 1 : 0;
};

const fileName = (path) => path.slice(path.lastIndexOf('/') + 1);
const directoryName = (path) => (path.includes('/') ? path.slice(0, path.lastIndexOf('/')) : '');

// The extension with its dot, or '' when there is none.
function extension(path) {
  const name = fileName(path);
  const dot = name.lastIndexOf('.');
  return dot >= 0 ? name.slice(dot) : '';
}

function nameWithoutExtension(path) {
  const name = fileName(path);
  const dot = name.lastIndexOf('.');
  return dot >= 0 ? name.slice(0, dot) : name;
}

// Unity ignores hidden names and names ending in ~, so they have no .meta.
const ignoredByUnity = (path) => path.split('/').some((segment) => segment.startsWith('.') || segment.endsWith('~'));

// Every folder under Assets that holds one of the files.
function assetFolders(files) {
  const folders = new Set();
  for (const file of files) {
    let parent = directoryName(file);
    while (parent && parent !== 'Assets') {
      folders.add(parent);
      parent = directoryName(parent);
    }
  }
  return folders;
}

// The folder directly under Content/Audio (Music, SFX or VO), or '' for audio stored anywhere else.
function audioKind(file) {
  if (!file.startsWith(audioFolder)) {
    return '';
  }
  const rest = file.slice(audioFolder.length);
  const slash = rest.indexOf('/');
  return slash > 0 ? rest.slice(0, slash) : '';
}

// Missing and orphaned .meta files.
function testMetaPairing(files, fileSet, folders) {
  for (const file of files) {
    if (file.endsWith('.meta') || ignoredByUnity(file)) {
      continue;
    }
    if (!fileSet.has(`${file}.meta`)) {
      finding(
        file,
        'has no .meta. Let the Editor import it (focus the Editor or run npm run unity:recompile), then commit the .meta with it.',
      );
    }
  }

  for (const folder of [...folders].sort(byNameIgnoringCase)) {
    if (!ignoredByUnity(folder) && !fileSet.has(`${folder}.meta`)) {
      finding(folder, 'folder has no .meta. Let the Editor import it, then commit the folder .meta.');
    }
  }

  for (const meta of files.filter((file) => file.endsWith('.meta'))) {
    const asset = meta.slice(0, -'.meta'.length);
    if (!fileSet.has(asset) && !folders.has(asset)) {
      finding(
        meta,
        'is orphaned: its asset is gone. Delete the asset through the Editor (AssetDatabase.DeleteAsset), which removes both.',
      );
    }
  }
}

// Binary files outside Git LFS, and broken LFS pointers.
function testLfsStorage() {
  const binaryInIndex = git(['ls-files', '--eol', '--', 'Assets'])
    .lines.filter((line) => /^i\/-text\s/.test(line))
    .map((line) => line.slice(line.indexOf('\t') + 1));

  // Paths go in as arguments, in batches, to stay under the command-line length limit.
  for (let start = 0; start < binaryInIndex.length; start += 100) {
    for (const line of git(['check-attr', 'filter', '--', ...binaryInIndex.slice(start, start + 100)]).lines) {
      const [path, , ...value] = line.split(': ');
      if (value.join(': ') !== 'lfs') {
        finding(
          path,
          'is binary but not stored through Git LFS. Add its extension to .gitattributes with filter=lfs, then re-add the file.',
        );
      }
    }
  }

  if (spawnSync('git-lfs', ['version'], { stdio: 'ignore' }).error) {
    console.log('warning: git-lfs is not installed, so LFS pointers were not checked.');
    return;
  }

  const fsck = git(['lfs', 'fsck', '--pointers'], { withStderr: true });
  if (fsck.status !== 0) {
    for (const line of fsck.lines) {
      finding('git lfs fsck --pointers', line);
    }
  }
}

// PascalCase names, content prefixes and suffixes, UI file locations and two-digit variants.
function testContentNames(files, folders) {
  const projectFiles = files.filter(
    (file) => file.startsWith('Assets/_Project/') && !file.endsWith('.meta') && !ignoredByUnity(file),
  );
  const viewNames = new Set(
    projectFiles.filter((file) => file.startsWith(uxmlFolder) && file.endsWith('.uxml')).map(nameWithoutExtension),
  );
  const uiHomes = { '.uxml': uxmlFolder, '.uss': ussFolder };

  for (const folder of [...folders].filter((path) => path.startsWith('Assets/_Project/')).sort(byNameIgnoringCase)) {
    const name = fileName(folder);
    if (!pascalName.test(name) && !allowedFolderNames.has(name.toLowerCase())) {
      finding(folder, 'folder name is not PascalCase (no spaces or dashes). [.claude/rules/file-naming.md]');
    }
  }

  for (const file of projectFiles) {
    const name = nameWithoutExtension(file);
    const fileExtension = extension(file).toLowerCase();

    if (fixedFileNames.has(fileName(file).toLowerCase())) {
      continue;
    }

    if (!pascalName.test(name)) {
      finding(
        file,
        'file name is not PascalCase parts joined by _ or . (no spaces or dashes). [.claude/rules/file-naming.md]',
      );
      continue;
    }

    const uiHome = uiHomes[fileExtension];
    if (uiHome && !file.startsWith(uiHome) && !file.startsWith(uiDebugFolder)) {
      finding(
        file,
        `move it to ${uiHome} (or ${uiDebugFolder} for test and debug UI). [.claude/rules/unity-ui-toolkit.md Rule 1]`,
      );
    }

    if (!file.startsWith('Assets/_Project/Content/')) {
      continue;
    }

    if (Object.hasOwn(contentPrefixes, fileExtension)) {
      const prefixes = contentPrefixes[fileExtension];
      if (!prefixes.some((prefix) => name.startsWith(prefix))) {
        finding(file, `content of this type starts with ${prefixes.join(' or ')}. [.claude/rules/file-naming.md]`);
      } else if (name.startsWith('T_') && !textureSuffixes.test(name)) {
        finding(
          file,
          'texture names end with the map: _BaseColor, _Normal, _Mask, _Emission or _Ramp. [.claude/rules/file-naming.md]',
        );
      }
    } else if (audioExtensions.has(fileExtension)) {
      const kind = audioKind(file).toLowerCase();
      const prefixes = Object.hasOwn(audioPrefixes, kind) ? [audioPrefixes[kind]] : Object.values(audioPrefixes);
      if (!prefixes.some((prefix) => name.startsWith(prefix))) {
        finding(file, `audio here starts with ${prefixes.join(' or ')}. [.claude/rules/file-naming.md]`);
      }
    } else if (fileExtension === '.uss' && file.startsWith(ussFolder) && !file.startsWith(`${ussFolder}Shared/`)) {
      if (!viewNames.has(name)) {
        finding(
          file,
          `has no ${name}.uxml in ${uxmlFolder}. Name a view's USS after its UXML, or move a stylesheet shared by several views to ${ussFolder}Shared/. [.claude/rules/unity-ui-toolkit.md Rule 1]`,
        );
      }
    }

    if (/[A-Za-z]\d$/.test(name)) {
      finding(file, 'variants and sequences use two digits (Attack01, not Attack1). [.claude/rules/file-naming.md]');
    }
  }
}

// kebab-case names outside Assets, Packages, ProjectSettings and UserSettings.
function testRepositoryNames() {
  const repositoryPaths = new Set();
  for (const file of git(['ls-files', '--cached', '--others', '--exclude-standard']).lines) {
    if (unityFolders.test(file)) {
      continue;
    }
    let path = '';
    for (const segment of file.split('/')) {
      path = path ? `${path}/${segment}` : segment;
      repositoryPaths.add(path);
    }
  }

  for (const path of [...repositoryPaths].sort(byNameIgnoringCase)) {
    const name = fileName(path);
    if (!kebabName.test(name) && !toolFileNames.has(name.toLowerCase()) && !toolFilePattern.test(name)) {
      finding(
        path,
        'name is not kebab-case (lowercase words joined by -). Rename it, or add it to the tool names in scripts/checks/assets.mjs if a tool requires it. [.claude/rules/file-naming.md Rule 6]',
      );
    }
  }
}

const files = [
  ...new Set(git(['ls-files', '--cached', '--others', '--exclude-standard', '--', 'Assets']).lines),
].sort(byNameIgnoringCase);
const fileSet = new Set(files);
const folders = assetFolders(files);

testMetaPairing(files, fileSet, folders);
testLfsStorage();
testContentNames(files, folders);
testRepositoryNames();

if (findings > 0) {
  const useColor = Boolean(process.stdout.isTTY) && !process.env.NO_COLOR;
  console.log('');
  console.log(useColor ? `\u001b[31mcheck:assets: ${findings} finding(s).\u001b[0m` : `check:assets: ${findings} finding(s).`);
  process.exit(1);
}

console.log('check:assets: no findings.');
