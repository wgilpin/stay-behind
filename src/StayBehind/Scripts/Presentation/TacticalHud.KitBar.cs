using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    public readonly struct SelectedKitBarState
    {
        public SelectedKitBarState(
            bool isVisible,
            string primaryButtonText,
            bool primaryButtonEnabled,
            bool primaryButtonPressed,
            string sidearmButtonText,
            bool sidearmButtonEnabled,
            bool sidearmButtonPressed,
            string daggerButtonText,
            bool daggerButtonEnabled,
            bool daggerButtonPressed,
            string entryToolText,
            string fragButtonText,
            bool fragButtonEnabled,
            bool fragButtonPressed,
            string ordnanceSummaryText)
        {
            IsVisible = isVisible;
            PrimaryButtonText = primaryButtonText ?? "";
            PrimaryButtonEnabled = primaryButtonEnabled;
            PrimaryButtonPressed = primaryButtonPressed;
            SidearmButtonText = sidearmButtonText ?? "";
            SidearmButtonEnabled = sidearmButtonEnabled;
            SidearmButtonPressed = sidearmButtonPressed;
            DaggerButtonText = daggerButtonText ?? "";
            DaggerButtonEnabled = daggerButtonEnabled;
            DaggerButtonPressed = daggerButtonPressed;
            EntryToolText = entryToolText ?? "";
            FragButtonText = fragButtonText ?? "";
            FragButtonEnabled = fragButtonEnabled;
            FragButtonPressed = fragButtonPressed;
            OrdnanceSummaryText = ordnanceSummaryText ?? "";
        }

        public bool IsVisible { get; }
        public string PrimaryButtonText { get; }
        public bool PrimaryButtonEnabled { get; }
        public bool PrimaryButtonPressed { get; }
        public string SidearmButtonText { get; }
        public bool SidearmButtonEnabled { get; }
        public bool SidearmButtonPressed { get; }
        public string DaggerButtonText { get; }
        public bool DaggerButtonEnabled { get; }
        public bool DaggerButtonPressed { get; }
        public string EntryToolText { get; }
        public string FragButtonText { get; }
        public bool FragButtonEnabled { get; }
        public bool FragButtonPressed { get; }
        public string OrdnanceSummaryText { get; }
    }

    [Export]
    public NodePath SelectedKitBarPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar");

    [Export]
    public NodePath KitPrimaryButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitWeaponsRow/KitPrimaryButton");

    [Export]
    public NodePath KitSidearmButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitWeaponsRow/KitSidearmButton");

    [Export]
    public NodePath KitDaggerButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitWeaponsRow/KitDaggerButton");

    [Export]
    public NodePath KitEntryToolLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitGearRow/KitEntryToolLabel");

    [Export]
    public NodePath KitFragButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitFragButton");

    [Export]
    public NodePath KitSmokeButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitSmokeButton");

    [Export]
    public NodePath KitOrdnanceLabelPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitOrdnanceLabel");

    private Control _selectedKitBar;
    private Button _kitPrimaryButton;
    private Button _kitSidearmButton;
    private Button _kitDaggerButton;
    private Label _kitEntryToolLabel;
    private Button _kitFragButton;
    private Button _kitSmokeButton;
    private Label _kitOrdnanceLabel;
    private StyleBoxFlat _kitActiveStyle;
    private StyleBoxFlat _kitInactiveStyle;
    private StyleBoxFlat _kitDisabledStyle;

    public bool IsSelectedKitBarVisible => _selectedKitBar != null && _selectedKitBar.Visible;
    public string SelectedKitPrimaryText => _kitPrimaryButton != null ? _kitPrimaryButton.Text : "";
    public string SelectedKitSidearmText => _kitSidearmButton != null ? _kitSidearmButton.Text : "";
    public string SelectedKitDaggerText => _kitDaggerButton != null ? _kitDaggerButton.Text : "";
    public string SelectedKitEntryToolText => _kitEntryToolLabel != null ? _kitEntryToolLabel.Text : "";
    public string SelectedKitFragText => _kitFragButton != null ? _kitFragButton.Text : "";
    public string SelectedKitOrdnanceText => _kitOrdnanceLabel != null ? _kitOrdnanceLabel.Text : "";
    public bool IsSelectedKitPrimaryActive => _kitPrimaryButton != null && _kitPrimaryButton.ButtonPressed;
    public bool IsSelectedKitSidearmActive => _kitSidearmButton != null && _kitSidearmButton.ButtonPressed;
    public bool IsSelectedKitDaggerActive => _kitDaggerButton != null && _kitDaggerButton.ButtonPressed;
    public bool IsSelectedKitSidearmEnabled => _kitSidearmButton != null && !_kitSidearmButton.Disabled;
    public bool IsSelectedKitDaggerEnabled => _kitDaggerButton != null && !_kitDaggerButton.Disabled;
    public string SelectedKitSmokeText => _kitSmokeButton != null ? _kitSmokeButton.Text : "";
    public bool IsSelectedKitSmokeEnabled => _kitSmokeButton != null && !_kitSmokeButton.Disabled;
    public bool IsSelectedKitFragEnabled => _kitFragButton != null && !_kitFragButton.Disabled;

    public static string FormatKitPrimaryWeaponText(SoldierSnapshotDto soldier)
    {
        return soldier.PrimaryWeapon switch
        {
            PrimaryWeaponKind.Suppressed556 => "SUPP 5.56",
            PrimaryWeaponKind.Suppressed22Lr => $".22 LR ({Math.Max(0, soldier.Ammo22LrRounds)})",
            PrimaryWeaponKind.Ru545 => "AK 5.45",
            _ => "M4 5.56",
        };
    }

    public static string FormatKitSidearmText(SoldierSnapshotDto soldier)
    {
        return soldier.HasSuppressed9mm
            ? $"9MM ({Math.Max(0, soldier.Ammo9mmRounds)})"
            : "9MM";
    }

    public static string FormatKitEntryToolText(EntryToolKind tool)
    {
        return tool switch
        {
            EntryToolKind.BoltCutters => "TOOL: CUTTERS",
            EntryToolKind.PryBar => "TOOL: PRY BAR",
            _ => "TOOL: NONE",
        };
    }

    public static string FormatKitOrdnanceSummaryText(SoldierSnapshotDto soldier)
    {
        var parts = new List<string>();
        if (soldier.SmokeGrenades > 0)
        {
            parts.Add($"SMOKE x{soldier.SmokeGrenades}");
        }

        if (soldier.DelayPe8Charges > 0)
        {
            parts.Add($"PE8 x{soldier.DelayPe8Charges}");
        }

        if (soldier.ThermiteCharges > 0)
        {
            parts.Add($"THERM x{soldier.ThermiteCharges}");
        }

        if (soldier.ClaymoreMines > 0)
        {
            parts.Add($"CLAY x{soldier.ClaymoreMines}");
        }

        return parts.Count > 0 ? string.Join(" | ", parts) : "ORD: NONE";
    }

    public static string FormatKitSmokeButtonText(SoldierSnapshotDto soldier)
    {
        return $"SMOKE x{Math.Max(0, soldier.SmokeGrenades)}";
    }

    public static bool IsKitSmokeButtonEnabled(SoldierSnapshotDto soldier)
    {
        return soldier.Hp > 0 && soldier.SmokeGrenades > 0;
    }

    public static SelectedKitBarState BuildSelectedKitBarState(SoldierSnapshotDto soldier, bool isGrenadeTargetingMode)
    {
        bool alive = !string.IsNullOrEmpty(soldier.Id) && soldier.Hp > 0;
        if (!alive)
        {
            return new SelectedKitBarState(
                isVisible: false,
                primaryButtonText: FormatKitPrimaryWeaponText(soldier),
                primaryButtonEnabled: false,
                primaryButtonPressed: false,
                sidearmButtonText: "9MM",
                sidearmButtonEnabled: false,
                sidearmButtonPressed: false,
                daggerButtonText: "DAGGER",
                daggerButtonEnabled: false,
                daggerButtonPressed: false,
                entryToolText: FormatKitEntryToolText(soldier.EntryTool),
                fragButtonText: "FRAG x0",
                fragButtonEnabled: false,
                fragButtonPressed: false,
                ordnanceSummaryText: "ORD: NONE");
        }

        bool hasFrag = soldier.Grenades > 0;
        return new SelectedKitBarState(
            isVisible: true,
            primaryButtonText: FormatKitPrimaryWeaponText(soldier),
            primaryButtonEnabled: true,
            primaryButtonPressed: soldier.ActiveWeaponSlot == ActiveWeaponSlot.Primary,
            sidearmButtonText: FormatKitSidearmText(soldier),
            sidearmButtonEnabled: soldier.HasSuppressed9mm,
            sidearmButtonPressed: soldier.HasSuppressed9mm && soldier.ActiveWeaponSlot == ActiveWeaponSlot.Sidearm9mm,
            daggerButtonText: "DAGGER",
            daggerButtonEnabled: soldier.HasFsDagger,
            daggerButtonPressed: soldier.HasFsDagger && soldier.ActiveWeaponSlot == ActiveWeaponSlot.DaggerFs,
            entryToolText: FormatKitEntryToolText(soldier.EntryTool),
            fragButtonText: $"FRAG x{Math.Max(0, soldier.Grenades)}",
            fragButtonEnabled: hasFrag,
            fragButtonPressed: isGrenadeTargetingMode && hasFrag,
            ordnanceSummaryText: FormatKitOrdnanceSummaryText(soldier));
    }

    private void BindKitBarNodes()
    {
        BindKitOrdnanceNodes();
        _selectedKitBar = GetNodeOrNull<Control>(SelectedKitBarPath);
        _kitPrimaryButton = GetNodeOrNull<Button>(KitPrimaryButtonPath);
        _kitSidearmButton = GetNodeOrNull<Button>(KitSidearmButtonPath);
        _kitDaggerButton = GetNodeOrNull<Button>(KitDaggerButtonPath);
        _kitEntryToolLabel = GetNodeOrNull<Label>(KitEntryToolLabelPath);
        _kitFragButton = GetNodeOrNull<Button>(KitFragButtonPath);
        _kitSmokeButton = GetNodeOrNull<Button>(KitSmokeButtonPath);
        _kitOrdnanceLabel = GetNodeOrNull<Label>(KitOrdnanceLabelPath);

        EnsureKitButtonStyles();
        if (_kitPrimaryButton != null) _kitPrimaryButton.Pressed += OnKitPrimaryPressed;
        if (_kitSidearmButton != null) _kitSidearmButton.Pressed += OnKitSidearmPressed;
        if (_kitDaggerButton != null) _kitDaggerButton.Pressed += OnKitDaggerPressed;
        if (_kitFragButton != null) _kitFragButton.Pressed += OnKitFragPressed;
        if (_kitSmokeButton != null) _kitSmokeButton.Pressed += OnKitSmokePressed;
    }

    private void UnbindKitBarNodes()
    {
        UnbindKitOrdnanceNodes();
        if (_kitPrimaryButton != null) _kitPrimaryButton.Pressed -= OnKitPrimaryPressed;
        if (_kitSidearmButton != null) _kitSidearmButton.Pressed -= OnKitSidearmPressed;
        if (_kitDaggerButton != null) _kitDaggerButton.Pressed -= OnKitDaggerPressed;
        if (_kitFragButton != null) _kitFragButton.Pressed -= OnKitFragPressed;
        if (_kitSmokeButton != null) _kitSmokeButton.Pressed -= OnKitSmokePressed;
    }

    private void OnKitPrimaryPressed() => _commandController?.HandleUseKitWeapon("Primary");
    private void OnKitSidearmPressed() => _commandController?.HandleUseKitWeapon("Sidearm9mm");
    private void OnKitDaggerPressed() => _commandController?.HandleUseKitWeapon("DaggerFs");
    private void OnKitFragPressed() => _commandController?.HandleUseKitFragGrenade();
    private void OnKitSmokePressed() => _commandController?.HandleUseKitSmoke();

    private void UpdateSelectedKitBar(SoldierSnapshotDto? soldier)
    {
        bool smokeTargeting = _commandController != null && _commandController.IsSmokeTargetingMode;
        bool otherOrdnanceTargeting = smokeTargeting ||
            (_commandController != null && (_commandController.IsClaymoreTargetingMode || _commandController.IsSabotageTargetingMode));
        var state = soldier.HasValue
            ? BuildSelectedKitBarState(soldier.Value, _isGrenadeTargetingMode && !otherOrdnanceTargeting)
            : default;

        if (_selectedKitBar != null)
        {
            _selectedKitBar.Visible = state.IsVisible;
        }

        if (!state.IsVisible)
        {
            return;
        }

        ApplyKitButtonState(_kitPrimaryButton, state.PrimaryButtonText, state.PrimaryButtonEnabled, state.PrimaryButtonPressed);
        ApplyKitButtonState(_kitSidearmButton, state.SidearmButtonText, state.SidearmButtonEnabled, state.SidearmButtonPressed);
        ApplyKitButtonState(_kitDaggerButton, state.DaggerButtonText, state.DaggerButtonEnabled, state.DaggerButtonPressed);
        ApplyKitButtonState(_kitFragButton, state.FragButtonText, state.FragButtonEnabled, state.FragButtonPressed);
        if (soldier.HasValue)
        {
            bool smokeEnabled = IsKitSmokeButtonEnabled(soldier.Value);
            ApplyKitButtonState(_kitSmokeButton, FormatKitSmokeButtonText(soldier.Value), smokeEnabled, smokeTargeting && smokeEnabled);
        }

        UpdateKitClaymoreButtons(_kitBarSnapshot, soldier);

        if (_kitEntryToolLabel != null)
        {
            _kitEntryToolLabel.Text = state.EntryToolText;
        }

        if (_kitOrdnanceLabel != null)
        {
            _kitOrdnanceLabel.Text = state.OrdnanceSummaryText;
        }
    }

    private void EnsureKitButtonStyles()
    {
        if (_kitActiveStyle == null)
        {
            _kitActiveStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.22f, 0.34f, 0.24f, 0.96f),
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                BorderColor = new Color(0.95f, 0.84f, 0.36f, 0.98f),
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomRight = 3,
                CornerRadiusBottomLeft = 3,
                ContentMarginLeft = 6.0f,
                ContentMarginTop = 3.0f,
                ContentMarginRight = 6.0f,
                ContentMarginBottom = 3.0f,
            };
        }

        if (_kitInactiveStyle == null)
        {
            _kitInactiveStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.11f, 0.13f, 0.15f, 0.90f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                BorderColor = new Color(0.38f, 0.45f, 0.40f, 0.88f),
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomRight = 3,
                CornerRadiusBottomLeft = 3,
                ContentMarginLeft = 6.0f,
                ContentMarginTop = 3.0f,
                ContentMarginRight = 6.0f,
                ContentMarginBottom = 3.0f,
            };
        }

        if (_kitDisabledStyle == null)
        {
            _kitDisabledStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.08f, 0.09f, 0.10f, 0.72f),
                BorderWidthLeft = 1,
                BorderWidthTop = 1,
                BorderWidthRight = 1,
                BorderWidthBottom = 1,
                BorderColor = new Color(0.24f, 0.27f, 0.26f, 0.65f),
                CornerRadiusTopLeft = 3,
                CornerRadiusTopRight = 3,
                CornerRadiusBottomRight = 3,
                CornerRadiusBottomLeft = 3,
                ContentMarginLeft = 6.0f,
                ContentMarginTop = 3.0f,
                ContentMarginRight = 6.0f,
                ContentMarginBottom = 3.0f,
            };
        }
    }

    private void ApplyKitButtonState(Button button, string text, bool enabled, bool isActive)
    {
        if (button == null)
        {
            return;
        }

        EnsureKitButtonStyles();
        button.Text = text;
        button.Disabled = !enabled;
        button.ButtonPressed = enabled && isActive;

        var style = !enabled
            ? _kitDisabledStyle
            : (isActive ? _kitActiveStyle : _kitInactiveStyle);
        button.AddThemeStyleboxOverride("normal", style);
        button.AddThemeStyleboxOverride("hover", style);
        button.AddThemeStyleboxOverride("pressed", style);
        button.AddThemeStyleboxOverride("disabled", _kitDisabledStyle);
        button.AddThemeColorOverride(
            "font_color",
            !enabled
                ? new Color(0.48f, 0.52f, 0.50f)
                : (isActive ? new Color(0.98f, 0.92f, 0.46f) : new Color(0.84f, 0.88f, 0.82f)));
        button.AddThemeColorOverride("font_pressed_color", new Color(0.98f, 0.92f, 0.46f));
        button.AddThemeColorOverride("font_disabled_color", new Color(0.48f, 0.52f, 0.50f));
    }
}
