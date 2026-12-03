---
paths:
  - "Assets/_Project/Scripts/Tests/**/*.cs"
---

# Unity Testing

## 1. Overview

A test fails for exactly one reason, and its name says which. Tests run with the Unity Test Framework (NUnit) in two assemblies, `ProjectS.Tests.EditMode` and `ProjectS.Tests.PlayMode`. Both see the `internal` members of every layer through `InternalsVisibleTo`, so nothing is made public for a test.

Checked by tools: test and fixture names, the GIVEN/WHEN/THEN markers, `[Timeout]` on PlayMode tests, NUnit-only test dependencies, and the banned test APIs (clock, unseeded random, reflection into privates, `Resources`, classic asserts, `[Ignore]`, `[Explicit]`, `Assume`). A skipped or inconclusive test fails the run. The rest is judgment.

## 2. Cross-References

- **Architecture** → [unity-architecture.md](unity-architecture.md) (What each layer holds, and so what its tests cover)
- **Netcode** → [unity-netcode.md](unity-netcode.md) (Server validation and multiplayer checks)
- **Tooling** → [build-and-tooling.md](build-and-tooling.md) (Running the suites; adding a check)

## 3. Core Rules

- **Rule 1 (EditMode By Default):** Write an EditMode test unless the behavior needs the engine running (frames, physics, scene loading, coroutines). Simulation and Shared code is always testable in EditMode, and EditMode runs in seconds.
- **Rule 2 (Test Each Layer For Its Job):**
  - **Simulation:** every rule, exhaustively, including the boundaries (the last tick of a dodge window, zero and maximum values).
  - **Server:** every request handler, including the requests it must reject (wrong owner, on cooldown, out of range, wrong state).
  - **Shared:** message and data round trips where serialization is custom.
  - **Client:** only logic of its own, such as prediction and correction; presentation is checked by playing.
- **Rule 3 (Name And Shape):** A fixture is `<TypeUnderTest>Tests`. A test is `MemberUnderTest_Scenario_ExpectedOutcome` (`CanDodge_CooldownElapsed_ReturnsTrue`). The body has `// GIVEN`, `// WHEN` and `// THEN` markers; keep an empty `// GIVEN` rather than dropping it, and use `// THEN` alone for a test that only checks a fact.
- **Rule 4 (One Behavior Per Test):** One act and the assertions about its result. Use `[TestCase]` for the same behavior over several inputs. Keep loops and branches out of the decision of what to assert.
- **Rule 5 (Assert With Constraints):** Use `Assert.That(actual, Is.EqualTo(expected), message)` and the other constraint forms, with a message that says what went wrong in game terms. Compare floats with `.Within(tolerance)`.
- **Rule 6 (Deterministic Inputs):** A test controls its time, randomness and order: pass ticks and seeds in. A test that passes or fails depending on timing is a bug.
- **Rule 7 (Through The Public Or Internal API):** Test behavior through the members the code exposes. Build fixtures in code.
- **Rule 8 (Hand-Written Fakes):** Replace a dependency with a small hand-written fake that implements its interface; ask the user before adding a mocking framework.
- **Rule 9 (Tests Pass Alone And In Any Order):** Destroy every `GameObject` and `ScriptableObject` a test creates, in `[TearDown]` with `Object.DestroyImmediate` in EditMode, and reset any static state the test touched. No test depends on another's leftovers.
- **Rule 10 (PlayMode Tests Cannot Hang):** Every `[UnityTest]` has `[Timeout]`. Yield only as many frames as the behavior needs, and say why in the `// WHEN` block.
- **Rule 11 (A Bug Fix Comes With Its Test):** Write the test that reproduces the bug first, watch it fail, then fix the code.
- **Rule 12 (Multiplayer Behavior Is Checked With Multiplayer Play Mode):** Networked features are checked with a dedicated server and at least two clients in Multiplayer Play Mode, including what the server rejects. Automated tests cover the rules; this check covers the wiring.
- **Rule 13 (Architecture Tests Guard Conventions):** A convention a tool can check by reflection or by reading sources becomes a test in `Tests/EditMode/Architecture/`. Its failure message names the offending member or file and says what to change. Use `ProjectAssemblies` to reach the project's types.

## 4. Code & Configuration Examples

### 🚫 Don't (Bad)

```csharp
[Test]
public void TestDodge() // ❌ name says nothing
{
    var rules = new DodgeRules(10, 4);
    Assert.IsTrue(rules.CanDodge((uint)DateTime.Now.Second, 0)); // ❌ clock (banned), classic assert, no message
    Assert.IsFalse(rules.IsInvulnerable(100, 0));                // ❌ second behavior in the same test
}
```

### ✅ Do (Good)

```csharp
public class DodgeRulesTests
{
    [TestCase(10u, true)]
    [TestCase(9u, false)]
    public void CanDodge_TicksSinceLastDodge_MatchesCooldown(uint currentTick, bool expected)
    {
        // GIVEN
        var rules = new DodgeRules(cooldownTicks: 10, invulnerableTicks: 4);

        // WHEN
        bool canDodge = rules.CanDodge(currentTick, lastDodgeTick: 0);

        // THEN
        Assert.That(canDodge, Is.EqualTo(expected), "Dodge availability must follow the 10-tick cooldown.");
    }
}
```

## 5. Quick Reference & Decision Matrix

| Situation                                   | Choice                                        |
| :------------------------------------------ | :-------------------------------------------- |
| Pure rule, data, request validation         | EditMode                                      |
| Needs frames, physics, scenes or coroutines | PlayMode with `[Timeout]`                     |
| Same behavior, several inputs               | `[TestCase]`                                  |
| Dependency on another system                | Hand-written fake behind an interface         |
| Networked feature                           | Multiplayer Play Mode: server and two clients |
| A convention keeps getting broken           | A new architecture test                       |
