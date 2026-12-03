---
paths:
  - "Assets/_Project/Content/**"
  - "Assets/_Project/Data/**"
  - "Assets/_Project/Scenes/**"
  - "Assets/_Project/Settings/**"
---

# File Naming

## 1. Overview

Inside `Assets/`, names are PascalCase with no spaces, dashes or accents; content files also carry a type prefix. Outside `Assets/`, names are kebab-case. Unity search, import presets and the asset checks all rely on these names, so pick the name before creating the file: renaming later breaks nothing in Unity but churns history and references in tasks.

`npm run check:assets` reports a wrong name with the fix. Two choices stay with you: the base name and the data asset's name (Rules 2 and 4).

## 2. Cross-References

- **C# files and folders** → [unity-code-style.md](unity-code-style.md) (a `.cs` file is named after its one type; script folders match the namespace)
- **UI files** → [unity-ui-toolkit.md](unity-ui-toolkit.md) (where UXML, USS and icons live)
- **Editor-owned files** → [build-and-tooling.md](build-and-tooling.md) (create, rename and delete assets through the Editor)

## 3. Core Rules

- **Rule 1 (Content Name Pattern):** Content under `Content/` is named `Prefix_BaseName_Variant_Suffix`: PascalCase parts joined by underscores, variants and sequences with two digits (`Attack01`, `Hit02`).
- **Rule 2 (Base Name Follows The Folder):** Content is grouped by purpose, so one folder mixes asset types. Everything in `Content/Equipment/Weapons/Greatsword/` is named `*_Greatsword_*`. Assets shared by several folders go in `Content/Shared/` with a descriptive base name.
- **Rule 3 (Type Prefixes):**

  | Type                | Prefix | Example                           |
  | :------------------ | :----- | :-------------------------------- |
  | Static mesh         | `SM_`  | `SM_Greatsword_Iron.fbx`          |
  | Skeletal mesh       | `SK_`  | `SK_PlayerBase.fbx`               |
  | Material            | `M_`   | `M_Greatsword_Iron.mat`           |
  | Texture             | `T_`   | `T_Greatsword_Iron_BaseColor.png` |
  | Animation clip      | `A_`   | `A_Greatsword_Attack01.anim`      |
  | Animator controller | `AC_`  | `AC_PlayerBase.controller`        |
  | Avatar mask         | `AM_`  | `AM_UpperBody.mask`               |
  | Prefab              | `PF_`  | `PF_Greatsword_Iron.prefab`       |
  | Shader              | `SH_`  | `SH_Outline.shader`               |
  | Shader Graph        | `SG_`  | `SG_ToonLit.shadergraph`          |
  | Visual effect       | `VFX_` | `VFX_Dodge_Trail.vfx`             |
  | Music               | `MUS_` | `MUS_Aegis_Battle.ogg`            |
  | Sound effect        | `SFX_` | `SFX_Greatsword_Hit01.wav`        |
  | Voice line          | `VO_`  | `VO_God_UniqueLost.wav`           |
  | UI sprite           | `UI_`  | `UI_Frame_Tooltip.png`            |
  | Icon                | `ICO_` | `ICO_Item_Greatsword.png`         |

  Audio in `Audio/Music`, `Audio/SFX` or `Audio/VO` takes that folder's prefix.

- **Rule 4 (Texture Suffix Names The Map):** `_BaseColor`, `_Normal`, `_Mask` (packed metallic, occlusion, emission masks), `_Emission`, `_Ramp` (toon ramp). Import presets match on these.
- **Rule 5 (No Prefix Where The Folder Says The Type):** Settings, scenes and data use a descriptive PascalCase name:
  - `Settings/Rendering/Pipeline/HighFidelityPipeline.asset`, `Settings/Input/InputSystemActions.inputactions`
  - `Scenes/Bootstrap/Main.unity`, `Scenes/World/Domain01/Frontier.unity`
  - `Data/Items/Greatsword.asset`, named after the content it configures
  - `Content/UI/UXML/InventoryView.uxml` with `Content/UI/USS/InventoryView.uss`; a stylesheet several views share goes in `Content/UI/USS/Shared/`

  Assets Unity or a package creates with a fixed name keep it (`UniversalRenderPipelineGlobalSettings.asset`, FishNet's `Assets/DefaultPrefabObjects.asset`), as does the `Build Profiles/` folder.

- **Rule 6 (Kebab-Case Outside Assets):** Repository files and folders are kebab-case (`commitlint.config.mjs`, `scripts/unity-test.ps1`). A leading underscore marks a script that other scripts include and nobody runs directly (`_unity-lib.ps1`). Names a tool requires keep their form (`README.md`, `SKILL.md`, `Directory.Build.props`, `BannedSymbols.Client.txt`); add a new one to the list in `scripts/check-assets.ps1`.
