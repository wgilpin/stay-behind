using Godot;
using StayBehind.Core;
using StayBehind.Presentation;
using StayBehind.Sensors;
using StayBehind.World;
using System.Collections.Generic;

namespace StayBehind.CoreBridge;

public partial class SimulationHost : Node
{
    [Signal]
    public delegate void PauseChangedEventHandler(bool isPaused);

    [Signal]
    public delegate void PatrolRoutedEventHandler();

    [Signal]
    public delegate void SquadDefeatedEventHandler();

    [Signal]
    public delegate void BergensCachedEventHandler(string actorId, Vector3 position);

    [Signal]
    public delegate void AllyRevivedEventHandler(string rescuerId, string allyId, int restoredHp);

    [Signal]
    public delegate void SquadExtractedEventHandler(int extractedCount, int lostCount);

    [Signal]
    public delegate void SquadRetreatedMapEdgeEventHandler(int retreatedCount, int lostCount);

    [Signal]
    public delegate void QrfTriggeredEventHandler(float durationSeconds);

    [Signal]
    public delegate void QrfWaveSpawnedEventHandler(int waveIndex, int spawnedCount, Vector3 entryPosition);

    [Signal]
    public delegate void SquadScatteredByQrfEventHandler(int scatteredCount, int lostCount);

    [Signal]
    public delegate void RelayRiggedEventHandler(string actorId, string nodeId);

    [Signal]
    public delegate void BreachOpenedEventHandler(string actorId, string nodeId);

    [Signal]
    public delegate void SnapshotChangedEventHandler();

    public event System.Action<SimulationSnapshotDto, SimEventDto[]> StepEventsDispatched;

    public event System.Action<PlayerCommandDto> CommandEnqueued;

    [Export]
    public NodePath SensorServicePath { get; set; } = new("../SpatialSensorService");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    [Export]
    public NodePath AssemblerPath { get; set; } = new("../RaidSceneAssembler");

    [Export]
    public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");

    [Export]
    public NodePath BaseEntrancePresenterPath { get; set; } = new("../BaseEntrancePresenter");

    private readonly List<PlayerCommandDto> _pendingCommands = new();
    private SimulationState _state;
    private SpatialSensorService _sensorService;
    private ActorPresenter _actorPresenter;
    private RaidSceneAssembler _assembler;
    private FogOfWarRenderer _fogRenderer;
    private RaidMapDefinitionDto? _assembledMapDefinition;
    private bool _isPaused;
    private bool _campaignRaidResolved;

    public readonly struct RaidBootSelection
    {
        public RaidBootSelection(SimulationState state, bool isCampaignRaid)
        {
            State = state;
            IsCampaignRaid = isCampaignRaid;
        }

        public SimulationState State { get; }
        public bool IsCampaignRaid { get; }
    }

    public bool IsPaused => _isPaused;

    public bool IsCampaignRaid { get; private set; }

    public int PendingCommandCount => _pendingCommands.Count;

    public float ElapsedSeconds => _state != null ? Interop.ToSnapshot(_state).ElapsedSeconds : 0.0f;

    public bool IsPatrolRouted => _state != null && Interop.ToSnapshot(_state).IsPatrolRouted;

    public int MissionOutcome => _state != null ? (int)Interop.ToSnapshot(_state).Outcome : (int)MissionOutcomeKind.InProgress;

    public bool HasBergenCache => _state != null && CurrentSnapshot.HasBergenCache;

    public bool AllowOpenExtraction => _state != null && _state.AllowOpenExtraction;

    public bool CanExtract => _state != null && CurrentSnapshot.CanExtract;

    public int FirstAidKits => _state != null ? CurrentSnapshot.FirstAidKits : 0;

    public int ExtractedCount => _state != null ? CurrentSnapshot.ExtractedSoldierIds.Length : 0;

    public int LostCount => _state != null ? CurrentSnapshot.LostSoldierIds.Length : 0;

    public bool HasDrone => _state != null && CurrentSnapshot.HasDrone;

    public int DroneFlightMode =>
        _state != null && CurrentSnapshot.HasDrone
            ? (int)CurrentSnapshot.Drone.FlightMode
            : (int)StayBehind.Core.DroneFlightMode.Grounded;

    public float DroneBattery => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.Battery : 0.0f;

    public float DroneSignalQuality => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.SignalQuality : 0.0f;

    public string DroneOperatorId => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.OperatorId : "";

