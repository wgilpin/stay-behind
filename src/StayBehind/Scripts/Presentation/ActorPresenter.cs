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

    public string SelectedSoldierId => _selectedSoldierId;
    public int ActiveTracerCount => _activeTracers.Count;

    public static readonly Color PatrolDownedTorsoColor = new(0.78f, 0.15f, 0.15f);
    public const float TracerRadius = 0.009f;
    private const float SprintSpeedMultiplier = 1.45f;
    private const string CharacterRigNodeName = "CharacterRig";
    private const string CampfireNodeName = "BivouacCampfire";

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
        UpdateExplosionEffects(dt);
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
            ResetPresentationCachesOnRewind();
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
        PresentGrenades(snapshot, events);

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
                pilotSuffix + searchSuffix + stanceSuffix + FormatSuppressionTag(soldier.Suppression, soldier.IsPinned),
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
                HideEscapedPatrolNode(patrol.Id);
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
            ApplyPatrolFogVisibilityFallback(snapshot);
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

    public static string FormatPatrolStatusSuffix(PatrolMemberSnapshotDto patrol)
    {
        string suppressionTag = FormatSuppressionTag(patrol.Suppression, patrol.IsPinned);
        if (patrol.Posture == PatrolPostureKind.Routing)
        {
            return " [ROUTING]" + suppressionTag;
        }

        if (patrol.Posture == PatrolPostureKind.RunningOffMap)
        {
            return " [RUNNER!]" + suppressionTag;
        }

        if (patrol.Posture == PatrolPostureKind.FallingBack)
        {
            return " [FALLBACK]" + suppressionTag;
        }

        if (patrol.ShockRemainingSeconds > 0.0f)
        {
            return " [SHOCKED]" + suppressionTag;
        }

        if (patrol.Posture == PatrolPostureKind.Patrolling && patrol.Awareness > 0.05f && patrol.Awareness < 1.0f)
        {
            return $" [{Mathf.RoundToInt(patrol.Awareness * 100.0f)}%]" + suppressionTag;
        }

        return suppressionTag;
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
            _campfireNode = BuildCampfireNode(CampfireNodeName);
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

    private static void BindRigBoneAttachments(Node3D rig, Skeleton3D skeleton)
    {
        BindBoneAttachment(rig, skeleton, "RifleAttachment", "RightHand");
        BindBoneAttachment(rig, skeleton, "BergenAttachment", "UpperChest");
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

    private void UpdatePatrolDownedTorsoMaterial(string id, int hp)
    {
        if (!_patrolTorsoTargets.TryGetValue(id, out var torsoTarget))
        {
            return;
        }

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

    private void UpdateRigAnimationTree(
        Node3D rig,
        string id,
        float moveSpeedScale,
        string targetAnim,
        bool firedThisTick)
    {
        if (rig.GetNodeOrNull<AnimationTree>("AnimationTree") is not AnimationTree animTree)
        {
            return;
        }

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

    private void UpdateActorHealthBar(Node3D node, string id, int hp, int maxHp, bool showHealthBarWhenInjured)
    {
        if (node.GetNodeOrNull<MeshInstance3D>("HealthBar") is not MeshInstance3D healthBar)
        {
            return;
        }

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
}
