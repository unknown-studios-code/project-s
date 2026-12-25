# Improving a Task

Run this when a task is verified. The code works; the question is whether it is in the shape it should stay in. The loop ends when a reviewer that wrote none of it says OK to the exact code that merges.

## A Round

**1. Review.** Dispatch one fresh `architecture-reviewer`, with its line of [../models.md](../models.md). Its brief:

- The commit, the task's goal, and what the next tasks of the story will build on it.
- The scope. **Round 1**: the modules the task touched and whatever calls them directly. **Later rounds**: what changed since the last round, and the candidates still open.
- The round's number, and every earlier candidate with what was decided and why (`npm run task:record -- show` has them).

**2. Explore.** Read the list. Dispatch one `architecture-explorer` for each candidate, all in one message: they only read, so they run in parallel. Each gets its own candidate word for word, the commit and the task's goal, and not the others.

**3. Decide.** You decide, from the explorers' evidence:

| The explorer found                                                     | Do                                                                                               |
| :--------------------------------------------------------------------- | :----------------------------------------------------------------------------------------------- |
| The claims hold, and the gain is one you can name for the coming tasks | It                                                                                               |
| Most of the gain in a smaller change, or in a test                     | The smaller one                                                                                  |
| A claim it rests on is false, or the gain is only taste                | Nothing, and note why                                                                            |
| It would change how the game plays                                     | It, only when the GDD or a rule says which way is right; otherwise into the report, with options |
| It needs an approval, or cannot be undone once players have it         | Park the task                                                                                    |

Note every decision with its reason: `npm run task:record -- note <task> "C2 rejected: ..."`. The next reviewer reads it.

**4. Build.** One accepted candidate at a time, each by a fresh `task-worker` on the `fix-round` line, with the explorer's design in its brief. An improvement changes the shape and not the game: every behavior an old test checked is checked by a new one before the old one goes.

**5. Prove and commit.** Go through [verification.md](verification.md) from rung 1. The verifier is needed again when the change reaches something a player sees; otherwise the scenarios its explorer named are enough until the last round. Then commit it alone, through `create-commit`, with `Related: PJST-<n>`. `Implements:` stays with the commits that built the task, because a resumed run reads it to know which tasks exist.

**6. Again.** A new reviewer looks at the new commit.

## Old Problems

A candidate of `old` origin, or a bug that was there before the task, is fixed on the same branch, as a commit of its own. It needs no pull request and no Notion task.

- **At most three for each task**, the ones with the most to gain. What the task created or made worse does not count toward the three and is always fixed.
- The rest goes into the report, with the reviewer's evidence.

## When It Ends

- **`VERDICT: OK`** for the code as it is: pass `architecture` with what the reviewer said it looked at. An OK with no account of what was examined is not one; send a fresh reviewer.
- **After five rounds** without one: a strong candidate of `task` origin that is still open keeps the task from merging, so park it with the question of whether to go on. When only `old` ones are open, pass the gate and put them in the report.

A rejected candidate may come back once, and only with evidence that is new. A reviewer that raises it again without any has not read the brief: ignore that candidate and count the round.

An OK holds for the code it was given to. When a later step changes the code (a bug-review finding, a failed check), the record opens the gate again: a fresh reviewer gets that change alone as its scope.
