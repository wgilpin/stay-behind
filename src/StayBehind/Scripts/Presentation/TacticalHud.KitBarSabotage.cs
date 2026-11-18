using Godot;
using StayBehind.Core;
using StayBehind.PlayerInput;
using System;

namespace StayBehind.Presentation;

/// <summary>PE8 and thermite kit-bar buttons (phase 04) plus the relay objective line.</summary>
public partial class TacticalHud
{
    private const string RelayObjectivePrefix = "RELAY: ";

    [Export]
    public NodePath KitPe8ButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitPe8Button");

    [Export]
    public NodePath KitThermiteButtonPath { get; set; } = new("BottomLeft/SelectedSoldierCard/MarginContainer/CardStack/SelectedKitBar/KitOrdnanceRow/KitThermiteButton");

    private Button _kitPe8Button;
    private Button _kitThermiteButton;

    public bool IsKitPe8ButtonVisible => _kitPe8Button != null && _kitPe8Button.Visible;
    public bool IsKitThermiteButtonVisible => _kitThermiteButton != null && _kitThermiteButton.Visible;

    public static bool ShouldShowKitPe8Button(SoldierSnapshotDto soldier) =>
        soldier.Hp > 0 && soldier.DelayPe8Charges > 0;

    public static bool ShouldShowKitThermiteButton(SoldierSnapshotDto soldier) =>
        soldier.Hp > 0 && soldier.ThermiteCharges > 0;

    public static string FormatKitPe8ButtonText(SoldierSnapshotDto soldier) =>
        $"PE8 x{Math.Max(0, soldier.DelayPe8Charges)}";

    public static string FormatKitThermiteButtonText(SoldierSnapshotDto soldier) =>
        $"THERMITE x{Math.Max(0, soldier.ThermiteCharges)}";

    private void BindKitSabotageNodes()
    {
        _kitPe8Button = GetNodeOrNull<Button>(KitPe8ButtonPath);
        _kitThermiteButton = GetNodeOrNull<Button>(KitThermiteButtonPath);
        if (_kitPe8Button != null) _kitPe8Button.Pressed += OnKitPe8Pressed;
        if (_kitThermiteButton != null) _kitThermiteButton.Pressed += OnKitThermitePressed;
    }

    private void UnbindKitSabotageNodes()
    {
        if (_kitPe8Button != null) _kitPe8Button.Pressed -= OnKitPe8Pressed;
        if (_kitThermiteButton != null) _kitThermiteButton.Pressed -= OnKitThermitePressed;
    }

    private void OnKitPe8Pressed() => _commandController?.HandleUseKitPe8();
    private void OnKitThermitePressed() => _commandController?.HandleUseKitThermite();

    private void UpdateKitSabotageButtons(SoldierSnapshotDto? soldier)
    {
        bool showPe8 = soldier.HasValue && ShouldShowKitPe8Button(soldier.Value);
        bool showThermite = soldier.HasValue && ShouldShowKitThermiteButton(soldier.Value);
        var active = _commandController != null && _commandController.IsSabotageTargetingMode
            ? _commandController.ActiveOrdnanceTargetKind
            : CommandController.OrdnanceTargetKind.Frag;
        bool sabotageActive = _commandController != null && _commandController.IsSabotageTargetingMode;

        if (_kitPe8Button != null)
        {
            _kitPe8Button.Visible = showPe8;
            if (showPe8)
            {
                ApplyKitButtonState(_kitPe8Button, FormatKitPe8ButtonText(soldier.Value), true,
                    sabotageActive && active == CommandController.OrdnanceTargetKind.Pe8);
            }
        }

        if (_kitThermiteButton != null)
        {
            _kitThermiteButton.Visible = showThermite;
            if (showThermite)
            {
                ApplyKitButtonState(_kitThermiteButton, FormatKitThermiteButtonText(soldier.Value), true,
                    sabotageActive && active == CommandController.OrdnanceTargetKind.Thermite);
            }
        }
    }

    private static bool TryFindFixture(SimulationSnapshotDto snapshot, string id, out TacticalFixtureSnapshotDto fixture)
    {
        var fixtures = snapshot?.TacticalFixtures;
        if (fixtures != null)
        {
            for (int i = 0; i < fixtures.Length; i++)
            {
                if (fixtures[i].Id == id)
                {
                    fixture = fixtures[i];
                    return true;
                }
            }
        }

        fixture = default;
        return false;
    }

    private static bool AnySoldierCarriesThermite(SimulationSnapshotDto snapshot)
    {
        var soldiers = snapshot?.Soldiers;
        if (soldiers == null)
        {
            return false;
        }

        for (int i = 0; i < soldiers.Length; i++)
        {
            if (soldiers[i].Hp > 0 && soldiers[i].ThermiteCharges > 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Relay objective: ready, PE8 armed (seconds), thermite burning, destroyed, or no charge carried.</summary>
    private static string ResolveRelayObjectiveText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.HasCommsRelay)
        {
            return "";
        }

        bool hasMast = TryFindFixture(snapshot, Sabotage.RelayMastPe8FixtureId, out var mast);
        bool hasRack = TryFindFixture(snapshot, Sabotage.RelayRackThermiteFixtureId, out var rack);

        if (hasMast && mast.State == TacticalFixtureStateKind.DelayArmed)
        {
            return $"{RelayObjectivePrefix}PE8 ARMED {Mathf.CeilToInt(mast.TimerRemainingSeconds)}s — EXTRACT!";
        }

        if (hasRack && rack.State == TacticalFixtureStateKind.BurningThermite)
        {
            return $"{RelayObjectivePrefix}THERMITE BURNING — EXTRACT!";
        }

        if ((hasMast && mast.State == TacticalFixtureStateKind.DestroyedBlast) ||
            (hasRack && rack.State == TacticalFixtureStateKind.DestroyedSilent))
        {
            return $"{RelayObjectivePrefix}DESTROYED — EXTRACT!";
        }

        if (snapshot.IsRelayRigged)
        {
            return $"{RelayObjectivePrefix}RIGGED — EXTRACT!";
        }

        bool thermiteReady = hasRack && rack.State == TacticalFixtureStateKind.Intact && AnySoldierCarriesThermite(snapshot);
        return snapshot.CanRigRelay || thermiteReady
            ? $"{RelayObjectivePrefix}READY — PLANT CHARGE"
            : $"{RelayObjectivePrefix}NO CHARGE CARRIED";
    }
}
