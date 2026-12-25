---
name: create-commit
description: >-
  Stage changes and create git commits in the Project S repository following the project's Conventional Commits convention with mandatory scopes, footer trackers, and multi-line message handling in PowerShell and Bash. Use whenever the user asks to create a commit, commit changes, write a commit message, or mentions committing — even if they don't explicitly mention formatting or conventions.
---

# Project S: Create Commit

This skill **creates the commit**. Composing the message is a step, not the deliverable. Unless the user explicitly asks for a message only ("just draft the message", "what should the commit message be?"), always finish by running `git commit` and reporting the resulting commit hash and subject.

## Execution Workflow

Run these steps in order:

1. **Inspect the working tree** — run `git status --short` and `git diff --stat` (plus `git diff --staged --stat` when something is already staged) to see what changed.
2. **Read the actual diff** — run `git diff` / `git diff --staged` for the relevant files so the body describes real changes, not assumptions.
3. **Resolve trackers** — if a task ID (`PJSE`/`PJSS`/`PJST`) is known or the branch name encodes one (`feat/PJST-12`), use the `track-task` skill to fetch task metadata for the footers. If no ID can be resolved, ask before adding footer references.
4. **Stage** — stage only files that belong to this commit. Use `git add <path>` with explicit paths; use `git add -A` only when the user asked to commit everything or the whole tree clearly belongs together. Never stage unrelated in-progress work without asking. Do not format or scan by hand: the `pre-commit` hook runs `lint-staged` (CSharpier, `dotnet format`, Prettier), the sensitive-file block and the Betterleaks secret scan for you, on exactly what you staged.
5. **Compose the message** — follow the format rules below.
6. **Humanize the prose** — invoke the `humanizer:humanizer` skill on the body's prose: the explanation and the bullet text. It rewrites wording only. The subject line, the `type(scope):` prefix, section titles, footers, identifiers, paths and code stay exactly as composed, and the line limits still apply afterwards.
7. **Create the commit** — run the commit command with the body as a multi-line argument (see Running the Commit Command). Never write the message to a temporary file, and **do not set `HUSKY=0`** — the hooks are meant to run.
8. **Verify** — run `git log -1 --stat` and report the commit hash, subject, and file count back to the user.
9. **Do not push** — pushing requires explicit user approval. Offer it as a next step instead.

### Splitting Commits

If the working tree contains clearly unrelated changes, propose a split into multiple commits, confirm the grouping with the user, then create each commit in sequence with its own staged file set.

### Inside a Run

A `/start-task` run commits without asking, because starting it was the request. The branch and the run record give the IDs, the lead decides the split, and what this file would ask is decided from the diff. A commit that builds a task has `Implements: PJST-<n>`. One that improves it, or fixes an older problem on the way, has `Related: PJST-<n>`, because a resumed run reads `Implements:` to know which tasks exist. A scope that does not exist yet is the one question left: the run parks it.

### When Commits Fail

- The hook fails on formatting: `lint-staged` already rewrote and re-staged what it could, so read its output — what remains is something no formatter fixes, usually a line over 160 characters. Fix it by hand and retry.
- The hook fails on the Docker check: start Docker Desktop and retry. Never work around it with `HUSKY=0`.
- The hook fails on a secret finding: stop and report it. Treat it as a real leak until proven otherwise; never force the commit through.
- The `commit-msg` hook fails: commitlint names the broken rule. Fix the message and retry; never bypass it.
- Nothing staged: report it and stop; do not create an empty commit.
- Merge conflicts or a dirty rebase state: stop and report; do not force past them.

## Commit Message Format

Every commit message must follow this structure:

```
type(scope): subject

[body]

[optional footer(s)]
```

Every part is mandatory except the footers. Separate subject, body, and footers with blank lines. Wrap body and footer lines at 72 characters; `commitlint` rejects any line over 72.

**Subject** — `type(scope): subject`, all lowercase, imperative mood (`add`, `fix`, `remove`), specific, no trailing period, at most 72 characters. Not past tense (`added`), not vague (`update code`, `fix bug`).

**Body** — explains what changed and why, never repeats the subject.

**Sections** — at least one titled section with bullet points, e.g. `Implementation:`, `Tests:`, `Performance:`, `Fixes:`, `Configuration:`. Pick titles that fit the commit; bullets start uppercase.

