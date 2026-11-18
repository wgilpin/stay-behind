using Godot;
using StayBehind.Core;
using StayBehind.PlayerInput;

namespace StayBehind.Presentation;

public partial class TacticalHud
{
    [Export]
    public NodePath KitClaymoreTripButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitClaymoreTripButton");

    [Export]
    public NodePath KitClaymoreCommandButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitClaymoreCommandButton");

    [Export]
    public NodePath KitClackerButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitClackerButton");

    private Button _kitClaymoreTripButton;
    private Button _kitClaymoreCommandButton;
    private Button _kitClackerButton;
    private SimulationSnapshotDto _kitBarSnapshot;

    public bool IsKitClaymoreTripButtonVisible => _kitClaymoreTripButton != null && _kitClaymoreTripButton.Visible;
    public bool IsKitClaymoreCommandButtonVisible => _kitClaymoreCommandButton != null && _kitClaymoreCommandButton.Visible;
    public bool IsKitClackerButtonVisible => _kitClackerButton != null && _kitClackerButton.Visible;

    public static string FormatKitClaymoreTripButtonText(SoldierSnapshotDto soldier) => "CLAY TRIP";

    public static string FormatKitClaymoreCommandButtonText(SoldierSnapshotDto soldier) => "CLAY CMD";

    public static bool ShouldShowKitClaymoreButtons(SoldierSnapshotDto soldier) =>
        soldier.Hp > 0 && soldier.ClaymoreMines > 0;

    public static bool ShouldShowKitClackerButton(SimulationSnapshotDto snapshot, SoldierSnapshotDto soldier) =>
        soldier.Hp > 0 && CommandController.HasArmedCommandClaymore(snapshot, soldier.Id);

    private void BindKitOrdnanceNodes()
    {
        _kitClaymoreTripButton = GetNodeOrNull<Button>(KitClaymoreTripButtonPath);
        _kitClaymoreCommandButton = GetNodeOrNull<Button>(KitClaymoreCommandButtonPath);
        _kitClackerButton = GetNodeOrNull<Button>(KitClackerButtonPath);
        if (_kitClaymoreTripButton != null) _kitClaymoreTripButton.Pressed += OnKitClaymoreTripPressed;
        if (_kitClaymoreCommandButton != null) _kitClaymoreCommandButton.Pressed += OnKitClaymoreCommandPressed;
        if (_kitClackerButton != null) _kitClackerButton.Pressed += OnKitClackerPressed;
        BindKitSabotageNodes();
    }

    private void UnbindKitOrdnanceNodes()
    {
        if (_kitClaymoreTripButton != null) _kitClaymoreTripButton.Pressed -= OnKitClaymoreTripPressed;
        if (_kitClaymoreCommandButton != null) _kitClaymoreCommandButton.Pressed -= OnKitClaymoreCommandPressed;
        if (_kitClackerButton != null) _kitClackerButton.Pressed -= OnKitClackerPressed;
        UnbindKitSabotageNodes();
    }

    private void OnKitClaymoreTripPressed() => _commandController?.HandleUseKitClaymoreTripwire();
    private void OnKitClaymoreCommandPressed() => _commandController?.HandleUseKitClaymoreCommand();
    private void OnKitClackerPressed() => _commandController?.HandleUseKitClacker();

    private void UpdateKitClaymoreButtons(SimulationSnapshotDto snapshot, SoldierSnapshotDto? soldier)
    {
        bool hasSoldier = soldier.HasValue;
        bool showMines = hasSoldier && ShouldShowKitClaymoreButtons(soldier.Value);
        bool showClacker = hasSoldier && ShouldShowKitClackerButton(snapshot, soldier.Value);
        bool tripActive = _commandController != null && _commandController.IsClaymoreTargetingMode &&
            _commandController.ActiveOrdnanceTargetKind == CommandController.OrdnanceTargetKind.ClaymoreTripwire;
        bool cmdActive = _commandController != null && _commandController.IsClaymoreTargetingMode &&
            _commandController.ActiveOrdnanceTargetKind == CommandController.OrdnanceTargetKind.ClaymoreCommand;

        if (_kitClaymoreTripButton != null)
        {
            _kitClaymoreTripButton.Visible = showMines;
            if (showMines) ApplyKitButtonState(_kitClaymoreTripButton, FormatKitClaymoreTripButtonText(soldier.Value), true, tripActive);
        }

        if (_kitClaymoreCommandButton != null)
        {
            _kitClaymoreCommandButton.Visible = showMines;
            if (showMines) ApplyKitButtonState(_kitClaymoreCommandButton, FormatKitClaymoreCommandButtonText(soldier.Value), true, cmdActive);
        }

        if (_kitClackerButton != null)
        {
            _kitClackerButton.Visible = showClacker;
            if (showClacker) ApplyKitButtonState(_kitClackerButton, "CLACKER", true, false);
        }

        UpdateKitSabotageButtons(soldier);
    }
}
