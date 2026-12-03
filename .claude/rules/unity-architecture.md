---
paths:
  - "Assets/_Project/Scripts/**/*.cs"
  - "Assets/_Project/Scripts/**/*.asmdef"
---

# Project S Architecture

Game rules are plain C# shared by client and server; Unity handles input and rendering (GDD, Technical Constraints). The code is split into four layers, one assembly each, with feature folders inside (`Combat/`, `Characters/`, `Items/`, `Creatures/`...). Rules marked with a check name are enforced by that check, whose failure message says the fix; the rest are judgment.

## Rules

- **Rule 1 (Every Piece Lives In One Layer):**

  | Layer      | Assembly              | Holds                                                                                          |
  | :--------- | :-------------------- | :--------------------------------------------------------------------------------------------- |
  | Simulation | `ProjectS.Simulation` | Game rules as pure C#: damage, dodge windows, progression math, item rules. No engine          |
  | Shared     | `ProjectS.Shared`     | What both sides compile against: network messages and networked objects, IDs, data definitions |
  | Client     | `ProjectS.Client`     | Input, presentation, UI Toolkit, camera, audio, prediction                                     |
  | Server     | `ProjectS.Server`     | Authority: validation, spawning, persistence, access to the unique ledger, server-only data    |

  When a piece seems to need two layers, it is two pieces: the rule goes to Simulation, the network contract to Shared, the decision to Server, the feedback to Client.

- **Rule 2 (Dependencies Point Inward):** Shared references Simulation; Client and Server reference Shared and Simulation; Client and Server never reference each other, and no runtime assembly references Editor or tests (`AssemblyReferenceTests`). A feature that seems to need another reference is an architecture decision: stop and ask the user.
- **Rule 3 (Simulation Is Deterministic):** Simulation code receives everything it depends on (tick, UTC timestamps, a seeded random source, the current state) and returns results without side effects outside its own state, so client and server running the same rule on the same input agree and tests control every input (`BannedSymbols.Simulation.txt`, `StaticStateTests`). Take wall-clock time only from an injected `IWallClock` (UTC); keep durations shorter than a session in ticks and longer ones as persisted UTC timestamps, and resolve Brasília time (`America/Sao_Paulo`, from server config) in one tested place (`BannedSymbols.WallClock.txt`). Code that decides outcomes (Simulation, Shared, Server) parses and formats text with `CultureInfo.InvariantCulture`: a pt-BR machine reads `"1.5"` as 15. Text shown to players follows `unity-localization.md`.
- **Rule 4 (Numbers Are Data):** Keep server-tunable values in server config files validated by an EditMode schema test, send the client at login only the values prediction needs, keep server-only data (spawn tables, kill conditions, Aegis door candidates) under `Data/Server/` out of the client build, and give each shared value one source that everything reads.
- **Rule 5 (Simplest Code First):** Write the simplest code that works and add a pattern only when its problem is present; name that problem in the PR. Use `UnityEngine.Pool`, the Input System, `ListView`, the Localization package, FishNet SyncTypes, `ObserverCondition` and `[Replicate]`/`[Reconcile]` instead of writing your own pools, input layers, virtual lists, string tables, change tracking, interest management or prediction.
- **Rule 6 (Patterns For Known Problems):**

  | Problem                                                   | Pattern                                                                              |
  | :-------------------------------------------------------- | :----------------------------------------------------------------------------------- |
  | A player action must be sent, validated, queued or undone | Command: an immutable request object (see `unity-netcode.md` Rule 2; `CommandTests`) |
  | An entity whose states carry behavior                     | State (`Enter`, `Execute`, `Exit`), by the rule below                                |
  | Interchangeable behavior chosen at runtime or by data     | Strategy                                                                             |
  | Objects created and destroyed during play                 | Object pool (see `unity-performance.md` Rule 2)                                      |
  | Several concrete products behind one interface            | Factory, by the rule below                                                           |
  | One-to-many notification                                  | Observer through C# events; `UnityEvent` only for wiring done in the Inspector       |
  | Expensive work that only matters after a change           | Dirty flag                                                                           |
  | Many objects sharing immutable data                       | Flyweight in a ScriptableObject                                                      |
  | A UI that shows game state                                | MVP, or MVVM with UI Toolkit data binding (see `unity-ui-toolkit.md` Rule 5)         |

  Model an entity's states as an `enum` and a `switch` until a state needs its own enter or exit work or the enum is switched on in a second method; then convert it to State (`Enter`, `Execute`, `Exit`) and never convert it back (`StateSwitchTests`). Create objects with `new` until one caller chooses between two or more concrete types behind one interface; then create them through a non-static factory that looks them up by ID in a dictionary.