    public int Weather => _state != null ? (int)CurrentSnapshot.Weather : (int)WeatherCondition.Clear;

    public SquadRoe CurrentRoe => _state != null ? CurrentSnapshot.Roe : SquadRoe.WeaponsTight;

    public PatrolGoalKind CurrentPatrolGoal => _state != null ? CurrentSnapshot.PatrolGoal : PatrolGoalKind.Bivouac;

    public PatrolFallbackState CurrentPatrolFallbackState =>
        _state != null ? CurrentSnapshot.PatrolFallbackState : PatrolFallbackState.NotTriggered;

    public bool HasCampfire => _state != null && CurrentSnapshot.HasCampfire;

    public bool IsQrfEnabled => _state != null && CurrentSnapshot.IsQrfEnabled;

    public bool HasQrfTimer => _state != null && CurrentSnapshot.HasQrfTimer;

    public float QrfRemainingSeconds => _state != null ? CurrentSnapshot.QrfRemainingSeconds : 0.0f;

    public bool HasCommsRelay => _state != null && CurrentSnapshot.HasCommsRelay;

    public bool IsRelayRigged => _state != null && CurrentSnapshot.IsRelayRigged;

    public bool CanRigRelay => _state != null && CurrentSnapshot.CanRigRelay;

    public float EffectiveSightRange => _state != null ? CurrentSnapshot.EffectiveSightRange : Simulation.DefaultMaxSightRange;

    public float DroneMaxRange => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.MaxRange : 0.0f;

    public float DroneReconRadius => _state != null && CurrentSnapshot.HasDrone ? CurrentSnapshot.Drone.ReconRadius : 0.0f;

    public Vector3 DronePosition
    {
        get
        {
            if (_state == null || !CurrentSnapshot.HasDrone)
            {
                return Vector3.Zero;
            }

            var pos = CurrentSnapshot.Drone.Position;
            return new Vector3(pos.X, pos.Y, pos.Z);
        }
    }

    public SimulationSnapshotDto CurrentSnapshot =>
        _state != null
            ? (_pendingCommands.Count > 0
                ? Interop.PreviewCommands(_state, _pendingCommands)
                : Interop.ToSnapshot(_state))
            : new SimulationSnapshotDto(
                0.0f,
                System.Array.Empty<SoldierSnapshotDto>(),
                System.Array.Empty<PatrolMemberSnapshotDto>());

    private RaidSiteKind _fallbackSite = RaidSiteKind.Farmstead;

    public static RaidSiteKind ResolveFallbackSiteForScenePath(string scenePath)
    {
        if (!string.IsNullOrEmpty(scenePath)
            && scenePath.Contains("RoadsideRelay", System.StringComparison.OrdinalIgnoreCase))
        {
            return RaidSiteKind.RoadsideRelay;
        }

        return RaidSiteKind.Farmstead;
    }

    public static RaidBootSelection ResolveBootScenario(OperationSessionCoordinator coordinator)
    {
        return ResolveBootScenarioForSite(coordinator, RaidSiteKind.Farmstead);
    }

    public static RaidBootSelection ResolveBootScenarioForSite(
        OperationSessionCoordinator coordinator,
        RaidSiteKind fallbackSite)
    {
        var queuedRaid = coordinator?.ConsumePendingRaid();
        if (queuedRaid != null)
        {
            return new RaidBootSelection(queuedRaid, isCampaignRaid: true);
        }

        var config = fallbackSite == RaidSiteKind.RoadsideRelay
            ? Interop.DefaultRoadsideRelayConfig()
            : Interop.DefaultSlice1Config();

        return new RaidBootSelection(
            Interop.CreateSlice1Scenario(config),
            isCampaignRaid: false);
    }

    public static RaidBootSelection ResolveBootScenarioFromMapDefinition(
        OperationSessionCoordinator coordinator,
        RaidSiteKind fallbackSite,
        RaidMapDefinitionDto? mapDefinition)
    {
        if (mapDefinition.HasValue)
        {
            var queuedMapRaid = coordinator?.ConsumeOrBeginRaidForMap(mapDefinition.Value);
            if (queuedMapRaid != null)
            {
                return new RaidBootSelection(queuedMapRaid, isCampaignRaid: true);
            }

            return new RaidBootSelection(
                Interop.CreateScenarioFromMapDefinition(mapDefinition.Value),
                isCampaignRaid: false);
        }

        return ResolveBootScenarioForSite(coordinator, fallbackSite);
    }

