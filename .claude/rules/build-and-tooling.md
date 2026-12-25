# Build & Tooling

Most of this project's rules are checks, and every check says what to change: write the code, run the checks, and treat a failure message as the instruction.

- `npm run check` recompiles through the open Editor, then runs what the CI Format Check and EditorConfig Check jobs run: CSharpier (layout), `dotnet format` with `.editorconfig` (naming, IDE style, Unity analyzers, StyleCop, banned APIs, selected .NET rules, XML docs), Prettier, stylelint (USS), `scripts/checks/source.mjs` (comment forms, subscriptions, UXML classes, ASCII identifiers) `scripts/checks/assets.mjs` (`.meta` files, Git LFS, file names) and cspell (`cspell.json`: GDD Glossary terms, forbidden third-party names).
- `npm run unity:test:editmode` runs the EditMode suite, including every test in `Tests/EditMode/Architecture/`.
- Each project assembly compiles with warnings as errors (`csc.rsp`).

## Rules

- **Rule 1 (Compile Before Formatting):** `npm run format` and `npm run check` recompile through the open Editor first, because `dotnet format` reads the `.csproj` files Unity generates during a compile and a stale one makes it report or delete the wrong things. With the Editor closed they skip the compile and use the last `.csproj` files. Run `npm run unity:recompile` yourself after adding a script, a folder or an `.asmdef`. A compile that prints only the header line means zero errors and zero warnings.
- **Rule 2 (Format, Then Check):** `npm run format` fixes what tools can fix in one pass (`dotnet format`, then CSharpier, then Prettier); `npm run check` reports what is left.
- **Rule 3 (A Clean Console Is Not A Clean Check):** The analyzers, StyleCop, banned API lists and .NET rules come from `Directory.Build.props`, which only `dotnet format` and the IDE read; Unity compiles without them. The analyzer versions are pinned there, so every machine and CI run the same rules.
- **Rule 4 (Fix The Code, Not The Check):** Make a check pass by changing the code. Loosening a check (a `#pragma warning disable`, a lower severity in `.editorconfig`, an entry removed from a banned list or an allowlist, a skipped test, `HUSKY=0`, `--no-verify`) needs the user's approval first; when approved, a `#pragma` carries its reason on the same line, as in `Tests/EditMode/Architecture/ProjectAssemblies.cs`.
- **Rule 5 (A Repeated Correction Becomes A Check):** When the same correction is needed a second time, add a check instead of a paragraph, in this order of preference:
  1. an existing analyzer rule turned on in `.editorconfig`;
  2. an entry in `.config/banned-symbols/BannedSymbols.<List>.txt` (`<doc id>;<what to do instead>`, one line per overload);
  3. an EditMode test in `Tests/EditMode/Architecture/` whose failure message states the fix (`IlInstructions` reads method bodies);
  4. a pattern in `scripts/checks/source.mjs` or `scripts/checks/assets.mjs`, or a stylelint rule for USS.

  Prove the check with a temporary file that breaks it, then delete the file and fix the existing occurrences, so no example of the old pattern remains to be copied. Write prose only when no check can express the rule.

- **Rule 6 (Run The Suites Through The Open Editor):** `npm run unity:test:editmode` and `npm run unity:test:playmode` compile first and refuse to run on a broken build. With the Editor open they run inside it; with it closed they fall back to `unity test`. `npm run unity:batch:open` opens the project without a window for a whole stretch of work, and every script that talks to an open Editor works with it. Start a batch-mode Unity only when no Editor has the project open. Report the pass and fail counts.
- **Rule 7 (Editor-Owned Files Change Through The Editor):** `.meta`, `.asset`, `.prefab`, `.unity` and everything in `ProjectSettings/` are written by the Editor, and `.claude/settings.json` denies direct edits. Change them with `unity command` (for example `script eval` with `AssetDatabase`), or give the user the menu path and values. Delete an asset with `AssetDatabase.DeleteAsset` and rename it with `AssetDatabase.RenameAsset`, which keep the `.meta` in step.
- **Rule 8 (The Hooks Are The Local Gate):** `pre-commit` checks Docker and the solution, refuses a staged script that no `.csproj` lists yet, runs `lint-staged` on the staged files (`dotnet format` fix, CSharpier, `dotnet format` verify, cspell, Prettier, stylelint), then the Betterleaks secret scan and the secret-shaped extension block. `pre-push` runs `check:source` and `check:assets`, then Git LFS. The hooks skip the test suites; run the EditMode suite before pushing. Treat a secret finding as a real leak until proven otherwise.
- **Rule 9 (Warnings Are Errors In Project Assemblies):** Each `ProjectS` assembly folder has a `csc.rsp` holding only `-warnaserror+`, so an unused variable or an obsolete API fails the compile while third-party code keeps its warnings. Unity reads every word of that file as an argument, so it holds no comments. A new assembly gets the same file.
- **Rule 10 (New Scripts Match The Template):** A `.cs` you create with a file tool skips the Editor's script template, so match it: the namespace is `ProjectS.` plus the folder path (`NamespaceFolderTests`), there are no empty `Start` or `Update` methods, and one type per file named after it. Then run `npm run unity:recompile`, so the Editor imports the file, writes its `.meta` and lists it in a `.csproj`.
- **Rule 11 (Commit Only When Asked):** Leave changes in the working tree and report them. Commit or push only when the user asks, through the `create-commit` skill; a request for a pull request is a request to push.
- **Rule 12 (Scripts Are Node):** Project scripts are `.mjs` files run by Node, which every npm script already needs, so one file serves macOS, Windows and Linux CI. Write a new one in Node too, not PowerShell or a shell script, and start child processes with an argument array rather than a shell command line.

- **Rule 13 (A Run Ends By Its Record):** During a `/start-task` run, `scripts/claude-hooks/keep-run-going.mjs` refuses a stop while the run's record (`npm run task:record -- show`) has open work. Do the work, park the task that waits for the user, or record the user's own words that stop the run; never edit the record by hand.

## When A Check Fails

| Symptom                                               | Cause                                                       | What to do                                     |
| :---------------------------------------------------- | :---------------------------------------------------------- | :--------------------------------------------- |
| `check` fails but the Unity Console is clean          | The rule comes from an analyzer Unity does not load         | Read the `check:dotnet` output (Rule 3)        |
| `check` stops at the first failing step               | The `check:*` steps run in a chain                          | Fix it, or run the later `check:*` step alone  |
| `using` directives vanished, or a new file is ignored | Stale `.csproj`                                             | `npm run unity:recompile`, then retry (Rule 1) |
| `RS0030` on a call                                    | Banned API; the message says what to use instead            | Use the replacement (Rule 4)                   |
| `IDE0010` or `IDE0072` remains after `npm run format` | A `switch` misses enum members or a `default`               | Write the cases yourself; format does not      |
| `CA1502` on a method                                  | Cyclomatic complexity over `.config/CodeMetricsConfig.txt`  | Split the method                               |
| Commit fails on the Docker check                      | Docker Desktop is not running; the secret gate fails closed | Start Docker Desktop and retry                 |
| Commit fails: a script is not in any `.csproj`        | The Editor has not compiled the new script yet              | `npm run unity:recompile`, then retry          |
| Compile error for a warning (CS0168, CS0618...)       | `csc.rsp` turns warnings into errors in project assemblies  | Fix the warning (Rule 9)                       |
