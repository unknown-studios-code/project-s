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
| Format Check         | `format-check.yml`             | Pull request, push to `main`                    | `Format Check`, `EditorConfig Check`                    |
| Secret Scan          | `secret-scan.yml`              | Pull request and push to `main`, weekly         | `Secret Scan`                                           |
| CodeQL Analysis      | `codeql.yml`                   | Pull request and push to `main`, weekly         | `CodeQL Analysis (actions)`, `CodeQL Analysis (csharp)` |
| Edit Mode Tests      | `unity-tests-editmode.yml`     | Pull request to `main`, manual                  | `Unity Edit Mode Tests`                                 |
| Play Mode Tests      | `unity-tests-playmode.yml`     | Pull request to `main`, manual                  | `Unity Play Mode Tests`                                 |
| Windows Client Build | `unity-build-windows.yml`      | Pull request to `main`, manual                  | `Build Windows Client`                                  |
| macOS Client Build   | `unity-build-macos.yml`        | Pull request to `main`, manual                  | `Build macOS Client`                                    |
| Linux Server Build   | `unity-build-linux-server.yml` | Pull request to `main`, manual                  | `Build Linux Server`                                    |
| Sync Labels          | `sync-labels.yml`              | Push to `main` changing `labels.json`, manual   | `Sync Labels`                                           |

### PR Check

Runs commitlint on the pull request title with the same `commitlint.config.mjs` the `commit-msg` hook uses, so commits and titles share one rule set: `type(scope): subject`, a scope from `scope-enum`, a lowercase subject, no final period and at most 72 characters. The `skip-title-check` label bypasses it.

It runs on `pull_request`, because GitHub blocks `pull_request_target` on public repositories by default, and checks out the base branch's commit, never the pull request's code, so a pull request cannot change the rules its title is checked against. Dependabot titles pass because `dependabot.yml` sets the `ci(deps)` and `build(deps)` prefixes.

### Format Check

- **Format Check** runs CSharpier on `Assets/_Project/Scripts`, Prettier on JSON, Markdown and YAML, stylelint on USS, `scripts/checks/source.mjs` (comment forms, lambda subscriptions, `#pragma` reasons, BEM classes, ASCII identifiers) and `scripts/checks/assets.mjs` (`.meta` files, Git LFS, file names).
- **EditorConfig Check** boots Unity to generate the C# project files through `ProjectS.Editor.Automation.SolutionSync.Sync`, then runs `dotnet format --verify-no-changes` so the rules in `.editorconfig` (naming, IDE analyzers, Unity analyzers, and the StyleCop, banned API and XML documentation analyzers that `Directory.Build.props` adds) are enforced.

### Secret Scan

Runs Betterleaks and blocks secret-shaped file extensions listed in `rulesets/push-rulesets/01-sensitive-files-protection.json`. Pull requests and pushes to `main` scan only the commits they add; the weekly run scans the full history. The extension step is the server-side block, because GitHub does not evaluate the push ruleset without a paid plan.

### Tests

Edit Mode and Play Mode tests run through `game-ci/unity-test-runner`, with code coverage and results uploaded as artifacts.

### Builds

- **Windows Client** builds `StandaloneWindows64` with the IL2CPP backend on a `windows-2022` runner, in the GameCI Windows IL2CPP container: IL2CPP for Windows builds only on Windows. GameCI's Windows script cannot set up the git credentials, so the job clones FishNet Pro on the runner into `Packages/` first, as an embedded package.
- **macOS Client** builds `StandaloneOSX` with the IL2CPP backend on a `macos-latest` runner, with Unity installed on the runner by Unity's standalone CLI before unity-builder runs: IL2CPP for macOS builds only on macOS, and unity-builder's own install goes through Unity Hub, whose version 4 no longer installs headless. Both clients pass `-standaloneBuildSubtarget Player`, because a Library restored from the Linux Server job would otherwise build a server. Signing and notarization are not set up yet.
- **Linux Server** builds `StandaloneLinux64` with `-standaloneBuildSubtarget Server`, the headless authoritative server. The Dedicated Server package strips client-only content.

### Sync Labels

Creates and updates every label in `.github/labels.json` with `gh label create --force`. It never deletes labels, so GitHub's default labels stay until removed by hand. Run it manually once after the repository is created.

## Shared CI Variables

These are set in the repository under `Settings > Secrets and variables > Actions > Variables`; the organization holds none. Change a value there and here together.

| Variable                  | Value         | Used by                                                                            |
| ------------------------- | ------------- | ---------------------------------------------------------------------------------- |
| `UNITY_VERSION`           | `6000.3.30f1` | Builds, tests, EditorConfig Check; must match `ProjectSettings/ProjectVersion.txt` |
| `UNITY_CACHE_VERSION`     | `v1`          | Library cache key; bump it (`v2`) to invalidate every cache                        |
| `UNITY_COVERAGE_OPTIONS`  | See below     | Tests                                                                              |
| `CI_FETCH_DEPTH`          | `1`           | Every checkout except Secret Scan                                                  |
| `ARTIFACT_RETENTION_DAYS` | `7`           | Builds and tests                                                                   |
| `NODE_VERSION`            | `24`          | Format Check                                                                       |

`UNITY_COVERAGE_OPTIONS` measures only the game's runtime assemblies, leaving out the tests, the Editor tools and the development-only debug UI:

```text
generateAdditionalMetrics;generateHtmlReport;generateBadgeReport;assemblyFilters:+ProjectS.*,-ProjectS.Tests.*,-ProjectS.Editor,-ProjectS.Client.UI.Debug
```

A new assembly under `ProjectS.*` is covered automatically; exclude it here only if it never ships.

## Required Secrets

| Secret              | Purpose                                                                                                                                                                          |
| ------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `UNITY_LICENSE`     | Content of the Unity license file used by game-ci                                                                                                                                |
| `UNITY_EMAIL`       | Unity account email                                                                                                                                                              |
| `UNITY_PASSWORD`    | Unity account password                                                                                                                                                           |
| `FISHNET_PRO_TOKEN` | Fine-grained personal access token with read-only `Contents` on `unknown-studios-code/fishnet-pro`, so Unity can resolve FishNet Pro in builds, tests and the EditorConfig Check |

The token expires on the date chosen when it was created; renew it before then, or every Unity job fails to resolve `com.firstgeargames.fishnet`.

## Ruleset Integration

The main branch ruleset requires the job names in the table above. See `rulesets/README.md`.

## Notes

- Third-party actions are pinned by commit SHA where they run with secrets.
- Dependabot updates GitHub Actions and npm dependencies weekly.
- Release workflows (signed Windows and macOS IL2CPP clients, versioned server image) are not defined yet.
