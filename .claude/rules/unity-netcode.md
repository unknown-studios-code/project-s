---
paths:
  - "Assets/_Project/Scripts/Shared/**/*.cs"
  - "Assets/_Project/Scripts/Client/**/*.cs"
  - "Assets/_Project/Scripts/Server/**/*.cs"
---

# Unity Netcode (FishNet)

Project S runs an authoritative dedicated server with FishNet. The game rules are plain C# in Simulation, shared by client and server; the server decides every outcome and the client shows it (GDD, Technical Constraints).

FishNet Pro comes from the Package Manager as a git URL to the private `unknown-studios-code/fishnet-pro` repository, pinned to a tag named after the FishNet version. That repository holds the `Assets/FishNet` folder of the Pro unitypackage and stays private, because the FishNet license lets the buyer share Pro only with their team. `Packages/manifest.json` holds the version; an upgrade imports the new unitypackage into that repository, pushes the new tag, changes the tag here and re-runs the suites. Its runtime assembly is `FishNet.Runtime`, referenced by Shared, Client and Server, never by Simulation. Read the package source in `Library/PackageCache/com.firstgeargames.fishnet@*/Runtime` and <https://fish-networking.gitbook.io/docs/> before using a FishNet type.

Pro adds collider rollback (`RollbackManager`), network level of detail, automatic code stripping, extrapolation in `NetworkTransform`, synchronized parameters in `NetworkAnimator` and the Yak offline transport. The public FishNet package compiles the same types with those bodies empty, so code that uses them would fail silently there; `DependencyAllowlistTests` keeps the manifest on the Pro repository.

## Rules

- **Rule 1 (The Client Sends Intent, The Server Decides):** A client sends what the player wants to do (move, attack, dodge, use, trade), never a result (damage dealt, a hit, loot, a position it was not allowed to reach). The server computes the outcome with Simulation and replicates it, because any value a client computes can be forged. The server is always dedicated, so client code never uses `ServerManager` and server code never uses `ClientManager` (banned lists).
- **Rule 2 (Every Request Is Validated On The Server):** A request is an immutable command object carrying everything the server needs (`CommandTests`). Before acting, the server handler checks that the sender owns the entity it acts for, that the entity's state allows the action, cooldowns and resources, range and line of sight, the request rate, the location (towns, zone color), the hunt bag, the account state (2FA, cooldowns, blocks) and every movement. The check is a Simulation or Server rule that tests can call. Apply the request only after every check passes, so a rejected request changes nothing; log the rejection on the server by ID (`unity-architecture.md` Rule 14). `[ServerRpc]` keeps `RequireOwnership = true`; set it to `false` only on world objects a player does not own (a door, a chest), whose handler then checks the sender's right to act.
- **Rule 3 (Networked Types Live In Shared):** RPC, SyncType and broadcast layouts must match in the client and server builds, so every `NetworkBehaviour` and every `IBroadcast` struct lives in Shared (`NetworkedTypeTests`). Its server-side handling delegates to an interface declared in Shared and implemented in Server, which the server's composition root injects in `OnStartServer`; client-side feedback goes through events Client subscribes to. Server-only data and logic stay in Server. FishNet Pro also strips release builds (`StripReleaseBuilds` in `Assets/FishNet.Config.XML`): a client build loses the `[ServerRpc]` bodies, the `[Server]` methods and `OnStartServer` with the other server callbacks, and the server build loses their client counterparts. Mark a Shared method that only one side runs `[Server]` or `[Client]` so it goes too. Stripping skips development builds and removes method bodies, not types or data, so it is a second layer and never the reason server logic may live in Shared. Wire messages in Shared are structs with public fields, because FishNet's generated serializer writes public fields. A `NetworkBehaviour` starts in `OnStartNetwork`, `OnStartServer` or `OnStartClient` (`public override`) and subscribes there, undoing it in the matching `OnStop*`: FishNet rewrites `Awake` for its own initialization, and network state is not ready before these callbacks.
- **Rule 4 (Gameplay Runs On The Tick):** Authoritative gameplay advances in `TimeManager.OnTick`, never in `Update` (`NetworkedTypeTests`; `UnityEngine.Time` is banned in Shared and Server). Pass `TimeManager.Tick` and `TimeManager.TickDelta` into Simulation and derive game time from ticks; durations longer than a session use UTC timestamps (`unity-architecture.md` Rule 3).
- **Rule 5 (Combat Follows The GDD Model):** The client plays an attack's animation at once and sends its `PreciseTick` (`TimeManager.GetPreciseTick`) with the request; the server resolves the hit at the attack's fixed timing and validates it with collider rollback (`RollbackManager.Rollback`, then `Return`) behind an `IHitValidator`. The interface lets the server handler tests fake the hit result in EditMode, since rollback needs a running `NetworkManager`, registered colliders and real tick history, and it keeps the `Rollback`/`Return` pair in one implementation that returns the colliders in a `finally`, because a missed `Return` corrupts every later hit check in that tick. Dodge invulnerability windows absorb latency. No player-to-player grabs and no physics-based crowd control. Model combat action states as a transition table in Simulation that client prediction and the server share; the Animator only mirrors the current state.
- **Rule 6 (Choose The Replication Tool By Lifetime):**
  - State a late-joining client must see (health, equipment, stance): a `readonly SyncVar<T>` or `SyncList<T>` field on the `NetworkBehaviour`. The `[SyncVar]` attribute is obsolete and fails the compile.
  - A one-off event for nearby players (an attack started, an effect played): an `[ObserversRpc]`.
  - Something for one client only (an inventory change, a rejection reason): a `[TargetRpc]` with the `NetworkConnection` first.
  - A message not tied to a networked object (login, chat, door queue): an `IBroadcast` struct. A message that crosses channels (God announcements, the door queue) comes from a central service; the broadcast is only its last hop to the clients of one server.
  - Replicate IDs and compact values, never Unity objects (`NetworkedTypeTests`), and nothing clients can derive from other replicated state.
