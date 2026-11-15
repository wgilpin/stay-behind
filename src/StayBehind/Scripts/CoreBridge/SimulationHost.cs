using Godot;
using StayBehind.Core;
using StayBehind.Presentation;
using StayBehind.Sensors;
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
    public delegate void SquadScatteredByQrfEventHandler(int scatteredCount, int lostCount);

    [Signal]
    public delegate void RelayRiggedEventHandler(string actorId, string nodeId);

    [Signal]
    public delegate void SnapshotChangedEventHandler();

    public event System.Action<SimulationSnapshotDto, SimEventDto[]> StepEventsDispatched;

    public event System.Action<PlayerCommandDto> CommandEnqueued;

    [Export]
    public NodePath SensorServicePath { get; set; } = new("../SpatialSensorService");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    private readonly List<PlayerCommandDto> _pendingCommands = new();
    private SimulationState _state;
    private SpatialSensorService _sensorService;
    private ActorPresenter _actorPresenter;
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

        string scenePath = IsInsideTree()
            ? (GetTree()?.CurrentScene?.SceneFilePath ?? Owner?.SceneFilePath ?? SceneFilePath)
            : SceneFilePath;
        _fallbackSite = ResolveFallbackSiteForScenePath(scenePath);

        var session = ResolveOperationSession();
        var boot = ResolveBootScenarioForSite(session?.Coordinator, _fallbackSite);
        _state = boot.State;
        IsCampaignRaid = boot.IsCampaignRaid;
        _campaignRaidResolved = false;

        _actorPresenter.Present(Interop.ToSnapshot(_state), System.Array.Empty<SimEventDto>());
        EmitSignal(SignalName.SnapshotChanged);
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

    public override void _PhysicsProcess(double delta)
    {
        if (_state == null || _isPaused || MissionOutcome != (int)MissionOutcomeKind.InProgress)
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
        if (IsCampaignRaid)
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

    public bool IsSoldierCarryingBergen(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].CarryingBergen;
            }
        }

        return false;
    }

    public int GetSoldierOrderKind(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return (int)snapshot.Soldiers[i].OrderKind;
            }
        }

        return -1;
    }

    public int GetSoldierStance(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return (int)snapshot.Soldiers[i].Stance;
            }
        }

        return -1;
    }

    public int GetSoldierCoverGrade(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return (int)snapshot.Soldiers[i].CoverGrade;
            }
        }

        return -1;
    }

    public string GetSoldierAttackTargetId(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].AttackTargetId ?? "";
            }
        }

        return "";
    }

    public int GetSoldierHp(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hp;
            }
        }

        return -1;
    }

    public int GetSoldierRevivedCap(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].RevivedCap;
            }
        }

        return -1;
    }

    public int GetSoldierAmmoRounds(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].AmmoRounds;
            }
        }

        return -1;
    }

    public StayBehind.Core.RifleCalibre GetSoldierEquippedCalibre(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].EquippedCalibre;
            }
        }

        return StayBehind.Core.RifleCalibre.Nato556;
    }

    public float GetSoldierHpRatio(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].HpRatio;
            }
        }

        return -1.0f;
    }

    public float GetSoldierStamina(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Stamina;
            }
        }

        return -1.0f;
    }

    public float GetSoldierMaxStamina(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].MaxStamina;
            }
        }

        return -1.0f;
    }

    public bool IsSoldierSprinting(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].IsSprinting;
            }
        }

        return false;
    }

    public float GetSoldierAccuracyMultiplier(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].AccuracyMultiplier;
            }
        }

        return -1.0f;
    }

    public float GetSoldierFood(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Food;
            }
        }

        return -1.0f;
    }

    public float GetSoldierHydration(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hydration;
            }
        }

        return -1.0f;
    }

    public float GetSoldierWarmth(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Warmth;
            }
        }

        return -1.0f;
    }

    public float GetSoldierDryness(string actorId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Dryness;
            }
        }

        return -1.0f;
    }

    public int GetPatrolHp(string patrolId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            if (snapshot.Patrol[i].Id == patrolId)
            {
                return snapshot.Patrol[i].Hp;
            }
        }

        return -1;
    }

    public int GetPatrolPosture(string patrolId)
    {
        var snapshot = CurrentSnapshot;
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            if (snapshot.Patrol[i].Id == patrolId)
            {
                return (int)snapshot.Patrol[i].Posture;
            }
        }

        return -1;
    }
}
