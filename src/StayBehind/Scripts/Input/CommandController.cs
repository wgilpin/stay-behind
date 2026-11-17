using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Presentation;

namespace StayBehind.PlayerInput;

/// <summary>
/// Translates left-click soldier selection, Escape/empty-ground deselection, and right-click
/// walkable-ground movement orders into PlayerCommandDto entries on SimulationHost.
/// </summary>
public partial class CommandController : Node
{
    [Signal]
    public delegate void SelectionChangedEventHandler(string actorId);

    [Signal]
    public delegate void DroneControlModeChangedEventHandler(bool enabled);

    [Signal]
    public delegate void GrenadeTargetingModeChangedEventHandler(bool enabled);

    public const uint TerrainCollisionLayer = 1u;
    public const uint SoldierCollisionLayer = 2u;
    public const uint ObstacleCollisionLayer = 4u;
    public const uint PatrolCollisionLayer = 8u;
    public const uint InteractablesCollisionLayer = 32u;
    public const uint LeftClickCollisionMask = TerrainCollisionLayer | SoldierCollisionLayer;
    public const uint RightClickCollisionMask =
        TerrainCollisionLayer |
        SoldierCollisionLayer |
        ObstacleCollisionLayer |
        PatrolCollisionLayer |
        InteractablesCollisionLayer;
    private const int MaxClickRaycastPasses = 8;

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    [Export]
    public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    [Export]
    public float RayLength { get; set; } = 200.0f;

    private SimulationHost _simulationHost;
    private ActorPresenter _actorPresenter;
    private NavigationRegion3D _navigationRegion;
    private string _selectedSoldierId;
    private bool _isDroneControlMode;
    private bool _isGrenadeTargetingMode;

