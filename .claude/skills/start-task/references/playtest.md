# Extending the Playtest

`npm run playtest` plays the game by itself at 150 ms against a bot, through a virtual keyboard and mouse, and compares what the screen showed with what the server counted. The test suites cannot see those two disagree: every suite was green while each swing sent every character back to its spawn point. So a new mechanic ships with a scenario that would show it broken.

The worker writes the scenario in the same task as the mechanic. The lead plays it in rung 5 of [verification.md](verification.md).

## Choosing the Scenario

Write the question a player would ask, and the numbers that answer it: "does a block in time stop the damage?" becomes "blocked 9 of 10 at 200 ms, 0 of 5 without blocking".

Extend an existing scenario when the mechanic joins a situation it already plays (a second attack belongs in `chase`). Add one when the mechanic needs its own situation. `npm run playtest` lists what exists.

## Writing It

A scenario is a folder, `scripts/playtest/scenarios/<name>/`, and nothing outside it names it:

- `play.cs` holds a class `Scenario : PlayScenario` whose `Play` presses the keys, one frame at a time. The shared moves (aim, chase, swing, a timed press) are in `PlayScenario`, at the end of `play-recorder.cs`.
- `scenario.mjs` exports `scenario`: the question it answers, how long it plays, the bot's arguments and the report that prints its numbers. Measures that several scenarios need are in `recording.mjs`.

A value the reports do not have yet is one `Add("name", value)` line in `Record` of `play-recorder.cs`; the report reads it as `frame.name`.

- **Play like a person.** Press keys and move the mouse, and aim at `Movement.Graphic`, the body on screen. The character's root is where the client simulates it, which nobody sees.
- **Compare the screen with the outcome.** Record both what the player saw when it acted and what the server answered, and report how often they agree.
- **Give the opponent the mechanic** when it is done to the player. Teach `BotBrain` to use it, behind its own `-bot...` flag as `-botDodgeChance` is, so the load tests can use it and the older scenarios keep the bot they were written for.
- **Include a control**: the same situation without the player's action, as `dodge` lets some swings through. A control that does not fail means the scenario proves nothing.
- **Read timings from the run**: the rules the server sent (`Stage.Me.Combat.Rules`), or the config passed to the report. Written-in numbers go wrong the first time the mechanic is tuned.
- **Try each case at least five times.** Near a timing limit, one run says yes and the next says no.
- **Count complete tries only.** Leave out one that the end of the recording, a death or a respawn cut short.

The worker checks the scripts without playing them, because playing needs player builds, which are the lead's:

```bash
node --check scripts/playtest/scenarios/<name>/scenario.mjs
npm run playtest -- --scenario <name> --check
```

## Playing It

The server and the bot's client must be built from the unit's code, or they disagree about its messages. The Editor plays the third part, the player.

```bash
npm run dev:server:build
unity command script eval --timeout 1500 --result-only --code 'var profile = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Build.Profile.BuildProfile>("Assets/_Project/Settings/Build Profiles/MacClient.asset"); var options = new UnityEditor.BuildPlayerWithProfileOptions { buildProfile = profile, locationPathName = "Build/MacClientDevelopment/project-s.app", options = UnityEditor.BuildOptions.Development }; return UnityEditor.BuildPipeline.BuildPlayer(options).summary.result.ToString();'
```

On Windows, build the `WindowsClient` profile the same way and pass its executable with `--client`. Each player build rewrites tracked settings under `Assets/_Project/Settings/` and `ProjectSettings/`. The unit is committed by now, so `git restore Assets/_Project/Settings ProjectSettings` puts back only that.

Play the unit's scenario twice, then every other scenario once: a mechanic breaks its neighbours. The numbers pass when:

- The unit's scenario gives the numbers its brief asked for, in both runs, and its control fails as it should.
- The round trip is about 150 ms. About 300 means the Editor also ran as a server, and the run is void.
- Every snap in the report has its reason in `events.csv`: a respawn, or a refused action. A snap without one is a bug.
- At least 9 in 10 swings that touched the opponent on screen did damage.

A run is silent: it mutes the Editor and puts the sound back when it ends, and the bot's client plays no sound. The recording still tells when a sound played.

Leave the machine idle while it plays: a compile beside it makes the client stall, and the server never shortens the queue of inputs that a stall leaves behind. Before a number counts as worse, play the code from before the change in the same hour, a few sessions of each. The same code gave a latest dodge of 245 to 310 ms from one session to the next, and an opponent's dodge that ran smoothly in the afternoon jumped three to five times a run in the evening.

A number that misses is a finding like a failing test: read `frames.csv` and `events.csv` around the failing try before blaming the scenario or the code.
