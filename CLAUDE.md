# CLAUDE.md

## Project

Project S is a server-authoritative action MMORPG for PC. Legendary Uniques exist once per server and can be lost, and the whole server unites to break each divine Aegis that seals the next Domain. The design source is the GDD in Notion, read through `/read-gdd`; its Glossary decides the name of every game term in code.

The code is four layers, one assembly each: Simulation (pure C# rules) ← Shared (network contracts) ← Client and Server. The server decides every outcome, and the client sends intent and shows results.

## Tech Stack

Versions come from `ProjectSettings/ProjectVersion.txt` and `Packages/manifest.json`; read those rather than this table when a version decides something.

| Layer         | Choice                                                                                                                    |
| :------------ | :------------------------------------------------------------------------------------------------------------------------ |
| Engine        | Unity 6000.3.30f1, URP 17.3.0                                                                                             |
| Targets       | Windows and macOS clients (Steam), a dedicated Linux server                                                               |
| Local server  | `npm run dev:server`: a development build for the developer's OS; load tests and production run Linux                     |
| Multiplayer   | FishNet Pro 4.7.4 from a tag of the private `unknown-studios-code/fishnet-pro` repository, authoritative dedicated server |
| Game rules    | Plain C# in `ProjectS.Simulation`: no engine, ticks and UTC timestamps passed in                                          |
| Dependencies  | Constructors and serialized fields, a composition root in the server bootstrap; no DI framework                           |
| Persistence   | PostgreSQL with an append-only unique ledger: specified in the GDD, not in the repository yet                             |
| Configuration | Server config files for tunable values; ScriptableObjects only for immutable definitions                                  |
| Input         | Input System 1.20.2                                                                                                       |
| UI            | UI Toolkit (UXML, USS), MVP with plain C# Presenters                                                                      |
| Text          | Localization 1.5.14, `pt-BR` and `en`                                                                                     |
| Spawning      | `UnityEngine.Pool` with `maxSize` set; FishNet's pool for `NetworkObject`s                                                |
| Tests         | Unity Test Framework 1.6.0 (EditMode, PlayMode); `npm run playtest`: a dedicated server and two clients at 150 ms         |
| Editor bridge | `com.unity.pipeline` 1.0.1: `unity command`, `unity recompile` and `unity test` against the open Editor                   |
| Checks        | CSharpier, `dotnet format` with pinned analyzers and banned API lists, Prettier, stylelint, cspell                        |

Each row replaces something the banned lists and tests reject: the legacy Input Manager, uGUI, `Resources.Load`, scene searches, singletons and `InstanceFinder`, local time, and `Instantiate` during play. Reaching for one of them needs the user's approval and a stated reason.

## Rules

A rule file loads when you read or edit a file its `paths:` match; `build-and-tooling.md` is always loaded. `file-naming.md` matches only content folders, so open it by path before naming or creating an asset. Rules marked with a check name are enforced by that check, whose failure message is the instruction.

Verify every change with `npm run format`, then `npm run check` (both recompile through the open Editor first) and `npm run unity:test:editmode`, and report the pass and fail counts. A clean Unity Console is not a clean check. A change to how the game plays is also played: `npm run playtest`. Never ask the user to run, play or look at something you can check yourself.

| Rule                    | Covers                                                                                               | Use it when                                              |
| :---------------------- | :--------------------------------------------------------------------------------------------------- | :------------------------------------------------------- |
| `build-and-tooling.md`  | The format and check chain, hooks, warnings as errors, adding a check, editor-owned files            | Formatting, committing, or a hook or CI check fails      |
| `unity-architecture.md` | Layers and references, determinism and wall-clock time, configuration, patterns, singletons, records | Placing code, adding a dependency, choosing a pattern    |
| `unity-code-style.md`   | Names, Glossary terms, events (`Raise`/`On`), method and type size, fields, switches, comments       | Naming anything or shaping a type or method              |
| `unity-netcode.md`      | Intent and validation, networked types, the tick, combat, replication, large fights, failure paths   | Writing anything replicated or validated on the server   |
| `unity-performance.md`  | Hot paths, allocation, pooling, lookups, collections, profiling                                      | Writing code that runs per tick, per entity or per frame |
| `unity-testing.md`      | Which suite, test shape, asserts, determinism, fakes, architecture tests, milestone suites           | Writing a test, or a test itself is suspect              |
| `unity-ui-toolkit.md`   | File layout, BEM, USS limits, View and Presenter, callbacks, virtualized lists, debug UI             | Building a screen or a custom control                    |
| `unity-localization.md` | Text from tables, display formatting, announcements, placeholders                                    | Showing any text to players                              |
| `file-naming.md`        | Content name pattern, type prefixes, texture suffixes, kebab-case outside `Assets/`                  | Naming or creating an asset, or a file outside `Assets/` |

## Skills

Work runs Notion (PJSE, PJSS, PJST) → branch (see Branch Naming) → commits → pull request → merge by the author once the checks pass. The skills perform each step and own its conventions, Conventional Commits with a mandatory scope among them, so invoke the skill instead of formatting by hand.

| Skill                | Does                                                                            | Invoke when                                               |
| :------------------- | :------------------------------------------------------------------------------ | :-------------------------------------------------------- |
| `/read-gdd`          | Resolves a GDD chapter to its Notion page and fetches it                        | Design intent or a game term is needed                    |
| `/update-gdd`        | Edits a GDD chapter, the Glossary or the version in Notion                      | A design decision must be written into the GDD            |
| `/refine-task`       | Writes an epic, story, task or bug into Notion from the project templates       | Scoping work before any code is written                   |
| `/track-task`        | Looks up and updates PJSE, PJSS and PJST pages                                  | A task ID is mentioned, or its status, branch or PR moves |
| `/create-commit`     | Stages and commits with the mandatory scope and footer trackers                 | Committing anything                                       |
| `/open-pull-request` | Opens, updates and labels the pull request from the template, with Notion sync  | Opening or updating a pull request                        |
| `/start-task`        | Implements an epic, story or task end to end, through merged PRs and Done pages | Only when the user runs it; never invoked on its own      |

**A message that asks to change how the game plays is a run too**, with or without a task ID ("make the jump higher"). Read `.claude/skills/start-task/SKILL.md` and follow it: write the Notion task first, update the GDD and every related task, then build, prove and deliver it on the task's branch. A question, a review, or a change to tooling and documents is not.

`/start-task` delegates to the agents in `.claude/agents/`: `task-worker` builds, `task-verifier` plays the result, `architecture-reviewer` and `architecture-explorer` judge its shape. Their models are in `.claude/skills/start-task/models.md`.

## Branch Naming

Every branch is `<prefix>/<ID>`, cut from `main` and merged back through a pull request. The ID is the Notion page the branch delivers: `PJST-<n>` for one task, `PJSS-<n>` for a whole story.

| Prefix  | Task `Type` | Example        |
| :------ | :---------- | :------------- |
| `feat/` | `Feature`   | `feat/PJST-12` |
| `fix/`  | `Bug`       | `fix/PJST-30`  |
| `tech/` | `Tech`      | `tech/PJSS-4`  |

These three are the only prefixes. A story branch takes `feat/` when any of its tasks is a `Feature`, else `fix/` when any is a `Bug`, else `tech/`. `tech` is a branch prefix only: commits and pull request titles keep the Conventional Commits types in `commitlint.config.mjs`. Once the branch exists, write its name to the page's `Branch` property through `/track-task`.

## Boundaries

- **`.meta`, `.asset`, `.prefab`, `.unity` and `ProjectSettings/` are the Editor's to write.** The deny rules in `.claude/settings.json` protect their GUIDs: change them through `unity command` (`AssetDatabase.DeleteAsset`, `RenameAsset`, `script eval`), and read the value back before saying it landed.
- **`project-s.slnx` and the `ProjectS.*.csproj` files are generated and untracked.** Change the `.asmdef` and run `npm run unity:recompile`, never the generated files.
- **Start a batch-mode Unity only when no Editor has the project open.** The `npm run unity:*` scripts choose the open Editor or batch mode for you.
- **Packages, plugins, project settings and checks are the user's call.** Ask before adding a dependency (`DependencyAllowlistTests`), changing a project or build setting, or loosening a check; `.claude/settings.json` asks before edits to the check files.
- **Write player-facing text only as a `PLACEHOLDER` entry in the localization tables.** The developer writes the final text, and no AI-written text ships.
- **Server-only data never reaches the client build**, and records keep IDs, not names (`unity-architecture.md` Rules 4 and 14).
- **Never commit, push or open a pull request unless asked.** A request for a pull request is a request to push. Starting a run, with `/start-task` or with a message that asks for a change to the game, is a request to branch, commit, push, open and auto-merge its pull requests.
