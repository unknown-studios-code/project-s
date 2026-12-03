# GitHub Actions Workflows for Project S

## Structure

```text
.github/
├── actions/
│   ├── ci-preflight/      # Fails early on missing CI variables
│   ├── lfs-setup/         # Caches and pulls Git LFS objects
│   ├── library-cache/     # Restores and saves the Unity Library folder
│   ├── unity-build/       # Builds a player or dedicated server with game-ci
│   └── unity-test/        # Runs Unity tests with game-ci
├── codeql/codeql-config.yml
├── rulesets/              # Repository rulesets (see rulesets/README.md)
├── workflows/
├── CODEOWNERS
├── dependabot.yml
└── labels.json          # Repository labels, synced by sync-labels.yml
```

## Workflows

| Workflow             | File                           | Trigger                                         | Job name (status check)                                 |
| -------------------- | ------------------------------ | ----------------------------------------------- | ------------------------------------------------------- |
| PR Check             | `pr-check.yml`                 | Pull request opened, edited, updated or labeled | `PR Check`                                              |
| Sync Labels          | `sync-labels.yml`              | Push to `main` changing `labels.json`, manual   | `Sync Labels`                                           |
| Format Check         | `format-check.yml`             | Pull request, push to `main`                    | `Format Check`, `EditorConfig Check`                    |
| CodeQL Analysis      | `codeql.yml`                   | Pull request and push to `main`, weekly         | `CodeQL Analysis (actions)`, `CodeQL Analysis (csharp)` |
| Secret Scan          | `secret-scan.yml`              | Every push, weekly                              | `Secret Scan`                                           |
| Windows Client Build | `unity-build-windows.yml`      | Pull request to `main`, manual                  | `Build Windows Client`                                  |
| macOS Client Build   | `unity-build-macos.yml`        | Pull request to `main`, manual                  | `Build macOS Client`                                    |
| Linux Server Build   | `unity-build-linux-server.yml` | Pull request to `main`, manual                  | `Build Linux Server`                                    |
| Edit Mode Tests      | `unity-tests-editmode.yml`     | Pull request to `main`, manual                  | `Unity Edit Mode Tests`                                 |
| Play Mode Tests      | `unity-tests-playmode.yml`     | Pull request to `main`, manual                  | `Unity Play Mode Tests`                                 |

### PR Check

Runs commitlint on the pull request title with the same `commitlint.config.mjs` the `commit-msg` hook uses, so commits and titles share one rule set: `type(scope): subject`, a scope from `scope-enum`, a lowercase subject, no final period and at most 72 characters. The `skip-title-check` label bypasses it.

It runs on `pull_request_target`, which checks out the base branch, never the pull request's code. Dependabot titles pass because `dependabot.yml` sets the `ci(deps)` and `build(deps)` prefixes.

### Sync Labels

Creates and updates every label in `.github/labels.json` with `gh label create --force`. It never deletes labels, so GitHub's default labels stay until removed by hand. Run it manually once after the repository is created.

### Format Check

- **Format Check** runs CSharpier on `Assets/_Project/Scripts`, Prettier on JSON, Markdown and YAML, stylelint on USS, `scripts/check-source.ps1` (comment forms, lambda subscriptions, `#pragma` reasons, BEM classes, ASCII identifiers) and `scripts/check-assets.ps1` (`.meta` files, Git LFS, file names).
- **EditorConfig Check** boots Unity to generate the C# project files through `ProjectS.Editor.Automation.SolutionSync.Sync`, then runs `dotnet format --verify-no-changes` so the rules in `.editorconfig` (naming, IDE analyzers, Unity analyzers, and the StyleCop, banned API and XML documentation analyzers that `Directory.Build.props` adds) are enforced.

### Secret Scan

Runs Betterleaks over the full history and blocks secret-shaped file extensions listed in `rulesets/push-rulesets/01-sensitive-files-protection.json`.

### Builds

- **Windows Client** builds `StandaloneWindows64` with the Mono backend on a Linux runner. An IL2CPP release build needs a Windows runner.
- **macOS Client** builds `StandaloneOSX` with the Mono backend on a Linux runner. A signed and notarized IL2CPP release build needs a macOS runner.
- **Linux Server** builds `StandaloneLinux64` with `-standaloneBuildSubtarget Server`, the headless authoritative server. The Dedicated Server package strips client-only content.

### Tests

Edit Mode and Play Mode tests run through `game-ci/unity-test-runner`, with code coverage and results uploaded as artifacts.

## Shared CI Variables

Set these under `Settings > Secrets and variables > Actions > Variables`:

| Variable                  | Example                                                            | Used by                                              |
| ------------------------- | ------------------------------------------------------------------ | ---------------------------------------------------- |
| `UNITY_VERSION`           | `6000.3.30f1`                                                      | Builds, tests, EditorConfig Check                    |
| `UNITY_CACHE_VERSION`     | `1`                                                                | Library cache key; bump it to invalidate every cache |
| `UNITY_COVERAGE_OPTIONS`  | `generateAdditionalMetrics;generateHtmlReport;generateBadgeReport` | Tests                                                |
| `CI_FETCH_DEPTH`          | `1`                                                                | Every checkout except Secret Scan                    |
| `ARTIFACT_RETENTION_DAYS` | `7`                                                                | Builds and tests                                     |
| `NODE_VERSION`            | `24`                                                               | Format Check                                         |

## Required Secrets

| Secret           | Purpose                                           |
| ---------------- | ------------------------------------------------- |
| `UNITY_LICENSE`  | Content of the Unity license file used by game-ci |
| `UNITY_EMAIL`    | Unity account email                               |
| `UNITY_PASSWORD` | Unity account password                            |

## Ruleset Integration

The main branch ruleset requires the job names in the table above. See `rulesets/README.md`.

## Notes

- Third-party actions are pinned by commit SHA where they run with secrets.
- Dependabot updates GitHub Actions and npm dependencies weekly.
- Release workflows (signed Windows and macOS IL2CPP clients, versioned server image) are not defined yet.
