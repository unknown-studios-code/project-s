---
paths:
  - "Assets/_Project/Scripts/Tests/**/*.cs"
---

# Unity Testing

A test fails for exactly one reason, and its name says which. Tests run with the Unity Test Framework (NUnit) in two assemblies, `ProjectS.Tests.EditMode` and `ProjectS.Tests.PlayMode`. Both see the `internal` members of every layer through `InternalsVisibleTo`, so nothing is made public for a test. Rules marked with a check name are enforced by it; a skipped or inconclusive test fails the local run.

## Rules

- **Rule 1 (EditMode By Default):** Write an EditMode test unless the behavior needs the engine running (frames, physics, scene loading, coroutines). Simulation and Shared code is always testable in EditMode, and EditMode runs in seconds.
- **Rule 2 (Test Each Layer For Its Job):**
  - **Simulation:** every rule, exhaustively, including the boundaries (the last tick of a dodge window, zero and maximum values).
  - **Server:** every request handler, including the requests it must reject (wrong owner, on cooldown, out of range, wrong state, over the rate, wrong location).
  - **Shared:** message and data round trips where serialization is custom.
  - **Client:** prediction and correction, and every Presenter: write each Presenter as plain C# and test its decisions in EditMode with a hand-written fake View. Visuals are checked by playing.
- **Rule 3 (Name And Shape):** A fixture is `<TypeUnderTest>Tests`, a test is `MemberUnderTest_Scenario_ExpectedOutcome`, and the body has `// GIVEN`, `// WHEN` and `// THEN` markers, or `// THEN` alone for a test that only checks a fact (`TestConventionTests`).
- **Rule 4 (One Behavior Per Test):** One act and the assertions about its result. Use `[TestCase]` for the same behavior over several inputs. Keep loops and branches out of the decision of what to assert.
- **Rule 5 (Assert With Constraints):** Use `Assert.That(actual, constraint, message)`, with a message that says what went wrong in game terms (banned lists). Compare floats with `.Within(tolerance)`. Prove that a hot path leaves no garbage with `AllocationCounter.Count(action)` and `Is.Zero`: the Test Framework's `AllocatingGCMemory` also counts other threads now and then.
- **Rule 6 (Deterministic Inputs):** A test controls its time, time zone, randomness and order: pass ticks, UTC timestamps and seeds in (banned lists). A test that passes or fails depending on timing is a bug.
- **Rule 7 (Through The Public Or Internal API):** Test behavior through the members the code exposes. Build fixtures in code.
- **Rule 8 (Hand-Written Fakes):** Replace a dependency with a small hand-written fake that implements its interface; ask the user before adding a mocking framework (`TestAssemblyDefinitions_PrecompiledReferences_AreNUnitOnly`, `DependencyAllowlistTests`).
- **Rule 9 (Tests Pass Alone And In Any Order):** Destroy every `GameObject` and `ScriptableObject` a test creates, in `[TearDown]` with `Object.DestroyImmediate` in EditMode, and reset any static state the test touched. No test depends on another's leftovers.
- **Rule 10 (PlayMode Tests Cannot Hang):** Every `[UnityTest]` has `[Timeout]` (`TestConventionTests`). Yield only as many frames as the behavior needs, and say why in the `// WHEN` block.
- **Rule 11 (A Bug Fix Comes With Its Test):** Write the test that reproduces the bug first, watch it fail, then fix the code.
- **Rule 12 (Multiplayer Behavior Is Checked With The Playtest):** See `unity-netcode.md` Rule 11: you play it yourself. Every mechanic has a scenario under `scripts/playtest/scenarios/`, and a test is silent: mute the game before you play it any way but `npm run playtest` and `npm run play`, which do.
- **Rule 13 (Architecture Tests Guard Conventions):** A convention a tool can check by reflection, by reading IL (`IlInstructions`) or by reading sources becomes a test in `Tests/EditMode/Architecture/`. Its failure message names the offending member or file and says what to change. Use `ProjectAssemblies` to reach the project's types.
- **Rule 14 (Some Suites Start With A Milestone):** Three kinds of test arrive with the code they check. Each one runs outside the pull request checks:
  - **Bot load tests (M0):** networked features load-tested with bot clients at 50 to 200 players, 150 ms of simulated latency and 60 minutes of play. They run by hand or on a schedule.
  - **Ledger tests against a real PostgreSQL (M2):** include a crash in the middle of a transfer. In CI they run in a container, only when persistence paths change.
  - **Disconnect tests (M1):** a disconnected character stays in the world for the GDD's timeout.

## Example

```csharp
public class CombatActionRulesTests
{
    [TestCase(129u, CombatActionCheck.OnCooldown)]
    [TestCase(130u, CombatActionCheck.Allowed)]
    public void StartDodge_AfterADodge_AllowsOnlyOnceTheCooldownHasPassed(uint tick, CombatActionCheck expected)
    {
        // GIVEN
        CombatTimeline dodged = Dodge(default, StartTick);

        // WHEN
        CombatActionResult result = _rules.StartDodge(dodged, tick, MovementPhase.Grounded);

        // THEN
        Assert.That(result.Check, Is.EqualTo(expected), "The last tick of the 30-tick cooldown must refuse the dodge.");
    }
}
```
