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

    public const string HeadworksSealedPrompt = "HEADWORKS SEALED — OPEN A VECTOR";
    public const string HeadworksVulnerablePrompt = "HEADWORKS VULNERABLE — PLANT CHARGE";
    public const string HeadworksDestroyedPrompt = "HEADWORKS DESTROYED — EXTRACT!";
    private const float HeadworksGateBlockedDisplaySeconds = 4.0f;

    private float _headworksGateBlockedRemainingSeconds;
    private string _headworksGateBlockedNoticeText = "";

    public bool IsHeadworksGateBlockedNoticeVisible => _headworksGateBlockedRemainingSeconds > 0.0f;
    public string HeadworksGateBlockedText => IsHeadworksGateBlockedNoticeVisible ? _headworksGateBlockedNoticeText : "";

    private static bool IsHeadworksFixtureId(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return false;
        }

        int colonIdx = id.IndexOf(':');
        string localId = colonIdx >= 0 && colonIdx + 1 < id.Length ? id[(colonIdx + 1)..] : id;
        return string.Equals(localId, "garrison-hq-dump", StringComparison.OrdinalIgnoreCase)
            || string.Equals(localId, "headworks-core", StringComparison.OrdinalIgnoreCase);
    }

    private static bool TryFindHeadworksFixture(SimulationSnapshotDto snapshot, out TacticalFixtureSnapshotDto fixture)
    {
        var fixtures = snapshot?.TacticalFixtures;
        if (fixtures != null)
        {
            bool foundAny = false;
            TacticalFixtureSnapshotDto best = default;
            for (int i = 0; i < fixtures.Length; i++)
            {
                var candidate = fixtures[i];
                if (!IsHeadworksFixtureId(candidate.Id))
                {
                    continue;
                }

                if (!foundAny
                    || candidate.IsDestroyed
                    || (!best.IsDestroyed && (candidate.State == TacticalFixtureStateKind.DelayArmed || candidate.State == TacticalFixtureStateKind.BurningThermite)))
                {
                    best = candidate;
                    foundAny = true;
                }
            }

            if (foundAny)
            {
                fixture = best;
                return true;
            }
        }

        fixture = default;
        return false;
    }

    public static bool IsHeadworksDestroyed(SimulationSnapshotDto snapshot) =>
        snapshot != null
        && ParishIds.isParishSiteId(snapshot.SiteId)
        && TryFindHeadworksFixture(snapshot, out var hq)
        && hq.IsDestroyed;

    public static string FormatHeadworksObjectiveText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !ParishIds.isParishSiteId(snapshot.SiteId))
        {
            return "";
        }

        if (TryFindHeadworksFixture(snapshot, out var hq))
        {
            if (hq.State == TacticalFixtureStateKind.DestroyedBlast || hq.State == TacticalFixtureStateKind.DestroyedSilent)
            {
                return HeadworksDestroyedPrompt;
            }

            if (hq.State == TacticalFixtureStateKind.DelayArmed)
            {
                return $"HEADWORKS: PE8 ARMED {Mathf.CeilToInt(hq.TimerRemainingSeconds)}s — EXTRACT!";
            }

            if (hq.State == TacticalFixtureStateKind.BurningThermite)
            {
                return "HEADWORKS: THERMITE BURNING — EXTRACT!";
            }
        }

        return snapshot.IsHeadworksVulnerable ? HeadworksVulnerablePrompt : HeadworksSealedPrompt;
    }

    public static string FormatHeadworksGateBlockedText(string fixtureNodeId)
    {
        string targetSuffix = string.IsNullOrWhiteSpace(fixtureNodeId) ? "" : $" [{fixtureNodeId}]";
        return $"HEADWORKS SEALED — OPEN AN ATTACK VECTOR FIRST{targetSuffix}";
    }

    private void OnHeadworksGateBlocked(string actorId, string nodeId)
    {
        _headworksGateBlockedRemainingSeconds = HeadworksGateBlockedDisplaySeconds;
        _headworksGateBlockedNoticeText = FormatHeadworksGateBlockedText(nodeId);
        UpdateRelayObjectiveStatus(_simulationHost?.CurrentSnapshot);
    }

    private void TickHeadworksGateBlockedNotice(float dt)
    {
        if (_headworksGateBlockedRemainingSeconds <= 0.0f)
        {
            return;
        }

        _headworksGateBlockedRemainingSeconds = Math.Max(0.0f, _headworksGateBlockedRemainingSeconds - Math.Max(0.0f, dt));
        if (_headworksGateBlockedRemainingSeconds <= 0.0f)
        {
            _headworksGateBlockedNoticeText = "";
            UpdateRelayObjectiveStatus(_simulationHost?.CurrentSnapshot);
        }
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

    private void UpdateRelayObjectiveStatus(SimulationSnapshotDto snapshot)
    {
        if (_relayObjectiveLabel == null)
        {
            return;
        }

        bool isParish = snapshot != null && ParishIds.isParishSiteId(snapshot.SiteId);
        bool gateBlockedActive = _headworksGateBlockedRemainingSeconds > 0.0f;
        bool show = snapshot != null && (snapshot.HasCommsRelay || isParish || gateBlockedActive);
        _relayObjectiveLabel.Visible = show;
        if (show)
        {
            if (gateBlockedActive)
            {
                _relayObjectiveLabel.Text = _headworksGateBlockedNoticeText;
                _relayObjectiveLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.36f, 0.34f));
                return;
            }

            _relayObjectiveLabel.Text = FormatRelayObjectiveText(snapshot);
            Color color = isParish
                ? (IsHeadworksDestroyed(snapshot)
                    ? new Color(0.55f, 0.96f, 0.62f)
                    : (snapshot.IsHeadworksVulnerable ? new Color(0.98f, 0.78f, 0.34f) : new Color(0.92f, 0.48f, 0.45f)))
                : (snapshot.IsRelayRigged
                    ? new Color(0.55f, 0.96f, 0.62f)
                    : (snapshot.CanRigRelay ? new Color(0.98f, 0.78f, 0.34f) : new Color(0.92f, 0.48f, 0.45f)));
            _relayObjectiveLabel.AddThemeColorOverride("font_color", color);
        }
    }
}
