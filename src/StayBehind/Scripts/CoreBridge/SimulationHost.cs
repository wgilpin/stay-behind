using Godot;
using StayBehind.Core;
using StayBehind.Presentation;
using StayBehind.Sensors;
using StayBehind.World;
using System.Collections.Generic;

namespace StayBehind.CoreBridge;

public partial class SimulationHost : Node
{
    [Signal] public delegate void PauseChangedEventHandler(bool isPaused);
    [Signal] public delegate void PatrolRoutedEventHandler();
    [Signal] public delegate void SquadDefeatedEventHandler();
    [Signal] public delegate void BergensCachedEventHandler(string actorId, Vector3 position);
    [Signal] public delegate void AllyRevivedEventHandler(string rescuerId, string allyId, int restoredHp);
    [Signal] public delegate void SquadExtractedEventHandler(int extractedCount, int lostCount);
    [Signal] public delegate void SquadRetreatedMapEdgeEventHandler(int retreatedCount, int lostCount);
    [Signal] public delegate void QrfTriggeredEventHandler(float durationSeconds);
    [Signal] public delegate void QrfWaveSpawnedEventHandler(int waveIndex, int spawnedCount, Vector3 entryPosition);
    [Signal] public delegate void SquadScatteredByQrfEventHandler(int scatteredCount, int lostCount);
    [Signal] public delegate void RelayRiggedEventHandler(string actorId, string nodeId);
    [Signal] public delegate void BreachOpenedEventHandler(string actorId, string nodeId);
    [Signal] public delegate void HeadworksGateBlockedEventHandler(string actorId, string nodeId);
    [Signal] public delegate void SnapshotChangedEventHandler();

    public event System.Action<SimulationSnapshotDto, SimEventDto[]> StepEventsDispatched;
    public event System.Action<PlayerCommandDto> CommandEnqueued;

    [Export] public NodePath SensorServicePath { get; set; } = new("../SpatialSensorService");
    [Export] public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");
    [Export] public NodePath AssemblerPath { get; set; } = new("../RaidSceneAssembler");
    [Export] public NodePath ParishAssemblerPath { get; set; } = new("../ParishSceneAssembler");
    [Export] public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");
    [Export] public NodePath BaseEntrancePresenterPath { get; set; } = new("../BaseEntrancePresenter");

    private readonly List<PlayerCommandDto> _pendingCommands = new();
    private SimulationState _state;
    private SpatialSensorService _sensorService;
    private ActorPresenter _actorPresenter;
    private RaidSceneAssembler _assembler;
    private ParishSceneAssembler _parishAssembler;
    private FogOfWarRenderer _fogRenderer;
    private RaidMapDefinitionDto? _assembledMapDefinition;
    private bool _isPaused;
    private bool _campaignRaidResolved;
    private RaidSiteKind _fallbackSite = RaidSiteKind.Farmstead;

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
    public bool IsParishRaid { get; private set; }
    public int MissionOutcome => _state != null ? (int)Interop.ToSnapshot(_state).Outcome : (int)MissionOutcomeKind.InProgress;
    public bool CanExtract => _state != null && CurrentSnapshot.CanExtract;
    public SquadRoe CurrentRoe => _state != null ? CurrentSnapshot.Roe : SquadRoe.WeaponsTight;
    public PatrolGoalKind CurrentPatrolGoal => _state != null ? CurrentSnapshot.PatrolGoal : PatrolGoalKind.Bivouac;
    public bool HasCampfire => _state != null && CurrentSnapshot.HasCampfire;

    public SimulationSnapshotDto CurrentSnapshot =>
        _state != null
            ? (_pendingCommands.Count > 0
                ? Interop.PreviewCommands(_state, _pendingCommands)
                : Interop.ToSnapshot(_state))
            : new SimulationSnapshotDto(
                0.0f,
                System.Array.Empty<SoldierSnapshotDto>(),
                System.Array.Empty<PatrolMemberSnapshotDto>());

    public static RaidSiteKind ResolveFallbackSiteForScenePath(string scenePath)
    {
        if (!string.IsNullOrEmpty(scenePath)
            && scenePath.Contains("RoadsideRelay", System.StringComparison.OrdinalIgnoreCase))
        {
            return RaidSiteKind.RoadsideRelay;
        }

        return RaidSiteKind.Farmstead;
    }

