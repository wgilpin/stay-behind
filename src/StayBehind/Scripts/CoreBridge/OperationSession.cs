using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.CoreBridge;

/// <summary>
/// Pure C# campaign state coordinator wrapped by the Godot <see cref="OperationSession"/> autoload
/// so campaign day transitions and raid queueing can be exercised deterministically in tests.
/// </summary>
public sealed class OperationSessionCoordinator
{
    public const string HideoutScenePath = "res://Scenes/Ui/HideoutScreen.tscn";
    public const string FarmsteadScenePath = "res://Scenes/Maps/FarmsteadSlice1.tscn";
    public const string RoadsideRelayScenePath = "res://Scenes/Maps/RoadsideRelay.tscn";
    public const string RaidHostScenePath = "res://Scenes/Maps/RaidHost.tscn";

    private OperationState _operationState;
    private SimulationState _pendingRaidState;

    public OperationSessionCoordinator()
        : this(null)
    {
    }

    public OperationSessionCoordinator(OperationState initialOperation)
    {
        _operationState = initialOperation ?? Interop.CreateNewOperation();
    }

    public OperationState CurrentOperation => _operationState;

    public OperationSnapshotDto CurrentSnapshot => Interop.ToOperationSnapshot(_operationState);

    public bool HasPendingRaid => _pendingRaidState != null;

    public bool IsOperationActive => CurrentSnapshot.Outcome == OperationOutcomeKind.Active;

    public int ParishAlert => CurrentSnapshot.ParishAlert;

    public int HideoutCompromise => CurrentSnapshot.HideoutCompromise;

    public int ExpectedPatrolCount => CurrentSnapshot.ExpectedPatrolCount;

    public int ExpectedQrfSeconds => CurrentSnapshot.ExpectedQrfSeconds;

    public float DroneCharge => CurrentSnapshot.DroneCharge;

    public bool WasForcedBugOut => CurrentSnapshot.WasForcedBugOut;

    public string TargetSiteId => CurrentSnapshot.TargetSiteId;

    public string TargetRecipePath => CurrentSnapshot.TargetRecipePath;

    public OperationSnapshotDto RestDayColdAndDark()
    {
        _operationState = Interop.StepHideoutColdRest(_operationState);
        return CurrentSnapshot;
    }

    public OperationSnapshotDto StepHideoutDay(HideoutDayPlan plan)
    {
        _operationState = Interop.StepHideoutDay(plan, _operationState);
        return CurrentSnapshot;
    }

    public OperationSnapshotDto StepHideoutDay(bool cookHotMeal, bool dryKit, bool chargeDrone)
    {
        return StepHideoutDay(Interop.CreateHideoutDayPlan(cookHotMeal, dryKit, chargeDrone));
    }

    public OperationSnapshotDto StepHideoutDay(
        bool cookHotMeal,
        bool dryKit,
        bool chargeDrone,
        IReadOnlyList<string> treatSoldierIds,
        RadioMode radioMode)
    {
        return StepHideoutDay(
            Interop.CreateHideoutDayPlanWithMedicalAndRadio(
                cookHotMeal,
                dryKit,
                chargeDrone,
                treatSoldierIds,
                radioMode));
    }

    public HideoutDayPlanPreviewDto PreviewHideoutDayPlan(HideoutDayPlan plan)
    {
        return Interop.PreviewHideoutDayPlan(plan, _operationState);
    }

    public OperationSnapshotDto RelocateHideout()
    {
        _operationState = Interop.RelocateHideout(_operationState);
        return CurrentSnapshot;
    }

