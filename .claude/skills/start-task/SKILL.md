---
name: start-task
description: >-
  Implement a Project S epic, story, or task from its Notion ID (PJSE/PJSS/PJST) end to end and on its own: asks everything once, plans, implements, proves the result by playing the game, has the architecture reviewed and improved until the reviewer says OK, then merges one pull request per branch and marks the Notion pages Done. Use when the user runs /start-task with an epic, story, or task ID, a Notion URL, or a branch name.
argument-hint: "PJSE-n, PJSS-n, or PJST-n; a Notion page URL; or a branch like feat/PJST-12. Empty uses the current branch."
disable-model-invocation: true
---

# Project S: Start Task

This skill **delivers the work**. It ends with merged pull requests and Done pages in Notion, and with nothing left for the developer to check.

You are the **lead**. You own the questions, the plan, every brief, the review of every diff, git, the pull requests, Notion and the run record. You decide; others make and judge:

| Agent                   | Does                                                        | Never                          |
| :---------------------- | :---------------------------------------------------------- | :----------------------------- |
| `task-worker`           | Writes the scenario, the code and the tests of one task     | Says that its own work is good |
| `task-verifier`         | Plays the game and confirms each criterion                  | Edits                          |
| `architecture-reviewer` | Lists what would improve the shape of the work, or says OK  | Edits                          |
| `architecture-explorer` | Tries to refute one candidate, and designs it when it holds | Edits                          |

You never write the implementation yourself, and no agent touches git or Notion.

## Non-negotiables

