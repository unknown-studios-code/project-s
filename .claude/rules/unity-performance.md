---
paths:
  - "Assets/_Project/Scripts/**/*.cs"
---

# Unity Performance

## 1. Overview

Project S runs fights of 100 to 200 players on one server instance (GDD, Technical Constraints), so the cost of a line is multiplied by the tick rate and the number of entities. A hot path is code that runs:

- every server tick, including all Simulation code a tick calls;
- once per entity (player, creature, projectile) per tick or per frame;
- every client frame (`Update`, `LateUpdate`, UI refresh, per-frame callbacks).

Rules 1–8 apply to hot paths. Elsewhere (loading, menus, one-off setup) clarity wins: LINQ and allocation are fine there. Measure before optimizing; the Profiler and the Memory Profiler decide, not intuition. The Unity analyzers and banned API lists catch the mechanical cases (scene searches, LINQ in Simulation, `Renderer.material` in Client, tag comparison, allocating physics queries).

## 2. Cross-References

- **Architecture** → [unity-architecture.md](unity-architecture.md) (Pooling and dirty flag as patterns)
- **Netcode** → [unity-netcode.md](unity-netcode.md) (Bandwidth, aggregation, network level of detail)
- **Testing** → [unity-testing.md](unity-testing.md) (Performance tests)

## 3. Core Rules

- **Rule 1 (No Garbage In Hot Paths):** In a hot path, create nothing the garbage collector must later collect: no `new` of classes or collections, no LINQ, no string concatenation or interpolation, no closures that capture variables, no boxing of structs, no `params` arrays. Reuse buffers owned by the caller or the system, prefer structs for small short-lived data, and borrow temporary collections from `ListPool<T>`, `HashSetPool<T>` or `DictionaryPool<TKey, TValue>` (`UnityEngine.Pool`), releasing them when done.
- **Rule 2 (Pool What Spawns Often):** Projectiles, hit effects, damage numbers and anything created and destroyed during a fight come from `UnityEngine.Pool.ObjectPool<T>`, with `collectionCheck` on in the Editor and `maxSize` set. Warm pools during loading, and reset every field when an object returns. A networked object (a `NetworkObject`) is pooled by FishNet instead: get it with `NetworkManager.GetPooledInstantiated`, spawn it with `ServerManager.Spawn` and return it with `Despawn(DespawnType.Pool)`, so clients reuse their copies too.
- **Rule 3 (Look Things Up Once):** Cache components, transforms, query results and IDs in `Awake` or at construction. Inside a per-frame loop, call `GetComponent`, `Camera.main` or a dictionary lookup by string only when the result can change.
- **Rule 4 (Choose The Collection By Access Pattern):** Arrays or `List<T>` with a preset capacity for iteration; `Dictionary<TKey, TValue>` keyed by an integer ID for lookups; `HashSet<T>` for membership. Iterate lists with `for` in hot paths. Size a collection once when its maximum is known (players per channel, targets per attack).
- **Rule 5 (Do Expensive Work Only When Needed):** Recompute derived values after a change (dirty flag), not every tick. Spread periodic work (AI decisions, interest checks, regeneration) across ticks instead of running it for every entity in the same tick.
- **Rule 6 (Shared Materials Only):** Read and change materials through `sharedMaterial` or a `MaterialPropertyBlock`; `Renderer.material` silently clones the material and leaks it.
- **Rule 7 (Profile Systems That Run Every Tick):** Wrap each per-tick server system and each per-frame client system in a `ProfilerMarker`, so its cost shows by name in the Profiler. A performance fix comes with a before-and-after measurement in the PR.
- **Rule 8 (Physics Queries Without Allocation):** Use the non-allocating physics queries with a reused results buffer, a layer mask and a maximum distance.

## 4. Code & Configuration Examples

### 🚫 Don't (Bad)

```csharp
private void Update()
{
    var enemies = FindObjectsByType<Enemy>(FindObjectsSortMode.None) // ❌ scene search every frame (banned)
        .Where(enemy => enemy.IsAlive)                                // ❌ LINQ allocates
        .ToList();                                                    // ❌ new list every frame

    foreach (Enemy enemy in enemies)
    {
        enemy.GetComponent<Renderer>().material.color = Color.red;    // ❌ lookup per frame, material clone
        _label.text = "HP: " + enemy.Health;                          // ❌ string allocation per frame
    }
}
```

### ✅ Do (Good)

```csharp
private static readonly ProfilerMarker _updateMarker = new("EnemyHighlighter.Update");
private static readonly int _colorId = Shader.PropertyToID("_BaseColor");

private readonly List<Enemy> _aliveEnemies = new(capacity: 128);
private MaterialPropertyBlock _propertyBlock;

private void Awake()
{
    _propertyBlock = new MaterialPropertyBlock();
}

private void Update()
{
    using (_updateMarker.Auto())
    {
        for (int i = 0; i < _aliveEnemies.Count; i++)
        {
            _propertyBlock.SetColor(_colorId, Color.red);
            _aliveEnemies[i].Renderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
```

## 5. Quick Reference & Decision Matrix

| Situation                                   | Do                                                  |
| :------------------------------------------ | :-------------------------------------------------- |
| Runs per tick, per entity or per frame      | Hot path: Rules 1–8 apply                           |
| Runs once (load, menu, setup)               | Write it clearly; LINQ and allocation are fine      |
| Object created and destroyed during a fight | Pool it                                             |
| Value derived from other values             | Recompute on change, not every tick                 |
| "This is probably slow"                     | Profile first; fix with a measured before and after |
