using Godot;
using StayBehind.Core;
using System;

namespace StayBehind.Presentation;

public partial class HideoutScreenController
{
    public readonly struct LoadoutDropdownItem
    {
        public LoadoutDropdownItem(string label, bool enabled, bool selected, int value)
        {
            Label = label;
            Enabled = enabled;
            Selected = selected;
            Value = value;
        }

        public string Label { get; }
        public bool Enabled { get; }
        public bool Selected { get; }
        public int Value { get; }
    }

    private OperationSnapshotDto _latestOperationSnapshot;
    private readonly PopupMenu[] _primaryMenus = new PopupMenu[4];
    private readonly PopupMenu[] _sidearmMenus = new PopupMenu[4];
    private readonly PopupMenu[] _daggerMenus = new PopupMenu[4];

    private StyleBoxFlat _equippedBtnNormalStyle;
    private StyleBoxFlat _equippedBtnHoverStyle;
    private StyleBoxFlat _emptyBtnNormalStyle;
    private StyleBoxFlat _emptyBtnHoverStyle;
    private StyleBoxFlat _disabledBtnStyle;
    private StyleBoxFlat _dropdownPanelStyle;
    private StyleBoxFlat _dropdownHoverStyle;

    public static LoadoutDropdownItem[] BuildPrimaryDropdownItems(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        if (snapshot == null)
        {
            return Array.Empty<LoadoutDropdownItem>();
        }

        var current = soldier.Loadout.PrimaryWeapon;
        int supp556Count = Math.Max(0, snapshot.Armoury.Suppressed556Rifles);
        int rimfireCount = Math.Max(0, snapshot.Armoury.Varmint22LrRifles);
        int ru545Count = Math.Max(0, snapshot.AvailableRifles545);

        return new[]
        {
            new LoadoutDropdownItem(
                "M4 5.56",
                true,
                current == PrimaryWeaponKind.Unsuppressed556,
                (int)PrimaryWeaponKind.Unsuppressed556),
            new LoadoutDropdownItem(
                current == PrimaryWeaponKind.Suppressed556 ? "SUPP 5.56 (EQUIPPED)" : $"SUPP 5.56 ({supp556Count})",
                current == PrimaryWeaponKind.Suppressed556 || supp556Count > 0,
                current == PrimaryWeaponKind.Suppressed556,
                (int)PrimaryWeaponKind.Suppressed556),
            new LoadoutDropdownItem(
                current == PrimaryWeaponKind.Suppressed22Lr ? ".22 LR (EQUIPPED)" : $".22 LR ({rimfireCount})",
                current == PrimaryWeaponKind.Suppressed22Lr || rimfireCount > 0,
                current == PrimaryWeaponKind.Suppressed22Lr,
                (int)PrimaryWeaponKind.Suppressed22Lr),
            new LoadoutDropdownItem(
                current == PrimaryWeaponKind.Ru545 ? "AK 5.45 (EQUIPPED)" : $"AK 5.45 ({ru545Count})",
                current == PrimaryWeaponKind.Ru545 || ru545Count > 0,
                current == PrimaryWeaponKind.Ru545,
                (int)PrimaryWeaponKind.Ru545),
        };
    }

    public static LoadoutDropdownItem[] BuildSidearmDropdownItems(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        if (snapshot == null)
        {
            return Array.Empty<LoadoutDropdownItem>();
        }

        bool equipped = soldier.Loadout.HasSuppressed9mm;
        int poolCount = Math.Max(0, snapshot.Armoury.Suppressed9mmPistols);

        return new[]
        {
            new LoadoutDropdownItem("NO 9MM", true, !equipped, 0),
            new LoadoutDropdownItem(
                equipped ? "SUPP 9MM (EQUIPPED)" : $"SUPP 9MM ({poolCount})",
                equipped || poolCount > 0,
                equipped,
                1),
        };
    }

