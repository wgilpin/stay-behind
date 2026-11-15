using Godot;
using StayBehind.Core;
using StayBehind.Sensors;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ActorPresenter : Node3D
{
    [Export]
    public PackedScene SoldierScene { get; set; }

    [Export]
    public PackedScene PatrolScene { get; set; }

    [Export]
    public PackedScene BergenStashScene { get; set; }

    [Export]
    public PackedScene DroneScene { get; set; }

    [Export]
    public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");

    private readonly Dictionary<string, Node3D> _soldierNodes = new();
    private readonly Dictionary<string, Node3D> _patrolNodes = new();
    private readonly Dictionary<string, Color> _actorBaseColors = new();
    private readonly Dictionary<string, Vector3> _previousPositions = new();
    private readonly Dictionary<string, bool> _actorMovingStates = new();
    private readonly Dictionary<string, float> _moveStateHoldTimers = new();
    private readonly Dictionary<string, string> _currentAnimStates = new();
    private readonly Dictionary<string, float> _actorMoveSpeedScales = new();
    private readonly Dictionary<string, float> _shotFireTimers = new();
    private readonly Dictionary<string, Vector3> _shotTargetPositions = new();
    private readonly Dictionary<string, StandardMaterial3D> _actorAccentMaterials = new();
    private readonly Dictionary<string, (MeshInstance3D MeshNode, int TorsoSurfaceIndex)> _patrolTorsoTargets = new();
    private readonly Dictionary<Mesh, (ArrayMesh SplitMesh, int TorsoSurfaceIndex)> _patrolSplitMeshCache = new();
    private readonly Dictionary<string, ShaderMaterial> _soldierHealthBarMaterials = new();
    private readonly List<ActiveTracer> _activeTracers = new();
    private readonly List<string> _expiredFireTimerKeys = new();
    private FogOfWarRenderer _fogOfWarRenderer;
    private Shader _healthBarShader;
    private StandardMaterial3D _patrolDownedTorsoMaterial;
    private Node3D _bergenStashNode;
    private Node3D _droneNode;
    private Node3D _campfireNode;
    private bool _hasLastCampfire;
    private Vec3 _lastCampfirePosition;
    private string _selectedSoldierId;
    private float _lastPresentedElapsedSeconds = -1.0f;

    public readonly struct TracerSegment
    {
        public Vector3 Start { get; }
        public Vector3 End { get; }
        public Vector3 Center { get; }
        public float Length { get; }

        public TracerSegment(Vector3 start, Vector3 end, Vector3 center, float length)
        {
            Start = start;
            End = end;
            Center = center;
            Length = length;
        }
    }

    private sealed class ActiveTracer
    {
        public MeshInstance3D Mesh;
        public Vector3 From;
        public Vector3 To;
        public float ElapsedSeconds;
        public float DurationSeconds;
    }

    public string SelectedSoldierId => _selectedSoldierId;
    public int ActiveTracerCount => _activeTracers.Count;

    private static readonly Color[] SquadColors =
    {
        new Color(0.24f, 0.56f, 0.34f),
        new Color(0.25f, 0.45f, 0.72f),
        new Color(0.72f, 0.55f, 0.24f),
        new Color(0.62f, 0.31f, 0.42f)
    };

    private static readonly Color PatrolColor = new(0.68f, 0.22f, 0.20f);
    private static readonly Color DownedColor = new(0.28f, 0.25f, 0.25f);
    public static readonly Color PatrolDownedTorsoColor = new(0.78f, 0.15f, 0.15f);
    private static readonly string[] PatrolTorsoBoneNames = { "Spine", "Chest", "UpperChest" };
    public const float TracerDurationSeconds = 0.18f;
    public const float MinTracerDurationSeconds = 0.06f;
    public const float TracerSpeedMetersPerSecond = 110.0f;
    public const float TracerRadius = 0.009f;
    public const float TracerMaxStreakLength = 1.6f;
    private const float ShotFireWindowSeconds = 0.35f;
    private const float MoveStateHoldSeconds = 0.15f;
    private const float MinMoveSpeedScale = 0.25f;
    private const float MaxMoveSpeedScale = 1.0f;
    private const float SprintSpeedMultiplier = 1.45f;
    private const float CrouchRigOffsetY = -0.34f;
    private const int SoldierMaxHp = 100;
    private const float HealthBarHeight = 2.24f;
    private static readonly Vector2 HealthBarSize = new(0.95f, 0.12f);
    private const string HealthBarShaderCode = @"
shader_type spatial;
render_mode unshaded, depth_test_disabled, cull_disabled;

uniform float fill_ratio : hint_range(0.0, 1.0) = 1.0;

void vertex() {
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
        INV_VIEW_MATRIX[0],
        INV_VIEW_MATRIX[1],
        INV_VIEW_MATRIX[2],
        MODEL_MATRIX[3]
    );
    MODELVIEW_NORMAL_MATRIX = mat3(MODELVIEW_MATRIX);
}

