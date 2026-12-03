---
paths:
  - "Assets/_Project/Scripts/**/*.cs"
---

# Unity Netcode (FishNet)

## 1. Overview

Project S runs an authoritative dedicated server with FishNet. The game rules are plain C# in Simulation, shared by client and server; the server decides every outcome and the client shows it (GDD, Technical Constraints).

FishNet 4.7.4 (free) comes from the Package Manager as a git URL pinned to its tag (`Packages/manifest.json`); upgrade by changing the tag and re-running the suites. Its runtime assembly is `FishNet.Runtime`, referenced by Shared, Client and Server, never by Simulation. The API reference is the package source in `Library/PackageCache/com.firstgeargames.fishnet@*/Runtime` and <https://fish-networking.gitbook.io/docs/>; read them before using a FishNet type, and revisit this file after the M0 network experiment.

Some features compile in the free package but do nothing until FishNet Pro is installed: collider rollback (`RollbackManager.Rollback` has an empty body), the Yak offline transport and the `NetworkTransform` fields marked `*` in the Inspector, such as level of detail. Code that depends on them goes behind an interface, so tests and the free package still run.

## 2. Cross-References

- **Architecture** → [unity-architecture.md](unity-architecture.md) (Layers; Simulation is deterministic)
- **Performance** → [unity-performance.md](unity-performance.md) (Per-tick cost)
- **Testing** → [unity-testing.md](unity-testing.md) (Validation tests; Multiplayer Play Mode)
- **Design source** → GDD _Technical Constraints_ and _Combat_ through the `read-gdd` skill

## 3. Core Rules

- **Rule 1 (The Client Sends Intent, The Server Decides):** A client sends what the player wants to do (move, attack, dodge, use, trade), never a result (damage dealt, a hit, loot, a position it was not allowed to reach). The server computes the outcome with Simulation and replicates it, because any value a client computes can be forged. The server is always dedicated, so client code never uses `ServerManager` and server code never uses `ClientManager`.
- **Rule 2 (Every Request Is Validated On The Server):** A request is a command object carrying everything the server needs. Before acting, the server handler checks that the sender owns the entity it acts for, that the entity's state allows the action, cooldowns and resources, range and line of sight, and the request rate. The check is a Simulation or Server rule that tests can call. Apply the request only after every check passes, so a rejected request changes nothing; log the rejection on the server. `[ServerRpc]` keeps `RequireOwnership = true`; set it to `false` only on world objects a player does not own (a door, a chest), whose handler then checks the sender's right to act.
- **Rule 3 (Networked Types Live In Shared):** RPC, SyncType and broadcast layouts must match in the client and server builds, so every `NetworkBehaviour` and every `IBroadcast` struct lives in Shared. Its server-side handling delegates to an interface declared in Shared and implemented in Server, registered when the server starts; client-side feedback goes through events Client subscribes to. Server-only data and logic stay in Server. Wire messages in Shared are structs with public fields, because FishNet's generated serializer writes public fields. A `NetworkBehaviour` starts in `OnStartNetwork`, `OnStartServer` or `OnStartClient` (`public override`) and subscribes there, undoing it in the matching `OnStop*`: FishNet rewrites `Awake` for its own initialization, and network state is not ready before these callbacks.
- **Rule 4 (Gameplay Runs On The Tick):** Authoritative gameplay advances in `TimeManager.OnTick`, not in `Update`. Pass `TimeManager.Tick` and `TimeManager.TickDelta` into Simulation; derive game time from ticks, never from frame time (`UnityEngine.Time` is banned in Server).
- **Rule 5 (Combat Follows The GDD Model):** The client plays an attack's animation at once and sends its `PreciseTick` (`TimeManager.GetPreciseTick`) with the request; the server resolves the hit at the attack's fixed timing and validates it with collider rollback (`RollbackManager.Rollback`, then `Return`). Collider rollback needs FishNet Pro, so hit validation goes behind an `IHitValidator` in Server with a non-rollback implementation until Pro is installed. Dodge invulnerability windows absorb latency. No player-to-player grabs and no physics-based crowd control.
- **Rule 6 (Choose The Replication Tool By Lifetime):**
  - State a late-joining client must see (health, equipment, stance): a `readonly SyncVar<T>` or `SyncList<T>` field on the `NetworkBehaviour`. The `[SyncVar]` attribute is obsolete and fails the compile.
  - A one-off event for nearby players (an attack started, an effect played): an `[ObserversRpc]`.
  - Something for one client only (an inventory change, a rejection reason): a `[TargetRpc]` with the `NetworkConnection` first.
  - A message not tied to a networked object (login, chat, God announcements, door queue): an `IBroadcast` struct.
  - Replicate IDs and compact values, never Unity objects, and nothing clients can derive from other replicated state.