- **Nothing is handed to the developer that the run can check itself.** Not a scenario to play, a screen to look at, a number to judge or an option to pick that can be undone. "Please verify" is a step you skipped.
- **Questions come once, at the start.** After that round, decide what can be undone and note it. What cannot be undone parks its task, and the others go on.
- **The record says when the run is over, not you.** `npm run task:record` keeps what every task still has to pass, and a Stop hook sends you back while something is open. A change to the code opens again what was proven with the old code.
- **Whoever made something does not judge it.** The verifier and the reviewer are fresh agents each time, and their briefs hold facts, never your opinion of the work.
- **Never loosen a check to pass it.** No limit of the playtest, no skipped test, no `--no-verify`, no `HUSKY=0`, no admin merge. When a limit is wrong, that is a question for the developer.
- **One Editor, one user of it.** Workers and verifiers run one at a time. Agents that only read (reviewer, explorers) may run beside them.
- **Copy [the run](#the-run) into the todo list** before step 1, with an entry per task, and keep it current. The first message restates the goal: the ID, its title, and what will exist when the run ends.

## Principles

Each line names when it applies and what it changes.

- **Attack the Premise.** Before a plan, a candidate or a fix. Ask what would make it wrong and look there first. The page, the reviewer and you can all be mistaken.
- **Ground Before You Build.** Reading a task. Paths, type names, folders and snippets in a Notion page were written before the code existed: they are intent, not identifiers. Resolve them against the repository before a brief names them.
- **Shape Before Code.** Planning a task that adds a module or changes who calls what. Decide what the module hides and what its callers must know, and put it in the brief.
- **Laziness Protocol.** Sizing a change. The smallest diff that meets the criteria; no abstraction a second caller has not asked for.
- **Prove It Works.** Before any claim. Verify against the running game and the real tests, not against "it compiles" or a report. An inconclusive or wrong-surface check is not a pass.
- **Fix Root Causes.** A red check, a failing scenario, a finding. Trace it to where the system first went wrong and fix it there; a guard is a fix only when the state it handles is legitimate.
- **Test Behavior, Not Implementation.** Briefing tests. Assert what the code's callers observe, so the test breaks when the behavior does and survives a refactor.
- **Make Operations Idempotent.** Every step. Running `/start-task` again with the same ID converges on the same end state; see [Resuming](#resuming).
- **Guard the Context Window.** Large reads. Agents carry the implementation context; the lead keeps the plan, the grounding table and the record.

## Scope

The ID's prefix decides what a **unit** is. A unit is one branch and one pull request.

| Input            | Units                                              | Commits in a unit                              |
| :--------------- | :------------------------------------------------- | :--------------------------------------------- |
| `PJSE-n` (epic)  | One per story, in story order: `<prefix>/PJSS-<n>` | One per task, and one per improvement          |
| `PJSS-n` (story) | One per task, in task order: `<prefix>/PJST-<n>`   | As many as the task needs, one per improvement |
| `PJST-n` (task)  | One: `<prefix>/PJST-<n>`                           | As many as the task needs, one per improvement |

The prefix comes from Branch Naming in `CLAUDE.md`: the task's `Type`, or for a story branch the precedence that section gives.

A Notion URL resolves to its page's ID. A branch name gives its ID. With no argument, take the ID from `git branch --show-current`; on `main` with no argument, ask for the ID.

**A plain message that changes how the game plays** ("make the jump higher", "a block should cost stamina") goes through the same run: write its task first ([new tasks](#new-tasks)), then start at step 1 with that ID.

## The Run

```
- [ ] 1. Prepare
- [ ] 2. Ask once
- [ ] 3. Plan
- [ ] 4. Each task: implement, the scenario first
- [ ] 5. Each task: verify
- [ ] 6. Each task: improve until the reviewer says OK
- [ ] 7. Each unit: deliver
- [ ] 8. Close and report
```

### 1. Prepare

A run does not start when one of these fails. Say what is wrong; never stash, reset or discard anything to make one pass.

- `git status --short` is empty, on `main`, level with `origin/main` after `git fetch origin` (pull with `--ff-only` when it is only behind). When resuming, the run's branch may be checked out instead.
- The Notion MCP answers (`track-task`'s precondition) and `gh auth status` passes. Note the Notion user the MCP runs as (`notion-get-self`): it is the `Assignee` of every page this run moves to `In progress`.
- The last run of every required workflow on `main` is green (`gh run list --branch main -L 20`). A check that is already red on `main` would block every merge.
- Docker is running: the commit hook needs it.
- `npm run unity:batch:open` opens the project without a window, so that nobody disturbs it, and keeps the computer awake. It closes an Editor with a window, but only when nothing in it is unsaved.

Then load the hierarchy through `track-task`: query by `userDefined:ID`, never by search.

1. Fetch the page. For an epic, each story in its `Stories` relation; for a story or an epic, each task in the `Tasks` relation. Drop pages whose `Status` is `Done` or `Cancelled`.
2. Read each task's body and the GDD chapters it mentions, through `read-gdd`. For an epic, start from its `Documentation` relation.

### 2. Ask Once

Find everything the run will need from the developer before the first line of code, for **all** tasks of the run:

- A design value or rule the page leaves open, or that depends on a question open in GDD chapter 19.
- A contradiction between the task and the GDD, between two tasks, or with a pillar in chapter 01.
- An approval `CLAUDE.md` asks for: a package, a project or build setting, a check to loosen, a new commit scope, a reference against the layer direction. So is an edit to a file under `permissions.ask` in `.claude/settings.json`: its prompt would hold up the run with nobody there.
- A task with no Definition of Done or acceptance criteria: refine it now ([new tasks](#new-tasks)), and its questions join this round.

Answer yourself what the repository, the GDD or Notion can answer, and what can be undone later. Put the rest to the developer in **one message**, through the `mattpocock-skills:grilling` skill: every question numbered, each with your recommendation, worded so that "yes" accepts it. Ask a second round only for what an answer opened. With no questions, go straight on.

When the answers are in, open the record: `npm run task:record -- begin <goal> <every task>`. From here on the Stop hook holds the run to it, so nothing after this waits for an answer except by [parking](#parking-a-task).

### 3. Plan

**Order.** Stories by the dependencies their bodies state, then by ID. Tasks the same way, breaking ties by layer: Simulation, Shared, Server, Client, then Editor tooling.

**Ground** every concrete name in the tasks before a brief uses it:

1. List the folders under `Assets/_Project/Scripts/` that the tasks touch, and read their `.asmdef` files.
2. Search for each type the tasks name, and its obvious synonyms, to find whether it already exists under another name.
3. Read one or two neighbouring files in each destination folder for the established naming and structure.
4. Note which `.claude/rules/` files govern each task's files, by their `paths:`. `file-naming.md` applies to any content asset.
5. Invoke the `unity:using-unity` skill once, and pick from its index the Unity skills each task touches. Note every step of theirs that conflicts with [Unity skills](#unity-skills).

**Decide how each criterion is proven in the game.** A task that adds or changes a _mechanic_ gets a playtest scenario, whether or not its page asks for one. A mechanic is anything a player does, or has done to them, in real time: movement, an attack, a skill, a dodge, a creature's behavior, or a value that tunes one. Read [references/playtest.md](references/playtest.md) and write down the scenario and what it measures. A screen is proven by the verifier, state by state. Everything else names its test. A criterion nothing can prove is rewritten until something can.

**Write the design down before the code.** What was decided goes into the GDD through `update-gdd`, and into every related task it changes through `track-task`. A page that tells the developer to run a scenario gets this skill's check instead. Note each edit in the record with what it replaced, and put it back when its task is abandoned.

**Show the plan once**, then go on without waiting:

- The tree: epic → stories → tasks, each with its unit and branch, its Unity skills and how it is proven.
- The grounding table:

  | Task says        | Actual target                                            | Why                               |
  | :--------------- | :------------------------------------------------------- | :-------------------------------- |
  | `DodgeSystem.cs` | `Assets/_Project/Scripts/Simulation/Combat/DodgeRule.cs` | Rules in Simulation end in `Rule` |

  A task path that would create a root outside `Assets/_Project/` is replaced with the correct nested location.

- What was decided, and by whom.

Mark the epic and the stories `In progress`, with `Assignee` filled as `track-task` says. Pass `planned` for each task.

### 4. Implement

`git switch -c <prefix>/<ID>` from the current `main` for each unit. Then for each of its tasks, in order:

1. Mark it `In progress` and fill its `Assignee`.
2. **The scenario first.** Dispatch a `task-worker` for the scenario alone, written against the game as it is. Play it: `npm run playtest:build`, then `npm run playtest -- --scenario <name>`. It must **fail**, because the mechanic is missing. One that passes measures the wrong thing. Pass `fails-first --scenario <name>`. A task without a scenario passes it with the test that failed first.
3. **Then the code.** Dispatch a fresh `task-worker` with the brief in [Briefing a task-worker](#briefing-a-task-worker). It is done when the scenario passes.
4. **Review its diff yourself**, file by file, against the brief, the criteria and the rules. Check namespaces, signatures and `.asmdef` references by hand: a compile error names one file, a wrong reference names none. What is wrong goes to a fresh worker; never patch it yourself.

### 5. Verify

Follow [references/verification.md](references/verification.md): the checks, the suites and the verifier. Every finding goes to a fresh worker and back through this step. Commit through `create-commit` only what has passed, with `Implements: PJST-<n>` in the footer.

### 6. Improve

Follow [references/architecture.md](references/architecture.md): a reviewer lists candidates, an explorer examines each, you decide, a worker implements, step 5 proves it, and a new reviewer looks again. At most five rounds. Each improvement is its own commit, with `Related: PJST-<n>`.

### 7. Deliver

When every task of the unit is through step 6, follow [references/delivery.md](references/delivery.md): the bug review, the playtest of the whole game, the pull request, the merge and Notion. The next unit starts from a fresh `main`.

### 8. Close And Report

1. `npm run unity:batch:close`, then `npm run task:record -- finish`.
2. Report, from the record (`npm run task:record -- show`):
   - **Goal**: the ID, its title, and whether it is fully delivered.
   - **What changed in the game**, in a player's words, and **what is worth playing**. Playing is the developer's pleasure here, not a check that is still missing.
   - **Units**: per branch, its pull request, its tasks and its commits.
   - **Evidence**: per task, the test counts, the scenario's numbers, and what the verifier saw, with the captures by path.
   - **Improvements**: each candidate, whether it was done, and why not when it was not. Old problems left over, with options.
   - **Decisions**: every choice the run made that the task left open.
   - **Waiting for you**: each parked task with its question and your recommendation.
   - **Notion and GDD**: every page written.

## Parking a Task

A question that comes up later is parked when its answer cannot be undone: a value the design hangs on, an approval from [step 2](#2-ask-once), a contradiction no choice settles, a check that fails for the third time.

1. `npm run task:record -- park <task> --question "<the question, with your recommendation>"`.
2. Tell the developer at once: in a message, and with a notification when the session has a tool for one (`PushNotification`). One question per task, each with your recommendation, so that "yes" is an answer.
3. Commit what is proven, keep the rest of the task out of `main` (`gh pr merge <n> --disable-auto` when its merge was armed), and go on with a task that does not depend on it.
4. When the answer comes, whatever else is going on: `resume <task> --answer "..."`, and take the task up again at the step it left.

A run whose tasks are all delivered or parked may stop and wait. So may one the developer stops: `npm run task:record -- stop --said "<their words>"`.

## New Tasks

Every Notion task that comes into being during a run is written by the `refine-task` skill, in its mode for runs: the same reading, template and quality checks, without an interview in the middle. It goes under the story of the current branch.

- A plain message that changes the game always gets one.
- An old problem fixed under [Improve](#6-improve) needs none: its commit and the report are enough.
- Work the run leaves for later gets one only when it has a gain you can name. Add it to the record (`add`) only when this run does it.

## Briefing a Task-Worker

Dispatch with `subagent_type: "task-worker"`, passing `model` and `effort` from [models.md](models.md). The worker cannot see this conversation, the Notion page or the grounding table, so the brief is all it knows. It contains:

- The goal in outcome terms, and the task's ID and title.
- The acceptance criteria and the Definition of Done items that code can satisfy, verbatim.
- The **resolved** paths, assembly names and type names from the grounding table, never the task's placeholder names.
- The shape decided in step 3: what the module hides, and what its callers must know.
- The files to read first, by path, and the `.claude/rules/` files that govern its files, by path. When you point at an exemplar, say which rules it does not follow.
- The Unity skills chosen in step 3, by name and by their file in the `unity:using-unity` index, with the steps of each that do not apply here and why (see [Unity skills](#unity-skills)).
- The playtest scenario and what it must measure, with `.claude/skills/start-task/references/playtest.md` among the files to read first and `scripts/playtest/` inside the boundary. For a worker that writes the code, the scenario is finished, and its limits are not the worker's to change.
- The GDD facts it needs, quoted, with the chapter title.
- Decisions already taken in earlier tasks of this run that it must build on.
- The boundary: the files it may touch, and that it does not commit, push, branch, or write to Notion.
- What to return: files changed, decisions made, tests added and their result, the scenario's numbers, anything left open.

A fix round is a fresh worker with the original brief, the previous worker's report, and the finding with its evidence (failing output, a verifier's steps, a review comment, a check log).

## Unity Skills

The `unity:using-unity` skill indexes Unity's own skills, which are newer than training data on Unity APIs, packages, docs lookup and `unity command`. They rank below `CLAUDE.md`, `.claude/rules/` and this skill. Where they disagree, the project wins, and the brief or the report says so:

- **Stack.** The Tech Stack in `CLAUDE.md` stands: FishNet Pro rather than Netcode for GameObjects, Netcode for Entities or Unity Gaming Services; UI Toolkit rather than uGUI or IMGUI; the project's localization tables and Input System setup.
- **Git.** A Unity skill's restore point (a commit or stash) is the lead's branch and commits, never the worker's.
- **Approvals.** A package, project setting or build setting a Unity skill would add is a question under [Ask once](#2-ask-once), not a step.
- **Demos and logging.** Build only what the acceptance criteria ask for; a demo scene or extra logging the task does not ship stays out of the diff.

## Resuming

Running `/start-task` again with the same ID continues the run. `npm run task:record -- begin <ID> <tasks>` takes the record up in this session, and `show` says what each task has passed. Without a record, find the state of each unit:

| State found                   | Resume at                                                                           |
| :---------------------------- | :---------------------------------------------------------------------------------- |
| Every task `Done`             | Skip the unit                                                                       |
| PR merged, Notion not updated | The Notion step of [references/delivery.md](references/delivery.md)                 |
| PR open                       | Step 5 for its tasks, then the rest, then watch the checks                          |
| Branch exists, no PR          | Check it out; a task with an `Implements: PJST-<n>` commit is built and starts at 5 |
| Nothing                       | Step 4                                                                              |

## Boundaries

- `.meta`, `.asset`, `.prefab`, `.unity` and `ProjectSettings/` change only through the Editor (`unity command`), as `build-and-tooling.md` Rule 7 says.
- Player-facing text is a `PLACEHOLDER` entry in the localization tables, never final text.
- Every test is silent. `npm run playtest` and `npm run play` mute the game by themselves; mute it before you play it any other way.
- Never force-push, never push to `main`, never merge with admin rights, never edit a pull request's base.
- Never delete or archive a Notion page, and never set `Done` before the merge.
- An Editor that stops answering is closed and opened again (`npm run unity:batch:close`, `npm run unity:batch:open`). When that fails twice, park the task.
