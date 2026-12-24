# Proving a Unit

Run this when every ready task of a unit is committed, on the unit's branch, before the code review. Each rung either passes with evidence or sends a fix-round worker back to the code; after a fix, start again from rung 1. Keep the output of every rung: the pull request's Verification section and the final report quote it.

Before rung 3, invoke the `unity:using-unity` skill and read its `unity-pipeline` reference. It is the source for every `unity command` below; read the page it names for a command before you rely on a flag.

## 1. Format, Check, EditMode

```powershell
npm run format
npm run check
npm run unity:test:editmode
```

All three compile through the open Editor first. `format` may change files: review its diff and commit it through `create-commit` as part of the unit before going on. Record the EditMode pass and fail counts. A suite run that reports no counts did not run.

## 2. PlayMode

Run `npm run unity:test:playmode` when the unit adds or changes a PlayMode test, or touches a scene, a prefab, physics or anything that needs frames. Record the counts. CI runs the PlayMode suite on every pull request anyway; running it here keeps a failure out of the three-strike count.

## 3. Play Mode Proof

Required when the unit touches `ProjectS.Client`, UI, a scene, a prefab or anything a player sees. Captures go to `Library/StartTask/<ID>/`, which git ignores and the Editor keeps.

1. Open the scene the acceptance criteria describe.
2. `unity command editor.playmode start`.
3. Drive the behavior with `unity command script eval` where input is needed, then `unity command capture game_view --output-path Library/StartTask/<ID>/<criterion>.png`.
4. **Read each PNG** and check it against the acceptance criterion it is meant to prove. A capture you did not look at proves nothing.
5. `unity command console status`: `consoleErrors` is 0 and `compilationFailed` is false. Read any error with `unity command console get --level error`.
6. `unity command editor.playmode stop`.

## 4. Multiplayer Proof

Required when the unit touches `ProjectS.Shared` or `ProjectS.Server`, or any replicated or validated behavior (`unity-netcode.md`). The bar is the one `refine-task` puts in every networked Definition of Done: a dedicated server and at least two clients, with the server rejecting an invalid client request.

1. `unity command editor.playmode list_scenarios`. When no scenario has a dedicated server and two clients, create one through the Editor with `unity command` and read it back; it is an `.asset`, so never write its bytes.
2. Set it active while the Editor is idle, then `start_scenario`.
3. Poll `get_scenario_status` until every player is `reachable: true`. Address each clone by its `projectPath`.
4. Drive the valid flow and the invalid one. Capture each player's view and read the captures. Confirm in the server's console that the invalid request was rejected and why.
5. `stop_scenario`.

## 5. Playtest

Required when the plan gives any task of the unit a playtest scenario, or the unit touches what the existing scenarios measure: movement, combat, health, smoothing, prediction, rollback, or the server config values of those. Follow Playing It in [playtest.md](playtest.md) to the end of its list of numbers.

Record every scenario's printed report. A unit with a mechanic and no scenario for it goes back to a fix-round worker.

## 6. Acceptance Criteria

Go through every acceptance criterion and every Definition of Done item that code can satisfy, one by one. Next to each, write the evidence that proves it: a test name with its result, a capture path, a playtest number, or a console line. An item with no evidence is not done. Send it to a fix round, or, when it cannot be proven from the Editor at all, record it as unproven in the report and the pull request.

## Clean Up

Leave the Editor as you found it: Play Mode and every scenario stopped, the settings a player build rewrote restored, auto tick back to what it was, no files left under `Assets/` that the unit does not ship. Captures stay in `Library/StartTask/<ID>/`.