    public OperationSnapshotDto StartNewOperation()
    {
        _operationState = Interop.CreateNewOperation();
        _pendingRaidState = null;
        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSoldierCalibre(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.ToggleSoldierCalibre(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSoldierCalibre(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        if (slotIndex >= 0 && slotIndex < roster.Length)
        {
            _operationState = Interop.ToggleSoldierCalibre(roster[slotIndex].Id, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierPrimaryWeapon(string actorId, PrimaryWeaponKind weapon)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierPrimaryWeapon(actorId, weapon, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSoldierPrimaryWeapon(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.CycleSoldierPrimaryWeapon(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSlotPrimaryWeapon(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? CycleSoldierPrimaryWeapon(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierSidearm(string actorId, bool equip)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierSidearm(actorId, equip, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSoldierSidearm(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.ToggleSoldierSidearm(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSlotSidearm(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? ToggleSoldierSidearm(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierDagger(string actorId, bool equip)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierDagger(actorId, equip, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSoldierDagger(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.ToggleSoldierDagger(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto ToggleSlotDagger(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? ToggleSoldierDagger(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AssignSoldierEntryTool(string actorId, EntryToolKind tool)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AssignSoldierEntryTool(actorId, tool, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSoldierEntryTool(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.CycleSoldierEntryTool(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSlotEntryTool(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? CycleSoldierEntryTool(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto AdjustSoldierOrdnance(string actorId, LoadoutOrdnanceKind kind, int delta)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.AdjustSoldierOrdnance(actorId, kind, delta, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSoldierOrdnance(string actorId)
    {
        if (!string.IsNullOrWhiteSpace(actorId))
        {
            _operationState = Interop.CycleSoldierOrdnance(actorId, _operationState);
        }

        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleSlotOrdnance(int slotIndex)
    {
        var roster = CurrentSnapshot.Roster;
        return slotIndex >= 0 && slotIndex < roster.Length
            ? CycleSoldierOrdnance(roster[slotIndex].Id)
            : CurrentSnapshot;
    }

    public OperationSnapshotDto SelectTargetSite(RaidSiteKind site)
    {
        _operationState = Interop.SelectTargetSite(_operationState, site);
        return CurrentSnapshot;
    }

    public OperationSnapshotDto SelectTargetSiteById(string siteId)
    {
        _operationState = Interop.SelectTargetSiteById(_operationState, siteId);
        return CurrentSnapshot;
    }

    public OperationSnapshotDto CycleTargetSite()
    {
        _operationState = Interop.CycleTargetSite(_operationState);
        return CurrentSnapshot;
    }

    public SimulationState QueueRaid()
    {
        if (CurrentSnapshot.Outcome != OperationOutcomeKind.Active)
        {
            return null;
        }

        _pendingRaidState = Interop.BeginRaid(_operationState);
        return _pendingRaidState;
    }

    public static string ResolveRaidScenePath(RaidSiteKind site)
    {
        return site == RaidSiteKind.RoadsideRelay
            ? RoadsideRelayScenePath
            : FarmsteadScenePath;
    }

    public static string ResolveRaidScenePathForSiteId(string siteId)
    {
        return SiteManifestModule.getOrDefault(siteId).ScenePath;
    }

    public static string ResolveRaidScenePathForSnapshot(OperationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return FarmsteadScenePath;
        }

        if (!string.IsNullOrEmpty(snapshot.TargetRecipePath)
            || string.Equals(snapshot.TargetSiteId, SiteManifestModule.WoodlandApproachId, System.StringComparison.OrdinalIgnoreCase))
        {
            return RaidHostScenePath;
        }

        if (string.Equals(snapshot.TargetSiteId, SiteManifestModule.RoadsideRelayId, System.StringComparison.OrdinalIgnoreCase)
            || snapshot.TargetSiteKind == RaidSiteKind.RoadsideRelay
            || (!string.IsNullOrEmpty(snapshot.TargetSiteName)
                && snapshot.TargetSiteName.Contains("Roadside", System.StringComparison.OrdinalIgnoreCase)))
        {
            return RoadsideRelayScenePath;
        }

        return FarmsteadScenePath;
    }

    public string ResolveTargetRaidScenePath()
    {
        return ResolveRaidScenePathForSnapshot(CurrentSnapshot);
    }

    public string TryQueueRaidScenePath()
    {
        if (QueueRaid() == null)
        {
            return null;
        }

        return ResolveTargetRaidScenePath();
    }

    public SimulationState ConsumePendingRaid()
    {
        var queued = _pendingRaidState;
        _pendingRaidState = null;
        return queued;
    }

    public SimulationState ConsumeOrBeginRaidForMap(RaidMapDefinitionDto mapDefinition)
    {
        if (_pendingRaidState == null)
        {
            return null;
        }

        _pendingRaidState = null;
        return Interop.BeginRaidWithMap(_operationState, mapDefinition);
    }

    public OperationSnapshotDto ResolveRaid(SimulationState finishedRaid)
    {
        if (finishedRaid != null)
        {
            _operationState = Interop.ResolveRaid(_operationState, finishedRaid);
        }

        _pendingRaidState = null;
        return CurrentSnapshot;
    }
}

/// <summary>
/// Autoload singleton holding the active <see cref="OperationState"/> across 2D hideout and 3D raid scenes.
/// </summary>
public partial class OperationSession : Node
{
    public const string HideoutScenePath = OperationSessionCoordinator.HideoutScenePath;
    public const string FarmsteadScenePath = OperationSessionCoordinator.FarmsteadScenePath;
    public const string RoadsideRelayScenePath = OperationSessionCoordinator.RoadsideRelayScenePath;
    public const string RaidHostScenePath = OperationSessionCoordinator.RaidHostScenePath;

    [Signal]
    public delegate void OperationChangedEventHandler();

    public static OperationSession Instance { get; private set; }

    private readonly OperationSessionCoordinator _coordinator = new();

    public OperationSessionCoordinator Coordinator => _coordinator;

    public OperationState CurrentOperation => _coordinator.CurrentOperation;

    public OperationSnapshotDto CurrentSnapshot => _coordinator.CurrentSnapshot;

    public bool HasPendingRaid => _coordinator.HasPendingRaid;

    public bool IsOperationActive => _coordinator.IsOperationActive;

    public int ParishAlert => _coordinator.ParishAlert;

    public int HideoutCompromise => _coordinator.HideoutCompromise;

    public int ExpectedPatrolCount => _coordinator.ExpectedPatrolCount;

    public int ExpectedQrfSeconds => _coordinator.ExpectedQrfSeconds;

    public float DroneCharge => _coordinator.DroneCharge;

    public bool WasForcedBugOut => _coordinator.WasForcedBugOut;

    public string TargetSiteId => _coordinator.TargetSiteId;

    public string TargetRecipePath => _coordinator.TargetRecipePath;

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public OperationSnapshotDto RestDayColdAndDark()
    {
        var snapshot = _coordinator.RestDayColdAndDark();
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto StepHideoutDay(HideoutDayPlan plan)
    {
        var snapshot = _coordinator.StepHideoutDay(plan);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto StepHideoutDay(bool cookHotMeal, bool dryKit, bool chargeDrone)
    {
        var snapshot = _coordinator.StepHideoutDay(cookHotMeal, dryKit, chargeDrone);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto StepHideoutDay(
        bool cookHotMeal,
        bool dryKit,
        bool chargeDrone,
        IReadOnlyList<string> treatSoldierIds,
        RadioMode radioMode)
    {
        var snapshot = _coordinator.StepHideoutDay(cookHotMeal, dryKit, chargeDrone, treatSoldierIds, radioMode);
        NotifyChanged();
        return snapshot;
    }

    public HideoutDayPlanPreviewDto PreviewHideoutDayPlan(HideoutDayPlan plan)
    {
        return _coordinator.PreviewHideoutDayPlan(plan);
    }

    public OperationSnapshotDto RelocateHideout()
    {
        var snapshot = _coordinator.RelocateHideout();
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto StartNewOperation()
    {
        var snapshot = _coordinator.StartNewOperation();
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierCalibre(string actorId)
    {
        var snapshot = _coordinator.ToggleSoldierCalibre(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierCalibre(int slotIndex)
    {
        var snapshot = _coordinator.ToggleSoldierCalibre(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierPrimaryWeapon(string actorId, PrimaryWeaponKind weapon)
    {
        var snapshot = _coordinator.AssignSoldierPrimaryWeapon(actorId, weapon);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSoldierPrimaryWeapon(string actorId)
    {
        var snapshot = _coordinator.CycleSoldierPrimaryWeapon(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSlotPrimaryWeapon(int slotIndex)
    {
        var snapshot = _coordinator.CycleSlotPrimaryWeapon(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierSidearm(string actorId, bool equip)
    {
        var snapshot = _coordinator.AssignSoldierSidearm(actorId, equip);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierSidearm(string actorId)
    {
        var snapshot = _coordinator.ToggleSoldierSidearm(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSlotSidearm(int slotIndex)
    {
        var snapshot = _coordinator.ToggleSlotSidearm(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierDagger(string actorId, bool equip)
    {
        var snapshot = _coordinator.AssignSoldierDagger(actorId, equip);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSoldierDagger(string actorId)
    {
        var snapshot = _coordinator.ToggleSoldierDagger(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto ToggleSlotDagger(int slotIndex)
    {
        var snapshot = _coordinator.ToggleSlotDagger(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AssignSoldierEntryTool(string actorId, EntryToolKind tool)
    {
        var snapshot = _coordinator.AssignSoldierEntryTool(actorId, tool);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSoldierEntryTool(string actorId)
    {
        var snapshot = _coordinator.CycleSoldierEntryTool(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSlotEntryTool(int slotIndex)
    {
        var snapshot = _coordinator.CycleSlotEntryTool(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto AdjustSoldierOrdnance(string actorId, LoadoutOrdnanceKind kind, int delta)
    {
        var snapshot = _coordinator.AdjustSoldierOrdnance(actorId, kind, delta);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSoldierOrdnance(string actorId)
    {
        var snapshot = _coordinator.CycleSoldierOrdnance(actorId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleSlotOrdnance(int slotIndex)
    {
        var snapshot = _coordinator.CycleSlotOrdnance(slotIndex);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto SelectTargetSite(RaidSiteKind site)
    {
        var snapshot = _coordinator.SelectTargetSite(site);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto SelectTargetSiteById(string siteId)
    {
        var snapshot = _coordinator.SelectTargetSiteById(siteId);
        NotifyChanged();
        return snapshot;
    }

    public OperationSnapshotDto CycleTargetSite()
    {
        var snapshot = _coordinator.CycleTargetSite();
        NotifyChanged();
        return snapshot;
    }

    public static string ResolveRaidScenePath(RaidSiteKind site)
    {
        return OperationSessionCoordinator.ResolveRaidScenePath(site);
    }

    public static string ResolveRaidScenePathForSiteId(string siteId)
    {
        return OperationSessionCoordinator.ResolveRaidScenePathForSiteId(siteId);
    }

    public static string ResolveRaidScenePathForSnapshot(OperationSnapshotDto snapshot)
    {
        return OperationSessionCoordinator.ResolveRaidScenePathForSnapshot(snapshot);
    }

    public string ResolveTargetRaidScenePath()
    {
        return _coordinator.ResolveTargetRaidScenePath();
    }

    public SimulationState QueueRaid()
    {
        return _coordinator.QueueRaid();
    }

    public bool QueueCampaignRaidForSite(string siteId)
    {
        _coordinator.StartNewOperation();
        if (!string.IsNullOrWhiteSpace(siteId))
        {
            _coordinator.SelectTargetSiteById(siteId);
        }

        return _coordinator.QueueRaid() != null;
    }

    public bool LaunchRaid()
    {
        string raidScenePath = _coordinator.TryQueueRaidScenePath();
        if (string.IsNullOrEmpty(raidScenePath))
        {
            return false;
        }

        TransitionToScene(raidScenePath);
        return true;
    }

    public bool ReturnToHideout()
    {
        TransitionToScene(HideoutScenePath);
        return true;
    }

    public SimulationState ConsumePendingRaid()
    {
        return _coordinator.ConsumePendingRaid();
    }

    public SimulationState ConsumeOrBeginRaidForMap(RaidMapDefinitionDto mapDefinition)
    {
        return _coordinator.ConsumeOrBeginRaidForMap(mapDefinition);
    }

    public OperationSnapshotDto ResolveRaid(SimulationState finishedRaid)
    {
        var snapshot = _coordinator.ResolveRaid(finishedRaid);
        NotifyChanged();
        return snapshot;
    }

    private void TransitionToScene(string scenePath)
    {
        if (IsInsideTree() && !string.IsNullOrEmpty(scenePath))
        {
            GetTree()?.ChangeSceneToFile(scenePath);
        }
    }

    private void NotifyChanged()
    {
        if (IsInsideTree())
        {
            EmitSignal(SignalName.OperationChanged);
        }
    }
}
