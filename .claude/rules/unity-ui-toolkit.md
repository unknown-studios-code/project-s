---
paths:
  - "Assets/_Project/Scripts/Client/**/*.cs"
  - "Assets/_Project/Content/UI/**/*.uxml"
  - "Assets/_Project/Content/UI/**/*.uss"
---

# Unity UI Toolkit

All runtime UI in Project S is UI Toolkit: UXML for structure, USS for style, C# for behavior. The same rules apply to the test and debug UI built during development. uGUI (`UnityEngine.UI`) is banned in Client, Shared and Server; the `com.unity.ugui` package stays installed only because TextMeshPro ships inside it.

USS is not CSS: stylelint rejects the units, properties, pseudo-classes and selectors USS lacks, and `check:source` checks the BEM class names in UXML and C#. Text shown to players follows `unity-localization.md`.

## Rules

- **Rule 1 (Files Live By Purpose):** UXML in `Content/UI/UXML/`, USS in `Content/UI/USS/`, icons in `Content/UI/Icons/`, panel settings in `Content/UI/PanelSettings/`, C# in `Scripts/Client/UI/`. A view's UXML and USS share its name (`InventoryView.uxml`, `InventoryView.uss`); a stylesheet several views use goes in `Content/UI/USS/Shared/` (`check:assets`).
- **Rule 2 (BEM Class Names In Kebab-Case):** Classes are `block__element--modifier`: `inventory-slot`, `inventory-slot__icon`, `inventory-slot__icon--empty` (stylelint, `check:source`). Names describe meaning, not looks (`button-quit`, not `button-red`). Add classes in C# with `AddToClassList`, in the custom element's constructor.
- **Rule 3 (Select By Class):** Style through classes; type selectors (`Button`) and name selectors (`#quit-button`) couple style to structure (stylelint). With BEM most selectors need one class; prefer the child combinator over deep descendant chains, and avoid `:hover` on elements with many descendants, which forces style updates on the whole subtree.
- **Rule 4 (Lay Out With Flexbox):** USS lengths are `px` or `%`. Lay out with flexbox, margins and element order; USS has no grid, `gap`, `z-index`, `float`, `box-shadow` or fixed positioning (stylelint). Use `:checked` for a selected toggle. Put shared colors and sizes in variables on `:root`.
- **Rule 5 (The View Shows, The Presenter Decides):** Build every UI that shows game state as a View plus a plain C# Presenter, and bind to a view-model only a panel whose fields mirror one object's properties one to one. A View (UXML plus a small class that queries its elements) only displays and raises UI events; it never reads the Model and holds no game rules. The Presenter subscribes to the Model's change events, updates the View and turns UI events into requests; with data binding, the view-model, not the game Model, is the binding source.
- **Rule 6 (Query Once, Then Cache):** Query elements with `Q<T>("name")` once, when the view is built, and keep the references; a query walks the tree, so never repeat it per frame.
- **Rule 7 (Every Callback Is Unregistered):** Each `RegisterCallback` and `RegisterValueChangedCallback` has its unregister call when the view is hidden or destroyed, with named methods (`SubscriptionTests`).
- **Rule 8 (Custom Controls Use `[UxmlElement]`):** A reusable control is a `partial` class with `[UxmlElement]`, exposing attributes with `[UxmlAttribute]`; `UxmlFactory` and `UxmlTraits` are banned.
- **Rule 9 (Long Lists Are Virtualized):** Inventories, market listings, chat and leaderboards use `ListView` (or `MultiColumnListView`) with `makeItem` and `bindItem`, so only visible rows exist.
- **Rule 10 (Test And Debug UI Stays Out Of Release):** Development UI follows Rules 1–9, with its files under `Content/UI/Debug/` and its code under `Scripts/Client/UI/Debug/`. That folder is the `ProjectS.Client.UI.Debug` assembly, which compiles only in the Editor and development builds, so release builds never contain it and the code needs no `#if`. Client code reaches it only through what the debug assembly registers on startup, never by referencing it.

## Example

```css
:root {
  --color-accent: #e8b04a;
}

.wallet__amount {
  color: var(--color-accent);
  font-size: 18px;
}

.wallet__amount--low {
  opacity: 0.6;
}
```

```csharp
public sealed class WalletPresenter : IDisposable
{
    private readonly Label _amountLabel;
    private readonly LocalizedString _amountText;
    private readonly Wallet _wallet;

    public WalletPresenter(VisualElement root, Wallet wallet, LocalizedString amountText)
    {
        _amountLabel = root.Q<Label>("wallet-amount");
        _amountText = amountText;
        _wallet = wallet;
        _wallet.GoldChanged += OnWalletGoldChanged;
    }

    public void Dispose()
    {
        _wallet.GoldChanged -= OnWalletGoldChanged;
    }

    private void OnWalletGoldChanged(GoldChange change)
    {
        _amountLabel.text = _amountText.GetLocalizedString(change.Current);
        _amountLabel.EnableInClassList("wallet__amount--low", _wallet.IsLow);
    }
}
```