    public static RaidBootSelection ResolveBootScenario(OperationSessionCoordinator coordinator) =>
        ResolveBootScenarioForSite(coordinator, RaidSiteKind.Farmstead);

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
        var parishAssembler = GetNodeOrNull<ParishSceneAssembler>(ParishAssemblerPath);
        _assembler = assembler;
        _parishAssembler = parishAssembler;
        _fogRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath)
                       ?? parishAssembler?.GetNodeOrNull<FogOfWarRenderer>(parishAssembler.FogOfWarRendererPath)
                       ?? assembler?.GetNodeOrNull<FogOfWarRenderer>(assembler.FogOfWarRendererPath);

        bool useParish = parishAssembler != null &&
                         ParishSceneAssembler.ShouldAssembleParishForSession(session?.Coordinator, parishAssembler.ExplicitSeed);
        if (useParish)
        {
            if (!parishAssembler.AssembledMapDefinition.HasValue)
            {
                parishAssembler.AssembleForSession(session?.Coordinator);
            }

            _assembledMapDefinition = parishAssembler.AssembledMapDefinition;
        }
        else
        {
            if (assembler != null && !assembler.AssembledMapDefinition.HasValue)
            {
                assembler.ApplySessionRecipeOverride(session?.Coordinator);
                assembler.AssembleFromRecipe();
            }

            _assembledMapDefinition = assembler?.AssembledMapDefinition;
        }
        var boot = _assembledMapDefinition.HasValue
            ? ResolveBootScenarioFromMapDefinition(session?.Coordinator, _fallbackSite, _assembledMapDefinition)
            : ResolveBootScenarioForSite(session?.Coordinator, _fallbackSite);
        _state = boot.State;
        IsCampaignRaid = boot.IsCampaignRaid;
        IsParishRaid = useParish ||
                       (_state != null && string.Equals(_state.SiteId, ParishLayoutPlanner.ParishSiteId, System.StringComparison.Ordinal));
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

        StepSimulationTick((float)delta);
    }

    private void StepSimulationTick(float deltaSeconds)
    {
        var snapshot = Interop.PreviewCommands(_state, _pendingCommands);
        var sensors = _sensorService.Sample(snapshot);
        var result = Interop.Step(_state, deltaSeconds, _pendingCommands, sensors);

        _state = result.State;
        _pendingCommands.Clear();
        _actorPresenter.Present(result.Snapshot, result.Events);
        StepEventsDispatched?.Invoke(result.Snapshot, result.Events);
        EmitSignal(SignalName.SnapshotChanged);

        DispatchStepSignals(result.Snapshot, result.Events);
    }

    private void DispatchStepSignals(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        for (int i = 0; i < events.Length; i++)
        {
            var ev = events[i];
            if (ev.Kind == SimEventKind.PatrolRouted)
            {
                EmitSignal(SignalName.PatrolRouted);
            }
            else if (ev.Kind == SimEventKind.SquadDefeated)
            {
                EmitSignal(SignalName.SquadDefeated);
            }
            else if (ev.Kind == SimEventKind.BergensCached)
            {
                var pos = ev.Position;
                EmitSignal(SignalName.BergensCached, ev.ActorId, new Vector3(pos.X, pos.Y, pos.Z));
            }
            else if (ev.Kind == SimEventKind.AllyRevived)
            {
                EmitSignal(SignalName.AllyRevived, ev.ActorId, ev.TargetId, ev.RemainingHp);
            }
            else if (ev.Kind == SimEventKind.SquadExtracted)
            {
                if (snapshot.HasBaseEntrance)
                {
                    StartHatchExtraction(snapshot);
                }

                EmitSignal(SignalName.SquadExtracted, snapshot.ExtractedSoldierIds.Length, snapshot.LostSoldierIds.Length);
            }
            else if (ev.Kind == SimEventKind.SquadRetreatedMapEdge)
            {
                EmitSignal(SignalName.SquadRetreatedMapEdge, snapshot.ExtractedSoldierIds.Length, snapshot.LostSoldierIds.Length);
            }
            else if (ev.Kind == SimEventKind.QrfTriggered)
            {
                EmitSignal(SignalName.QrfTriggered, (float)ev.Damage);
            }
            else if (ev.Kind == SimEventKind.QrfWaveSpawned)
            {
                var entryPos = ev.Position;
                EmitSignal(SignalName.QrfWaveSpawned, ev.Damage, ev.RemainingHp, new Vector3(entryPos.X, entryPos.Y, entryPos.Z));
            }
            else if (ev.Kind == SimEventKind.SquadScatteredByQrf)
            {
                EmitSignal(SignalName.SquadScatteredByQrf, snapshot.ExtractedSoldierIds.Length, snapshot.LostSoldierIds.Length);
            }
            else if (ev.Kind == SimEventKind.RelayRigged)
            {
                EmitSignal(SignalName.RelayRigged, ev.ActorId, ev.TargetId);
            }
            else if (ev.Kind == SimEventKind.BreachOpened)
            {
                string breachNodeId = ev.TargetId;
                if (_parishAssembler != null && _parishAssembler.AssembledMapDefinition.HasValue)
                {
                    _parishAssembler.TryOpenBreachObstacle(breachNodeId);
                }
                else
                {
                    _assembler?.TryOpenBreachObstacle(breachNodeId);
                }

                _fogRenderer?.InvalidateStaticObstacles();
                EmitSignal(SignalName.BreachOpened, ev.ActorId, breachNodeId);
            }
            else if (ev.Kind == SimEventKind.HeadworksGateBlocked)
            {
                EmitSignal(SignalName.HeadworksGateBlocked, ev.ActorId, ev.TargetId);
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

    public void TogglePause() => SetPaused(!_isPaused);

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
}
