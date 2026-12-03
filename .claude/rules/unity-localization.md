---
paths:
  - "Assets/_Project/Scripts/Client/**/*.cs"
  - "Assets/_Project/Content/UI/**/*.uxml"
  - "Assets/_Project/Localization/**"
---

# Unity Localization

Project S ships in Brazilian Portuguese and English, with Spanish once the GDD confirms it (GDD, Overview). All player-facing text goes through the Unity Localization package; its tables live in `Assets/_Project/Localization/`.

## Rules

- **Rule 1 (Text Comes From Tables):** Show player-facing text only through Localization tables, with `pt-BR` and `en` entries, through `LocalizedString` in C# and table bindings in UXML. Text written straight into UXML or assigned to `.text` stays only in `Scripts/Client/UI/Debug/` and `Content/UI/Debug/`.
- **Rule 2 (Display Follows The Player's Locale):** Format displayed numbers, dates and times with the selected locale, through smart strings or the locale's culture. Code that decides outcomes keeps `CultureInfo.InvariantCulture` (`unity-architecture.md` Rule 3); the two never mix in one method.
- **Rule 3 (Announcements Are Smart Strings):** God announcements, record entries and other text that names a player are smart strings with the name as an argument, resolved from an ID when shown (`unity-architecture.md` Rule 14). Each announcement type also has a pre-recorded voice line per language; names appear only on screen.
- **Rule 4 (The Developer Writes Final Text):** An agent adds an entry with the value `PLACEHOLDER` and a comment saying what the text must convey; the developer writes the words.
