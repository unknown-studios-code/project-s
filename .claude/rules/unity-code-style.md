---
paths:
  - "Assets/_Project/Scripts/**/*.cs"
---

# Unity C# Code Style

Formatting, casing, member order, file layout and many naming rules are enforced by CSharpier, `.editorconfig`, StyleCop, the .NET analyzers and the architecture tests. This file says what to write so those checks pass the first time, and holds what no tool can judge: whether a name says the right thing, whether a method does one thing, whether a comment earns its place.

Some project choices differ from Unity's samples and e-books (the C# style guide and the design patterns book), so do not copy their style: private fields are `_camelCase` (no `m_`, `k_` or `s_`), `private` is always written, Unity messages are `private`, each file holds one top-level type, public fields appear only in structs, input goes through the Input System, and an event handler is `On` + subject + event.

## Rules

- **Rule 1 (Names Say What, In Full):** Variables and fields are nouns; methods are verb phrases; booleans, `bool` methods and `bool` parameters ask a question (`IsDead`, `CanDodge`, `TryGetTarget`, `isCritical`); enums are singular nouns unless `[Flags]` (`NamingSemanticsTests`). Write whole words; abbreviate only loop counters and math (`i`, `x`, `dt`). Put the unit in the name when there is one (`DodgeDurationSeconds`, `RangeInMeters`). Do not repeat the type's name in its members (`Player.Score`, not `Player.PlayerScore`). Name an entity ability `I` plus an `-able` or `-ible` adjective (`IDamageable`) and a service contract `I` plus a role noun ending in `-er`, `-or`, `-Service`, `-Provider` or `-Repository` (`IHitValidator`).
- **Rule 2 (Game Terms Come From The Glossary):** Use the GDD Glossary's spelling for game terms (`AdventurerRank`, `Contract`, `Party`, `Channel`, `Gold`, `Unique`, `Domain`, `Aegis`, `Guild`, `Clan`), never their synonyms (`Level`, `Quest`, `Group`, `Shard`, `Currency`, `Faction`) (`GlossaryTermTests`, cspell). Names from other works (Sword Art Online, Grimgar...) are never used, in code or text (`.config/cspell/forbidden-ip-names.txt`). For a concept the Glossary lacks, agree a name with the user, then add it to the Glossary with the `update-gdd` skill.
- **Rule 3 (Events):** Name an event for what is about to happen or what happened (`OpeningDoor`, `DoorOpened`), raise it only through `private void Raise<Event>()` (`protected` when a subclass raises it), and name each handler `On` + subject + event (`OnDoorOpened`). Events are `event Action` or `event Action<T>`, and several values travel as one `readonly struct` payload (`EventConventionTests`, `NamingSemanticsTests`).
- **Rule 4 (A Method Does One Thing):** A method performs one action or answers one question. Split a flag argument into two methods (`GetAngleInDegrees`, `GetAngleInRadians`). Keep side effects visible in the name. Use `out`/`ref` only when returning through them is the method's purpose. Group more than three related arguments into a type; constructors are exempt (`MethodSignatureTests`).
- **Rule 5 (A Type Has One Reason To Change):** Give each type one concern (input, movement, audio, animation, UI, network, rules or persistence) and under 300 lines across all its `partial` files; split a type past either limit into components that one type composes, without extracting one-method types that exist only to be split (`TypeSizeTests`, `CA1502`).
- **Rule 6 (Method Order):** Unity messages come first, in lifecycle order (`Awake`, `OnEnable`, `Start`, `FixedUpdate`, `Update`, `LateUpdate`, `OnDisable`, `OnDestroy`), then public methods, then private ones, each helper below the method that calls it, so a type reads top-down.
- **Rule 7 (Data Through Private Fields And Properties):** Expose Inspector data as a `[SerializeField] private` field behind a read-only property, and use an auto-property only for values the Inspector does not show. A `[Serializable]` struct that groups related values, and a network message struct, may use public fields. Give each number or `bool` a designer tunes a `[Tooltip]` with the unit and sensible range (`SerializationTests`), and `[Range]` or `[Min]` where the limit can be enforced. Read a value through a method when reading costs more than a field access.
- **Rule 8 (Every `switch` Has A `default`):** Handle every enum member and add a `default` (or a final `_` arm) that logs, throws or rejects, so a new member or a corrupt message fails where it happens (`IDE0010`, `IDE0072`). `npm run format` leaves missing cases for you to write, because only you know what each case should do.
- **Rule 9 (One Decision, One Place):** When the same logic appears twice, extract it. Similar lines that express different decisions may stay.
- **Rule 10 (Comments Explain Why):** First make the comment unnecessary: rename, extract a method or a named boolean, replace a magic value with a constant. A remaining comment states a reason the code cannot show (an engine quirk, a trade-off, a formula's source), on its own line above the code. Mark deliberate workarounds with `// WORKAROUND:` and unfinished work with `// TODO (PJST-12): ...`; delete code instead of commenting it out (`check:source`).
- **Rule 11 (XML Docs State Contracts):** Exposed types and members of Simulation and Shared have XML docs (`SA1600`), because Client and Server compile against them. Document the contract: what parameters and the return value mean, what is invalid, units and invariants; do not restate the signature.
- **Rule 12 (Catch Only What You Can Handle):** Fix the cause of a `NullReferenceException` instead of guarding it. Use `try`/`catch` only around calls that fail for reasons outside the code (file and network I/O, deserialization, platform APIs); catch the specific exception and act on it (`CA1031`).
- **Rule 13 (`Editor` Is A Namespace Here):** Inside `ProjectS.Editor`, `Editor` means the namespace, so a custom inspector derives from `UnityEditor.Editor`, written in full; `: Editor` fails with CS0118.
- **Rule 14 (Extension Methods For Engine Types):** Add behavior to engine or sealed types with extension methods in a static class named after the extended type (`TransformExtensions`), instead of a new MonoBehaviour (`ExtensionMethodTests`).

## Example

```csharp
public sealed class PlayerHealth : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Health at spawn, in hit points. 100 to 500.")]
    [Range(1, 1000)]
    private int _maximumHealth = 100;

    private int _currentHealth;

    public event Action<HealthChange> HealthChanged;

    public bool IsDead => _currentHealth == 0;

    private void Awake()
    {
        _currentHealth = _maximumHealth;
    }

    public void ApplyDamage(int amount)
    {
        int previous = _currentHealth;
        _currentHealth = Mathf.Max(0, _currentHealth - amount);
        RaiseHealthChanged(previous);
    }

    private void RaiseHealthChanged(int previous)
    {
        HealthChanged?.Invoke(new HealthChange(previous, _currentHealth));
    }
}
```
