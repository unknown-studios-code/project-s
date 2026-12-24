# Delivering a Unit

Run this after [verification.md](verification.md) passes. The order matters: auto-merge is enabled on the repository, so GitHub merges the moment the last required check turns green. Everything that gates the merge (proof, review) happens before step 3.

## 1. Code Review

Invoke the `code-review` skill on the unit's branch against `main`, at the level the `code-review` line of [../models.md](../models.md) gives.

Judge each finding on its merits. A real one goes to a fresh fix-round worker with the finding and its evidence; commit the fix through `create-commit`, then prove the unit again from rung 1 of [verification.md](verification.md) and review again. A finding you reject gets one line in the pull request's Key Technical Decisions saying why.

## 2. Pull Request

Invoke the `open-pull-request` skill on the unit's branch. It pushes, writes the title and body from the template, applies the labels and writes `Branch` and `Pull Request` to the Notion page. Open it ready for review, never as a draft.

Give it what only this run knows:

- The Verification section: the commands, the EditMode and PlayMode counts, the playtest's numbers per scenario, and what each capture proved, by path.
- Every decision the run made that the task left open, under Key Technical Decisions.
- For an epic's story unit, every task the branch delivers, so `open-pull-request` writes `Branch` and `Pull Request` on each task and on the story.

## 3. Arm Auto-Merge

```powershell
gh pr merge <n> --auto --rebase
```

Rebase is the only method that keeps the linear history the `main` ruleset requires and the one-commit-per-task history of a story unit. The repository deletes the head branch on merge.

## 4. Watch the Checks

Run `gh pr checks <n> --watch --fail-fast` in the background and wait for it to finish. It exits zero when every check passes.

**When a check fails:**

1. Read the failure: `gh run view <run-id> --log-failed`.
2. If the same workflow is also red on `main` (`gh run list --branch main --workflow <file> -L 1`), the failure is not this unit's. Disarm auto-merge and stop.
3. Otherwise, count a strike. Send the log to a fresh fix-round worker, commit the fix, prove the unit again from rung 1, push. Auto-merge stays armed across pushes. Watch again.
4. On the third strike, `gh pr merge <n> --disable-auto` and stop the run with the pull request open.

**When the branch is behind `main`** (the ruleset requires branches to be up to date), `gh pr update-branch <n> --rebase`, then watch again. Never resolve that with a force-push.

## 5. Merged

Wait until `gh pr view <n> --json state,mergedAt` reports `MERGED`. A green check run is not a merge. Then:

```powershell
git switch main
git pull --ff-only
```

## 6. Notion

Through `track-task`, after the merge and never before:

1. Each task the unit delivered: `Status` = `Done`. Confirm `Branch` and `Pull Request` landed; write them when they did not.
2. The story: `Done` when every one of its tasks is `Done` and none was skipped. A story unit's own `Branch` and `Pull Request` were written in step 2.
3. The epic: `Done` when every one of its stories is `Done`.

Read each page back; a setter's response is not proof. Then start the next unit from a fresh `main`.
