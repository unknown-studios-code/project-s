// Claude Code PostToolUse hook for Edit and Write. Formats the file just edited with the tool that owns its layout,
// so the agent never reads back unformatted code. Formatting failures are left to npm run check, so this always
// exits 0. See .claude/settings.json.
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { relative } from 'node:path';

const input = JSON.parse(readFileSync(0, 'utf8'));
const filePath = input?.tool_input?.file_path;
const projectDir = process.env.CLAUDE_PROJECT_DIR ?? process.cwd();

if (!filePath) {
  process.exit(0);
}

const file = relative(projectDir, filePath).replace(/\\/g, '/');
if (file.startsWith('..')) {
  process.exit(0);
}

const formatters = [
  { test: /^Assets\/_Project\/Scripts\/.+\.cs$/, command: 'dotnet', args: ['csharpier', 'format', '--ignore-path', '.formatterignore', file] },
  { test: /^Assets\/_Project\/.+\.uss$/, command: 'npx', args: ['stylelint', '--fix', '--allow-empty-input', file] },
  { test: /\.(json|md|mdc|ya?ml)$/, command: 'npx', args: ['prettier', '--write', '--ignore-path', '.formatterignore', file] },
];

const formatter = formatters.find((candidate) => candidate.test.test(file));
if (formatter) {
  spawnSync(formatter.command, formatter.args, { cwd: projectDir, shell: true, stdio: 'ignore', timeout: 60000 });
}

process.exit(0);
