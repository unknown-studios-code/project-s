# Build & Tooling

## 1. Overview

Most of this project's rules are checks, not prose, and every check says what to change. The loop is: write the code, run the checks, and treat a failure message as the instruction.

- `npm run check` runs everything the CI Format Check runs: CSharpier (layout), `dotnet format` with `.editorconfig` (naming, IDE style, Unity analyzers, StyleCop, banned APIs, selected .NET rules, XML docs), Prettier, stylelint (USS), `scripts/check-source.ps1` (comment forms, subscriptions, UXML classes, ASCII identifiers) and `scripts/check-assets.ps1` (`.meta` files, Git LFS, file names).
- `npm run unity:test:editmode` runs the EditMode suite, including the architecture tests in `Tests/EditMode/Architecture/` (layers, headless types, networked types, naming semantics, serialization, singletons, subscriptions, commands, Unity messages, test conventions).
- Each project assembly compiles with warnings as errors (`csc.rsp`).

## 2. Cross-References

- **Code Style** → [unity-code-style.md](unity-code-style.md) (The judgment part of naming, methods, comments)
- **Architecture** → [unity-architecture.md](unity-architecture.md) (Layers and patterns)
- **Testing** → [unity-testing.md](unity-testing.md) (Writing tests, including new architecture tests)
- **File names** → [file-naming.md](file-naming.md)

## 3. Core Rules

- **Rule 1 (Compile Before Formatting):** Run `npm run unity:recompile` before `format` or `check`, and after adding a script, a folder or an `.asmdef`. `dotnet format` reads the `.csproj` files Unity generates during a compile, and a stale one makes it report or delete the wrong things. A compile that prints only the header line means zero errors and zero warnings.
- **Rule 2 (Format, Then Check):** `npm run format` fixes what tools can fix; `npm run check` reports what is left. If `check` still shows a CSharpier diff right after `format`, run `format` once more: `dotnet format` can rewrite a member that CSharpier then lays out.
- **Rule 3 (A Clean Console Is Not A Clean Check):** The analyzers, StyleCop, banned API lists and .NET rules come from `Directory.Build.props`, which only `dotnet format` and the IDE read; Unity compiles without them. The analyzer versions are pinned there, so every machine and CI run the same rules.
- **Rule 4 (Fix The Code, Not The Check):** Make a check pass by changing the code. Loosening a check (a `#pragma warning disable`, a lower severity in `.editorconfig`, an entry removed from a banned list, a skipped test, `HUSKY=0`) needs the user's approval first; when approved, a `#pragma` carries its reason on the same line, as in `Tests/EditMode/Architecture/ProjectAssemblies.cs`.
- **Rule 5 (A Repeated Correction Becomes A Check):** When the same correction is needed a second time, add a check instead of a paragraph, in this order of preference:
  1. an existing analyzer rule turned on in `.editorconfig`;
  2. an entry in `.config/banned-symbols/BannedSymbols.<Assembly>.txt` (`<doc id>;<what to do instead>`, one line per overload);
  3. an EditMode test in `Tests/EditMode/Architecture/` whose failure message states the fix;
  4. a pattern in `scripts/check-source.ps1` or `scripts/check-assets.ps1`, or a stylelint rule for USS.

  Prove the check with a temporary file that breaks it, then fix the existing occurrences, so no example of the old pattern remains to be copied. Write prose only when no check can express the rule.

- **Rule 6 (Run The Suites Through The Open Editor):** `npm run unity:test:editmode` and `npm run unity:test:playmode` compile first and refuse to run on a broken build. With the Editor open they run inside it; with it closed they fall back to `unity test`. Never start a batch-mode Unity while the Editor has the project open. Report the pass and fail counts.
- **Rule 7 (Editor-Owned Files Change Through The Editor):** `.meta`, `.asset`, `.prefab`, `.unity` and everything in `ProjectSettings/` are written by the Editor, and `.claude/settings.json` denies direct edits. Change them with `unity command` (for example `script eval` with `AssetDatabase`), or give the user the menu path and values. Delete an asset with `AssetDatabase.DeleteAsset`, which also removes its `.meta`.
- **Rule 8 (The Hook Is The Local Gate):** `pre-commit` checks Docker and the solution, refuses a staged script that no `.csproj` lists yet, runs `lint-staged` on the staged files (CSharpier, `dotnet format` fix, CSharpier again, `dotnet format` verify, Prettier, stylelint), then the Betterleaks secret scan. The hook skips the test suites and the source and asset checks; run `npm run check` and the EditMode suite before pushing. Treat a secret finding as a real leak until proven otherwise.
- **Rule 9 (Warnings Are Errors In Project Assemblies):** Each `ProjectS` assembly folder has a `csc.rsp` holding only `-warnaserror+`, so an unused variable or an obsolete API fails the compile while third-party code keeps its warnings. Unity reads every word of that file as an argument, so it holds no comments. A new assembly gets the same file.
- **Rule 10 (New Scripts Come From The Project Templates):** Create scripts through Create > Scripting (MonoBehaviour, ScriptableObject or Empty C# Script). The templates in `Assets/ScriptTemplates` leave out empty `Start`/`Update`, and `Editor/Tools/ScriptTemplateNamespace.cs` fills in the folder's namespace on import. Unity reads templates at startup, so a template change needs an Editor restart.
- **Rule 11 (Commit Only When Asked):** Leave changes in the working tree and report them. Commit or push only when the user asks, through the `create-commit` skill.

## 4. Quick Reference

```powershell
npm install                     # Husky hooks and dotnet tool restore
npm run unity:recompile         # compile through the open Editor; before format and check
npm run format                  # CSharpier + dotnet format + Prettier, rewriting files
npm run check                   # everything CI's Format Check runs, verify only
npm run unity:test:editmode     # EditMode suite, including the architecture tests
npm run unity:test:playmode     # PlayMode suite
npm run unity:console           # read the Editor console
```

| Symptom                                               | Cause                                                       | What to do                                     |
| :---------------------------------------------------- | :---------------------------------------------------------- | :--------------------------------------------- |
| `check` fails but the Unity Console is clean          | The rule comes from an analyzer Unity does not load         | Read the `check:dotnet` output (Rule 3)        |
| `check` stops at the first failing step               | The `check:*` steps run in a chain                          | Fix it, or run the later `check:*` step alone  |
| CSharpier diff right after `npm run format`           | `dotnet format` rewrote a member after CSharpier ran        | Run `npm run format` again (Rule 2)            |
| `using` directives vanished, or a new file is ignored | Stale `.csproj`                                             | `npm run unity:recompile`, then retry (Rule 1) |
| `RS0030` on a call                                    | Banned API; the message says what to use instead            | Use the replacement (Rule 4)                   |
| `IDE0010` remains after `npm run format`              | A `switch` misses enum members or a `default`               | Write the cases yourself; format does not      |
| Commit fails on the Docker check                      | Docker Desktop is not running; the secret gate fails closed | Start Docker Desktop and retry                 |
| Commit fails: a script is not in any `.csproj`        | The Editor has not compiled the new script yet              | `npm run unity:recompile`, then retry          |
| Compile error for a warning (CS0168, CS0618...)       | `csc.rsp` turns warnings into errors in project assemblies  | Fix the warning (Rule 9)                       |