    public string SelectedSoldierId => _selectedSoldierId;
    public bool IsDroneControlMode => _isDroneControlMode;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _actorPresenter = GetNodeOrNull<ActorPresenter>(ActorPresenterPath);
        _navigationRegion = GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
    }

    public override void _Process(double delta)
    {
        if (!string.IsNullOrEmpty(_selectedSoldierId) && !IsSoldierAlive(_selectedSoldierId))
        {
            ClearSelection();
        }

        if (_isDroneControlMode && _simulationHost != null)
        {
            var snapshot = _simulationHost.CurrentSnapshot;
            if (!snapshot.HasDrone ||
                snapshot.Drone.FlightMode != DroneFlightMode.Piloted ||
                snapshot.Drone.Battery <= 0.0f)
            {
                SetDroneControlMode(false);
            }
        }

        SyncGrenadeTargetingState();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("clear_selection") ||
            (@event is InputEventKey keyEvent && keyEvent.Pressed && !keyEvent.Echo && keyEvent.Keycode == Key.Escape))
        {
            ClearSelection();
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsActionOrKeyPressed(@event, "cache_bergens", Key.B) && HandleCacheBergens())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsActionOrKeyPressed(@event, "toggle_sprint", Key.Shift) && HandleToggleSprint())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsActionOrKeyPressed(@event, "extract_squad", Key.E) && HandleExtractSquad())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsUnmodifiedActionOrKey(@event, "retreat_squad", Key.R) && HandleRetreatSquad())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsActionOrKeyPressed(@event, "toggle_drone_control", Key.Q) && HandleToggleDroneControl())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if ((IsActionOrKeyPressed(@event, "throw_grenade", Key.G) ||
             IsActionOrKeyPressed(@event, "ground_drone", Key.G)) &&
            HandleGKeyPressed())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsActionOrKeyPressed(@event, "cycle_weather", Key.V) && HandleCycleWeather())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsUnmodifiedActionOrKey(@event, "toggle_stance", Key.C) && HandleToggleStance())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsUnmodifiedActionOrKey(@event, "toggle_prone", Key.X) && HandleToggleProne())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsUnmodifiedActionOrKey(@event, "set_roe_hold", Key.Key1) && HandleSetSquadRoe(SquadRoe.WeaponsHold))
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsUnmodifiedActionOrKey(@event, "set_roe_tight", Key.Key2) && HandleSetSquadRoe(SquadRoe.WeaponsTight))
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsUnmodifiedActionOrKey(@event, "set_roe_free", Key.Key3) && HandleSetSquadRoe(SquadRoe.WeaponsFree))
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (IsUnmodifiedActionOrKey(@event, "cycle_patrol_goal", Key.P) && HandleCyclePatrolGoal())
        {
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed)
        {
            if (mouseEvent.ButtonIndex == MouseButton.Left)
            {
                HandleLeftClickAt(mouseEvent.Position);
                GetViewport()?.SetInputAsHandled();
            }
            else if (mouseEvent.ButtonIndex == MouseButton.Right && HandleRightClickAt(mouseEvent.Position))
            {
                GetViewport()?.SetInputAsHandled();
            }
        }
    }

    private static bool IsActionOrKeyPressed(InputEvent @event, string actionName, Key key)
    {
        return @event.IsActionPressed(actionName, allowEcho: false) ||
            (@event is InputEventKey keyEv &&
             keyEv.Pressed &&
             !keyEv.Echo &&
             (keyEv.Keycode == key || keyEv.PhysicalKeycode == key));
    }

    public bool HandleToggleDroneControl()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
            return true;
        }

        if (string.IsNullOrEmpty(_selectedSoldierId) || !IsSoldierAlive(_selectedSoldierId))
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (!snapshot.HasDrone ||
            snapshot.Drone.OperatorId != _selectedSoldierId ||
            snapshot.Drone.Battery <= 0.0f ||
            snapshot.Weather == WeatherCondition.Rain ||
            snapshot.Weather == WeatherCondition.Fog)
        {
            return false;
        }

        if (_isGrenadeTargetingMode)
        {
            SetGrenadeTargetingMode(false);
        }

        SetDroneControlMode(true);
        if (snapshot.Drone.FlightMode != DroneFlightMode.Piloted)
        {
            var initialTarget = new Vec3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z);
            _simulationHost.EnqueueCommand(PlayerCommandDto.PilotDrone(_selectedSoldierId, initialTarget));
        }

        return true;
    }

    public bool HandleCycleWeather()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var current = _simulationHost.CurrentSnapshot.Weather;
        var next = current switch
        {
            WeatherCondition.Clear => WeatherCondition.Rain,
            WeatherCondition.Rain => WeatherCondition.Fog,
            WeatherCondition.Fog => WeatherCondition.Snow,
            _ => WeatherCondition.Clear
        };

        if ((next == WeatherCondition.Rain || next == WeatherCondition.Fog) && _isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.SetWeather(next));
        return true;
    }

    public bool HandleCyclePatrolGoal()
    {
        if (_simulationHost == null)
        {
            return false;
        }

        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        _simulationHost.CyclePatrolGoal();
        return true;
    }

    public bool HandleRetrieveBergens()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress ||
            string.IsNullOrEmpty(_selectedSoldierId) ||
            !IsSoldierAlive(_selectedSoldierId))
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (snapshot == null || !snapshot.HasBergenCache)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id != _selectedSoldierId)
            {
                continue;
            }

            var pos = snapshot.Soldiers[i].Position;
            var cache = snapshot.BergenCachePosition;
            float dx = pos.X - cache.X;
            float dy = pos.Y - cache.Y;
            float dz = pos.Z - cache.Z;
            float distSq = dx * dx + dy * dy + dz * dz;
            if (distSq <= Simulation.DefaultExtractionRadius * Simulation.DefaultExtractionRadius)
            {
                _simulationHost.EnqueueCommand(PlayerCommandDto.RetrieveBergens(_selectedSoldierId));
                return true;
            }

            break;
        }

        return false;
    }

    public bool HandleGroundDrone()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (!snapshot.HasDrone || snapshot.Drone.FlightMode == DroneFlightMode.Grounded)
        {
            if (_isDroneControlMode)
            {
                SetDroneControlMode(false);
            }

            return false;
        }

        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.GroundDrone());
        return true;
    }

    private void SetDroneControlMode(bool enabled)
    {
        if (_isDroneControlMode == enabled)
        {
            return;
        }

        _isDroneControlMode = enabled;
        EmitSignal(SignalName.DroneControlModeChanged, _isDroneControlMode);
    }

    public static SoldierStance NextStanceForCycle(SoldierStance currentStance, bool carryingBergen)
    {
        return currentStance switch
        {
            SoldierStance.Standing => SoldierStance.Kneeling,
            SoldierStance.Kneeling => carryingBergen ? SoldierStance.Standing : SoldierStance.Prone,
            _ => SoldierStance.Standing,
        };
    }

    public static bool TryResolveToggleProne(SoldierStance currentStance, bool carryingBergen, out SoldierStance nextStance)
    {
        if (carryingBergen)
        {
            nextStance = currentStance;
            return false;
        }

        nextStance = currentStance == SoldierStance.Prone
            ? SoldierStance.Standing
            : SoldierStance.Prone;
        return true;
    }

    private delegate bool StanceTransitionResolver(SoldierStance currentStance, bool carryingBergen, out SoldierStance nextStance);

    private bool TryApplySelectedStance(StanceTransitionResolver resolveNextStance)
    {
        if (string.IsNullOrEmpty(_selectedSoldierId) ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (!IsSoldierAlive(_selectedSoldierId))
        {
            ClearSelection();
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id == _selectedSoldierId)
            {
                if (soldier.OrderKind == OrderKind.PilotDrone)
                {
                    return false;
                }

                if (!resolveNextStance(soldier.Stance, soldier.CarryingBergen, out var nextStance))
                {
                    return false;
                }

                _simulationHost.EnqueueCommand(PlayerCommandDto.SetStance(_selectedSoldierId, nextStance));
                return true;
            }
        }

        return false;
    }

    public bool HandleToggleStance()
    {
        return TryApplySelectedStance((SoldierStance current, bool carryingBergen, out SoldierStance next) =>
        {
            next = NextStanceForCycle(current, carryingBergen);
            return true;
        });
    }

    public bool HandleToggleProne()
    {
        return TryApplySelectedStance(TryResolveToggleProne);
    }

    public bool HandleSetSquadRoe(SquadRoe roe)
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress ||
            !System.Enum.IsDefined(typeof(SquadRoe), roe))
        {
            return false;
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.SetSquadRoe(roe));
        return true;
    }

    private static bool IsUnmodifiedActionOrKey(InputEvent @event, string actionName, Key key)
    {
        bool noPrimaryModifiers = @event is not InputEventWithModifiers mod ||
            (!mod.CtrlPressed && !mod.MetaPressed && !mod.AltPressed);
        bool actionPressed = InputMap.HasAction(actionName) && @event.IsActionPressed(actionName, allowEcho: false);
        return noPrimaryModifiers &&
            (actionPressed ||
             (@event is InputEventKey keyEv &&
              keyEv.Pressed &&
              !keyEv.Echo &&
              (keyEv.Keycode == key || keyEv.PhysicalKeycode == key)));
    }

    public bool HandleToggleSprint()
    {
        if (string.IsNullOrEmpty(_selectedSoldierId) ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (!IsSoldierAlive(_selectedSoldierId))
        {
            ClearSelection();
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Id == _selectedSoldierId)
            {
                if (soldier.IsSprinting)
                {
                    _simulationHost.EnqueueCommand(PlayerCommandDto.SetSprint(_selectedSoldierId, false));
                    return true;
                }

                if (soldier.OrderKind != OrderKind.Hold && soldier.Stamina > 0.0f)
                {
                    _simulationHost.EnqueueCommand(PlayerCommandDto.SetSprint(_selectedSoldierId, true));
                    return true;
                }

                return false;
            }
        }

        return false;
    }

    public bool HandleExtractSquad()
    {
        if (_simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress ||
            !_simulationHost.CanExtract)
        {
            return false;
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.ExtractSquad());
        return true;
    }

    public bool HandleRetreatSquad()
    {
        if (_simulationHost == null ||
            !CanTriggerRetreatSquadForSnapshot(_simulationHost.CurrentSnapshot))
        {
            return false;
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.RetreatSquad());
        return true;
    }

    public bool HandleRightClickAt(Vector2 screenPosition)
    {
        if (string.IsNullOrEmpty(_selectedSoldierId) ||
            _simulationHost == null ||
            _simulationHost.MissionOutcome != (int)MissionOutcomeKind.InProgress)
        {
            return false;
        }

        if (!IsSoldierAlive(_selectedSoldierId))
        {
            ClearSelection();
            return false;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (_isDroneControlMode)
        {
            return TryHandleDroneRightClick(screenPosition, snapshot);
        }

        if (_isGrenadeTargetingMode && _ordnanceTargetKind == OrdnanceTargetKind.Smoke)
        {
            // Smoke targeting: right-click cancels without issuing a command (left-click throws).
            SetGrenadeTargetingMode(false);
            return true;
        }

        if (_isGrenadeTargetingMode)
        {
            return TryHandleGrenadeClick(screenPosition, snapshot);
        }

        var exclude = new Godot.Collections.Array<Rid>();
        bool occludedByObstacle = false;
        for (int pass = 0; pass < MaxClickRaycastPasses; pass++)
        {
            var hit = RaycastFromScreen(
                screenPosition,
                RightClickCollisionMask,
                allowCutawayBuildingInteriorEntry: !occludedByObstacle,
                additionalExclude: exclude);

            if (hit.Count == 0 ||
                !hit.TryGetValue("collider", out var colliderVariant) ||
                colliderVariant.AsGodotObject() is not CollisionObject3D collider)
            {
                return false;
            }

            if ((collider.CollisionLayer & InteractablesCollisionLayer) != 0 &&
                collider.HasMeta("bergen_cache") &&
                collider.GetMeta("bergen_cache").AsBool())
            {
                if (TryResolveBergenCacheRightClick(snapshot, _selectedSoldierId, out var bergenCommand))
                {
                    _simulationHost.EnqueueCommand(bergenCommand);
                    return true;
                }

                if (_simulationHost.CanExtract && !snapshot.HasBaseEntrance)
                {
                    _simulationHost.EnqueueCommand(PlayerCommandDto.Extract(_selectedSoldierId));
                    return true;
                }

                return false;
            }

            var hitPos = hit["position"].AsVector3();
            var destination = (collider.CollisionLayer & TerrainCollisionLayer) != 0
                ? ProjectOntoNavMesh(hitPos)
                : hitPos;

            bool hasBaseEntrance =
                (collider.CollisionLayer & InteractablesCollisionLayer) != 0 &&
                collider.HasMeta("base_entrance") &&
                collider.GetMeta("base_entrance").AsBool();
            bool hasLootNodeId = collider.HasMeta("loot_node_id");
            string lootNodeId = hasLootNodeId ? collider.GetMeta("loot_node_id").AsString() : null;
            string actorId = (collider.CollisionLayer & (SoldierCollisionLayer | PatrolCollisionLayer)) != 0
                ? ExtractActorId(collider)
                : null;

            var candidate = new RightClickHitCandidate(
                collider.CollisionLayer,
                hasBergenCache: false,
                hasLootNodeId: hasLootNodeId,
                lootNodeId: lootNodeId,
                actorId: actorId,
                groundPoint: new Vec3(destination.X, 0.0f, destination.Z),
                hasBaseEntrance: hasBaseEntrance);

            var outcome = ResolveRightClickStep(
                snapshot,
                _selectedSoldierId,
                candidate,
                allowObstacleFallthrough: true,
                ref occludedByObstacle,
                out var command);
            if (outcome == RightClickStepOutcome.IssueCommand)
            {
                _simulationHost.EnqueueCommand(command);
                return true;
            }

            if (outcome == RightClickStepOutcome.FallThrough)
            {
                exclude.Add(collider.GetRid());
                continue;
            }

            return false;
        }

        return false;
    }

    private Vector3 ProjectOntoNavMesh(Vector3 hitPos)
    {
        if (_navigationRegion == null)
        {
            return hitPos;
        }

        var mapRid = _navigationRegion.GetNavigationMap();
        if (!mapRid.IsValid || NavigationServer3D.MapGetIterationId(mapRid) == 0)
        {
            return hitPos;
        }

        var closest = NavigationServer3D.MapGetClosestPointToSegment(
            mapRid,
            new Vector3(hitPos.X, 20.0f, hitPos.Z),
            new Vector3(hitPos.X, -20.0f, hitPos.Z),
            false);
        return new Vector3(closest.X, hitPos.Y, closest.Z);
    }

    private static bool TryResolveLootNodeRightClick(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        string lootNodeId,
        out PlayerCommandDto command)
    {
        command = default;
        if (!string.IsNullOrEmpty(lootNodeId) && CanSoldierInteractWithNode(snapshot, selectedSoldierId, lootNodeId))
        {
            command = PlayerCommandDto.Interact(selectedSoldierId, lootNodeId);
            return true;
        }

        return false;
    }
}