    private OperationSession ResolveOperationSession()
    {
        if (IsInsideTree())
        {
            return GetNodeOrNull<OperationSession>("/root/OperationSession") ?? OperationSession.Instance;
        }

        return OperationSession.Instance;
    }

    public override void _Ready()
    {
        _sensorService = GetNode<SpatialSensorService>(SensorServicePath);
        _actorPresenter = GetNode<ActorPresenter>(ActorPresenterPath);
        ResolveBaseEntrancePresenter();

        string scenePath = IsInsideTree()
            ? (GetTree()?.CurrentScene?.SceneFilePath ?? Owner?.SceneFilePath ?? SceneFilePath)
            : SceneFilePath;
        _fallbackSite = ResolveFallbackSiteForScenePath(scenePath);

        var session = ResolveOperationSession();
        var assembler = GetNodeOrNull<RaidSceneAssembler>(AssemblerPath);
        _assembler = assembler;
        _fogRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath)
                       ?? assembler?.GetNodeOrNull<FogOfWarRenderer>(assembler.FogOfWarRendererPath);
        if (assembler != null && !assembler.AssembledMapDefinition.HasValue)
        {
            assembler.ApplySessionRecipeOverride(session?.Coordinator);
            assembler.AssembleFromRecipe();
        }

        _assembledMapDefinition = assembler?.AssembledMapDefinition;
        var boot = _assembledMapDefinition.HasValue
            ? ResolveBootScenarioFromMapDefinition(session?.Coordinator, _fallbackSite, _assembledMapDefinition)
            : ResolveBootScenarioForSite(session?.Coordinator, _fallbackSite);
        _state = boot.State;
        IsCampaignRaid = boot.IsCampaignRaid;
        _campaignRaidResolved = false;

        var initialSnapshot = Interop.ToSnapshot(_state);
        _actorPresenter.Present(initialSnapshot, System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
        InitializeHatchSequenceOnBoot(initialSnapshot);
    }

    public static bool TryCompleteCampaignRaid(
        OperationSessionCoordinator coordinator,
        SimulationState raidState,
        bool isCampaignRaid)
    {
        if (coordinator == null || !isCampaignRaid || raidState == null)
        {
            return false;
        }

        if (Interop.ToSnapshot(raidState).Outcome == MissionOutcomeKind.InProgress)
        {
            return false;
        }

        coordinator.ResolveRaid(raidState);
        return true;
    }

