---
paths:
  - "Assets/_Project/Scripts/**/*.cs"
---

# Unity C# Code Style

## 1. Overview

Formatting, casing, member order, file layout and many naming rules are enforced by CSharpier, `.editorconfig`, StyleCop, the .NET analyzers and the architecture tests; `npm run check` and the EditMode suite report them with the fix. This file holds what a tool cannot judge: whether a name says the right thing, whether a method does one thing, whether a comment earns its place.

Some project choices differ from most Unity samples online, so do not copy a sample's style: private fields are `_camelCase` (no `m_`, `k_` or `s_`), `private` is always written, Unity messages are `private`, each file holds one top-level type, and public fields appear only in structs.

## 2. Cross-References

- **Tooling** → [build-and-tooling.md](build-and-tooling.md) (How the checks run and how to read a failure)
- **Architecture** → [unity-architecture.md](unity-architecture.md) (Layers, patterns, events, ScriptableObjects)
- **Testing** → [unity-testing.md](unity-testing.md) (Test naming and structure)
- **Asset and file names** → [file-naming.md](file-naming.md)

## 3. Core Rules

- **Rule 1 (Names Say What, In Full):** Variables and fields are nouns; methods are verb phrases; booleans and `bool` methods ask a question (`IsDead`, `HasTarget`, `CanDodge`); interfaces name a capability (`IDamageable`, `IInteractable`); enums are singular nouns (`WeaponFamily`) unless `[Flags]`. Write whole words; abbreviate only loop counters and math (`i`, `x`, `dt`). Put the unit in the name when there is one (`DodgeDurationSeconds`, `RangeInMeters`). Do not repeat the type's name in its members (`Player.Score`, not `Player.PlayerScore`).
- **Rule 2 (Terms Come From The Glossary):** Domain words use the GDD Glossary's spelling and meaning: `Unique`, `Domain`, `Aegis`, `Guild`, `Clan`, `Masterwork`. For a concept the Glossary lacks, agree a name with the user, then add it to the Glossary with the `update-gdd` skill, so code, design and tasks use one word for one thing.
- **Rule 3 (Events Use Verb Phrases):** An event is named for what is about to happen (`OpeningDoor`) or what happened (`DoorOpened`). The method that raises it is `On<Event>()`; a handler is `<Subject>_<Event>` (`Door_Opened`). Events are `event Action` or `event Action<T>`; several values travel as one `readonly struct` payload.
- **Rule 4 (A Method Does One Thing):** A method performs one action or answers one question. Split a flag argument into two methods (`GetAngleInDegrees`, `GetAngleInRadians`). Keep side effects visible in the name. Use `out`/`ref` only when returning through them is the method's purpose. Group more than three related arguments into a type (constructors are exempt).
- **Rule 5 (A Type Has One Reason To Change):** Split a type that mixes concerns (input, movement, audio, rules) into small types and let one compose them. Stop short of one-method classes that exist only to be split. A file past 300 lines prints a warning: split it, or justify the length in review.
- **Rule 6 (Method Order):** Unity messages come first, in lifecycle order (`Awake`, `OnEnable`, `Start`, `FixedUpdate`, `Update`, `LateUpdate`, `OnDisable`, `OnDestroy`), then public methods, then private ones, each helper below the method that calls it, so a type reads top-down.
- **Rule 7 (Data Through Private Fields And Properties):** In classes, expose Inspector data with `[SerializeField] private` fields. A `[Serializable]` struct that groups related values, and a network message struct, may use public fields. Give each number or `bool` a designer tunes a `[Tooltip]` with the unit and sensible range, and `[Range]` or `[Min]` where the limit can be enforced. Expose state through properties: an auto-property when there is no backing logic, a `private set` when only the type writes it, and a method when reading costs more than a field access.
- **Rule 8 (Every `switch` Has A `default`):** Handle every enum member and add a `default` that logs, throws or rejects, so a new member or a corrupt message fails where it happens; a switch expression ends with a `_` arm. `npm run format` leaves missing cases for you to write, because only you know what each case should do. Prefer a `switch` to a long `if`-`else` chain.
- **Rule 9 (One Decision, One Place):** When the same logic appears twice, extract it. Similar lines that express different decisions may stay.
- **Rule 10 (Comments Explain Why):** First make the comment unnecessary: rename, extract a method or a named boolean, replace a magic value with a constant. A remaining comment states a reason the code cannot show (an engine quirk, a trade-off, a formula's source), on its own line above the code. Mark deliberate workarounds with `// WORKAROUND:` and unfinished work with `// TODO (PJST-12): ...`. Delete code instead of commenting it out; git keeps it.
- **Rule 11 (XML Docs State Contracts):** Exposed types and members of Simulation and Shared need XML docs, because Client and Server compile against them. Document the contract: what parameters and the return value mean, what is invalid, units and invariants. Do not restate the signature. Elsewhere XML docs are optional and follow the same standard.
- **Rule 12 (Catch Only What You Can Handle):** Fix the cause of a `NullReferenceException` instead of guarding it. Use `try`/`catch` only around calls that fail for reasons outside the code (file and network I/O, deserialization, platform APIs); catch the specific exception and act on it.
- **Rule 13 (`Editor` Is A Namespace Here):** Inside `ProjectS.Editor`, `Editor` means the namespace, so a custom inspector derives from `UnityEditor.Editor`, written in full; `: Editor` fails with CS0118.
- **Rule 14 (Extension Methods For Engine Types):** Add behavior to engine or sealed types with extension methods in a static class named after the extended type (`TransformExtensions`), instead of a new MonoBehaviour.

## 4. Code & Configuration Examples

### 🚫 Don't (Bad)

```csharp
public class Player : MonoBehaviour
{
    public float spd = 0f; // ❌ public field in a class, abbreviation, no unit, redundant initializer
    public bool dead; // ❌ not a question

    public event Action<int, int> HealthEvent; // ❌ noun, two loose values

    // ❌ flag argument, two jobs, side effect on another object
    public float Move(Vector3 dir, bool run, Inventory inv)
    {
        inv.RemoveStamina(1);
        // move the player
        return transform.position.x;
    }
}
```

### ✅ Do (Good)

```csharp
public class PlayerMovement : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Ground speed in meters per second. 4 to 8 feels responsive.")]
    [Range(0f, 20f)]
    private float _walkSpeedMetersPerSecond = 6f;

    public event Action<HealthChange> HealthChanged;

    public bool IsGrounded { get; private set; }

    private void Update()
    {
        Walk(ReadDirection());
    }

    public void Walk(Vector3 direction)
    {
        transform.position += direction * (_walkSpeedMetersPerSecond * Time.deltaTime);
    }

    private Vector3 ReadDirection()
    {
        return Vector3.forward;
    }
}
```

## 5. Quick Reference & Decision Matrix

| Question                                  | Answer                                                                    |
| :---------------------------------------- | :------------------------------------------------------------------------ |
| Name of a bool                            | A question: `IsX`, `HasX`, `CanX`, `ShouldX` (`_isX` when private)        |
| Name of an event, its raiser, a handler   | `DoorOpened`, `OnDoorOpened()`, `Door_Opened`                             |
| More than three arguments                 | Group them into a type                                                    |
| A `switch` over an enum or message type   | Handle every case and add a `default` that reports the unexpected         |
| A comment explains what the code does     | Rename or extract instead                                                 |
| An exposed member in Simulation or Shared | XML docs stating the contract                                             |
| Public field                              | Only in a struct; in a class use `[SerializeField] private` or a property |
