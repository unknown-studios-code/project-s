# The Playtest

`npm run playtest` plays the game by itself at 150 ms against a bot, through a virtual keyboard and mouse, compares what the screen showed with what the server counted, and says whether that is good enough. The test suites cannot see those two disagree: every suite was green while each swing sent every character back to its spawn point. So a new mechanic ships with a scenario that would show it broken.

There are two ways to play:

- **A scenario** proves something. It plays the same way each time, measures it and passes or fails.
- **`npm run play`** is for looking around: an agent plays step by step, reads the state and takes pictures. The top of `scripts/playtest/play.mjs` lists the steps. What it finds becomes a scenario's measure or a bug report.

## What Passes

`scripts/playtest/verdict.mjs` decides, over three runs of a scenario:

- **A share** (hits that counted, dodges that worked) is added up over the runs and must be over 90%, out of five tries at least.
- **A limit** (a height, a delay, a count of refusals) must hold in every run.
- **An alarm** fails the playtest at its first occurrence, in any scenario: a body that teleports without a respawn, one that falls through the floor, an error in the client's, the server's or the bot's log.
- **A void run** proves nothing and is played again: a round trip far from 150 ms, or an empty recording.

A limit comes from the design: the GDD, the server config, or what a person can see. It never comes from what the game happens to do today, and it is never loosened to make a run pass. When the design says a limit is wrong, that is a question for the developer.

`Logs/playtest/<scenario>/results.json` holds the verdict and the hash of the code it is about, so a change to the game or to the playtest needs it played again.

## Choosing the Scenario

Write the question a player would ask, and the measure that answers it: "does a block in time stop the damage?" becomes a share of blocked swings that did no damage, and a share of the unblocked ones that did.

Extend an existing scenario when the mechanic joins a situation it already plays (a second attack belongs in `chase`). Add one when the mechanic needs its own situation. `npm run playtest` lists what exists. The `random` scenario plays every mechanic that has a key: add a new mechanic's key to it.

## Writing It

A scenario is a folder, `scripts/playtest/scenarios/<name>/`, and nothing outside it names it:

- `play.cs` holds a class `Scenario : PlayScenario` whose `Play` presses the keys, one frame at a time. The shared moves (aim, chase, swing, a timed press) are in `PlayScenario`, at the end of `play-recorder.cs`.
- `scenario.mjs` exports `scenario`: the question it answers, how long it plays, the bot's arguments, and `measure`, which gets a recording and returns `share`, `limit` and `note` values from `verdict.mjs`. Measures that several scenarios need are in `recording.mjs`.

A value the measures do not have yet is one `Add("name", value)` line in `Record` of `play-recorder.cs`; `measure` reads it as `frame.name`.

- **Write it before the mechanic**, against the game as it is, and see it fail for the right reason.
- **Play like a person.** Press keys and move the mouse, and aim at `Movement.Graphic`, the body on screen. The character's root is where the client simulates it, which nobody sees.
- **Compare the screen with the outcome.** Record both what the player saw when it acted and what the server answered, and measure how often they agree.
- **Give the opponent the mechanic** when it is done to the player. Teach `BotBrain` to use it, behind its own `-bot...` flag as `-botDodgeChance` is, so the load tests can use it and the older scenarios keep the bot they were written for.
- **Include a control**: the same situation without the player's action, as `dodge` lets some swings through. It gets a measure of its own. A control that does not fail means the scenario proves nothing.
- **Read timings from the run**: the rules the server sent (`Stage.Me.Combat.Rules`), or the config passed to `measure`. Written-in numbers go wrong the first time the mechanic is tuned.
- **Try each case at least five times** over the three runs, better in each. Near a timing limit, one try says yes and the next says no.
- **Count complete tries only.** Leave out one that the end of the recording, a death or a respawn cut short.

```bash
node --check scripts/playtest/scenarios/<name>/scenario.mjs
npm run playtest -- --scenario <name> --check     # compiles play.cs, plays nothing
npm run playtest -- --scenario <name> --runs 1    # one run, to look: it can fail but not pass
npm run playtest -- --scenario <name> --judge     # judges the last recording again, after a change to measure
```

## Playing It

The server and the bot's client are builds, and the Editor plays the third part, the player. The runner refuses builds older than the code.

```bash
npm run unity:batch:open
npm run playtest:build
npm run playtest -- --scenario <name>
npm run playtest -- --all
```

A run is silent: it mutes the Editor and puts the sound back when it ends, and the bot's client plays no sound. The recording still tells when a sound played.

Leave the machine idle while it plays: a compile beside it makes the client stall, and the server never shortens the queue of inputs that a stall leaves behind. Before a number counts as worse, play the code from before the change in the same hour. The same code gave a latest dodge of 245 to 310 ms from one session to the next, which is why a verdict takes three.

A measure that fails is a finding like a failing test: read `frames.csv` and `events.csv` around the failing try before blaming the scenario or the code.
