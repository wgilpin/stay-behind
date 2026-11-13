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
    private readonly Dictionary<string, string> _currentAnimStates = new();
    private readonly Dictionary<string, StandardMaterial3D> _actorAccentMaterials = new();
    private readonly List<ActiveTracer> _activeTracers = new();
    private FogOfWarRenderer _fogOfWarRenderer;
    private Node3D _bergenStashNode;
    private Node3D _droneNode;
    private string _selectedSoldierId;

    private sealed class ActiveTracer
    {
        public MeshInstance3D Mesh;
        public float RemainingSeconds;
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
    private const float TracerDurationSeconds = 0.18f;

    public override void _Ready()
    {
        _fogOfWarRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (dt <= 0.0f || _activeTracers.Count == 0)
        {
            return;
        }

        for (int i = _activeTracers.Count - 1; i >= 0; i--)
        {
            var tracer = _activeTracers[i];
            tracer.RemainingSeconds -= dt;
            if (tracer.RemainingSeconds <= 0.0f)
            {
                tracer.Mesh.QueueFree();
                _activeTracers.RemoveAt(i);
            }
        }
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

    public Node3D GetBergenStashNode()
    {
        return _bergenStashNode;
    }

    public Node3D GetDroneNode()
    {
        return _droneNode;
    }

    private float SampleGroundY(float x, float z)
    {
        return SpatialSensorService.SampleTerrainHeight(GetWorld3D()?.DirectSpaceState, x, z);
    }

    public void Present(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        PresentBergenStash(snapshot);
        PresentDrone(snapshot);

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
                    initialYaw: Mathf.Pi);
                _soldierNodes[soldier.Id] = node;
            }

            var targetPos = new Vector3(
                soldier.Position.X,
                SampleGroundY(soldier.Position.X, soldier.Position.Z),
                soldier.Position.Z);
            bool isMoving = UpdateLocomotionAndYaw(node, soldier.Id, targetPos, soldier.Hp > 0 && soldier.OrderKind != OrderKind.Hold, soldier.Hp <= 0);
            node.GlobalPosition = targetPos;

            string pilotSuffix = soldier.OrderKind == OrderKind.PilotDrone ? " [PILOT]" : "";
            string stanceSuffix = soldier.Stance == SoldierStance.Kneeling ? " [KNEEL]" : "";
            ApplyActorStateVisuals(
                node,
                soldier.Id,
                soldier.Hp,
                soldier.InCover,
                soldier.CoverNormal,
                pilotSuffix + stanceSuffix,
                revivedCap: soldier.RevivedCap,
                disableColliderWhenDowned: false,
                stance: soldier.Stance,
                isMoving: isMoving);
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (!_patrolNodes.TryGetValue(patrol.Id, out var node))
            {
                node = SpawnActorNode(
                    PatrolScene,
                    patrol.Id,
                    PatrolColor,
                    initiallyVisible: false,
                    applySquadAccentOverride: false,
                    initialYaw: 0.0f);
                _patrolNodes[patrol.Id] = node;
            }

            var targetPos = new Vector3(
                patrol.Position.X,
                SampleGroundY(patrol.Position.X, patrol.Position.Z),
                patrol.Position.Z);
            bool isMoving = UpdateLocomotionAndYaw(node, patrol.Id, targetPos, patrol.Hp > 0, patrol.Hp <= 0);
            node.GlobalPosition = targetPos;

            ApplyActorStateVisuals(
                node,
                patrol.Id,
                patrol.Hp,
                patrol.CoverGrade != CoverGrade.None,
                patrol.CoverNormal,
                patrol.Posture == PatrolPostureKind.Routing ? " [ROUTING]" : "",
                revivedCap: 100,
                disableColliderWhenDowned: true,
                isMoving: isMoving);
        }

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
                    node.Visible = patrol.IsSpotted;
                }
            }
        }

        if (events != null)
        {
            for (int i = 0; i < events.Length; i++)
            {
                var ev = events[i];
                if (ev.Kind == SimEventKind.ShotFired)
                {
                    SpawnShotTracer(ev.ActorId, ev.TargetId, ev.Position, ev.TargetPosition, ev.Hit);
                }
            }
        }

        UpdateSelectionRings(snapshot);
        UpdateFocusReticles(snapshot);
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
            if (snapshot.Outcome == MissionOutcomeKind.Victory)
            {
                stashLabel.Text = "BERGENS [EXTRACTED]";
            }
            else if (snapshot.IsPatrolRouted)
            {
                stashLabel.Text = "EXTRACT [E / RMB]";
            }
            else
            {
                stashLabel.Text = "BERGENS [CACHED]";
            }
        }
    }

    private Node3D SpawnActorNode(
        PackedScene scene,
        string id,
        Color color,
        bool initiallyVisible,
        bool applySquadAccentOverride,
        float initialYaw)
    {
        var node = scene != null
            ? scene.Instantiate<Node3D>()
            : new Node3D();

        node.Name = id;
        node.Visible = initiallyVisible;
        AddChild(node);

        _actorBaseColors[id] = color;

        if (node.GetNodeOrNull<StaticBody3D>("SelectionBody") is StaticBody3D selectionBody)
        {
            selectionBody.SetMeta("actor_id", id);
        }

        if (node.GetNodeOrNull<Label3D>("Label3D") is Label3D label)
        {
            label.Text = id;
        }

        if (node.GetNodeOrNull<Node3D>("CharacterRig") is Node3D rig)
        {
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
                var playback = animTree.Get("parameters/playback").As<AnimationNodeStateMachinePlayback>();
                playback?.Start("idle");
                animTree.Advance(0.0);
                _currentAnimStates[id] = "idle";
            }
        }

        return node;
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

    private bool UpdateLocomotionAndYaw(Node3D node, string id, Vector3 nextPos, bool canMove, bool isDowned)
    {
        if (!_previousPositions.TryGetValue(id, out var prevPos))
        {
            _previousPositions[id] = nextPos;
            return false;
        }

        float dx = nextPos.X - prevPos.X;
        float dz = nextPos.Z - prevPos.Z;
        _previousPositions[id] = nextPos;

        if (isDowned || !canMove)
        {
            return false;
        }

        float distSq = dx * dx + dz * dz;
        if (distSq <= 1e-7f)
        {
            return false;
        }

        if (node.GetNodeOrNull<Node3D>("CharacterRig") is Node3D rig)
        {
            float desiredYaw = Mathf.Atan2(dx, dz);
            float smoothedYaw = Mathf.LerpAngle(rig.Rotation.Y, desiredYaw, 0.35f);
            rig.Rotation = new Vector3(0.0f, smoothedYaw, 0.0f);
        }

        return true;
    }

    private void ApplyActorStateVisuals(
        Node3D node,
        string id,
        int hp,
        bool inCover,
        Vec3 coverNormal,
        string statusSuffix = "",
        int revivedCap = 100,
        bool disableColliderWhenDowned = true,
        SoldierStance stance = SoldierStance.Standing,
        bool isMoving = false)
    {
        bool isDowned = hp <= 0;
        var baseColor = _actorBaseColors.TryGetValue(id, out var color) ? color : Colors.White;

        if (node.GetNodeOrNull<Node3D>("CharacterRig") is Node3D rig)
        {
            if (isDowned)
            {
                rig.Position = new Vector3(0.0f, 0.14f, 0.0f);
                rig.Rotation = new Vector3(Mathf.Pi * 0.5f, rig.Rotation.Y, 0.0f);
            }
            else
            {
                rig.Position = Vector3.Zero;
                rig.Rotation = new Vector3(0.0f, rig.Rotation.Y, 0.0f);
            }

            if (_actorAccentMaterials.TryGetValue(id, out var accentMat))
            {
                accentMat.AlbedoColor = isDowned ? DownedColor : baseColor;
            }

            if (rig.GetNodeOrNull<AnimationTree>("AnimationTree") is AnimationTree animTree)
            {
                if (!animTree.Active)
                {
                    animTree.Active = true;
                }

                string targetAnim = !isDowned && isMoving ? "move" : "idle";
                if (!_currentAnimStates.TryGetValue(id, out var currentAnim) || currentAnim != targetAnim)
                {
                    var playback = animTree.Get("parameters/playback").As<AnimationNodeStateMachinePlayback>();
                    playback?.Travel(targetAnim);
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
    }

    private void SpawnShotTracer(string shooterId, string targetId, Vec3 shooterPos, Vec3 targetPos, bool hit)
    {
        var from = new Vector3(shooterPos.X, SampleGroundY(shooterPos.X, shooterPos.Z) + 1.1f, shooterPos.Z);
        var to = new Vector3(targetPos.X, SampleGroundY(targetPos.X, targetPos.Z) + 1.1f, targetPos.Z);
        var delta = to - from;
        float length = delta.Length();
        if (length < 0.05f)
        {
            return;
        }

        var tracerMesh = new MeshInstance3D
        {
            Name = $"Tracer_{Time.GetTicksMsec()}_{_activeTracers.Count}",
            Mesh = new BoxMesh { Size = new Vector3(0.06f, 0.06f, length) },
            MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                AlbedoColor = hit ? new Color(1.0f, 0.9f, 0.25f) : new Color(0.95f, 0.52f, 0.22f)
            }
        };
        tracerMesh.SetMeta("shooter_id", shooterId);
        tracerMesh.SetMeta("target_id", targetId);

        AddChild(tracerMesh);
        tracerMesh.GlobalPosition = (from + to) * 0.5f;
        var dir = delta / length;
        var up = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.99f ? Vector3.Forward : Vector3.Up;
        tracerMesh.LookAt(to, up);

        _activeTracers.Add(new ActiveTracer
        {
            Mesh = tracerMesh,
            RemainingSeconds = TracerDurationSeconds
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
                        isVisibleTarget = patrol.Hp > 0 && patrol.IsSpotted;
                        break;
                    }
                }
            }

            reticle.Visible = isVisibleTarget;
        }
    }
}
