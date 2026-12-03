---
paths:
  - "Assets/_Project/Scripts/Simulation/**/*.cs"
  - "Assets/_Project/Scripts/Shared/**/*.cs"
  - "Assets/_Project/Scripts/Client/**/*.cs"
  - "Assets/_Project/Scripts/Server/**/*.cs"
---

# Unity Performance

Fights target 100 players on one server instance and may reach 200 once the M0 load tests confirm it (GDD, Technical Constraints), so the cost of a line is multiplied by the tick rate and the number of entities. A hot path is code that runs:

- every server tick, including all Simulation code a tick calls;
- once per entity (player, creature, projectile) per tick or per frame;
- every client frame (`Update`, `LateUpdate`, UI refresh, per-frame callbacks).

Rules 1–8 apply to hot paths. Elsewhere (loading, menus, one-off setup) clarity wins: LINQ and allocation are fine there. The Unity analyzers and banned API lists catch the mechanical cases (scene searches, LINQ in Simulation, `Renderer.material` in Client, tag comparison, allocating physics queries). Measure before optimizing: you cannot run the Profiler, so add a `ProfilerMarker`, say which measurement the user should take, and ask for the numbers.

## Rules

- **Rule 1 (No Garbage In Hot Paths):** In a hot path, create nothing the garbage collector must later collect: no `new` of classes or collections, no LINQ, no string concatenation or interpolation, no closures that capture variables, no boxing of structs, no `params` arrays. Reuse buffers owned by the caller or the system, prefer structs for small short-lived data, and borrow temporary collections from `ListPool<T>`, `HashSetPool<T>` or `DictionaryPool<TKey, TValue>` (`UnityEngine.Pool`), releasing them when done.
- **Rule 2 (Pool What Spawns During Play):** Get every object created or destroyed during play from a `UnityEngine.Pool` pool (`maxSize` set, `collectionCheck` on in the Editor, warmed while loading, every field reset on release), and every `NetworkObject` from FishNet's pool (`NetworkManager.GetPooledInstantiated`, `ServerManager.Spawn`, `Despawn(DespawnType.Pool)`); call `Instantiate` only while loading.
- **Rule 3 (Look Things Up Once):** Cache components, transforms, query results and IDs in `Awake` or at construction. Inside a per-frame loop, call `GetComponent`, `Camera.main` or a dictionary lookup by string only when the result can change.
- **Rule 4 (Choose The Collection By Access Pattern):** Arrays or `List<T>` with a preset capacity for iteration; `Dictionary<TKey, TValue>` keyed by an integer ID for lookups; `HashSet<T>` for membership. Iterate lists with `for` in hot paths. Size a collection once when its maximum is known (players per channel, targets per attack).
- **Rule 5 (Do Expensive Work Only When Needed):** Recompute derived values when their inputs change (dirty flag), not every tick; networked state already tracks its changes through FishNet SyncTypes. Spread periodic work (AI decisions, interest checks, regeneration) across ticks instead of running it for every entity in the same tick.
- **Rule 6 (Shared Materials Only):** Read and change materials through `sharedMaterial` or a `MaterialPropertyBlock`; `Renderer.material` silently clones the material and leaks it.
- **Rule 7 (Profile Systems That Run Every Tick):** Wrap each per-tick server system and each per-frame client system in a `ProfilerMarker`, so its cost shows by name in the Profiler. A performance fix states, in the PR, the before-and-after measurement the user took.
- **Rule 8 (Physics Queries Without Allocation):** Use the non-allocating physics queries with a reused results buffer, a layer mask and a maximum distance.

## Example

```csharp
private static readonly ProfilerMarker _refreshMarker = new("EnemyHighlighter.Refresh");
private static readonly int _colorId = Shader.PropertyToID("_BaseColor");

private readonly List<Enemy> _highlighted = new(capacity: 128);
private MaterialPropertyBlock _propertyBlock;

private void Awake()
{
    _propertyBlock = new MaterialPropertyBlock();
    _propertyBlock.SetColor(_colorId, Color.red);
}

// Runs when the target set changes, not every frame
public void Highlight(IReadOnlyList<Enemy> targets)
{
    using (_refreshMarker.Auto())
    {
        _highlighted.Clear();
        for (int i = 0; i < targets.Count; i++)
        {
            targets[i].Renderer.SetPropertyBlock(_propertyBlock);
            _highlighted.Add(targets[i]);
        }
    }
}
```