- **Rule 7 (Predict Only Where Feel Needs It):** Client prediction covers the local player's movement and dodge, with `[Replicate]` and `[Reconcile]` methods built on the same Simulation code. Everything else waits for the server.
- **Rule 8 (Large Fights Are Budgeted):** Design every message for 100 to 200 players in one place: aggregate damage per time window instead of one message per hit; cap targets per area attack (boss wipe mechanics excepted); send a boss attack as one telegraphed event; limit who receives updates with `ObserverCondition`s such as `DistanceCondition`; send movement on start and stop, without facing-only updates.
- **Rule 9 (Uniques Change Hands Only In The Database):** Ownership of a Unique changes only inside a database transaction that also writes the append-only transfer ledger. A zone server never holds the truth about who owns a Unique; it asks and reports.
- **Rule 10 (Write The Failure Paths First):** For each networked feature, define what happens on disconnect, timeout, rejected request and server restart before the happy path. The client UI shows connection state and pending requests, and treats a request as pending until the server answers.
- **Rule 11 (Check With A Real Server):** A networked feature is done when it works in Multiplayer Play Mode with a dedicated server and at least two clients, including the rejected cases.

## 4. Code & Configuration Examples

### 🚫 Don't (Bad)

```csharp
// ❌ The client reports a result, and the server applies it without checking
[ServerRpc]
private void ApplyDamage(int targetId, int damage)
{
    _health.Apply(targetId, damage); // ❌ trusts the client's number and target
}
```

### ✅ Do (Good)

```csharp
// ProjectS.Shared: the contract both builds compile. FishNet fills sender with the caller's connection.
[ServerRpc]
private void RequestAttack(AttackRequest request, NetworkConnection sender = null)
{
    _attackHandler.Handle(sender, request);
}

// ProjectS.Server: the decision, through the IAttackHandler declared in Shared
public void Handle(NetworkConnection sender, AttackRequest request)
{
    AttackCheck check = _combatRules.CheckAttack(_world.EntityOf(sender), request, _timeManager.Tick);

    if (!check.IsAllowed)
    {
        _log.Rejected(sender, request, check.Reason);
        return;
    }

    // Resolved at the hit tick by the IHitValidator (collider rollback with FishNet Pro)
    _hitResolver.Schedule(request, check.HitTick);
}
```

## 5. Quick Reference & Decision Matrix

| What to send                               | FishNet tool                                       |
| :----------------------------------------- | :------------------------------------------------- |
| A player's intent                          | `[ServerRpc]`, validated on the server (Rules 1–2) |
| State a late joiner needs                  | `readonly SyncVar<T>` / `SyncList<T>`              |
| A visible one-off event for nearby players | `[ObserversRpc]`                                   |
| A private update for one player            | `[TargetRpc]`                                      |
| A message not tied to an object            | `IBroadcast` struct                                |
| Many hits in a short window                | One aggregated message per window                  |
| Code that runs every tick                  | `TimeManager.OnTick`                               |
