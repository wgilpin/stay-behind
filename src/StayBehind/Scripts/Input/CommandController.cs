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

        if (@event.IsActionPressed("cache_bergens", allowEcho: false) ||
            (@event is InputEventKey cacheKey &&
             cacheKey.Pressed &&
             !cacheKey.Echo &&
             (cacheKey.Keycode == Key.B || cacheKey.PhysicalKeycode == Key.B)))
        {
            if (HandleCacheBergens())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (@event.IsActionPressed("toggle_sprint", allowEcho: false) ||
            (@event is InputEventKey shiftKey &&
             shiftKey.Pressed &&
             !shiftKey.Echo &&
             (shiftKey.Keycode == Key.Shift || shiftKey.PhysicalKeycode == Key.Shift)))
        {
            if (HandleToggleSprint())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (@event.IsActionPressed("extract_squad", allowEcho: false) ||
            (@event is InputEventKey extractKey &&
             extractKey.Pressed &&
             !extractKey.Echo &&
             (extractKey.Keycode == Key.E || extractKey.PhysicalKeycode == Key.E)))
        {
            if (HandleExtractSquad())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (IsUnmodifiedActionOrKey(@event, "retreat_squad", Key.R))
        {
            if (HandleRetreatSquad())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (@event.IsActionPressed("toggle_drone_control", allowEcho: false) ||
            (@event is InputEventKey droneKey &&
             droneKey.Pressed &&
             !droneKey.Echo &&
             (droneKey.Keycode == Key.Q || droneKey.PhysicalKeycode == Key.Q)))
        {
            if (HandleToggleDroneControl())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (@event.IsActionPressed("ground_drone", allowEcho: false) ||
            (@event is InputEventKey groundDroneKey &&
             groundDroneKey.Pressed &&
             !groundDroneKey.Echo &&
             (groundDroneKey.Keycode == Key.G || groundDroneKey.PhysicalKeycode == Key.G)))
        {
            if (HandleRetrieveBergens() || HandleGroundDrone())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (@event.IsActionPressed("cycle_weather", allowEcho: false) ||
            (@event is InputEventKey weatherKey &&
             weatherKey.Pressed &&
             !weatherKey.Echo &&
             (weatherKey.Keycode == Key.V || weatherKey.PhysicalKeycode == Key.V)))
        {
            if (HandleCycleWeather())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (IsUnmodifiedActionOrKey(@event, "toggle_stance", Key.C))
        {
            if (HandleToggleStance())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (IsUnmodifiedActionOrKey(@event, "toggle_prone", Key.X))
        {
            if (HandleToggleProne())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (IsUnmodifiedActionOrKey(@event, "set_roe_hold", Key.Key1))
        {
            if (HandleSetSquadRoe(SquadRoe.WeaponsHold))
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (IsUnmodifiedActionOrKey(@event, "set_roe_tight", Key.Key2))
        {
            if (HandleSetSquadRoe(SquadRoe.WeaponsTight))
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (IsUnmodifiedActionOrKey(@event, "set_roe_free", Key.Key3))
        {
            if (HandleSetSquadRoe(SquadRoe.WeaponsFree))
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (IsUnmodifiedActionOrKey(@event, "cycle_patrol_goal", Key.P))
        {
            if (HandleCyclePatrolGoal())
            {
                GetViewport()?.SetInputAsHandled();
                return;
            }
        }

        if (@event is InputEventMouseButton mouseEvent && mouseEvent.Pressed)
        {
            if (mouseEvent.ButtonIndex == MouseButton.Left)
            {
                HandleLeftClickAt(mouseEvent.Position);
                GetViewport()?.SetInputAsHandled();
            }
            else if (mouseEvent.ButtonIndex == MouseButton.Right)
            {
                if (HandleRightClickAt(mouseEvent.Position))
                {
                    GetViewport()?.SetInputAsHandled();
                }
            }
        }
    }

    public void SelectSoldier(string actorId)
    {
        var nextSelected = string.IsNullOrEmpty(actorId) ? null : actorId;
        if (_selectedSoldierId != nextSelected && _isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        _selectedSoldierId = nextSelected;
        _actorPresenter?.SetSelectedSoldier(_selectedSoldierId);
        EmitSignal(SignalName.SelectionChanged, _selectedSoldierId ?? "");
    }

    public void ClearSelection()
    {
        if (_isDroneControlMode)
        {
            SetDroneControlMode(false);
        }

        _selectedSoldierId = null;
        _actorPresenter?.SetSelectedSoldier(null);
        EmitSignal(SignalName.SelectionChanged, "");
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

    public bool HandleCacheBergens()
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

        if (_simulationHost.HasBergenCache)
        {
            return false;
        }

        _simulationHost.EnqueueCommand(PlayerCommandDto.CacheBergens(_selectedSoldierId));
        return true;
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

    public static bool CanTriggerRetreatSquad(bool allowOpenExtraction, int missionOutcome)
    {
        return allowOpenExtraction && missionOutcome == (int)MissionOutcomeKind.InProgress;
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

    public readonly struct LeftClickHitCandidate
    {
        public LeftClickHitCandidate(uint collisionLayer, string actorId)
        {
            CollisionLayer = collisionLayer;
            ActorId = actorId;
        }

        public uint CollisionLayer { get; }
        public string ActorId { get; }
    }

    public bool HandleLeftClickAt(Vector2 screenPosition)
    {
        var exclude = new Godot.Collections.Array<Rid>();
        for (int pass = 0; pass < MaxClickRaycastPasses; pass++)
        {
            var hit = RaycastFromScreen(
                screenPosition,
                LeftClickCollisionMask,
                additionalExclude: exclude);

            if (hit.Count == 0 ||
                !hit.TryGetValue("collider", out var colliderVariant) ||
                colliderVariant.AsGodotObject() is not CollisionObject3D collider)
            {
                break;
            }

            if ((collider.CollisionLayer & SoldierCollisionLayer) != 0)
            {
                string actorId = ExtractActorId(collider);
                if (!string.IsNullOrEmpty(actorId) && IsSoldierAlive(actorId))
                {
                    SelectSoldier(actorId);
                    return true;
                }

                exclude.Add(collider.GetRid());
                continue;
            }

            break;
        }

        ClearSelection();
        return false;
    }

    public enum RightClickStepOutcome
    {
        Reject = 0,
        IssueCommand = 1,
        FallThrough = 2
    }

    public readonly struct RightClickHitCandidate
    {
        public RightClickHitCandidate(
            uint collisionLayer,
            bool hasBergenCache,
            bool hasLootNodeId,
            string lootNodeId,
            string actorId,
            Vec3 groundPoint)
            : this(collisionLayer, hasBergenCache, hasLootNodeId, lootNodeId, actorId, groundPoint, hasBaseEntrance: false)
        {
        }

        public RightClickHitCandidate(
            uint collisionLayer,
            bool hasBergenCache,
            bool hasLootNodeId,
            string lootNodeId,
            string actorId,
            Vec3 groundPoint,
            bool hasBaseEntrance)
        {
            CollisionLayer = collisionLayer;
            HasBergenCache = hasBergenCache;
            HasLootNodeId = hasLootNodeId;
            LootNodeId = lootNodeId;
            ActorId = actorId;
            GroundPoint = groundPoint;
            HasBaseEntrance = hasBaseEntrance;
        }

        public uint CollisionLayer { get; }
        public bool HasBergenCache { get; }
        public bool HasLootNodeId { get; }
        public string LootNodeId { get; }
        public string ActorId { get; }
        public Vec3 GroundPoint { get; }
        public bool HasBaseEntrance { get; }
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
            if (!snapshot.HasDrone ||
                snapshot.Drone.OperatorId != _selectedSoldierId ||
                snapshot.Drone.Battery <= 0.0f)
            {
                SetDroneControlMode(false);
                return false;
            }

            var droneHit = RaycastFromScreen(
                screenPosition,
                TerrainCollisionLayer | ObstacleCollisionLayer);
            if (droneHit.Count == 0)
            {
                return false;
            }

            var targetPos = droneHit["position"].AsVector3();
            _simulationHost.EnqueueCommand(
                PlayerCommandDto.PilotDrone(
                    _selectedSoldierId,
                    new Vec3(targetPos.X, 0.0f, targetPos.Z)));
            return true;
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

    private Godot.Collections.Dictionary RaycastFromScreen(
        Vector2 screenPosition,
        uint collisionMask,
        bool allowCutawayBuildingInteriorEntry = false,
        Godot.Collections.Array<Rid> additionalExclude = null)
    {
        var camera = GetViewport()?.GetCamera3D();
        if (camera == null)
        {
            return new Godot.Collections.Dictionary();
        }

        var world3d = camera.GetWorld3D();
        if (world3d == null)
        {
            return new Godot.Collections.Dictionary();
        }

        var rayOrigin = camera.ProjectRayOrigin(screenPosition);
        var rayEnd = rayOrigin + camera.ProjectRayNormal(screenPosition) * RayLength;
        var exclude = additionalExclude != null
            ? new Godot.Collections.Array<Rid>(additionalExclude)
            : new Godot.Collections.Array<Rid>();

        for (int attempt = 0; attempt < 4; attempt++)
        {
            var query = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, collisionMask);
            if (exclude.Count > 0)
            {
                query.Exclude = exclude;
            }

            var hit = world3d.DirectSpaceState.IntersectRay(query);
            if (hit.Count > 0 &&
                hit.TryGetValue("collider", out var colliderVariant) &&
                colliderVariant.AsGodotObject() is CollisionObject3D collider)
            {
                if (collider.HasMeta("cutaway_active") && collider.GetMeta("cutaway_active").AsBool())
                {
                    exclude.Add(collider.GetRid());
                    continue;
                }

                if (allowCutawayBuildingInteriorEntry &&
                    collider.HasMeta("cutaway_building") &&
                    collider.GetMeta("cutaway_building").AsBool())
                {
                    var buildingRoot = collider.GetParent();
                    var probeExclude = new Godot.Collections.Array<Rid>(exclude) { collider.GetRid() };
                    var probeQuery = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, collisionMask);
                    probeQuery.Exclude = probeExclude;
                    var behindHit = world3d.DirectSpaceState.IntersectRay(probeQuery);
                    if (behindHit.Count > 0 &&
                        behindHit.TryGetValue("collider", out var behindVariant) &&
                        behindVariant.AsGodotObject() is CollisionObject3D behindCollider &&
                        buildingRoot != null &&
                        behindCollider.GetParent() == buildingRoot &&
                        (behindCollider.CollisionLayer & TerrainCollisionLayer) != 0)
                    {
                        return behindHit;
                    }
                }
            }

            return hit;
        }

        return new Godot.Collections.Dictionary();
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

    private static bool IsLivingSoldier(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot == null || string.IsNullOrEmpty(actorId) || snapshot.Soldiers == null)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hp > 0;
            }
        }

        return false;
    }

    private bool IsSoldierAlive(string actorId)
    {
        return _simulationHost != null && IsLivingSoldier(_simulationHost.CurrentSnapshot, actorId);
    }

    private static bool IsSoldierDowned(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot == null || string.IsNullOrEmpty(actorId) || snapshot.Soldiers == null)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hp <= 0;
            }
        }

        return false;
    }

    private static bool IsSpottedLivingPatrol(SimulationSnapshotDto snapshot, string patrolId)
    {
        if (snapshot == null || string.IsNullOrEmpty(patrolId) || snapshot.Patrol == null)
        {
            return false;
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Id == patrolId)
            {
                return patrol.Hp > 0 && patrol.IsSpotted;
            }
        }

        return false;
    }

    private static string ExtractActorId(Node collider)
    {
        if (collider.HasMeta("actor_id"))
        {
            return collider.GetMeta("actor_id").AsString();
        }

        return collider.GetParent()?.Name.ToString();
    }

    public static bool TryResolveLeftClickSelection(
        SimulationSnapshotDto snapshot,
        LeftClickHitCandidate[] hitsAlongRay,
        out string selectedActorId)
    {
        selectedActorId = null;
        if (snapshot == null || hitsAlongRay == null)
        {
            return false;
        }

        for (int i = 0; i < hitsAlongRay.Length; i++)
        {
            var hit = hitsAlongRay[i];
            if ((hit.CollisionLayer & ObstacleCollisionLayer) != 0)
            {
                continue;
            }

            if ((hit.CollisionLayer & SoldierCollisionLayer) != 0)
            {
                if (!string.IsNullOrEmpty(hit.ActorId) && IsLivingSoldier(snapshot, hit.ActorId))
                {
                    selectedActorId = hit.ActorId;
                    return true;
                }

                continue;
            }

            if ((hit.CollisionLayer & TerrainCollisionLayer) != 0)
            {
                return false;
            }
        }

        return false;
    }

    public static RightClickStepOutcome ResolveRightClickHit(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        RightClickHitCandidate hit,
        out PlayerCommandDto command)
    {
        bool occludedByObstacle = false;
        return ResolveRightClickStep(
            snapshot,
            selectedSoldierId,
            hit,
            allowObstacleFallthrough: false,
            ref occludedByObstacle,
            out command);
    }

    private static RightClickStepOutcome ResolveRightClickStep(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        RightClickHitCandidate hit,
        bool allowObstacleFallthrough,
        ref bool occludedByObstacle,
        out PlayerCommandDto command)
    {
        command = default;
        if (snapshot == null || string.IsNullOrEmpty(selectedSoldierId))
        {
            return RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & InteractablesCollisionLayer) != 0)
        {
            if (hit.HasBaseEntrance)
            {
                return TryResolveBaseEntranceRightClick(snapshot, selectedSoldierId, out command)
                    ? RightClickStepOutcome.IssueCommand
                    : RightClickStepOutcome.Reject;
            }

            if (hit.HasBergenCache)
            {
                if (snapshot.HasBaseEntrance)
                {
                    return TryResolveBergenCacheRightClick(snapshot, selectedSoldierId, out command)
                        ? RightClickStepOutcome.IssueCommand
                        : RightClickStepOutcome.Reject;
                }

                if (snapshot.CanExtract)
                {
                    command = PlayerCommandDto.Extract(selectedSoldierId);
                    return RightClickStepOutcome.IssueCommand;
                }

                return RightClickStepOutcome.Reject;
            }

            if (hit.HasLootNodeId)
            {
                if (!string.IsNullOrEmpty(hit.LootNodeId) &&
                    CanInteractWithLootNode(snapshot, hit.LootNodeId))
                {
                    command = PlayerCommandDto.Interact(selectedSoldierId, hit.LootNodeId);
                    return RightClickStepOutcome.IssueCommand;
                }

                return RightClickStepOutcome.FallThrough;
            }

            return occludedByObstacle
                ? RightClickStepOutcome.FallThrough
                : RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & SoldierCollisionLayer) != 0)
        {
            if (!string.IsNullOrEmpty(hit.ActorId) &&
                hit.ActorId != selectedSoldierId &&
                IsSoldierDowned(snapshot, hit.ActorId) &&
                snapshot.FirstAidKits > 0)
            {
                command = PlayerCommandDto.Revive(selectedSoldierId, hit.ActorId);
                return RightClickStepOutcome.IssueCommand;
            }

            return occludedByObstacle
                ? RightClickStepOutcome.FallThrough
                : RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & PatrolCollisionLayer) != 0)
        {
            if (!string.IsNullOrEmpty(hit.ActorId) &&
                IsSpottedLivingPatrol(snapshot, hit.ActorId))
            {
                command = PlayerCommandDto.Attack(selectedSoldierId, hit.ActorId);
                return RightClickStepOutcome.IssueCommand;
            }

            return occludedByObstacle
                ? RightClickStepOutcome.FallThrough
                : RightClickStepOutcome.Reject;
        }

        if ((hit.CollisionLayer & ObstacleCollisionLayer) != 0)
        {
            if (!allowObstacleFallthrough)
            {
                return RightClickStepOutcome.Reject;
            }

            occludedByObstacle = true;
            return RightClickStepOutcome.FallThrough;
        }

        if (occludedByObstacle || (hit.CollisionLayer & TerrainCollisionLayer) == 0)
        {
            return RightClickStepOutcome.Reject;
        }

        command = PlayerCommandDto.Move(
            selectedSoldierId,
            new Vec3(hit.GroundPoint.X, 0.0f, hit.GroundPoint.Z));
        return RightClickStepOutcome.IssueCommand;
    }

    public static bool TryResolveRightClickCommand(
        SimulationSnapshotDto snapshot,
        string selectedSoldierId,
        RightClickHitCandidate[] hitsAlongRay,
        out PlayerCommandDto command)
    {
        command = default;
        if (hitsAlongRay == null || string.IsNullOrEmpty(selectedSoldierId))
        {
            return false;
        }

        bool occludedByObstacle = false;
        for (int i = 0; i < hitsAlongRay.Length; i++)
        {
            var outcome = ResolveRightClickStep(
                snapshot,
                selectedSoldierId,
                hitsAlongRay[i],
                allowObstacleFallthrough: true,
                ref occludedByObstacle,
                out command);
            if (outcome == RightClickStepOutcome.IssueCommand)
            {
                return true;
            }

            if (outcome == RightClickStepOutcome.Reject)
            {
                return false;
            }
        }

        return false;
    }

    public static bool CanInteractWithLootNode(SimulationSnapshotDto snapshot, string lootNodeId)
    {
        if (snapshot == null || string.IsNullOrEmpty(lootNodeId))
        {
            return false;
        }

        var nodes = snapshot.LootNodes;
        if (nodes == null)
        {
            return false;
        }

        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i].Id == lootNodeId)
            {
                if (nodes[i].Kind == LootNodeKind.CommsRelay)
                {
                    return snapshot.CanRigRelay;
                }

                return nodes[i].Contents != null && nodes[i].Contents.Length > 0;
            }
        }

        return false;
    }
}