void fragment() {
    float bx = 0.025;
    float by = 0.16;
    if (UV.x < bx || UV.x > 1.0 - bx || UV.y < by || UV.y > 1.0 - by) {
        ALBEDO = vec3(0.03, 0.03, 0.03);
    } else {
        float inner_x = (UV.x - bx) / (1.0 - 2.0 * bx);
        ALBEDO = inner_x <= fill_ratio
            ? vec3(0.92, 0.18, 0.16)
            : vec3(0.12, 0.08, 0.08);
    }
}
";

    public override void _Ready()
    {
        _fogOfWarRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (dt <= 0.0f)
        {
            return;
        }

        for (int i = _activeTracers.Count - 1; i >= 0; i--)
        {
            var tracer = _activeTracers[i];
            tracer.ElapsedSeconds += dt;
            if (tracer.ElapsedSeconds >= tracer.DurationSeconds)
            {
                tracer.Mesh.QueueFree();
                _activeTracers.RemoveAt(i);
                continue;
            }

            float progress = tracer.DurationSeconds > 0.0f
                ? Mathf.Clamp(tracer.ElapsedSeconds / tracer.DurationSeconds, 0.0f, 1.0f)
                : 1.0f;
            var segment = ComputeTracerSegment(tracer.From, tracer.To, progress, TracerMaxStreakLength);
            tracer.Mesh.GlobalPosition = segment.Center;
        }

        if (_shotFireTimers.Count > 0)
        {
            _expiredFireTimerKeys.Clear();
            foreach (var kvp in _shotFireTimers)
            {
                float remaining = kvp.Value - dt;
                if (remaining <= 0.0f)
                {
                    _expiredFireTimerKeys.Add(kvp.Key);
                }
                else
                {
                    _shotFireTimers[kvp.Key] = remaining;
                }
            }

            for (int i = 0; i < _expiredFireTimerKeys.Count; i++)
            {
                _shotFireTimers.Remove(_expiredFireTimerKeys[i]);
            }
        }

        UpdateCampfireVisibility();
    }

    public void SetSelectedSoldier(string selectedSoldierId)
    {
        _selectedSoldierId = string.IsNullOrEmpty(selectedSoldierId) ? null : selectedSoldierId;
        UpdateSelectionRings();
    }

    public Node3D GetSoldierNode(string id)
    {
        return !string.IsNullOrEmpty(id) && _soldierNodes.TryGetValue(id, out var node)
            ? node
            : null;
    }

    public Node3D GetPatrolNode(string id)
    {
        return !string.IsNullOrEmpty(id) && _patrolNodes.TryGetValue(id, out var node)
            ? node
            : null;
    }

    public string GetActorAnimState(string actorId)
    {
        return !string.IsNullOrEmpty(actorId) && _currentAnimStates.TryGetValue(actorId, out var state)
            ? state
            : "";
    }

    public float GetActorMoveSpeedScale(string actorId)
    {
        return !string.IsNullOrEmpty(actorId) && _actorMoveSpeedScales.TryGetValue(actorId, out var scale)
            ? scale
            : 1.0f;
    }

    public Node3D GetBergenStashNode()
    {
        return _bergenStashNode;
    }

    public Node3D GetDroneNode()
    {
        return _droneNode;
    }

    public Node3D GetCampfireNode()
    {
        return _campfireNode;
    }

    private float SampleGroundY(float x, float z)
    {
        return SpatialSensorService.SampleTerrainHeight(GetWorld3D()?.DirectSpaceState, x, z);
    }

    public void Present(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        bool hasPriorSnapshot = _lastPresentedElapsedSeconds >= 0.0f;
        if (hasPriorSnapshot && snapshot.ElapsedSeconds < _lastPresentedElapsedSeconds - 1e-4f)
        {
            _previousPositions.Clear();
            _actorMovingStates.Clear();
            _moveStateHoldTimers.Clear();
            _currentAnimStates.Clear();
            _shotFireTimers.Clear();
            _shotTargetPositions.Clear();
            hasPriorSnapshot = false;
        }

        float snapshotDt = hasPriorSnapshot
            ? Mathf.Max(0.0f, snapshot.ElapsedSeconds - _lastPresentedElapsedSeconds)
            : 0.0f;
        bool isZeroTimePreview = hasPriorSnapshot && snapshotDt <= 1e-6f;
        _lastPresentedElapsedSeconds = snapshot.ElapsedSeconds;

        PresentCampfire(snapshot);
        PresentBergenStash(snapshot);
        PresentDrone(snapshot);

        var firedThisTick = new HashSet<string>();
        var pendingShotTracers = new List<SimEventDto>();
        if (events != null)
        {
            for (int i = 0; i < events.Length; i++)
            {
                var ev = events[i];
                if (ev.Kind == SimEventKind.ShotFired)
                {
                    firedThisTick.Add(ev.ActorId);
                    _shotFireTimers[ev.ActorId] = ShotFireWindowSeconds;
                    _shotTargetPositions[ev.ActorId] = new Vector3(ev.TargetPosition.X, 0.0f, ev.TargetPosition.Z);
                    pendingShotTracers.Add(ev);
                }
            }
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (!_soldierNodes.TryGetValue(soldier.Id, out var node))
            {
                node = SpawnActorNode(
                    SoldierScene,
                    soldier.Id,
                    SquadColors[i % SquadColors.Length],
                    initiallyVisible: true,
                    applySquadAccentOverride: true,
                    initialYaw: Mathf.Pi,
                    enableHealthBar: true);
                _soldierNodes[soldier.Id] = node;
            }

            var targetPos = new Vector3(
                soldier.Position.X,
                SampleGroundY(soldier.Position.X, soldier.Position.Z),
                soldier.Position.Z);
            bool hasMoveOrder = soldier.OrderKind == OrderKind.MoveTo ||
                                soldier.OrderKind == OrderKind.ReviveAlly ||
                                soldier.OrderKind == OrderKind.Extract ||
                                soldier.OrderKind == OrderKind.RetreatMapEdge ||
                                soldier.OrderKind == OrderKind.AttackTarget ||
                                (soldier.OrderKind == OrderKind.Interact && !soldier.IsSearching && !soldier.IsRigging);
            bool isMoving = UpdateLocomotionAndYaw(
                node,
                soldier.Id,
                targetPos,
                soldier.Hp > 0 && hasMoveOrder,
                soldier.Hp <= 0,
                isZeroTimePreview,
                snapshotDt);
            node.GlobalPosition = targetPos;

            Vector3? fireTarget = ResolveSoldierFireTarget(snapshot, soldier);
            Vector3? threatDir = ResolveNearestSpottedPatrolPos(snapshot, targetPos);

            string pilotSuffix = soldier.OrderKind == OrderKind.PilotDrone ? " [PILOT]" : "";
            string searchSuffix = soldier.IsRigging ? " [RIG]" : (soldier.IsSearching ? " [SEARCH]" : "");
            string stanceSuffix = soldier.Stance switch
            {
                SoldierStance.Prone => " [PRONE]",
                SoldierStance.Kneeling => " [KNEEL]",
                _ => "",
            };
            ApplyActorStateVisuals(
                node,
                soldier.Id,
                soldier.Hp,
                soldier.HpRatio,
                soldier.IsSprinting,
                soldier.WeaponCooldown,
                soldier.InCover,
                soldier.CoverNormal,
                pilotSuffix + searchSuffix + stanceSuffix,
                revivedCap: soldier.RevivedCap,
                disableColliderWhenDowned: false,
                stance: soldier.Stance,
                isMoving: isMoving,
                firedThisTick: firedThisTick.Contains(soldier.Id),
                fireTargetPosition: fireTarget,
                fallbackThreatPosition: threatDir,
                carryingBergen: soldier.CarryingBergen,
                showHealthBarWhenInjured: true,
                maxHp: SoldierMaxHp);
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Posture == PatrolPostureKind.EscapedOffMap)
            {
                _shotFireTimers.Remove(patrol.Id);
                if (_patrolNodes.TryGetValue(patrol.Id, out var escapedNode))
                {
                    escapedNode.Visible = false;
                    if (escapedNode.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D escapedShape)
                    {
                        escapedShape.Disabled = true;
                    }
                    if (escapedNode.GetNodeOrNull<CollisionShape3D>("PresenceArea/PresenceShape") is CollisionShape3D escapedPresence)
                    {
                        escapedPresence.Disabled = true;
                    }
                }
                continue;
            }

            float initialYaw = Mathf.Atan2(patrol.Facing.X, patrol.Facing.Z);
            if (!_patrolNodes.TryGetValue(patrol.Id, out var node))
            {
                node = SpawnActorNode(
                    PatrolScene,
                    patrol.Id,
                    PatrolColor,
                    initiallyVisible: false,
                    applySquadAccentOverride: false,
                    initialYaw: initialYaw,
                    preparePatrolDownedTorso: true);
                _patrolNodes[patrol.Id] = node;
            }

            var targetPos = new Vector3(
                patrol.Position.X,
                SampleGroundY(patrol.Position.X, patrol.Position.Z),
                patrol.Position.Z);
            bool patrolCanMove = patrol.Hp > 0 && patrol.HasMoveTarget;
            bool isMoving = UpdateLocomotionAndYaw(
                node,
                patrol.Id,
                targetPos,
                patrolCanMove,
                patrol.Hp <= 0,
                isZeroTimePreview,
                snapshotDt);
            node.GlobalPosition = targetPos;

            float patrolHpRatio = patrol.Hp > 0 ? Mathf.Clamp(patrol.Hp / 100.0f, MinMoveSpeedScale, MaxMoveSpeedScale) : 1.0f;
            bool patrolSprinting =
                patrol.Posture == PatrolPostureKind.Routing
                || patrol.Posture == PatrolPostureKind.FallingBack
                || patrol.Posture == PatrolPostureKind.RunningOffMap;
            bool isShocked = patrol.Hp > 0 && patrol.ShockRemainingSeconds > 0.0f;
            bool patrolFiredThisTick = !isShocked && firedThisTick.Contains(patrol.Id);
            bool patrolActivelyEngaging =
                !isShocked &&
                (patrol.Posture == PatrolPostureKind.Engaging ||
                 patrolFiredThisTick ||
                 (_shotFireTimers.TryGetValue(patrol.Id, out float pShotTimer) && pShotTimer > 0.0f));
            Vector3? fireTarget = patrolActivelyEngaging
                ? ResolvePatrolFireTarget(snapshot, patrol, targetPos)
                : (isShocked && patrol.HasKnownThreat
                    ? new Vector3(patrol.KnownThreatPosition.X, 0.0f, patrol.KnownThreatPosition.Z)
                    : null);

            ApplyActorStateVisuals(
                node,
                patrol.Id,
                patrol.Hp,
                patrolHpRatio,
                patrolSprinting,
                patrol.WeaponCooldown,
                patrol.CoverGrade != CoverGrade.None,
                patrol.CoverNormal,
                FormatPatrolStatusSuffix(patrol),
                revivedCap: 100,
                disableColliderWhenDowned: true,
                stance: patrol.Stance,
                isMoving: isMoving,
                firedThisTick: patrolFiredThisTick,
                fireTargetPosition: fireTarget,
                fallbackThreatPosition: fireTarget,
                explicitFacing: patrol.Facing,
                preferExplicitFacing: isShocked);
        }

        _fogOfWarRenderer ??= GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
        if (_fogOfWarRenderer != null)
        {
            _fogOfWarRenderer.Apply(snapshot, _patrolNodes);
        }
        else
        {
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                var patrol = snapshot.Patrol[i];
                if (_patrolNodes.TryGetValue(patrol.Id, out var node))
                {
                    bool isEscaped = patrol.Posture == PatrolPostureKind.EscapedOffMap;
                    node.Visible = !isEscaped && patrol.IsSpotted;
                    if (node.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D shape)
                    {
                        shape.Disabled = isEscaped || !patrol.IsSpotted || patrol.Hp <= 0;
                    }
                    if (node.GetNodeOrNull<CollisionShape3D>("PresenceArea/PresenceShape") is CollisionShape3D presenceShape)
                    {
                        presenceShape.Disabled = isEscaped || patrol.Hp <= 0;
                    }
                }
            }
        }

        UpdateCampfireVisibility();

        UpdateSelectionRings(snapshot);
        UpdateFocusReticles(snapshot);

        for (int i = 0; i < pendingShotTracers.Count; i++)
        {
            var ev = pendingShotTracers[i];
            SpawnShotTracer(ev.ActorId, ev.TargetId, ev.Position, ev.TargetPosition, ev.Hit);
        }
    }

    private Vector3? ResolveSoldierFireTarget(SimulationSnapshotDto snapshot, SoldierSnapshotDto soldier)
    {
        if (_shotTargetPositions.TryGetValue(soldier.Id, out var recordedTarget))
        {
            return recordedTarget;
        }

        if (!string.IsNullOrEmpty(soldier.AttackTargetId))
        {
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                var patrol = snapshot.Patrol[i];
                if (patrol.Id == soldier.AttackTargetId)
                {
                    return new Vector3(patrol.Position.X, 0.0f, patrol.Position.Z);
                }
            }
        }

        return ResolveNearestSpottedPatrolPos(snapshot, new Vector3(soldier.Position.X, 0.0f, soldier.Position.Z));
    }

    private static Vector3? ResolveNearestSpottedPatrolPos(SimulationSnapshotDto snapshot, Vector3 fromPos)
    {
        float bestDistSq = float.MaxValue;
        Vector3? bestPos = null;
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Hp <= 0 || patrol.Posture == PatrolPostureKind.EscapedOffMap || !patrol.IsSpotted)
            {
                continue;
            }

            float dx = patrol.Position.X - fromPos.X;
            float dz = patrol.Position.Z - fromPos.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestPos = new Vector3(patrol.Position.X, 0.0f, patrol.Position.Z);
            }
        }

        return bestPos;
    }

    public static string FormatPatrolStatusSuffix(PatrolMemberSnapshotDto patrol)
    {
        if (patrol.Posture == PatrolPostureKind.Routing)
        {
            return " [ROUTING]";
        }

        if (patrol.Posture == PatrolPostureKind.RunningOffMap)
        {
            return " [RUNNER!]";
        }

        if (patrol.Posture == PatrolPostureKind.FallingBack)
        {
            return " [FALLBACK]";
        }

        if (patrol.ShockRemainingSeconds > 0.0f)
        {
            return " [SHOCKED]";
        }

        if (patrol.Posture == PatrolPostureKind.Patrolling && patrol.Awareness > 0.05f && patrol.Awareness < 1.0f)
        {
            return $" [{Mathf.RoundToInt(patrol.Awareness * 100.0f)}%]";
        }

        return "";
    }

    private Vector3? ResolvePatrolFireTarget(SimulationSnapshotDto snapshot, PatrolMemberSnapshotDto patrol, Vector3 fromPos)
    {
        if (_shotTargetPositions.TryGetValue(patrol.Id, out var recordedTarget))
        {
            return recordedTarget;
        }

        if (patrol.HasKnownThreat)
        {
            return new Vector3(patrol.KnownThreatPosition.X, 0.0f, patrol.KnownThreatPosition.Z);
        }

        float bestDistSq = float.MaxValue;
        Vector3? bestPos = null;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Hp <= 0)
            {
                continue;
            }

            float dx = soldier.Position.X - fromPos.X;
            float dz = soldier.Position.Z - fromPos.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                bestPos = new Vector3(soldier.Position.X, 0.0f, soldier.Position.Z);
            }
        }

        return bestPos;
    }

    private void PresentDrone(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || !snapshot.HasDrone)
        {
            if (_droneNode != null)
            {
                _droneNode.Visible = false;
            }
            return;
        }

        if (_droneNode == null)
        {
            var scene = DroneScene ?? ResourceLoader.Load<PackedScene>("res://Scenes/Actors/DroneActor.tscn");
            _droneNode = scene != null ? scene.Instantiate<Node3D>() : new Node3D();
            _droneNode.Name = "DroneActor";
            AddChild(_droneNode);
        }

        var drone = snapshot.Drone;
        if (drone.FlightMode == DroneFlightMode.Grounded)
        {
            float droneGroundY = SampleGroundY(drone.Position.X, drone.Position.Z);
            _droneNode.GlobalPosition = new Vector3(drone.Position.X, droneGroundY + 0.8f, drone.Position.Z);
            _droneNode.Visible = false;
            if (_droneNode.GetNodeOrNull<Label3D>("Label3D") is Label3D groundedLabel)
            {
                groundedLabel.Text = "DRONE [GROUNDED]";
            }
            return;
        }

        _droneNode.GlobalPosition = new Vector3(drone.Position.X, SpatialSensorService.DroneAltitude, drone.Position.Z);
        _droneNode.Visible = true;

        if (_droneNode.GetNodeOrNull<Label3D>("Label3D") is Label3D droneLabel)
        {
            string modeLabel = drone.FlightMode == DroneFlightMode.Piloted ? "PILOTED" : "HOVER-LOCKED";
            int batteryPct = Mathf.RoundToInt(Mathf.Clamp(drone.Battery, 0.0f, 1.0f) * 100.0f);
            droneLabel.Text = $"DRONE [{modeLabel}] {batteryPct}%";
        }
    }

    public static bool ShouldCampfireBeVisible(bool hasCampfire, bool isFogVisible)
    {
        return hasCampfire && isFogVisible;
    }

    private void UpdateCampfireVisibility()
    {
        if (_campfireNode == null)
        {
            return;
        }

        if (!_hasLastCampfire)
        {
            _campfireNode.Visible = false;
            return;
        }

        _fogOfWarRenderer ??= GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
        bool isFogVisible = _fogOfWarRenderer == null || _fogOfWarRenderer.IsVisibleAt(_lastCampfirePosition.X, _lastCampfirePosition.Z);
        _campfireNode.Visible = ShouldCampfireBeVisible(_hasLastCampfire, isFogVisible);
    }

    private void PresentCampfire(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        _hasLastCampfire = snapshot.HasCampfire;
        if (!snapshot.HasCampfire)
        {
            if (_campfireNode != null)
            {
                _campfireNode.Visible = false;
            }
            return;
        }

        if (_campfireNode == null)
        {
            _campfireNode = BuildCampfireNode();
            AddChild(_campfireNode);
        }

        var firePos = snapshot.CampfirePosition;
        _lastCampfirePosition = firePos;
        _campfireNode.GlobalPosition = new Vector3(
            firePos.X,
            SampleGroundY(firePos.X, firePos.Z),
            firePos.Z);
        UpdateCampfireVisibility();
    }

    private static Node3D BuildCampfireNode()
    {
        var root = new Node3D { Name = "BivouacCampfire" };

        var stoneMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.36f, 0.35f, 0.33f),
            Roughness = 0.9f
        };
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.Tau / 8.0f;
            var stone = new MeshInstance3D
            {
                Name = $"RingStone_{i}",
                Mesh = new SphereMesh { Radius = 0.13f, Height = 0.16f },
                MaterialOverride = stoneMat,
                Position = new Vector3(Mathf.Cos(angle) * 0.42f, 0.06f, Mathf.Sin(angle) * 0.42f)
            };
            root.AddChild(stone);
        }

        var logMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.24f, 0.15f, 0.09f),
            Roughness = 0.92f
        };
        for (int i = 0; i < 3; i++)
        {
            var log = new MeshInstance3D
            {
                Name = $"FireLog_{i}",
                Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.07f, Height = 0.65f },
                MaterialOverride = logMat,
                Position = new Vector3(0.0f, 0.08f, 0.0f),
                Rotation = new Vector3(Mathf.DegToRad(82.0f), i * Mathf.DegToRad(60.0f), 0.0f)
            };
            root.AddChild(log);
        }

        var flameOuter = new MeshInstance3D
        {
            Name = "CampfireFlameOuter",
            Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.20f, Height = 0.46f },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = new Color(1.0f, 0.46f, 0.12f, 0.92f),
                EmissionEnabled = true,
                Emission = new Color(1.0f, 0.48f, 0.12f),
                EmissionEnergyMultiplier = 2.2f
            },
            Position = new Vector3(0.0f, 0.25f, 0.0f)
        };
        root.AddChild(flameOuter);

        var fireLight = new OmniLight3D
        {
            Name = "CampfireLight",
            Position = new Vector3(0.0f, 0.48f, 0.0f),
            LightColor = new Color(1.0f, 0.58f, 0.24f),
            LightEnergy = 2.6f,
            OmniRange = 9.0f,
            ShadowEnabled = false
        };
        root.AddChild(fireLight);

        return root;
    }

    private void PresentBergenStash(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        if (!snapshot.HasBergenCache)
        {
            if (_bergenStashNode != null)
            {
                _bergenStashNode.Visible = false;
            }
            return;
        }

        if (_bergenStashNode == null)
        {
            var scene = BergenStashScene ?? ResourceLoader.Load<PackedScene>("res://Scenes/Actors/BergenStashActor.tscn");
            _bergenStashNode = scene != null ? scene.Instantiate<Node3D>() : new Node3D();
            _bergenStashNode.Name = "BergenStashActor";
            AddChild(_bergenStashNode);

            if (_bergenStashNode.GetNodeOrNull<StaticBody3D>("InteractionBody") is StaticBody3D interactionBody)
            {
                interactionBody.SetMeta("bergen_cache", true);
            }
        }

        var cachePos = snapshot.BergenCachePosition;
        _bergenStashNode.GlobalPosition = new Vector3(
            cachePos.X,
            SampleGroundY(cachePos.X, cachePos.Z),
            cachePos.Z);
        _bergenStashNode.Visible = true;

        if (_bergenStashNode.GetNodeOrNull<Label3D>("Label3D") is Label3D stashLabel)
        {
            stashLabel.Text = FormatBergenStashText(snapshot);
        }
    }

    public static string FormatBergenStashText(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return "BERGENS [CACHED]";
        }

        if (snapshot.Outcome == MissionOutcomeKind.Victory)
        {
            return "BERGENS [EXTRACTED]";
        }

        if (snapshot.Outcome == MissionOutcomeKind.Retreated || snapshot.Outcome == MissionOutcomeKind.Scattered)
        {
            return "BERGENS [LOST]";
        }

        if (snapshot.CanExtract)
        {
            return "EXTRACT [E / RMB]";
        }

        int bundleCount = snapshot.CachedBergenLoot != null ? snapshot.CachedBergenLoot.Length : 0;
        return bundleCount > 0 ? $"BERGENS [CACHED: {bundleCount}]" : "BERGENS [CACHED]";
    }

    public static bool ShouldHighlightPatrolDownedTorso(int hp)
    {
        return hp <= 0;
    }

    public static bool IsPatrolTorsoBoneName(string boneName)
    {
        for (int i = 0; i < PatrolTorsoBoneNames.Length; i++)
        {
            if (string.Equals(PatrolTorsoBoneNames[i], boneName, System.StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private Node3D SpawnActorNode(
        PackedScene scene,
        string id,
        Color color,
        bool initiallyVisible,
        bool applySquadAccentOverride,
        float initialYaw,
        bool enableHealthBar = false,
        bool preparePatrolDownedTorso = false)
    {
        var node = scene != null
            ? scene.Instantiate<Node3D>()
            : new Node3D();

        node.Name = id;
        node.Visible = initiallyVisible;
        AddChild(node);

        _actorBaseColors[id] = color;
        _actorMoveSpeedScales[id] = 1.0f;

        if (node.GetNodeOrNull<StaticBody3D>("SelectionBody") is StaticBody3D selectionBody)
        {
            selectionBody.SetMeta("actor_id", id);
        }

        if (node.GetNodeOrNull<Label3D>("Label3D") is Label3D label)
        {
            label.Text = id;
        }

        if (enableHealthBar)
        {
            EnsureHealthBar(node, id);
        }

        if (node.GetNodeOrNull<Node3D>("CharacterRig") is Node3D rig)
        {
            rig.Position = Vector3.Zero;
            rig.Scale = Vector3.One;
            rig.Rotation = new Vector3(0.0f, initialYaw, 0.0f);

            if (applySquadAccentOverride && FindFirstMeshInstance(rig) is MeshInstance3D rigMesh)
            {
                var accentMat = new StandardMaterial3D
                {
                    AlbedoColor = color,
                    Roughness = 0.78f
                };
                int accentSurface = rigMesh.Mesh != null && rigMesh.Mesh.GetSurfaceCount() > 1 ? 1 : 0;
                rigMesh.SetSurfaceOverrideMaterial(accentSurface, accentMat);
                _actorAccentMaterials[id] = accentMat;
            }

            if (rig.GetNodeOrNull<AnimationTree>("AnimationTree") is AnimationTree animTree)
            {
                animTree.Active = true;
                animTree.Set("parameters/move/move_speed_scale/scale", 1.0f);
                animTree.Set("parameters/crawl/crawl_speed_scale/scale", 1.0f);
                var playback = animTree.Get("parameters/playback").As<AnimationNodeStateMachinePlayback>();
                playback?.Start("idle");
                animTree.Advance(0.0);
                _currentAnimStates[id] = "idle";
            }

            if (FindSkeleton3D(rig) is Skeleton3D skeleton)
            {
                BindBoneAttachment(rig, skeleton, "RifleAttachment", "RightHand");
                BindBoneAttachment(rig, skeleton, "BergenAttachment", "UpperChest");
            }

            if (preparePatrolDownedTorso)
            {
                PreparePatrolDownedTorsoTarget(id, rig);
            }
        }

        return node;
    }

    private void PreparePatrolDownedTorsoTarget(string id, Node3D rig)
    {
        if (FindSkeleton3D(rig) is not Skeleton3D skeleton ||
            FindFirstMeshInstance(rig) is not MeshInstance3D rigMesh ||
            rigMesh.Mesh is not ArrayMesh origMesh ||
            origMesh.GetSurfaceCount() == 0)
        {
            return;
        }

        if (!_patrolSplitMeshCache.TryGetValue(origMesh, out var cached))
        {
            if (!TryBuildPatrolTorsoSplitMesh(origMesh, skeleton, out var splitMesh, out int torsoSurfaceIndex))
            {
                return;
            }

            cached = (splitMesh, torsoSurfaceIndex);
            _patrolSplitMeshCache[origMesh] = cached;
        }

        rigMesh.Mesh = cached.SplitMesh;
        _patrolTorsoTargets[id] = (rigMesh, cached.TorsoSurfaceIndex);
    }

    private static bool TryBuildPatrolTorsoSplitMesh(
        ArrayMesh origMesh,
        Skeleton3D skeleton,
        out ArrayMesh splitMesh,
        out int torsoSurfaceIndex)
    {
        splitMesh = null;
        torsoSurfaceIndex = -1;

        var torsoBoneIndices = new HashSet<int>();
        for (int i = 0; i < PatrolTorsoBoneNames.Length; i++)
        {
            int boneIndex = skeleton.FindBone(PatrolTorsoBoneNames[i]);
            if (boneIndex >= 0)
            {
                torsoBoneIndices.Add(boneIndex);
            }
        }

        if (torsoBoneIndices.Count == 0)
        {
            return false;
        }

        var s0Arrays = origMesh.SurfaceGetArrays(0);
        var verts = s0Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var bones = s0Arrays[(int)Mesh.ArrayType.Bones].AsInt32Array();
        var weights = s0Arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
        var indices = s0Arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        if (verts == null || verts.Length == 0 || bones == null || weights == null || indices == null || indices.Length < 3)
        {
            return false;
        }

        int stride = bones.Length / verts.Length;
        if (stride <= 0 || bones.Length != verts.Length * stride || weights.Length != verts.Length * stride)
        {
            return false;
        }

        var isTorsoVertex = new bool[verts.Length];
        for (int v = 0; v < verts.Length; v++)
        {
            int bestBone = -1;
            float bestWeight = -1.0f;
            int offset = v * stride;
            for (int k = 0; k < stride; k++)
            {
                float w = weights[offset + k];
                if (w > bestWeight)
                {
                    bestWeight = w;
                    bestBone = bones[offset + k];
                }
            }

            isTorsoVertex[v] = torsoBoneIndices.Contains(bestBone);
        }

        var bodyIndices = new List<int>(indices.Length);
        var torsoIndices = new List<int>(indices.Length / 4);
        for (int t = 0; t + 2 < indices.Length; t += 3)
        {
            int a = indices[t];
            int b = indices[t + 1];
            int c = indices[t + 2];
            if (isTorsoVertex[a] && isTorsoVertex[b] && isTorsoVertex[c])
            {
                torsoIndices.Add(a);
                torsoIndices.Add(b);
                torsoIndices.Add(c);
            }
            else
            {
                bodyIndices.Add(a);
                bodyIndices.Add(b);
                bodyIndices.Add(c);
            }
        }

        if (torsoIndices.Count == 0 || bodyIndices.Count == 0)
        {
            return false;
        }

        var origFormat = origMesh.SurfaceGetFormat(0);
        var origUniformMat = origMesh.SurfaceGetMaterial(0);
        var mesh = new ArrayMesh();

        var bodyArrays = s0Arrays.Duplicate();
        bodyArrays[(int)Mesh.ArrayType.Index] = Variant.From(bodyIndices.ToArray());
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, bodyArrays, null, null, origFormat);
        mesh.SurfaceSetMaterial(0, origUniformMat);

        int origSurfaceCount = origMesh.GetSurfaceCount();
        for (int s = 1; s < origSurfaceCount; s++)
        {
            mesh.AddSurfaceFromArrays(
                Mesh.PrimitiveType.Triangles,
                origMesh.SurfaceGetArrays(s),
                null,
                null,
                origMesh.SurfaceGetFormat(s));
            mesh.SurfaceSetMaterial(s, origMesh.SurfaceGetMaterial(s));
        }

        var torsoArrays = s0Arrays.Duplicate();
        torsoArrays[(int)Mesh.ArrayType.Index] = Variant.From(torsoIndices.ToArray());
        torsoSurfaceIndex = origSurfaceCount;
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, torsoArrays, null, null, origFormat);
        mesh.SurfaceSetMaterial(torsoSurfaceIndex, origUniformMat);

        splitMesh = mesh;
        return true;
    }

    private static void BindBoneAttachment(Node3D rig, Skeleton3D skeleton, string attachmentName, string defaultBoneName)
    {
        if (rig.GetNodeOrNull<BoneAttachment3D>(attachmentName) is not BoneAttachment3D attachment)
        {
            return;
        }

        attachment.UseExternalSkeleton = true;
        attachment.ExternalSkeleton = attachment.GetPathTo(skeleton);
        if (string.IsNullOrEmpty(attachment.BoneName))
        {
            attachment.BoneName = defaultBoneName;
        }
    }

    private static Skeleton3D FindSkeleton3D(Node root)
    {
        if (root is Skeleton3D skeleton)
        {
            return skeleton;
        }

        foreach (var child in root.GetChildren())
        {
            if (FindSkeleton3D(child) is Skeleton3D found)
            {
                return found;
            }
        }

        return null;
    }

    private static MeshInstance3D FindFirstMeshInstance(Node root)
    {
        if (root is MeshInstance3D meshInstance)
        {
            return meshInstance;
        }

        foreach (var child in root.GetChildren())
        {
            if (FindFirstMeshInstance(child) is MeshInstance3D found)
            {
                return found;
            }
        }

        return null;
    }

    private bool UpdateLocomotionAndYaw(
        Node3D node,
        string id,
        Vector3 nextPos,
        bool canMove,
        bool isDowned,
        bool isZeroTimePreview,
        float snapshotDt)
    {
        if (!_previousPositions.TryGetValue(id, out var prevPos))
        {
            _previousPositions[id] = nextPos;
            _actorMovingStates[id] = false;
            _moveStateHoldTimers[id] = 0.0f;
            return false;
        }

        if (isDowned || !canMove)
        {
            _previousPositions[id] = nextPos;
            _actorMovingStates[id] = false;
            _moveStateHoldTimers[id] = 0.0f;
            return false;
        }

        float dx = nextPos.X - prevPos.X;
        float dz = nextPos.Z - prevPos.Z;
        float distSq = dx * dx + dz * dz;

        if (distSq > 1e-7f)
        {
            _previousPositions[id] = nextPos;
            _actorMovingStates[id] = true;
            _moveStateHoldTimers[id] = MoveStateHoldSeconds;

            if (node.GetNodeOrNull<Node3D>("CharacterRig") is Node3D rig)
            {
                float desiredYaw = Mathf.Atan2(dx, dz);
                float smoothedYaw = Mathf.LerpAngle(rig.Rotation.Y, desiredYaw, 0.35f);
                rig.Rotation = new Vector3(0.0f, smoothedYaw, 0.0f);
            }

            return true;
        }

        if (isZeroTimePreview)
        {
            return _actorMovingStates.TryGetValue(id, out bool previewMoving) && previewMoving;
        }

        _previousPositions[id] = nextPos;

        if (_actorMovingStates.TryGetValue(id, out bool wasMoving) && wasMoving)
        {
            float remainingHold = (_moveStateHoldTimers.TryGetValue(id, out float hold) ? hold : 0.0f) -
                                  (snapshotDt > 0.0f ? snapshotDt : MoveStateHoldSeconds);
            if (remainingHold > 0.0f)
            {
                _moveStateHoldTimers[id] = remainingHold;
                return true;
            }
        }

        _actorMovingStates[id] = false;
        _moveStateHoldTimers[id] = 0.0f;
        return false;
    }

    private static void OrientRigTowardDirection(Node3D rig, float dx, float dz, float blend = 0.45f)
    {
        if (dx * dx + dz * dz <= 1e-6f)
        {
            return;
        }

        float desiredYaw = Mathf.Atan2(dx, dz);
        float smoothedYaw = Mathf.LerpAngle(rig.Rotation.Y, desiredYaw, blend);
        rig.Rotation = new Vector3(0.0f, smoothedYaw, 0.0f);
    }

    public static float ComputeMoveSpeedScale(float hpRatio, bool isSprinting, SoldierStance stance)
    {
        float stanceMultiplier = stance switch
        {
            SoldierStance.Prone => Simulation.ProneMoveSpeedMultiplier,
            SoldierStance.Kneeling => Simulation.KneelingMoveSpeedMultiplier,
            _ => 1.0f,
        };
        float sprintMultiplier = isSprinting && stance == SoldierStance.Standing
            ? SprintSpeedMultiplier
            : 1.0f;
        return Mathf.Clamp(hpRatio, MinMoveSpeedScale, MaxMoveSpeedScale) *
               sprintMultiplier *
               stanceMultiplier;
    }

    public static string ResolveTargetAnimState(
        bool isDowned,
        bool isFiring,
        bool isMoving,
        bool inCover,
        SoldierStance stance)
    {
        if (isDowned)
        {
            return "downed";
        }
        if (stance == SoldierStance.Prone)
        {
            return isMoving ? "crawl" : "prone";
        }
        if (isFiring)
        {
            return "fire";
        }
        if (isMoving)
        {
            return "move";
        }
        if (inCover || stance == SoldierStance.Kneeling)
        {
            return "cover";
        }
        return "idle";
    }

    public static float ComputeRigOffsetY(SoldierStance stance, string animState)
    {
        if (stance == SoldierStance.Kneeling && animState != "cover" && animState != "downed")
        {
            return CrouchRigOffsetY;
        }
        return 0.0f;
    }

    private void ApplyActorStateVisuals(
        Node3D node,
        string id,
        int hp,
        float hpRatio,
        bool isSprinting,
        float weaponCooldown,
        bool inCover,
        Vec3 coverNormal,
        string statusSuffix = "",
        int revivedCap = 100,
        bool disableColliderWhenDowned = true,
        SoldierStance stance = SoldierStance.Standing,
        bool isMoving = false,
        bool firedThisTick = false,
        Vector3? fireTargetPosition = null,
        Vector3? fallbackThreatPosition = null,
        bool carryingBergen = false,
        bool showHealthBarWhenInjured = false,
        int maxHp = SoldierMaxHp,
        Vec3? explicitFacing = null,
        bool preferExplicitFacing = false)
    {
        bool isDowned = hp <= 0;
        var baseColor = _actorBaseColors.TryGetValue(id, out var color) ? color : Colors.White;

        float moveSpeedScale = ComputeMoveSpeedScale(hpRatio, isSprinting, stance);
        _actorMoveSpeedScales[id] = moveSpeedScale;

        bool hasShotTimer = _shotFireTimers.TryGetValue(id, out float shotTimer) && shotTimer > 0.0f;
        bool isFiring = !isDowned && !isMoving && (firedThisTick || hasShotTimer || weaponCooldown > 0.25f);
        string targetAnim = ResolveTargetAnimState(isDowned, isFiring, isMoving, inCover, stance);
        if (isDowned)
        {
            _shotFireTimers.Remove(id);
        }

        if (node.GetNodeOrNull<Node3D>("CharacterRig") is Node3D rig)
        {
            rig.Position = new Vector3(0.0f, ComputeRigOffsetY(stance, targetAnim), 0.0f);
            rig.Scale = Vector3.One;

            if ((targetAnim == "fire" || (targetAnim == "prone" && isFiring)) && fireTargetPosition.HasValue)
            {
                var tp = fireTargetPosition.Value;
                OrientRigTowardDirection(rig, tp.X - node.GlobalPosition.X, tp.Z - node.GlobalPosition.Z, 0.7f);
            }
            else if (preferExplicitFacing && !isDowned && !isMoving && explicitFacing.HasValue)
            {
                var ef = explicitFacing.Value;
                OrientRigTowardDirection(rig, ef.X, ef.Z, 0.65f);
            }
            else if (inCover && (coverNormal.X * coverNormal.X + coverNormal.Z * coverNormal.Z) > 1e-6f)
            {
                OrientRigTowardDirection(rig, coverNormal.X, coverNormal.Z, 0.45f);
            }
            else if (!isDowned && !isMoving && explicitFacing.HasValue)
            {
                var ef = explicitFacing.Value;
                OrientRigTowardDirection(rig, ef.X, ef.Z, 0.65f);
            }
            else if (targetAnim == "cover" && fallbackThreatPosition.HasValue)
            {
                var tp = fallbackThreatPosition.Value;
                OrientRigTowardDirection(rig, tp.X - node.GlobalPosition.X, tp.Z - node.GlobalPosition.Z, 0.35f);
            }

            rig.Rotation = new Vector3(0.0f, rig.Rotation.Y, 0.0f);

            if (_actorAccentMaterials.TryGetValue(id, out var accentMat))
            {
                accentMat.AlbedoColor = isDowned ? DownedColor : baseColor;
            }

            if (_patrolTorsoTargets.TryGetValue(id, out var torsoTarget))
            {
                if (ShouldHighlightPatrolDownedTorso(hp))
                {
                    _patrolDownedTorsoMaterial ??= new StandardMaterial3D
                    {
                        AlbedoColor = PatrolDownedTorsoColor,
                        Roughness = 0.72f
                    };
                    torsoTarget.MeshNode.SetSurfaceOverrideMaterial(torsoTarget.TorsoSurfaceIndex, _patrolDownedTorsoMaterial);
                }
                else
                {
                    torsoTarget.MeshNode.SetSurfaceOverrideMaterial(torsoTarget.TorsoSurfaceIndex, null);
                }
            }

            if (rig.GetNodeOrNull<BoneAttachment3D>("BergenAttachment") is BoneAttachment3D bergenAttachment)
            {
                bergenAttachment.Visible = carryingBergen;
            }

            if (rig.GetNodeOrNull<AnimationTree>("AnimationTree") is AnimationTree animTree)
            {
                if (!animTree.Active)
                {
                    animTree.Active = true;
                }

                animTree.Set("parameters/move/move_speed_scale/scale", moveSpeedScale);
                animTree.Set("parameters/crawl/crawl_speed_scale/scale", moveSpeedScale);

                if (!_currentAnimStates.TryGetValue(id, out var currentAnim) || currentAnim != targetAnim)
                {
                    var playback = animTree.Get("parameters/playback").As<AnimationNodeStateMachinePlayback>();
                    playback?.Travel(targetAnim);
                    if (firedThisTick && targetAnim == "fire")
                    {
                        animTree.Advance(0.1);
                    }
                    _currentAnimStates[id] = targetAnim;
                }
            }
        }

        if (node.GetNodeOrNull<Node3D>("CoverIndicator") is Node3D coverIndicator)
        {
            bool showCover = !isDowned && inCover;
            coverIndicator.Visible = showCover;
            if (showCover)
            {
                var dir = new Vector3(coverNormal.X, 0.0f, coverNormal.Z);
                if (dir.LengthSquared() > 1e-6f)
                {
                    dir = dir.Normalized();
                    coverIndicator.Position = new Vector3(dir.X * 0.48f, 0.55f, dir.Z * 0.48f);
                    coverIndicator.Rotation = new Vector3(0.0f, Mathf.Atan2(dir.X, dir.Z), 0.0f);
                }
                else
                {
                    coverIndicator.Position = new Vector3(0.0f, 0.55f, -0.48f);
                    coverIndicator.Rotation = Vector3.Zero;
                }
            }
        }

        if (node.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D shape)
        {
            shape.Disabled = disableColliderWhenDowned && isDowned;
        }

        if (node.GetNodeOrNull<CollisionShape3D>("PresenceArea/PresenceShape") is CollisionShape3D presenceShape)
        {
            presenceShape.Disabled = isDowned;
        }

        if (node.GetNodeOrNull<Label3D>("Label3D") is Label3D label)
        {
            if (isDowned)
            {
                label.Text = $"{id} [DOWN]";
            }
            else if (revivedCap < 100)
            {
                label.Text = $"{id} ({hp}/{revivedCap}){statusSuffix}";
            }
            else if (hp < 100)
            {
                label.Text = $"{id} ({hp}){statusSuffix}";
            }
            else
            {
                label.Text = $"{id}{statusSuffix}";
            }
        }

        if (node.GetNodeOrNull<MeshInstance3D>("HealthBar") is MeshInstance3D healthBar)
        {
            bool showBar = showHealthBarWhenInjured && ShouldShowHealthBar(hp, maxHp);
            healthBar.Visible = showBar;
            if (showBar)
            {
                float fillRatio = ComputeHealthBarFillRatio(hp, maxHp);
                if (_soldierHealthBarMaterials.TryGetValue(id, out var barMat))
                {
                    barMat.SetShaderParameter("fill_ratio", fillRatio);
                }
                else if (healthBar.MaterialOverride is ShaderMaterial overrideMat)
                {
                    overrideMat.SetShaderParameter("fill_ratio", fillRatio);
                }
            }
        }
    }

    public static bool ShouldShowHealthBar(int hp, int maxHp)
    {
        return maxHp > 0 && hp < maxHp;
    }

    public static float ComputeHealthBarFillRatio(int hp, int maxHp)
    {
        if (maxHp <= 0)
        {
            return 0.0f;
        }

        return Mathf.Clamp((float)hp / maxHp, 0.0f, 1.0f);
    }

    private void EnsureHealthBar(Node3D actorNode, string id)
    {
        if (actorNode.GetNodeOrNull<MeshInstance3D>("HealthBar") is MeshInstance3D existing)
        {
            if (existing.MaterialOverride is ShaderMaterial existingMat)
            {
                _soldierHealthBarMaterials[id] = existingMat;
            }
            return;
        }

        _healthBarShader ??= new Shader { Code = HealthBarShaderCode };
        var barMat = new ShaderMaterial
        {
            Shader = _healthBarShader,
            RenderPriority = 10
        };
        barMat.SetShaderParameter("fill_ratio", 1.0f);

        var healthBar = new MeshInstance3D
        {
            Name = "HealthBar",
            Position = new Vector3(0.0f, HealthBarHeight, 0.0f),
            Mesh = new QuadMesh { Size = HealthBarSize },
            MaterialOverride = barMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };

        actorNode.AddChild(healthBar);
        _soldierHealthBarMaterials[id] = barMat;
    }

    public static TracerSegment ComputeTracerSegment(Vector3 from, Vector3 to, float progress, float maxStreakLength)
    {
        Vector3 delta = to - from;
        float totalLength = delta.Length();
        if (totalLength <= 1e-5f)
        {
            return new TracerSegment(from, from, from, 0.0f);
        }

        Vector3 dir = delta / totalLength;
        float streakLength = Mathf.Min(totalLength, Mathf.Max(0.0f, maxStreakLength));
        float clampedProgress = Mathf.Clamp(progress, 0.0f, 1.0f);
        float travelSpan = totalLength - streakLength;
        float startDist = clampedProgress * travelSpan;
        float endDist = startDist + streakLength;

        Vector3 start = from + dir * startDist;
        Vector3 end = from + dir * endDist;
        Vector3 center = (start + end) * 0.5f;
        return new TracerSegment(start, end, center, streakLength);
    }

    public static float ComputeTracerDuration(float distance)
    {
        if (distance <= 0.0f)
        {
            return MinTracerDurationSeconds;
        }

        return Mathf.Clamp(distance / TracerSpeedMetersPerSecond, MinTracerDurationSeconds, TracerDurationSeconds);
    }

    private void SpawnShotTracer(string shooterId, string targetId, Vec3 shooterPos, Vec3 targetPos, bool hit)
    {
        Node3D shooterNode = GetSoldierNode(shooterId) ?? GetPatrolNode(shooterId);
        Vector3 from = shooterNode?.FindChild("MuzzlePoint", recursive: true, owned: false) is Node3D muzzle
            ? muzzle.GlobalPosition
            : new Vector3(shooterPos.X, SampleGroundY(shooterPos.X, shooterPos.Z) + 1.1f, shooterPos.Z);
        var to = new Vector3(targetPos.X, SampleGroundY(targetPos.X, targetPos.Z) + 1.1f, targetPos.Z);
        var delta = to - from;
        float length = delta.Length();
        if (length < 0.05f)
        {
            return;
        }

        var initialSegment = ComputeTracerSegment(from, to, 0.0f, TracerMaxStreakLength);
        float duration = ComputeTracerDuration(length);
        var dir = delta / length;
        var refUp = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
        var xAxis = dir.Cross(refUp).Normalized();
        var zAxis = xAxis.Cross(dir).Normalized();
        var orientation = new Basis(xAxis, dir, zAxis);

        var tracerMesh = new MeshInstance3D
        {
            Name = $"Tracer_{Time.GetTicksMsec()}_{_activeTracers.Count}",
            Mesh = new CylinderMesh
            {
                TopRadius = TracerRadius * 0.55f,
                BottomRadius = TracerRadius,
                Height = initialSegment.Length,
                RadialSegments = 6,
                Rings = 1
            },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = hit ? new Color(1.0f, 0.9f, 0.25f) : new Color(0.95f, 0.52f, 0.22f)
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        tracerMesh.SetMeta("shooter_id", shooterId);
        tracerMesh.SetMeta("target_id", targetId);

        AddChild(tracerMesh);
        tracerMesh.GlobalTransform = new Transform3D(orientation, initialSegment.Center);

        _activeTracers.Add(new ActiveTracer
        {
            Mesh = tracerMesh,
            From = from,
            To = to,
            ElapsedSeconds = 0.0f,
            DurationSeconds = duration
        });
    }

    private void UpdateSelectionRings(SimulationSnapshotDto snapshot = null)
    {
        foreach (var (id, node) in _soldierNodes)
        {
            if (node.GetNodeOrNull<Node3D>("SelectionRing") is Node3D ring)
            {
                bool isAlive = true;
                if (snapshot != null)
                {
                    for (int i = 0; i < snapshot.Soldiers.Length; i++)
                    {
                        if (snapshot.Soldiers[i].Id == id)
                        {
                            isAlive = snapshot.Soldiers[i].Hp > 0;
                            break;
                        }
                    }
                }

                ring.Visible = isAlive && id == _selectedSoldierId;
            }
        }
    }

    private void UpdateFocusReticles(SimulationSnapshotDto snapshot)
    {
        var focusedTargets = new HashSet<string>();
        if (snapshot != null)
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                var soldier = snapshot.Soldiers[i];
                if (soldier.Hp > 0 &&
                    soldier.OrderKind == OrderKind.AttackTarget &&
                    !string.IsNullOrEmpty(soldier.AttackTargetId))
                {
                    focusedTargets.Add(soldier.AttackTargetId);
                }
            }
        }

        foreach (var (patrolId, node) in _patrolNodes)
        {
            if (node.GetNodeOrNull<Node3D>("FocusReticle") is not Node3D reticle)
            {
                continue;
            }

            bool isVisibleTarget = false;
            if (snapshot != null && focusedTargets.Contains(patrolId))
            {
                for (int i = 0; i < snapshot.Patrol.Length; i++)
                {
                    var patrol = snapshot.Patrol[i];
                    if (patrol.Id == patrolId)
                    {
                        isVisibleTarget = patrol.Hp > 0 && patrol.Posture != PatrolPostureKind.EscapedOffMap && patrol.IsSpotted;
                        break;
                    }
                }
            }

            reticle.Visible = isVisibleTarget;
        }
    }
}
