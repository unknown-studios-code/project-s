---
paths:
  - "Assets/_Project/Scripts/**/*.cs"
  - "Assets/_Project/Scripts/**/*.asmdef"
---

# Project S Architecture

## 1. Overview

Project S is a server-authoritative action MMORPG. Its game rules are plain C# shared by client and server; Unity handles input and rendering (GDD, Technical Constraints). The code is split into four layers, one assembly each, with feature folders inside (`Combat/`, `Characters/`, `Items/`, `Creatures/`...).

The layer references, engine-free Simulation, script placement, singletons and serialization are checked by the EditMode architecture tests and the banned API lists. Where a pattern fits, where a responsibility goes and whether a subscription is paired are your judgment.

## 2. Cross-References

- **Netcode** → [unity-netcode.md](unity-netcode.md) (Authority, request validation, replication, bandwidth)
- **Performance** → [unity-performance.md](unity-performance.md) (Hot paths, pooling, allocation)
- **Code Style** → [unity-code-style.md](unity-code-style.md) (Naming and method design)
- **Testing** → [unity-testing.md](unity-testing.md) (What to test in each layer)
- **Design source** → GDD _Technical Constraints_ through the `read-gdd` skill

## 3. Core Rules

- **Rule 1 (Every Piece Lives In One Layer):**

  | Layer      | Assembly              | Holds                                                                                          |
  | :--------- | :-------------------- | :--------------------------------------------------------------------------------------------- |
  | Simulation | `ProjectS.Simulation` | Game rules as pure C#: damage, dodge windows, progression math, item rules. No engine          |
  | Shared     | `ProjectS.Shared`     | What both sides compile against: network messages and networked objects, IDs, data definitions |
  | Client     | `ProjectS.Client`     | Input, presentation, UI Toolkit, camera, audio, prediction                                     |
  | Server     | `ProjectS.Server`     | Authority: validation, spawning, persistence, the Unique ledger, server-only data              |

  When a piece seems to need two layers, it is two pieces: the rule goes to Simulation, the network contract to Shared, the decision to Server, the feedback to Client.

- **Rule 2 (Dependencies Point Inward):** Shared references Simulation; Client and Server reference Shared and Simulation; Client and Server never reference each other, and no runtime assembly references Editor or tests. A feature that seems to need another reference is an architecture decision: stop and ask the user.
- **Rule 3 (Simulation Is Deterministic):** Simulation code receives everything it depends on (tick, elapsed time, a seeded random source, the current state) and returns results without side effects outside its own state. It never reads the clock, a global random, the engine, files or the network, and keeps no writable static state, so client and server running the same rule on the same input agree. Code that decides outcomes (Simulation, Shared, Server) parses and formats text with `CultureInfo.InvariantCulture`: a pt-BR machine reads `"1.5"` as 15.
- **Rule 4 (Numbers Are Data):** Values balance may change (health, damage, cooldowns, loss percentages, capacities) live in data, not code. Server-tunable values live in server configuration so they change without a client patch; server-only data (boss spawn tables, kill conditions) never ships in the client build. Each shared value has one source that everything reads, never copies kept in sync by hand.
- **Rule 5 (Simplest Code First):** Write the simplest code that works and add a pattern only when its problem is present (a third state, a second implementation, objects spawned every second); name that problem in the PR. Before writing a system, check whether Unity already has it: `UnityEngine.Pool` and its collection pools, the Animator state machine, Tilemap, the Input System.
- **Rule 6 (Patterns For Known Problems):**

  | Problem                                                   | Pattern                                                                                    |
  | :-------------------------------------------------------- | :----------------------------------------------------------------------------------------- |
  | A player action must be sent, validated, queued or undone | Command: an immutable request object (see [unity-netcode.md](unity-netcode.md) Rule 2)     |
  | An entity with several states, each with real behavior    | State (`Enter`, `Execute`, `Exit`)                                                         |
  | Interchangeable behavior chosen at runtime or by data     | Strategy                                                                                   |
  | Objects created and destroyed often                       | Object pool (see [unity-performance.md](unity-performance.md) Rule 2)                      |
  | Several kinds of one product created in one place         | Factory                                                                                    |
  | One-to-many notification                                  | Observer through C# events; `UnityEvent` only for wiring done in the Inspector             |
  | Expensive work that only matters after a change           | Dirty flag                                                                                 |
  | Many objects sharing immutable data                       | Flyweight in a ScriptableObject                                                            |
  | A large UI that mirrors game state                        | MVP, or MVVM with UI Toolkit data binding (see [unity-ui-toolkit.md](unity-ui-toolkit.md)) |

  Two or three simple states are an `enum` and a `switch`; one product type needs no factory. When a `switch` on kind keeps growing a case for every new variant, replace it with an abstraction that new variants implement.

