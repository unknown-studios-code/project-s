// Source checks that no analyzer covers, over Assets/_Project/Scripts (C#) and Assets/_Project (UXML).
// Run by `npm run check:source`, `npm run check` and the CI Format Check. Each finding prints the file, the
// line and what to change; findings exit with code 1. Type length is checked by TypeSizeTests.
import { readdirSync, readFileSync } from 'node:fs';
import { dirname, join, relative, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const projectRoot = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const scriptsRoot = join(projectRoot, 'Assets/_Project/Scripts');
const contentRoot = join(projectRoot, 'Assets/_Project');

// A word character as .NET regular expressions define \w, letters of every script included.
const W = String.raw`[\p{L}\p{Mn}\p{Nd}\p{Pc}]`;

// Line patterns in C#: TODO without a task ID, FIXME/HACK/XXX, comment banners, #pragma without a reason,
// commented-out code.
const csharpChecks = [
  {
    pattern: new RegExp(String.raw`//\s*TODO(?!\s\(PJS[EST]-\d+\):\s\S)`),
    message: 'TODO without a task ID. Write "// TODO (PJST-12): what is left", or delete it.',
  },
  {
    pattern: new RegExp(String.raw`//\s*(FIXME|HACK|XXX)\b`),
    message: 'Use "// TODO (PJST-12): ..." for unfinished work, or "// WORKAROUND: ..." to explain a deliberate one.',
  },
  {
    pattern: new RegExp(String.raw`^\s*(//\s*[-=*#/~+]{4,}|/\*{2,}\s*[-=*#~+]{3,})`),
    message: 'Decorative comment banner. Delete it; split the file or the type if it needs sections.',
  },
  {
    pattern: new RegExp(String.raw`^\s*#pragma\s+warning\s+disable\b(?!.*//\s*\S)`),
    message:
      'State the reason on the same line: #pragma warning disable ID // why the rule does not apply here. Ask the user first. [.claude/rules/build-and-tooling.md Rule 4]',
  },
  {
    pattern: new RegExp(String.raw`^\s*//(?!/).*[;{}]\s*$`),
    message: 'Commented-out code. Delete it; git keeps the history. [.claude/rules/unity-code-style.md Rule 10]',
  },
];

// A lambda or anonymous method subscribed to an event, RegisterCallback or AddListener.
const lambdaSubscription = new RegExp(
  String.raw`\+=\s*((async|static)\s+)*(\([^)]*\)|${W}+)\s*=>|\+=\s*delegate\b|\b(RegisterCallback(<[^>]+>)?|RegisterValueChangedCallback|AddListener)\(\s*((async|static)\s+)*(\([^)]*\)|${W}+)\s*=>`,
  'iu',
);

// A class name passed to AddToClassList, RemoveFromClassList, EnableInClassList or ToggleInClassList.
const classListCall = new RegExp(
  String.raw`\b(AddToClassList|RemoveFromClassList|EnableInClassList|ToggleInClassList)\(\s*"([^"]*)"`,
  'g',
);

// Class names in UXML class attributes, in BEM kebab-case like the USS selectors stylelint checks.
const uxmlClassAttribute = /class="([^"]*)"/g;
const uxmlMessage = 'UXML class names are BEM in kebab-case: block__element--modifier.';
const classPattern = /^[a-z][a-z0-9]*(-[a-z0-9]+)*(__[a-z0-9]+(-[a-z0-9]+)*)?(--[a-z0-9]+(-[a-z0-9]+)*)?$/;

// A string or char literal, or the start of a comment.
const codeToken = new RegExp(String.raw`//|/\*|@?\$?"(?:\\.|""|[^"\\])*"|'(?:\\.|[^'\\])'`);

let findings = 0;

function finding(file, lineNumber, message) {
  console.log(`${file}:${lineNumber}: ${message}`);
  findings++;
}

// Files with an extension under a folder, in name order, skipping hidden names.
function filesWithExtension(root, extension) {
  const files = [];
  const entries = readdirSync(root, { withFileTypes: true })
    .filter((entry) => !entry.name.startsWith('.'))
    .sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0));

  for (const entry of entries) {
    const path = join(root, entry.name);
    if (entry.isDirectory()) {
      files.push(...filesWithExtension(path, extension));
    } else if (entry.isFile() && entry.name.endsWith(extension)) {
      files.push(path);
    }
  }
  return files;
}