- **Rule 7 (Depend On Abstractions, Passed In):** Take every dependency that touches time, network, database, files or randomness, or that a test must fake, as an interface through the constructor or a serialized field; use concrete types for Simulation rules, value types and data definitions. The owner that creates a type wires it, and on the server a composition root in the bootstrap injects the handlers into the NetworkBehaviours in `OnStartServer`; `FishNet.InstanceFinder` is banned. Ask the user before adding any package, a DI framework included (`DependencyAllowlistTests`).
- **Rule 8 (Singletons Need Approval):** A global instance hides a dependency, leaks state between EditMode tests and keeps central services from moving out of the process. A type may expose one (a static `Instance`, `Current` or `Singleton`, or any static of its own type) only when it is on the allowlist in `SingletonAllowlistTests` as a `(type, reason)` pair. Static state elsewhere is `const` or `readonly` of an immutable type (`StaticStateTests`); an immutable type may keep sentinels (`static readonly Item None`).
- **Rule 9 (ScriptableObjects Hold Read-Only Definitions):** A ScriptableObject holds immutable shared definitions or presentation data, written with `[SerializeField] private` fields and read-only properties (`SerializationTests`). Runtime state lives in the object that owns it: in a shared asset every user would see the change, and in the Editor it survives Play Mode. There are no event channels in ScriptableObjects; events between types are C# events. Server-tunable values follow Rule 4.
- **Rule 10 (Every Subscription Has Its Unsubscription):** Components subscribe in `OnEnable` and unsubscribe in `OnDisable`; plain C# types subscribe in the constructor or `Initialize` and unsubscribe in `Dispose`, always with named methods (`SubscriptionTests`, `check:source`).
- **Rule 11 (Composition Over Inheritance):** Build behavior from small components and interfaces. Use an abstract base for shared core code and interfaces for optional abilities (`IDamageable`, `IInteractable`). A subclass keeps its base contract: an override that throws or does nothing means the hierarchy is wrong. Split an interface that forces empty implementations.
- **Rule 12 (Serialize Concrete Or Referenced Types):** Unity does not serialize interface-typed fields: serialize a concrete `MonoBehaviour` or `ScriptableObject`, or use `[SerializeReference]` for a plain C# implementation (`SerializationTests`).
- **Rule 13 (Every Script Lives In A Layer Assembly):** Scripts go under a layer folder with its `ProjectS` `.asmdef`; a script that falls into Assembly-CSharp escapes the analyzers, the banned lists and the layer tests. A new assembly is named `ProjectS.<Layer>[.<Part>]`, uses that name as `rootNamespace`, is not auto-referenced, and gets the layer's `csc.rsp` (`ScriptAssemblyTests`).
- **Rule 14 (Records Keep IDs, Not Names):** Store IDs, never names, in public records (Book of the God, ledger, monuments, announcements) and resolve names when showing them, so a rename, an LGPD erasure or a minor's anonymity reaches every record; log and send telemetry with pseudonymous `AccountId` and `CharacterId` only, and never send an `AccountId` to observers.
- **Rule 15 (Gold Is Whole Units):** Store gold as `long` whole units, round explicitly in Simulation with tests, and make market and bank operations idempotent by operation ID.

## Example

```csharp
// ProjectS.Simulation/Combat: the rule, deterministic and engine-free
/// <summary>Decides when a character may dodge and how long the dodge protects it.</summary>
public readonly struct DodgeRules
{
    private readonly int _cooldownTicks;
    private readonly int _invulnerableTicks;

    /// <summary>Initializes a new instance of the <see cref="DodgeRules"/> struct.</summary>
    /// <param name="cooldownTicks">Ticks between the start of one dodge and the next. Positive.</param>
    /// <param name="invulnerableTicks">Ticks of invulnerability from the start of a dodge. Not above the cooldown.</param>
    public DodgeRules(int cooldownTicks, int invulnerableTicks)
    {
        _cooldownTicks = cooldownTicks;
        _invulnerableTicks = invulnerableTicks;
    }

    /// <summary>Gets whether the cooldown since the last dodge has elapsed.</summary>
    /// <param name="currentTick">The tick being simulated.</param>
    /// <param name="lastDodgeTick">The tick the previous dodge started.</param>
    /// <returns>True once at least the cooldown has passed.</returns>
    public bool CanDodge(uint currentTick, uint lastDodgeTick)
    {
        return currentTick - lastDodgeTick >= _cooldownTicks;
    }
}

// ProjectS.Server/Combat: the decision, using the same rule
// ProjectS.Client/Combat: sends the request, plays the animation at once, shows the result
```

## Where Does It Go?

| Piece                                                | Layer                  |
| :--------------------------------------------------- | :--------------------- |
| A formula, a cooldown check, a state transition rule | Simulation             |
| A message both sides send, an item ID, a definition  | Shared                 |
| Accepting or rejecting a player request; saving data | Server                 |
| Reading input, animating, playing sound, drawing UI  | Client                 |
| A value balance will tune                            | Server config (Rule 4) |