    public static LoadoutDropdownItem[] BuildDaggerDropdownItems(OperationSnapshotDto snapshot, PersistentSoldierSnapshotDto soldier)
    {
        if (snapshot == null)
        {
            return Array.Empty<LoadoutDropdownItem>();
        }

        bool equipped = soldier.Loadout.HasFsDagger;
        int poolCount = Math.Max(0, snapshot.Armoury.FsDaggers);

        return new[]
        {
            new LoadoutDropdownItem("NO DAGGER", true, !equipped, 0),
            new LoadoutDropdownItem(
                equipped ? "F-S DAGGER (EQUIPPED)" : $"F-S DAGGER ({poolCount})",
                equipped || poolCount > 0,
                equipped,
                1),
        };
    }

    private void EnsureLoadoutStyles()
    {
        if (_equippedBtnNormalStyle != null)
        {
            return;
        }

        _equippedBtnNormalStyle = CreateBoxStyle(new Color(0.18f, 0.29f, 0.22f, 1.0f), new Color(0.56f, 0.78f, 0.58f, 1.0f), 1, 4);
        _equippedBtnHoverStyle = CreateBoxStyle(new Color(0.24f, 0.37f, 0.28f, 1.0f), new Color(0.88f, 0.93f, 0.54f, 1.0f), 2, 4);
        _emptyBtnNormalStyle = CreateBoxStyle(new Color(0.13f, 0.17f, 0.19f, 1.0f), new Color(0.40f, 0.48f, 0.52f, 1.0f), 1, 4);
        _emptyBtnHoverStyle = CreateBoxStyle(new Color(0.19f, 0.24f, 0.27f, 1.0f), new Color(0.84f, 0.90f, 0.56f, 1.0f), 2, 4);
        _disabledBtnStyle = CreateBoxStyle(new Color(0.09f, 0.11f, 0.12f, 0.95f), new Color(0.24f, 0.27f, 0.28f, 0.9f), 1, 4);
        _dropdownPanelStyle = CreateBoxStyle(new Color(0.10f, 0.14f, 0.13f, 0.98f), new Color(0.56f, 0.76f, 0.58f, 1.0f), 2, 4);
        _dropdownHoverStyle = CreateBoxStyle(new Color(0.22f, 0.35f, 0.27f, 1.0f), new Color(0.75f, 0.88f, 0.60f, 1.0f), 1, 3);
    }

