using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.CoreBridge;

/// <summary>
/// Pure C# campaign state coordinator wrapped by the Godot <see cref="OperationSession"/> autoload
/// so campaign day transitions and raid queueing can be exercised deterministically in tests.
/// </summary>
public sealed partial class OperationSessionCoordinator
{
    public const string HideoutScenePath = "res://Scenes/Ui/HideoutScreen.tscn";
    public const string FarmsteadScenePath = "res://Scenes/Maps/FarmsteadSlice1.tscn";
    public const string RoadsideRelayScenePath = "res://Scenes/Maps/RoadsideRelay.tscn";
    public const string RaidHostScenePath = "res://Scenes/Maps/RaidHost.tscn";

    private OperationState _operationState;
    private SimulationState _pendingRaidState;
    private bool _isParishCampaign;

    public OperationSessionCoordinator()
        : this(null)
    {
    }

    public OperationSessionCoordinator(OperationState initialOperation)
    {
        _operationState = initialOperation ?? Interop.CreateNewOperation();
        _isParishCampaign = Interop.TryGetParishBlueprint(_operationState, out _);
    }

    public static OperationSessionCoordinator CreateParish()
    {
        return new OperationSessionCoordinator(Interop.CreateNewParishOperation());
    }

    public static OperationSessionCoordinator CreateParishWithSeed(uint seed)
    {
        return new OperationSessionCoordinator(Interop.CreateNewParishOperationWithSeed(seed));
    }

    public OperationState CurrentOperation => _operationState;

    public OperationSnapshotDto CurrentSnapshot => Interop.ToOperationSnapshot(_operationState);

    public bool HasPendingRaid => _pendingRaidState != null;

    public bool IsParishOperation => CurrentSnapshot.IsParishOperation;

    public bool IsOperationActive => CurrentSnapshot.Outcome == OperationOutcomeKind.Active;

    public int ParishAlert => CurrentSnapshot.ParishAlert;

    public int HideoutCompromise => CurrentSnapshot.HideoutCompromise;

    public int ExpectedPatrolCount => CurrentSnapshot.ExpectedPatrolCount;

    public int ExpectedQrfSeconds => CurrentSnapshot.ExpectedQrfSeconds;

    public float DroneCharge => CurrentSnapshot.DroneCharge;

    public bool WasForcedBugOut => CurrentSnapshot.WasForcedBugOut;

    public string TargetSiteId => CurrentSnapshot.TargetSiteId;

    public string TargetRecipePath => CurrentSnapshot.TargetRecipePath;

    public string[] OpenBreachIds => CurrentSnapshot.OpenBreachIds;

    public string[] DestroyedFixtureIds => CurrentSnapshot.DestroyedFixtureIds;

    public bool TryGetParishBlueprint(out ParishBlueprintDto blueprint)
    {
        return Interop.TryGetParishBlueprint(_operationState, out blueprint);
    }

    public OperationSnapshotDto RestDayColdAndDark() => SetOperationState(Interop.StepHideoutColdRest(_operationState));
    public OperationSnapshotDto StepHideoutDay(HideoutDayPlan plan) => SetOperationState(Interop.StepHideoutDay(plan, _operationState));
    public OperationSnapshotDto StepHideoutDay(bool cookHotMeal, bool dryKit, bool chargeDrone) =>
        StepHideoutDay(Interop.CreateHideoutDayPlan(cookHotMeal, dryKit, chargeDrone));

    public OperationSnapshotDto StepHideoutDay(
        bool cookHotMeal,
        bool dryKit,
        bool chargeDrone,
        IReadOnlyList<string> treatSoldierIds,
        RadioMode radioMode) =>
        StepHideoutDay(Interop.CreateHideoutDayPlanWithMedicalAndRadio(cookHotMeal, dryKit, chargeDrone, treatSoldierIds, radioMode));

    public HideoutDayPlanPreviewDto PreviewHideoutDayPlan(HideoutDayPlan plan) => Interop.PreviewHideoutDayPlan(plan, _operationState);
    public OperationSnapshotDto RelocateHideout() => SetOperationState(Interop.RelocateHideout(_operationState));

