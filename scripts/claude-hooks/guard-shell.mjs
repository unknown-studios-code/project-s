// Claude Code PreToolUse hook for Bash and PowerShell. Blocks the commands that skip the project's gates or
// break the open Editor; exit code 2 sends the message back to the agent. See .claude/settings.json.
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const input = JSON.parse(readFileSync(0, 'utf8'));
const command = input?.tool_input?.command ?? '';
const projectDir = process.env.CLAUDE_PROJECT_DIR ?? process.cwd();

const guards = [
  {
    pattern: /\bHUSKY\s*=\s*['"]?0\b|\$env:HUSKY\s*=\s*['"]?0\b/,
    message: 'HUSKY=0 skips the format and secret gates. Fix what the hook reports instead (build-and-tooling.md Rule 4).',
  },
  {
    pattern: /--no-verify\b|\bgit\s+commit\b[^|;&]*\s-n\b/,
    message: '--no-verify skips the format and secret gates. Fix what the hook reports instead (build-and-tooling.md Rule 4).',
  },
  {
    pattern: /\bgit\s+push\b[^|;&]*\s(--force\b|--force-with-lease\b|-f\b)/,
    message: 'Force-pushing rewrites shared history. Ask the user to do it if it is really needed.',
  },
];

for (const guard of guards) {
  if (guard.pattern.test(command)) {
    process.stderr.write(guard.message + '\n');
    process.exit(2);
  }
}

const startsBatchUnity = /-batchmode\b/.test(command);
if (startsBatchUnity && existsSync(join(projectDir, 'Temp', 'UnityLockfile'))) {
  process.stderr.write(
    'The Editor has the project open (Temp/UnityLockfile). Use npm run unity:recompile or npm run unity:test:* instead of a batch-mode Unity (build-and-tooling.md Rule 6).\n',
  );
  process.exit(2);
}

process.exit(0);