    public bool CompleteCampaignRaid()
    {
        var session = ResolveOperationSession();
        if (_campaignRaidResolved || session == null || !IsCampaignRaid || _state == null)
        {
            return false;
        }

        if (MissionOutcome == (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        _campaignRaidResolved = true;
        session.ResolveRaid(_state);
        return true;
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("toggle_pause", allowEcho: false) ||
            (@event is InputEventKey keyEvent &&
             keyEvent.Pressed &&
             !keyEvent.Echo &&
             (keyEvent.Keycode == Key.Space || keyEvent.PhysicalKeycode == Key.Space)))
        {
            TogglePause();
            GetViewport()?.SetInputAsHandled();
        }
    }

    public override void _Process(double delta)
    {
        StepHatchSequence((float)delta);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_state == null || _isPaused || IsHatchIntroActive || MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return;
        }

        var snapshot = Interop.PreviewCommands(_state, _pendingCommands);
        var sensors = _sensorService.Sample(snapshot);
        var result = Interop.Step(_state, (float)delta, _pendingCommands, sensors);

        _state = result.State;
        _pendingCommands.Clear();
        _actorPresenter.Present(result.Snapshot, result.Events);
        StepEventsDispatched?.Invoke(result.Snapshot, result.Events);
        EmitSignal(SignalName.SnapshotChanged);

        for (int i = 0; i < result.Events.Length; i++)
        {
            if (result.Events[i].Kind == SimEventKind.PatrolRouted)
            {
                EmitSignal(SignalName.PatrolRouted);
            }
            else if (result.Events[i].Kind == SimEventKind.SquadDefeated)
            {
                EmitSignal(SignalName.SquadDefeated);
            }
            else if (result.Events[i].Kind == SimEventKind.BergensCached)
            {
                var pos = result.Events[i].Position;
                EmitSignal(SignalName.BergensCached, result.Events[i].ActorId, new Vector3(pos.X, pos.Y, pos.Z));
            }
            else if (result.Events[i].Kind == SimEventKind.AllyRevived)
            {
                EmitSignal(
                    SignalName.AllyRevived,
                    result.Events[i].ActorId,
                    result.Events[i].TargetId,
                    result.Events[i].RemainingHp);
            }
            else if (result.Events[i].Kind == SimEventKind.SquadExtracted)
            {
                if (result.Snapshot.HasBaseEntrance)
                {
                    StartHatchExtraction(result.Snapshot);
                }

                EmitSignal(
                    SignalName.SquadExtracted,
                    result.Snapshot.ExtractedSoldierIds.Length,
                    result.Snapshot.LostSoldierIds.Length);
            }
            else if (result.Events[i].Kind == SimEventKind.SquadRetreatedMapEdge)
            {
                EmitSignal(
                    SignalName.SquadRetreatedMapEdge,
                    result.Snapshot.ExtractedSoldierIds.Length,
                    result.Snapshot.LostSoldierIds.Length);
            }
            else if (result.Events[i].Kind == SimEventKind.QrfTriggered)
            {
                EmitSignal(SignalName.QrfTriggered, (float)result.Events[i].Damage);
            }
            else if (result.Events[i].Kind == SimEventKind.QrfWaveSpawned)
            {
                var entryPos = result.Events[i].Position;
                EmitSignal(
                    SignalName.QrfWaveSpawned,
                    result.Events[i].Damage,
                    result.Events[i].RemainingHp,
                    new Vector3(entryPos.X, entryPos.Y, entryPos.Z));
            }
            else if (result.Events[i].Kind == SimEventKind.SquadScatteredByQrf)
            {
                EmitSignal(
                    SignalName.SquadScatteredByQrf,
                    result.Snapshot.ExtractedSoldierIds.Length,
                    result.Snapshot.LostSoldierIds.Length);
            }
            else if (result.Events[i].Kind == SimEventKind.RelayRigged)
            {
                EmitSignal(SignalName.RelayRigged, result.Events[i].ActorId, result.Events[i].TargetId);
            }
            else if (result.Events[i].Kind == SimEventKind.BreachOpened)
            {
                string breachNodeId = result.Events[i].TargetId;
                _assembler?.TryOpenBreachObstacle(breachNodeId);
                _fogRenderer?.InvalidateStaticObstacles();
                EmitSignal(SignalName.BreachOpened, result.Events[i].ActorId, breachNodeId);
            }
        }
    }

    public void SetPaused(bool paused)
    {
        if (_isPaused == paused)
        {
            return;
        }

        _isPaused = paused;
        EmitSignal(SignalName.PauseChanged, _isPaused);
    }

    public void TogglePause()
    {
        SetPaused(!_isPaused);
    }

    public void SetSquadRoe(SquadRoe roe)
    {
        if (_state == null || MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return;
        }

        EnqueueCommand(PlayerCommandDto.SetSquadRoe(roe));
    }

