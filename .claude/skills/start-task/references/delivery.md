# Delivering a Unit

Run this when every task of the unit is through [architecture.md](architecture.md). The order matters: auto-merge is enabled on the repository, so GitHub merges the moment the last required check turns green. Everything that gates the merge happens before step 4.

## 1. Bug Review

Invoke the `code-review` skill on the unit's branch against `main`, at the level the `code-review` line of [../models.md](../models.md) gives, with `--include-pre-existing`: without it, a bug that was there before is left out, and [old problems](architecture.md#old-problems) are fixed too.

Judge each finding on its merits. A real one goes to a fresh fix-round worker with the finding and its evidence, comes with the test that would have caught it, and goes through [verification.md](verification.md); then review again. A finding you reject gets a note in the record saying why, and one line in the pull request's Key Technical Decisions.

Pass `reviewed` when a review of the code as it is leaves nothing to fix.

## 2. The Whole Game

A mechanic breaks its neighbours, so every scenario is played, over three runs each:

```bash
npm run playtest:build
npm run playtest -- --all
npm run task:record -- pass <tasks> playtest
```

It takes about twenty minutes: run it in the background, with nothing else working the machine. Then `npm run task:record -- show`. A gate that opened again because of a fix (`checks`, `verified`, `architecture`) is passed again now, with the code as it is.

## 3. Pull Request

Invoke the `open-pull-request` skill on the unit's branch. It pushes, writes the title and body from the template, applies the labels and writes `Branch` and `Pull Request` to the Notion page. Open it ready for review, never as a draft.

Give it what only this run knows:

- The Verification section: the counts of both suites, each scenario's verdict and its main numbers, and what the verifier saw, with the captures by path.
- Every decision the run made that the task left open, and each improvement with its reason, under Key Technical Decisions.
- For an epic's story unit, every task the branch delivers, so `open-pull-request` writes `Branch` and `Pull Request` on each task and on the story.

## 4. Arm Auto-Merge

```bash
gh pr merge <n> --auto --rebase
```

Rebase is the only method that keeps the linear history the `main` ruleset requires and the commits of a unit apart. The repository deletes the head branch on merge.

## 5. Watch the Checks

Run `gh pr checks <n> --watch --fail-fast` in the background: its end wakes you. It exits zero when every check passes.

**When a check fails:**

1. Read the failure: `gh run view <run-id> --log-failed`.
2. If the same workflow is also red on `main` (`gh run list --branch main --workflow <file> -L 1`), the failure is not this unit's. Disarm auto-merge and park the unit's tasks with the question.
3. Otherwise, count a strike. Send the log to a fresh fix-round worker, take the fix through the gates that opened again, commit and push. Auto-merge stays armed across pushes. Watch again.
4. On the third strike, `gh pr merge <n> --disable-auto` and park the unit's tasks, with what each strike showed.

**When the branch is behind `main`** (the ruleset requires branches to be up to date), `gh pr update-branch <n> --rebase`, then watch again. Never resolve that with a force-push. When what came in changed the game, the gates open again.

## 6. Merged

Wait until `gh pr view <n> --json state,mergedAt` reports `MERGED`. A green check run is not a merge. Then:

```bash
git switch main
git pull --ff-only
npm run task:record -- pass <tasks> merged --pull-request <n>
```

## 7. Notion

Through `track-task`, after the merge and never before:

1. Each task the unit delivered: `Status` = `Done`. Confirm `Branch` and `Pull Request` landed; write them when they did not.
2. The story: `Done` when every one of its tasks is `Done`. A story unit's own `Branch` and `Pull Request` were written in step 3.
3. The epic: `Done` when every one of its stories is `Done`.

Read each page back; a setter's response is not proof. Pass `notion` with what was read. Then start the next unit from a fresh `main`.
