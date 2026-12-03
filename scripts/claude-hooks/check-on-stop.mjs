// Claude Code Stop hook. When the working tree has C# changes under Assets/_Project/Scripts, runs the fast checks
// (CSharpier and check:source) before the agent ends its turn; exit code 2 sends the findings back so it fixes them.
// The full npm run check and the test suites stay explicit steps. See .claude/settings.json.
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';

const input = JSON.parse(readFileSync(0, 'utf8'));
const projectDir = process.env.CLAUDE_PROJECT_DIR ?? process.cwd();

// The agent is already continuing because of this hook; let it stop instead of looping.
if (input?.stop_hook_active) {
  process.exit(0);
}

const run = (command) =>
  spawnSync(command, { cwd: projectDir, shell: true, encoding: 'utf8', timeout: 120000 });

const status = run('git status --porcelain --untracked-files=all -- Assets/_Project/Scripts');
const touchesScripts = status.stdout.split('\n').some((line) => line.trim().endsWith('.cs'));
if (!touchesScripts) {
  process.exit(0);
}

const findings = [];
for (const check of ['npm run --silent check:csharpier', 'npm run --silent check:source']) {
  const result = run(check);
  if (result.status !== 0) {
    findings.push(`${check}\n${result.stdout}${result.stderr}`.trim());
  }
}

if (findings.length > 0) {
  process.stderr.write(`Fix these before ending the turn:\n\n${findings.join('\n\n')}\n`);
  process.exit(2);
}

process.exit(0);
