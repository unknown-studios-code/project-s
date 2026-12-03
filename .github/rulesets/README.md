# GitHub Rulesets for Project S

This directory contains the repository rulesets aligned with Project S's branch strategy and CI pipeline.

## Structure

```text
.github/rulesets/
├── branch-rulesets/
│   └── 01-main-protection.json
├── push-rulesets/
│   └── 01-sensitive-files-protection.json
├── tag-rulesets/
│   └── 01-release-tags-protection.json
└── README.md
```

## Branch Strategy Alignment

The project follows a lightweight GitHub Flow process:

- `main` is the only long-lived protected branch.
- `feat/*`, `fix/*`, and `tech/*` are short-lived topic branches, named after the Notion task or story they deliver (`feat/PJST-12`, `tech/PJSS-4`).
- All changes merge back into `main` through pull requests, by rebase: squash and merge commits are turned off in the repository settings, so every commit reaches `main` as written and must pass commitlint on its own.

## Configured Rulesets

### Main Branch Protection

- File: `branch-rulesets/01-main-protection.json`
- Target: `refs/heads/main`
- Required status checks:
  - Pull request: `PR Check`
  - Static analysis: `Format Check`, `EditorConfig Check`, `Secret Scan`, `CodeQL Analysis (actions)`, `CodeQL Analysis (csharp)`
  - Tests: `Unity Edit Mode Tests`, `Unity Play Mode Tests`
  - Builds: `Build Windows Client`, `Build macOS Client`, `Build Linux Server`
- No review is required: the project is run by one developer, who merges their own pull requests after the checks pass.
- `Secret Scan` runs on pull requests to `main`, so pull requests from forks receive it too.
- Additional protections:
  - block force-push
  - require linear history
  - block deletion

### Sensitive Files Protection

- File: `push-rulesets/01-sensitive-files-protection.json`
- Scope: entire repository
- Blocks generic secret files and signing assets such as `.key`, `.pem`, `.p12`, `.pfx` and `.keystore`.
- Enforces `100 MB` max file size and `255` max path length.
- Push rulesets need a paid GitHub plan for organization-owned repositories. Without one, GitHub does not evaluate this file. Its extension list is still enforced by `secret-scan.yml` ("Block secret-shaped file extensions") and by the `.husky/pre-commit` hook, which read it directly.

### Release Tag Protection

- File: `tag-rulesets/01-release-tags-protection.json`
- Target: `refs/tags/v*`
- Protects creation, deletion, updates, and requires signed tags.

## Importing Rulesets

### GitHub UI

1. Open the repository settings.
2. Go to `Settings > Rules > Rulesets`.
3. Create or import each JSON file from this directory.

### GitHub CLI

```bash
gh api repos/<owner>/<repo>/rulesets \
  --method POST \
  --input .github/rulesets/branch-rulesets/01-main-protection.json

gh api repos/<owner>/<repo>/rulesets \
  --method POST \
  --input .github/rulesets/push-rulesets/01-sensitive-files-protection.json

gh api repos/<owner>/<repo>/rulesets \
  --method POST \
  --input .github/rulesets/tag-rulesets/01-release-tags-protection.json
```

## Notes

- Rulesets must use the workflow job names, not the combined `Workflow / Job` label shown in the GitHub UI.
- If a release branch or a hotfix lane is introduced later, add a separate ruleset for it.