- **Rule 7 (Predict Only Where Feel Needs It):** Client prediction covers the local player's movement and dodge, with `[Replicate]` and `[Reconcile]` methods built on the same Simulation code. Everything else waits for the server.
- **Rule 8 (Large Fights Are Budgeted):** Fights target 100 players in one place and may reach 200 once the M0 load tests confirm it. Aggregate damage per time window instead of one message per hit; cap targets per area attack (boss wipe mechanics excepted); send a boss attack as one telegraphed event; batch buffs; limit who receives updates with `ObserverCondition`s such as `DistanceCondition` and network level of detail; send movement on start and stop, without facing-only updates. Time dilation is an emergency valve, not a design tool.
- **Rule 9 (Uniques Change Hands Only In The Database):** Ownership of a Unique changes only inside a database transaction that also writes the append-only transfer ledger. A zone server never holds the truth about who owns a Unique; it asks and reports.
- **Rule 10 (Write The Failure Paths First):** For each networked feature, define what happens on disconnect, timeout, rejected request and server restart before the happy path. A disconnected player's character stays in the world for the GDD's timeout: remove ownership instead of despawning it. The client UI shows connection state and pending requests, and treats a request as pending until the server answers.
- **Rule 11 (Check With A Real Server):** Tests cover the rules; the wiring needs a dedicated server and two clients at 150 ms, rejected requests included, and capacity needs the M0 bot load tests (`unity-testing.md` Rule 14). Play it yourself: `npm run playtest` measures a scenario and passes or fails, and `npm run play` lets you try things by hand (`.claude/skills/start-task/references/playtest.md`). Never leave a scenario for the user to run; record the results in the PR before calling the feature done.

## Example

```csharp
// ❌ The client reports a result, and the server applies it without checking
[ServerRpc]
private void ApplyDamage(int targetId, int damage)
{
    _health.Apply(targetId, damage);
}
```

```csharp
// ProjectS.Shared: the contract both builds compile. FishNet fills sender with the caller's connection.
[ServerRpc]
private void RequestAttack(AttackRequest request, NetworkConnection sender = null)
{
    var receipt = new AttackReceipt(_characterId, sender == Owner, TimeManager.Tick);
    AttackRejectionReason rejection = _attackHandler.Handle(receipt, request);
    // ...
}

// ProjectS.Server: the decision, through the IAttackHandler declared in Shared
public AttackRejectionReason Handle(AttackReceipt receipt, AttackRequest request)
{
    // An accepted attack queues its hit, which the IHitValidator resolves at the hit tick (collider rollback, FishNet Pro)
    AttackRejectionReason rejection = TryStartAttack(receipt, request);
    if (rejection != AttackRejectionReason.None)
    {
        LogAttackRejection(receipt, rejection);
    }

    return rejection;
}
```

## Which Tool?

| What to send                                      | FishNet tool                                          |
| :------------------------------------------------ | :---------------------------------------------------- |
| A player's intent                                 | `[ServerRpc]`, validated on the server (Rules 1–2)    |
| State a late joiner needs                         | `readonly SyncVar<T>` / `SyncList<T>`                 |
| What a client needs before an object's first tick | The spawn's payload: `WritePayload` and `ReadPayload` |
| A visible one-off event for nearby players        | `[ObserversRpc]`                                      |
| A private update for one player                   | `[TargetRpc]`                                         |
| A message not tied to an object                   | `IBroadcast` struct                                   |
| Many hits in a short window                       | One aggregated message per window                     |
| Code that runs every tick                         | `TimeManager.OnTick`                                  |