- **Rule 7 (Depend On Abstractions, Passed In):** High-level code depends on interfaces or abstract types. A type receives what it uses through its constructor (plain C#) or serialized references (MonoBehaviour), wired by the owner that creates it or by the bootstrap scene, so every dependency is visible and replaceable in tests. Ask the user before adding a dependency-injection framework.
- **Rule 8 (Singletons Need Approval):** A global instance hides a dependency, leaks state between EditMode tests and breaks when one server process hosts several zones. A type may expose one (a static `Instance`, `Current` or `Singleton`, or a mutable static of its own type) only when it is on the allowlist in `SingletonAllowlistTests`, with the reason in the PR. Immutable sentinels (`static readonly Item None`) are fine.
- **Rule 9 (ScriptableObjects Hold Read-Only Configuration):** A ScriptableObject holds shared data that does not change at runtime, written with `[SerializeField] private` fields and read-only properties. Runtime state lives in the object that owns it: in a shared asset every user would see the change, and in the Editor it survives Play Mode.
- **Rule 10 (Every Subscription Has Its Unsubscription):** Components subscribe in `OnEnable` and unsubscribe in `OnDisable`; plain C# types subscribe in the constructor or `Initialize` and unsubscribe in `Dispose`. Subscribe named methods so the matching `-=` can remove them.
- **Rule 11 (Composition Over Inheritance):** Build behavior from small components and interfaces. Use an abstract base for shared core code and interfaces for optional abilities (`IDamageable`, `IInteractable`). A subclass keeps its base contract: an override that throws or does nothing means the hierarchy is wrong. Split an interface that forces empty implementations.
- **Rule 12 (Serialize Concrete Or Referenced Types):** Unity does not serialize interface-typed fields. Serialize a reference to a concrete `MonoBehaviour` or `ScriptableObject`, or use `[SerializeReference]` for a plain C# implementation.
- **Rule 13 (Every Script Lives In A Layer Assembly):** Scripts go under a layer folder with its `ProjectS` `.asmdef`; a script that falls into Assembly-CSharp escapes the analyzers, the banned lists and the layer tests. A new assembly is named `ProjectS.<Layer>[.<Part>]`, uses that name as `rootNamespace`, is not auto-referenced, and gets the layer's `csc.rsp`.

## 4. Code & Configuration Examples

### 🚫 Don't (Bad)

```csharp
// ProjectS.Client — a rule, a decision and presentation in one place
public class DodgeController : MonoBehaviour
{
    public static DodgeController Instance; // ❌ singleton off the allowlist

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) && Time.time - _lastDodge > 0.8f) // ❌ legacy input, magic number
        {
            _isInvulnerable = true; // ❌ the client decides an authoritative outcome
            FindAnyObjectByType<HudView>().ShowDodge(); // ❌ scene search (banned)
        }
    }
}
```

### ✅ Do (Good)

```csharp
// ProjectS.Simulation/Combat — the rule, deterministic and engine-free
public readonly struct DodgeRules
{
    private readonly int _cooldownTicks;
    private readonly int _invulnerableTicks;

    public DodgeRules(int cooldownTicks, int invulnerableTicks)
    {
        _cooldownTicks = cooldownTicks;
        _invulnerableTicks = invulnerableTicks;
    }

    public bool CanDodge(uint currentTick, uint lastDodgeTick)
    {
        return currentTick - lastDodgeTick >= _cooldownTicks;
    }

    public bool IsInvulnerable(uint currentTick, uint dodgeStartTick)
    {
        return currentTick - dodgeStartTick < _invulnerableTicks;
    }
}

// ProjectS.Server/Combat — the decision, using the same rule
// ProjectS.Client/Combat — sends the request, plays the animation at once, shows the result
```

## 5. Quick Reference & Decision Matrix

| Where does it go?                                    | Layer                                        |
| :--------------------------------------------------- | :------------------------------------------- |
| A formula, a cooldown check, a state transition rule | Simulation                                   |
| A message both sides send, an item ID, a definition  | Shared                                       |
| Accepting or rejecting a player request; saving data | Server                                       |
| Reading input, animating, playing sound, drawing UI  | Client                                       |
| A value balance will tune                            | Data (server config if secret or tuned live) |