    public OperationSnapshotDto StartNewOperation() =>
        SetOperationState(_isParishCampaign ? Interop.CreateNewParishOperation() : Interop.CreateNewOperation(), clearPending: true);

    public OperationSnapshotDto StartNewParishOperation()
    {
        _isParishCampaign = true;
        return SetOperationState(Interop.CreateNewParishOperation(), clearPending: true);
    }

    public OperationSnapshotDto StartNewParishOperationWithSeed(uint seed)
    {
        _isParishCampaign = true;
        return SetOperationState(Interop.CreateNewParishOperationWithSeed(seed), clearPending: true);
    }

    public OperationSnapshotDto StartNewLegacyOperation()
    {
        _isParishCampaign = false;
        return SetOperationState(Interop.CreateNewOperation(), clearPending: true);
    }

    public OperationSnapshotDto SelectTargetSite(RaidSiteKind site) => SetOperationState(Interop.SelectTargetSite(_operationState, site));
    public OperationSnapshotDto SelectTargetSiteById(string siteId) => SetOperationState(Interop.SelectTargetSiteById(_operationState, siteId));
    public OperationSnapshotDto CycleTargetSite() => SetOperationState(Interop.CycleTargetSite(_operationState));
    public OperationSnapshotDto SetHideoutCompromiseForTest(int compromise) => SetOperationState(Interop.SetHideoutCompromiseForTest(_operationState, compromise));