    public PatrolGoalKind CyclePatrolGoal()
    {
        if (IsCampaignRaid || _assembledMapDefinition.HasValue)
        {
            return CurrentPatrolGoal;
        }

        var nextGoal = CurrentPatrolGoal == PatrolGoalKind.Bivouac
            ? PatrolGoalKind.VillageSweep
            : PatrolGoalKind.Bivouac;

        var config = _fallbackSite == RaidSiteKind.RoadsideRelay
            ? Interop.CreateRoadsideRelayConfigForGoal(nextGoal)
            : Interop.CreateSlice1ConfigForGoal(nextGoal);
        _pendingCommands.Clear();
        _state = Interop.CreateSlice1Scenario(config);

        var snapshot = Interop.ToSnapshot(_state);
        _actorPresenter?.Present(snapshot, System.Array.Empty<SimEventDto>());
        StepEventsDispatched?.Invoke(snapshot, System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
        return nextGoal;
    }

    public void EnqueueCommand(PlayerCommandDto command)
    {
        _pendingCommands.Add(command);
        if (_state != null)
        {
            _actorPresenter?.Present(
                Interop.PreviewCommands(_state, _pendingCommands),
                System.Array.Empty<SimEventDto>());
            EmitSignal(SignalName.SnapshotChanged);
        }

        CommandEnqueued?.Invoke(command);
    }

    public void EnqueueMoveCommand(string actorId, Vector3 destination)
    {
        EnqueueCommand(PlayerCommandDto.Move(actorId, new Vec3(destination.X, destination.Y, destination.Z)));
    }

    public void EnqueueThrowGrenadeCommand(string actorId, Vector3 targetPosition)
    {
        EnqueueCommand(PlayerCommandDto.ThrowGrenade(actorId, new Vec3(targetPosition.X, targetPosition.Y, targetPosition.Z)));
    }

    public void EnqueueInteractCommand(string actorId, string targetId)
    {
        EnqueueCommand(PlayerCommandDto.Interact(actorId, targetId));
    }

    public void StageOperatorForBreachTest(string actorId, Vector3 position)
    {
        if (_state == null || string.IsNullOrWhiteSpace(actorId))
        {
            return;
        }

        _pendingCommands.Clear();
        _state = Interop.StageBreachOperator(_state, actorId, new Vec3(position.X, position.Y, position.Z));
        var snapshot = Interop.ToSnapshot(_state);
        _actorPresenter?.Present(snapshot, System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
    }

    public bool IsTacticalFixtureOpen(string nodeId)
    {
        var fixtures = CurrentSnapshot.TacticalFixtures;
        if (fixtures == null || string.IsNullOrEmpty(nodeId))
        {
            return false;
        }

        for (int i = 0; i < fixtures.Length; i++)
        {
            if (fixtures[i].Id == nodeId)
            {
                return fixtures[i].IsOpen;
            }
        }

        return false;
    }

    public Vector3 GetSoldierPosition(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                var p = snapshot.Soldiers[i].Position;
                return new Vector3(p.X, p.Y, p.Z);
            }
        }

        return Vector3.Zero;
    }

    private bool TryGetSoldier(string actorId, out SoldierSnapshotDto soldier)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                soldier = snapshot.Soldiers[i];
                return true;
            }
        }

        soldier = default;
        return false;
    }

    private bool TryGetPatrolMember(string patrolId, out PatrolMemberSnapshotDto member)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            if (snapshot.Patrol[i].Id == patrolId)
            {
                member = snapshot.Patrol[i];
                return true;
            }
        }

        member = default;
        return false;
    }

    public bool IsSoldierCarryingBergen(string actorId) =>
        TryGetSoldier(actorId, out var s) && s.CarryingBergen;

    public int GetSoldierOrderKind(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (int)s.OrderKind : -1;

    public int GetSoldierStance(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (int)s.Stance : -1;

    public int GetSoldierCoverGrade(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (int)s.CoverGrade : -1;

    public string GetSoldierAttackTargetId(string actorId) =>
        TryGetSoldier(actorId, out var s) ? (s.AttackTargetId ?? "") : "";

    public int GetSoldierHp(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Hp : -1;

    public int GetSoldierRevivedCap(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.RevivedCap : -1;

    public int GetSoldierAmmoRounds(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.AmmoRounds : -1;

    public int GetSoldierGrenades(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Grenades : -1;

    public int GetActiveGrenadeCount() =>
        _state != null && CurrentSnapshot.ActiveGrenades != null ? CurrentSnapshot.ActiveGrenades.Length : 0;

    public StayBehind.Core.RifleCalibre GetSoldierEquippedCalibre(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.EquippedCalibre : StayBehind.Core.RifleCalibre.Nato556;

    public float GetSoldierHpRatio(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.HpRatio : -1.0f;

    public float GetSoldierStamina(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Stamina : -1.0f;

    public float GetSoldierMaxStamina(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.MaxStamina : -1.0f;

    public bool IsSoldierSprinting(string actorId) =>
        TryGetSoldier(actorId, out var s) && s.IsSprinting;

    public float GetSoldierAccuracyMultiplier(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.AccuracyMultiplier : -1.0f;

    public float GetSoldierFood(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Food : -1.0f;

    public float GetSoldierHydration(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Hydration : -1.0f;

    public float GetSoldierWarmth(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Warmth : -1.0f;

    public float GetSoldierDryness(string actorId) =>
        TryGetSoldier(actorId, out var s) ? s.Dryness : -1.0f;

    public int GetPatrolHp(string patrolId) =>
        TryGetPatrolMember(patrolId, out var p) ? p.Hp : -1;

    public int GetPatrolPosture(string patrolId) =>
        TryGetPatrolMember(patrolId, out var p) ? (int)p.Posture : -1;
}