    private static StyleBoxFlat CreateBoxStyle(Color bg, Color border, int borderWidth, int cornerRadius)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = cornerRadius,
            CornerRadiusTopRight = cornerRadius,
            CornerRadiusBottomLeft = cornerRadius,
            CornerRadiusBottomRight = cornerRadius,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 2,
            ContentMarginBottom = 2,
        };
    }

    private void ApplyButtonContrastStyle(Button btn, bool isEquipped, bool isEnabled)
    {
        if (btn == null)
        {
            return;
        }

        EnsureLoadoutStyles();
        var normalStyle = isEquipped ? _equippedBtnNormalStyle : _emptyBtnNormalStyle;
        var hoverStyle = isEquipped ? _equippedBtnHoverStyle : _emptyBtnHoverStyle;
        var normalColor = isEquipped ? new Color(0.96f, 0.99f, 0.92f, 1.0f) : new Color(0.80f, 0.85f, 0.87f, 1.0f);
        var hoverColor = new Color(1.0f, 1.0f, 0.95f, 1.0f);
        var disabledColor = new Color(0.46f, 0.49f, 0.50f, 1.0f);

        btn.AddThemeStyleboxOverride("normal", isEnabled ? normalStyle : _disabledBtnStyle);
        btn.AddThemeStyleboxOverride("hover", hoverStyle);
        btn.AddThemeStyleboxOverride("pressed", hoverStyle);
        btn.AddThemeStyleboxOverride("focus", hoverStyle);
        btn.AddThemeStyleboxOverride("disabled", _disabledBtnStyle);
        btn.AddThemeColorOverride("font_color", normalColor);
        btn.AddThemeColorOverride("font_hover_color", hoverColor);
        btn.AddThemeColorOverride("font_pressed_color", hoverColor);
        btn.AddThemeColorOverride("font_focus_color", hoverColor);
        btn.AddThemeColorOverride("font_disabled_color", disabledColor);
    }

    private PopupMenu EnsureSlotPopupMenu(PopupMenu[] cache, int slotIndex, Button anchor, Action<int> onSelected)
    {
        EnsureLoadoutStyles();
        if (cache[slotIndex] == null)
        {
            var menu = new PopupMenu();
            menu.AddThemeStyleboxOverride("panel", _dropdownPanelStyle);
            menu.AddThemeStyleboxOverride("hover", _dropdownHoverStyle);
            menu.AddThemeColorOverride("font_color", new Color(0.95f, 0.98f, 0.93f, 1.0f));
            menu.AddThemeColorOverride("font_hover_color", new Color(1.0f, 1.0f, 0.96f, 1.0f));
            menu.AddThemeColorOverride("font_disabled_color", new Color(0.46f, 0.49f, 0.49f, 1.0f));
            menu.AddThemeFontSizeOverride("font_size", 13);
            menu.IdPressed += id => onSelected((int)id);
            anchor.AddChild(menu);
            cache[slotIndex] = menu;
        }

        return cache[slotIndex];
    }

    private void OpenPrimaryWeaponMenu(int slotIndex)
    {
        if (!TryGetSoldierAtSlot(slotIndex, out var soldier) || _primaryWeaponButtons[slotIndex] == null)
        {
            return;
        }

        var items = BuildPrimaryDropdownItems(_latestOperationSnapshot, soldier);
        var menu = EnsureSlotPopupMenu(_primaryMenus, slotIndex, _primaryWeaponButtons[slotIndex], id =>
        {
            AssignRosterPrimaryWeapon(slotIndex, (PrimaryWeaponKind)id);
        });
        ShowDropdownMenu(menu, _primaryWeaponButtons[slotIndex], items);
    }

    private void OpenSidearmMenu(int slotIndex)
    {
        if (!TryGetSoldierAtSlot(slotIndex, out var soldier) || _sidearmButtons[slotIndex] == null)
        {
            return;
        }

        var items = BuildSidearmDropdownItems(_latestOperationSnapshot, soldier);
        var menu = EnsureSlotPopupMenu(_sidearmMenus, slotIndex, _sidearmButtons[slotIndex], id =>
        {
            AssignRosterSidearm(slotIndex, id == 1);
        });
        ShowDropdownMenu(menu, _sidearmButtons[slotIndex], items);
    }

    private void OpenDaggerMenu(int slotIndex)
    {
        if (!TryGetSoldierAtSlot(slotIndex, out var soldier) || _daggerButtons[slotIndex] == null)
        {
            return;
        }

        var items = BuildDaggerDropdownItems(_latestOperationSnapshot, soldier);
        var menu = EnsureSlotPopupMenu(_daggerMenus, slotIndex, _daggerButtons[slotIndex], id =>
        {
            AssignRosterDagger(slotIndex, id == 1);
        });
        ShowDropdownMenu(menu, _daggerButtons[slotIndex], items);
    }

    private bool TryGetSoldierAtSlot(int slotIndex, out PersistentSoldierSnapshotDto soldier)
    {
        soldier = default;
        if (_latestOperationSnapshot == null
            || _latestOperationSnapshot.Roster == null
            || slotIndex < 0
            || slotIndex >= _latestOperationSnapshot.Roster.Length)
        {
            return false;
        }

        soldier = _latestOperationSnapshot.Roster[slotIndex];
        return IsLivingActiveSoldier(_latestOperationSnapshot, soldier);
    }

    private static void ShowDropdownMenu(PopupMenu menu, Button anchor, LoadoutDropdownItem[] items)
    {
        menu.Clear();
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            menu.AddRadioCheckItem(item.Label, item.Value);
            menu.SetItemChecked(i, item.Selected);
            menu.SetItemDisabled(i, !item.Enabled);
        }

        var rect = anchor.GetGlobalRect();
        menu.Position = new Vector2I((int)rect.Position.X, (int)(rect.Position.Y + rect.Size.Y + 2.0f));
        menu.ResetSize();
        menu.Popup();
    }
}
