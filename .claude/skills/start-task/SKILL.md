---
name: start-task
description: >-
  Implement a Project S epic, story, or task from its Notion ID (PJSE/PJSS/PJST) end to end: reads the hierarchy, grounds it against the repository, delegates each task to a fresh task-worker agent, proves the result in the Unity Editor, then opens, auto-merges, and closes one pull request per branch and marks the Notion pages Done. Runs unattended until the work is merged or a stop condition is hit. Use when the user runs /start-task with an epic, story, or task ID, a Notion URL, or a branch name.
argument-hint: "PJSE-n, PJSS-n, or PJST-n; a Notion page URL; or a branch like feat/PJST-12. Empty uses the current branch."
disable-model-invocation: true
---

# Project S: Start Task

This skill **delivers the work**. It ends with merged pull requests and Done pages in Notion, not with a plan in chat.

You are the **lead**. You own intake, grounding, the plan, every brief, the review of every diff, verification, git, the pull requests and Notion. A `task-worker` agent writes the code and tests of one task at a time. You never write the implementation yourself, and the worker never touches git or Notion.

## Non-negotiables

- **First message:** restate the goal (the ID, its title, what will exist when the run ends) and proceed.
- **Show the plan once, then run.** After the plan is shown, keep going without asking until every unit is merged or a stop condition in [Stops](#stops) fires. Reversible work never waits for the user.
- **Copy the workflow below into the todo list** before step 1, with one entry per task and per unit, and keep it current.
- **One task-worker per task, always fresh.** A fix round is a new worker with the original brief, the previous worker's report, and the finding to fix.
- **One Unity Editor, one writer.** Workers run one at a time; never dispatch two in parallel. The Editor compiles and tests for one caller.
- **Auto-merge is armed only after the unit is proven and reviewed.** Once armed, GitHub merges on the last green check, so nothing may gate after it.
- **Never weaken a gate to finish.** No admin merge, no `--no-verify`, no `HUSKY=0`, no skipped test, no relaxed check. A gate that cannot be passed is a stop.

## Principles

Each line names when it applies and what it changes.

- **Laziness Protocol.** Sizing a task's change. The smallest diff that meets the acceptance criteria; no abstraction a second caller has not asked for.
- **Ground Before You Build.** Reading a task. Paths, type names, folders and snippets in a Notion page were written before the code existed: they are intent, not identifiers. Resolve them against the repository before a brief names them.
- **Sequence Work into Verifiable Units.** Ordering the run. Each branch is a unit that ends in proof and a merge before the next begins, so a failure is always in the last unit.
- **Prove It Works.** Before arming auto-merge. Verify against the running Editor and the real tests, not against "it compiles" or a worker's report. An inconclusive or wrong-surface check is not a pass.
- **Fix Root Causes.** A red check, a failing test, a review finding. Trace it to where the system first went wrong and fix it there; a guard is a fix only when the state it handles is legitimate.
- **Test Behavior, Not Implementation.** Briefing tests. Assert what the code's callers observe, so the test breaks when the behavior does and survives a refactor.
- **Make Operations Idempotent.** Every step. Running `/start-task` again with the same ID converges on the same end state; see [Resuming](#resuming).
- **Guard the Context Window.** Large reads. Workers carry the implementation context; the lead keeps the plan, the grounding table and the evidence.
- **Never Block on the Human.** A reversible choice the task leaves open. Make it, record it in the PR's Key Technical Decisions, and move on. Ask only for what [Stops](#stops) lists.

## Scope

The ID's prefix decides what a **unit** is. A unit is one branch, one pull request and one verification.

| Input            | Units                                              | Commits in a unit         |
| :--------------- | :------------------------------------------------- | :------------------------ |
| `PJSE-n` (epic)  | One per story, in story order: `<prefix>/PJSS-<n>` | One per task              |
| `PJSS-n` (story) | One per task, in task order: `<prefix>/PJST-<n>`   | As many as the task needs |
| `PJST-n` (task)  | One: `<prefix>/PJST-<n>`                           | As many as the task needs |

The prefix comes from Branch Naming in `CLAUDE.md`: the task's `Type`, or for a story branch the precedence that section gives.

A Notion URL resolves to its page's ID. A branch name gives its ID. With no argument, take the ID from `git branch --show-current`; on `main` with no argument, ask for the ID.

## Workflow

```
- [ ] 1. Preconditions
- [ ] 2. Load the hierarchy
- [ ] 3. Ground and plan (shown once)
- [ ] 4. For each unit: branch, then for each task: brief, worker, review, commit
- [ ] 5. For each unit: prove, review, pull request, auto-merge, merged, Notion
- [ ] 6. Report
```

### 1. Preconditions

Stop and say what is wrong when any of these fails. Never stash, reset or discard anything to make one pass.

- `git status --short` is empty.
- On `main`, and `git fetch origin` then `git status -sb` shows `main` level with `origin/main`. Pull with `--ff-only` when it is only behind.
- The Notion MCP answers (`track-task`'s precondition) and `gh auth status` passes. Note the Notion user the MCP runs as (`notion-get-self`): it is the `Assignee` of every page this run moves to `In progress`.
- `unity status --project-path .` shows the Editor open on this project. Without it, Play Mode proof is impossible: stop.
- The last run of every required workflow on `main` is green (`gh run list --branch main -L 20`). A check that is already red on `main` would block every merge: report it and stop.

Before resuming an interrupted run, the branch of that run may be checked out instead of `main`; see [Resuming](#resuming).

### 2. Load the hierarchy

Use the `track-task` skill for every read: query by `userDefined:ID`, never by search.

1. Fetch the given page. For an epic, read its `Stories` relation and fetch each story; for a story or an epic, read each story's `Tasks` relation and fetch each task.
2. Drop pages whose `Status` is `Done` or `Cancelled`.
3. For each remaining task, read the body: description, Definition of Done, acceptance criteria, Technical Refinement, dependencies.
4. Read the GDD chapters the pages mention, through `read-gdd`. For an epic, start from its `Documentation` relation.
5. **Classify each task as ready or skipped.** Skip a task that has no Definition of Done or acceptance criteria, depends on a question still open in GDD chapter 19, or depends on a skipped task. A skipped task stays `Not started` and goes to the report with a recommendation to run `/refine-task`. When the input is a single task and it is skipped, stop here.

### 3. Ground and plan

**Order.** Stories by the dependencies their bodies state, then by ID. Tasks the same way, breaking ties by layer: Simulation, Shared, Server, Client, then Editor tooling.

**Ground** every concrete name in the ready tasks before a brief uses it:

1. List the folders under `Assets/_Project/Scripts/` that the tasks touch, and read their `.asmdef` files.
2. Search for each type the tasks name, and its obvious synonyms, to find whether it already exists under another name.
3. Read one or two neighbouring files in each destination folder for the established naming and structure.
4. Note which `.claude/rules/` files govern each task's files, by their `paths:`. `file-naming.md` applies to any content asset.
5. Invoke the `unity:using-unity` skill once, and from its index pick, for each task, the Unity skills whose topic the task touches (for example `create-ui` for a screen, `localize-unity-project` for table entries, `unity-pipeline` for Editor commands). Read each chosen skill file far enough to know what it would have the worker do, and note every step that conflicts with [Unity skills](#unity-skills).
6. Decide each task's **playtest scenario**. A task that adds or changes a _mechanic_ extends the automated playtest, whether or not its page asks for it. A mechanic is anything a player does, or has done to them, in real time: movement, an attack, a skill, a dodge, a creature's behavior, or a value that tunes one. Read [references/playtest.md](references/playtest.md), then write down the scenario the task adds or extends and the numbers it must print. Every other task gets "none" and the reason.

**Show the plan once**, then go straight to step 4:

- The tree: epic → stories → tasks, each with ID, title, ready or skipped, its unit, its Unity skills, and its playtest scenario or "none".
- The units in order, each with its branch name.
- The grounding table:

  | Task says        | Actual target                                            | Why                               |
  | :--------------- | :------------------------------------------------------- | :-------------------------------- |
  | `DodgeSystem.cs` | `Assets/_Project/Scripts/Simulation/Combat/DodgeRule.cs` | Rules in Simulation end in `Rule` |

A task path that would create a root outside `Assets/_Project/` is rejected and replaced with the correct nested location.

Mark the epic and the stories of the run `In progress`, with `Assignee` filled as `track-task`'s Assignee on start says. Tasks are marked the same way, one by one as their worker starts. A page already `In progress` with an empty `Assignee` gets it filled too, so a resumed run converges.

### 4. Build each unit

For each unit, in order:

1. `git switch -c <prefix>/<ID>` from the current `main`.
2. For each ready task of the unit, in order:
   1. Mark the task `In progress` and fill its `Assignee`.
   2. Read the worker's model and effort from [models.md](models.md) for the task's `Type`, and dispatch a `task-worker` with the brief in [Briefing a task-worker](#briefing-a-task-worker).
   3. **Review the worker's diff yourself**, file by file, against the brief, the acceptance criteria and the governing rules. Check namespaces, signatures and `.asmdef` references by hand: a compile error names one file, a wrong reference names none. Anything wrong goes to a fresh fix-round worker (`fix-round` line in [models.md](models.md)); never patch it yourself.
   4. Commit through the `create-commit` skill, with `Implements: PJST-<n>` in the footer. In an epic run, the whole task is one commit. In a story or task run, split it into as many commits as the change has independent steps.

### 5. Deliver each unit

When every ready task of the unit is committed, follow [references/verification.md](references/verification.md) to prove the unit, then [references/delivery.md](references/delivery.md) to review it, open the pull request, arm auto-merge, wait for the merge and update Notion. The next unit starts only after this one is merged and `main` is pulled.

### 6. Report

- **Goal**: the ID, its title, and whether it is fully delivered.
- **Units**: per branch, its PR link, merge state, the tasks it delivered, and the commits.
- **Grounding**: the table from step 3.
- **Evidence**: per unit, the test counts (EditMode, PlayMode), the checks run, the playtest's numbers, and what each capture in `Library/StartTask/<ID>/` showed.
- **Decisions**: every choice the run made that the task left open.
- **Skipped and stopped**: each skipped task and why, and the stop condition if the run ended on one, with the exact state it left (branch, PR, auto-merge armed or not).
- **Notion**: every status, `Assignee`, `Branch` and `Pull Request` written, and every page left with another person as `Assignee`.

## Briefing a task-worker

Dispatch with `subagent_type: "task-worker"`, passing `model` and `effort` from [models.md](models.md). The worker cannot see this conversation, the Notion page or the grounding table, so the brief is all it knows. It contains:

- The goal in outcome terms, and the task's ID and title.
- The acceptance criteria and the Definition of Done items that code can satisfy, verbatim.
- The **resolved** paths, assembly names and type names from the grounding table, never the task's placeholder names.
- The files to read first, by path, and the `.claude/rules/` files that govern its files, by path. When you point at an exemplar, say which rules it does not follow.
- The Unity skills chosen in step 3, by name and by their file in the `unity:using-unity` index, with the steps of each that do not apply here and why (see [Unity skills](#unity-skills)).
- The playtest scenario chosen in step 3 and the numbers it must print, with `.claude/skills/start-task/references/playtest.md` among the files to read first and `scripts/playtest/` inside the boundary. It is part of the task, not an extra.
- The GDD facts it needs, quoted, with the chapter title.
- Decisions already taken in earlier tasks of this run that it must build on.
- The boundary: the files it may touch, and that it does not commit, push, branch, or write to Notion.
- What to return: files changed, decisions made, tests added and their result, anything left open.

A fix round adds the previous worker's report and the finding, with its evidence (failing output, review comment, check log).

## Unity skills

The `unity:using-unity` skill indexes Unity's own skills, which are newer than training data on Unity APIs, packages, docs lookup and `unity command`. The lead uses them to ground and prove each unit, and the worker uses them to write the code. They rank below `CLAUDE.md`, `.claude/rules/` and this skill. Where they disagree, the project wins, and the brief or the report says so:

- **Stack.** The Tech Stack in `CLAUDE.md` stands: FishNet Pro rather than Netcode for GameObjects, Netcode for Entities or Unity Gaming Services; UI Toolkit rather than uGUI or IMGUI; the project's localization tables and Input System setup.
- **Git.** A Unity skill's restore point (a commit or stash) is the lead's branch and commits, never the worker's.
- **Approvals.** A package, project setting or build setting a Unity skill would add is a stop under [Stops](#stops), not a step.
- **Demos and logging.** Build only what the acceptance criteria ask for; a demo scene or extra logging the task does not ship stays out of the diff.

## Stops

Stop the run, leave everything in place, and report when:

- A precondition in step 1 fails.
- A change needs the user's approval under CLAUDE.md: a new package or plugin, a project or build setting, a loosened check, a new `scope-enum` entry, or a reference against the allowed layer direction.
- A required check fails three times on the same pull request (see [references/delivery.md](references/delivery.md)), or a check fails that is also red on `main`.
- A worker reports a contradiction between the task and the GDD, or between two tasks, that no reversible choice settles.
- The Editor is blocked by a modal dialog (`unity command editor status` reports `blocked_by_dialog`).

Before stopping with a pull request open, disarm auto-merge (`gh pr merge <n> --disable-auto`) so nothing merges unproven.

## Resuming

Running `/start-task` again with the same ID continues the run. For each unit, find its state and start from the first step not yet done:

| State found                   | Resume at                                                                                        |
| :---------------------------- | :----------------------------------------------------------------------------------------------- |
| Every task `Done`             | Skip the unit                                                                                    |
| PR merged, Notion not updated | The Notion step of [references/delivery.md](references/delivery.md)                              |
| PR open                       | Re-prove the branch, then re-arm auto-merge and watch the checks                                 |
| Branch exists, no PR          | Check it out; tasks with an `Implements: PJST-<n>` commit are built; continue with the next task |
| Nothing                       | Step 4                                                                                           |

The check-failure count restarts on a resumed run.

## Boundaries

- `.meta`, `.asset`, `.prefab`, `.unity` and `ProjectSettings/` change only through the Editor (`unity command`), as `build-and-tooling.md` Rule 7 says. That holds for the worker and for an MPPM scenario asset you create to prove a unit.
- Player-facing text is a `PLACEHOLDER` entry in the localization tables, never final text.
- Never force-push, never push to `main`, never merge with admin rights, never edit a pull request's base.
- Never delete or archive a Notion page, and never set `Done` before the merge.
