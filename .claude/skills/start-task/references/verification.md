# Verifying a Task

Run this when a worker says a task is built, after every fix and after every improvement. Each rung passes with evidence or sends a fresh fix-round worker back to the code; after a fix, start again from rung 1. The record opens a gate again whenever the code changes, so nothing here can be skipped by remembering that it passed before.

## 1. Checks and Suites

```bash
npm run format
npm run task:record -- pass <task> checks
```

`format` may change files: read its diff. The second command compiles once, then runs every part of `npm run check` beside both test suites, and passes the gate only when all of them do. It prints the counts, which the pull request quotes.

A suite that reports no counts did not run.

## 2. The Scenario

```bash
npm run playtest:build
npm run playtest -- --scenario <the task's>
```

The playtest is a dedicated server and two clients at 150 ms, so it is also the proof that networked work holds together. Run it in the background: the notification wakes you.

After an improvement, also play every scenario its explorer named as a risk.

A failure is read before it is fixed: `results.json` names the measure or the alarm, and `frames.csv` and `events.csv` of that run show what happened around it. When the numbers were better before the change, play the code from before it in the same hour, before you believe either.

## 3. The Verifier

Dispatch one fresh `task-verifier`, with the `verifier` line of [../models.md](../models.md). Its brief holds facts and nothing that sounds like a result:

- The task's ID, title and goal, and every acceptance criterion and Definition of Done item a player or the server can show, word for word.
- The GDD facts they rest on, quoted.
- The commits or the uncommitted files, and the scenario's name.
- For a screen: its states, and how a player opens each.
- For networked work: the requests the server has to refuse. In the Editor and in development builds the debug panel forges some of them (`npm run play -- do "click forge-move"`).

Read its report against the criteria, not against its verdict:

- `refuted`, or a finding: a fresh worker gets it, with the steps that show it. A finding older than the task follows [the limits on old problems](architecture.md#old-problems).
- `not shown`: the scenario lacks a measure, or the verifier lacked a way to get there. Give it one, and send a fresh verifier.
- A capture it cites: open it yourself.

Pass `verified` with its evidence, a line for each criterion, only on `VERDICT: CONFIRMED`.

## Every Criterion Has Evidence

Go through the page once more: next to each acceptance criterion and each Definition of Done item stands a test's name with its result, a scenario's number, a capture and what is on it, or a line of a log. An item with none is not done.

Nothing is "unproven". When a criterion cannot be shown from this machine (another operating system, a real network, an hour of load), find the script that can (`scripts/load-test/README.md`), or park the task with the question of how it should be proven.

## Clean Up

Leave the Editor out of Play Mode (`npm run play -- stop`), no server or bot running, the settings a player build rewrote restored, and no files under `Assets/` that the task does not ship. Captures and recordings stay in `Logs/play/` and `Logs/playtest/`, which git ignores; copy a capture the report cites to `Library/StartTask/<ID>/`, because the next session overwrites it.