## Allowed Types

| Type       | Description                                               |
| :--------- | :-------------------------------------------------------- |
| `feat`     | A new feature (MINOR version bump)                        |
| `fix`      | A bug fix (PATCH bump)                                    |
| `docs`     | Documentation only changes                                |
| `style`    | Changes that do not affect the meaning of the code        |
| `refactor` | A code change that neither fixes a bug nor adds a feature |
| `perf`     | A code change that improves performance (PATCH bump)      |
| `test`     | Adding missing tests or correcting existing tests         |
| `build`    | Changes to the build system or external dependencies      |
| `ci`       | Changes to CI configuration files and scripts             |
| `chore`    | Other changes that do not modify source or test files     |
| `revert`   | Reverts a previous commit                                 |

## Project S Scopes

The scope list lives in one place: the `scope-enum` rule of `commitlint.config.mjs`, which the `commit-msg` hook enforces. Read it from there; do not keep a copy. Pick the scope that matches the affected area:

- A gameplay feature (`combat`, `characters`, `items`, `creatures`) wins over the layer it touches: a combat change spread across `Simulation`, `Shared`, `Client` and `Server` is `combat`.
- Use `app` only for changes that span the whole repository.

If no scope fits, ask whether one should be added to `scope-enum` rather than forcing the closest one.

## Allowed Footers

Only use these footer labels:

| Footer        | Format                         |
| :------------ | :----------------------------- |
| `Implements:` | `PJST-XX`                      |
| `Part of:`    | `PJSS-X`                       |
| `Related:`    | `PJSE-XX`, `PJST-XX`, `PJSS-X` |

Identifier meanings:

- `PJSE`: epic identifiers
- `PJSS`: story identifiers
- `PJST`: task identifiers

Footer rules:

- Use one footer per line.
- Keep the label exactly as written.
- Include all relevant references when available.
- Do not invent other footer labels.
- Add no `Co-Authored-By` trailer: `.claude/settings.json` turns commit attribution off for this project.
- If task or story identifiers are not provided, ask before adding footer references.
- If identifiers don't match the expected patterns, ask whether the convention should be updated.

## Example

```
feat(combat): add server-side dodge validation

Validate dodge timing on the server so a client cannot claim
invulnerability frames it did not earn.

Implementation:
- Add dodge window rules to the Simulation combat model
- Reject dodge requests outside the window on the server

Tests:
- Add edit mode coverage for dodge window boundaries

Implements: PJST-42
Part of: PJSS-8
Related: PJSE-2
```

## Running the Commit Command

**Let the hooks run.** The Commitizen `prepare-commit-msg` hook exits immediately when git already has a message, which is always the case below. Disabling Husky only skips the formatting and secret gates, so do not do it.

Pass the subject in the first `-m` and the entire body plus footers in a second `-m` — git inserts the blank line between them. Never chain one `-m` per line, and never write the message to a temporary file. Supplying `-m` is also what keeps Commitizen out of the way, so the two rules reinforce each other.

**Never pipe `git commit` through `head`, `Select-Object -First` or any filter that truncates output.** A truncated pipe can hide the commitlint rejection and leave you reporting a commit that was not checked. Read the full output, or redirect it to a file and read that.

PowerShell (this project's default shell on Windows) — use a literal here-string so `$` and backticks stay verbatim; the terminator `'@` must start at column 1:

```powershell
$body = @'
Body paragraph.

Implementation:
- First change description

Implements: PJST-42
'@
git commit -m "type(scope): subject" -m $body
```

Bash / Git Bash / zsh on macOS — embed the newlines inside the quoted argument:

```bash
git commit -m "type(scope): subject" -m "Body paragraph.

Implementation:
- First change description

Implements: PJST-42"
```

Never mix the two shells' quoting: a PowerShell here-string is a syntax error in bash, and a bash heredoc does nothing in PowerShell.

## Pre-flight

Before running the command, confirm: only the intended files are staged, the message satisfies the format rules above, the scope is in `scope-enum`, footers use only `Implements` / `Part of` / `Related`, there is no `Co-Authored-By` trailer, and the message is inline rather than in a file. `HUSKY=0` must not be set — the hooks are the gates.

After it runs, confirm the commit exists (`git log -1 --stat`) and report the hash, subject, and file count — plus the fact that nothing was pushed.
