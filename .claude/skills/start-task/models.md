# start-task model configuration

One line per role, `role: model effort`. The lead reads this file before every dispatch and passes both values to the `Agent` call.

- `model` is `opus`, `sonnet`, `haiku`, `fable`, or `inherit` (the session's model: leave `model` out of the call).
- `effort` is `low`, `medium`, `high`, or `xhigh`. Leave it out to use the agent's default effort.
- A role with no line runs as `inherit` at the default effort.
- `code-review` takes a level only: it is the level passed to the `code-review` skill, which picks its own models.

```text
feature: opus xhigh
bug: opus xhigh
tech: opus xhigh
fix-round: opus high
verifier: opus high
architecture-reviewer: opus xhigh
architecture-explorer: opus high
code-review: high
```

| Role                    | Used for                                                                     |
| :---------------------- | :--------------------------------------------------------------------------- |
| `feature`               | The `task-worker` of a task whose `Type` is `Feature`                        |
| `bug`                   | The `task-worker` of a task whose `Type` is `Bug`                            |
| `tech`                  | The `task-worker` of a task whose `Type` is `Tech`                           |
| `fix-round`             | A fresh `task-worker` that fixes a finding or builds an accepted improvement |
| `verifier`              | The `task-verifier` that plays the game                                      |
| `architecture-reviewer` | The reviewer of each round of the improvement loop                           |
| `architecture-explorer` | One per candidate of a round                                                 |
| `code-review`           | The level of the `code-review` skill run on each unit before its PR opens    |