function relativePath(path) {
  return relative(projectRoot, path).replaceAll('\\', '/');
}

// Lines as .NET ReadLines gives them: UTF-8 without the BOM, split on \r\n, \r or \n.
function readLines(path) {
  const lines = new TextDecoder('utf-8').decode(readFileSync(path)).split(/\r\n|\r|\n/);
  if (lines.at(-1) === '') {
    lines.pop();
  }
  return lines;
}

// One C# line without strings and comments: the code, whether a block comment is still open, and whether
// a // comment follows code.
function codeOnly(line, inBlockComment) {
  let code = '';
  let rest = line;

  while (rest.length > 0) {
    if (inBlockComment) {
      const end = rest.indexOf('*/');
      if (end < 0) {
        return { code, inBlockComment: true, hasTrailingComment: false };
      }
      rest = rest.slice(end + 2);
      inBlockComment = false;
      continue;
    }

    const match = codeToken.exec(rest);
    if (match === null) {
      code += rest;
      break;
    }

    code += rest.slice(0, match.index);
    if (match[0] === '//') {
      return { code, inBlockComment, hasTrailingComment: code.trim().length > 0 };
    }
    if (match[0] === '/*') {
      inBlockComment = true;
    }
    rest = rest.slice(match.index + match[0].length);
  }

  return { code, inBlockComment, hasTrailingComment: false };
}

// Joins a line to the previous one when that line ends in += or (, as CSharpier wraps long subscriptions.
function joinWrappedSubscription(previousCode, code) {
  return /(\+=|\()\s*$/.test(previousCode) ? `${previousCode} ${code}` : code;
}

function invalidClassNames(classes) {
  return classes.split(/\s+/).filter((name) => name && !classPattern.test(name));
}

for (const file of filesWithExtension(scriptsRoot, '.cs')) {
  const relativeFile = relativePath(file);
  let lineNumber = 0;
  let inBlockComment = false;
  let previousCode = '';

  for (const line of readLines(file)) {
    lineNumber++;

    for (const check of csharpChecks) {
      if (check.pattern.test(line)) {
        finding(relativeFile, lineNumber, check.message);
      }
    }

    const codeLine = codeOnly(line, inBlockComment);
    const { code } = codeLine;
    inBlockComment = codeLine.inBlockComment;
    if (/[^\x00-\x7F]/.test(code)) {
      finding(
        relativeFile,
        lineNumber,
        'Non-ASCII character outside strings and comments. Use ASCII letters and digits in identifiers.',
      );
    }

    if (lambdaSubscription.test(joinWrappedSubscription(previousCode, code))) {
      finding(
        relativeFile,
        lineNumber,
        'Subscribe a named method, so the matching -=, UnregisterCallback or RemoveListener can remove it. [.claude/rules/unity-architecture.md Rule 10]',
      );
    }
    previousCode = code;

    const isPreprocessorLine = code.trimStart().startsWith('#');
    if (codeLine.hasTrailingComment && !isPreprocessorLine) {
      finding(
        relativeFile,
        lineNumber,
        'Comment after code. Put it on its own line above the code it explains. [.claude/rules/unity-code-style.md Rule 10]',
      );
    }

    for (const match of line.matchAll(classListCall)) {
      for (const className of invalidClassNames(match[2])) {
        finding(
          relativeFile,
          lineNumber,
          `'${className}': class names are BEM in kebab-case: block__element--modifier. [.claude/rules/unity-ui-toolkit.md Rule 2]`,
        );
      }
    }
  }
}

for (const file of filesWithExtension(contentRoot, '.uxml')) {
  const relativeFile = relativePath(file);
  let lineNumber = 0;

  for (const line of readLines(file)) {
    lineNumber++;

    for (const match of line.matchAll(uxmlClassAttribute)) {
      for (const className of invalidClassNames(match[1])) {
        finding(relativeFile, lineNumber, `'${className}': ${uxmlMessage}`);
      }
    }
  }
}

if (findings > 0) {
  const useColor = Boolean(process.stdout.isTTY) && !process.env.NO_COLOR;
  console.log('');
  console.log(useColor ? `\u001b[31mcheck:source: ${findings} finding(s).\u001b[0m` : `check:source: ${findings} finding(s).`);
  process.exit(1);
}

console.log('check:source: no findings.');