    private OperationSnapshotDto SetOperationState(OperationState next, bool clearPending = false)
    {
        _operationState = next;
        if (clearPending)
        {
            _pendingRaidState = null;
        }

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

        if (snapshot.IsParishOperation
            || !string.IsNullOrEmpty(snapshot.TargetRecipePath)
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

    public SimulationState ConsumeOrBeginParishRaid(RaidMapDefinitionDto mapDefinition)
    {
        if (_pendingRaidState == null || !IsParishOperation)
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

    private readonly OperationSessionCoordinator _coordinator = OperationSessionCoordinator.CreateParish();

    public OperationSessionCoordinator Coordinator => _coordinator;
    public OperationState CurrentOperation => _coordinator.CurrentOperation;
    public OperationSnapshotDto CurrentSnapshot => _coordinator.CurrentSnapshot;
    public bool HasPendingRaid => _coordinator.HasPendingRaid;
    public bool IsParishOperation => _coordinator.IsParishOperation;
    public bool IsOperationActive => _coordinator.IsOperationActive;
    public int ParishAlert => _coordinator.ParishAlert;
    public int HideoutCompromise => _coordinator.HideoutCompromise;
    public int ExpectedPatrolCount => _coordinator.ExpectedPatrolCount;
    public int ExpectedQrfSeconds => _coordinator.ExpectedQrfSeconds;
    public float DroneCharge => _coordinator.DroneCharge;
    public bool WasForcedBugOut => _coordinator.WasForcedBugOut;
    public string TargetSiteId => _coordinator.TargetSiteId;
    public string TargetRecipePath => _coordinator.TargetRecipePath;

    public bool TryGetParishBlueprint(out ParishBlueprintDto blueprint) => _coordinator.TryGetParishBlueprint(out blueprint);

    public override void _EnterTree()
    {
        Instance = this;
    }

    public override void _Ready()
    {
        if (StayBehind.World.OfflineModelOptimizer.IsRequested())
        {
            AddChild(new StayBehind.World.OfflineModelOptimizer { Name = "OfflineModelOptimizer" });
            return;
        }

        if (PerfProbeController.IsRequested())
        {
            var probe = new PerfProbeController { Name = "PerfProbeController" };
            AddChild(probe);
        }
    }

    public override void _ExitTree()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public OperationSnapshotDto RestDayColdAndDark() => NotifySnapshot(_coordinator.RestDayColdAndDark());
    public OperationSnapshotDto StepHideoutDay(HideoutDayPlan plan) => NotifySnapshot(_coordinator.StepHideoutDay(plan));
    public OperationSnapshotDto StepHideoutDay(bool cookHotMeal, bool dryKit, bool chargeDrone) => NotifySnapshot(_coordinator.StepHideoutDay(cookHotMeal, dryKit, chargeDrone));

    public OperationSnapshotDto StepHideoutDay(
        bool cookHotMeal,
        bool dryKit,
        bool chargeDrone,
        IReadOnlyList<string> treatSoldierIds,
        RadioMode radioMode) =>
        NotifySnapshot(_coordinator.StepHideoutDay(cookHotMeal, dryKit, chargeDrone, treatSoldierIds, radioMode));

    public HideoutDayPlanPreviewDto PreviewHideoutDayPlan(HideoutDayPlan plan) => _coordinator.PreviewHideoutDayPlan(plan);
    public OperationSnapshotDto RelocateHideout() => NotifySnapshot(_coordinator.RelocateHideout());
    public OperationSnapshotDto StartNewOperation() => NotifySnapshot(_coordinator.StartNewOperation());
    public OperationSnapshotDto StartNewParishOperation() => NotifySnapshot(_coordinator.StartNewParishOperation());
    public OperationSnapshotDto StartNewParishOperationWithSeed(uint seed) => NotifySnapshot(_coordinator.StartNewParishOperationWithSeed(seed));
    public OperationSnapshotDto SelectTargetSite(RaidSiteKind site) => NotifySnapshot(_coordinator.SelectTargetSite(site));
    public OperationSnapshotDto SelectTargetSiteById(string siteId) => NotifySnapshot(_coordinator.SelectTargetSiteById(siteId));
    public OperationSnapshotDto CycleTargetSite() => NotifySnapshot(_coordinator.CycleTargetSite());

    public static string ResolveRaidScenePath(RaidSiteKind site) => OperationSessionCoordinator.ResolveRaidScenePath(site);
    public static string ResolveRaidScenePathForSiteId(string siteId) => OperationSessionCoordinator.ResolveRaidScenePathForSiteId(siteId);
    public static string ResolveRaidScenePathForSnapshot(OperationSnapshotDto snapshot) => OperationSessionCoordinator.ResolveRaidScenePathForSnapshot(snapshot);
    public string ResolveTargetRaidScenePath() => _coordinator.ResolveTargetRaidScenePath();
    public SimulationState QueueRaid() => _coordinator.QueueRaid();

    public bool QueueCampaignRaidForSite(string siteId)
    {
        _coordinator.StartNewLegacyOperation();
        if (!string.IsNullOrWhiteSpace(siteId))
        {
            _coordinator.SelectTargetSiteById(siteId);
        }

        return _coordinator.QueueRaid() != null;
    }

    public bool StartParishSeededRaidForTest(int seed)
    {
        _coordinator.StartNewParishOperationWithSeed((uint)System.Math.Max(1, seed));
        NotifyChanged();
        return _coordinator.QueueRaid() != null;
    }

    public int GetOperationDayForTest() => CurrentSnapshot.Day;

    public bool QueueParishRaidForTest() => _coordinator.QueueRaid() != null;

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

    public SimulationState ConsumePendingRaid() => _coordinator.ConsumePendingRaid();
    public SimulationState ConsumeOrBeginRaidForMap(RaidMapDefinitionDto mapDefinition) => _coordinator.ConsumeOrBeginRaidForMap(mapDefinition);
    public SimulationState ConsumeOrBeginParishRaid(RaidMapDefinitionDto mapDefinition) => _coordinator.ConsumeOrBeginParishRaid(mapDefinition);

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

    private OperationSnapshotDto NotifySnapshot(OperationSnapshotDto snapshot)
    {
        NotifyChanged();
        return snapshot;
    }

    private void NotifyChanged()
    {
        if (IsInsideTree())
        {
            EmitSignal(SignalName.OperationChanged);
        }
    }
}
