using Godot;
using StayBehind.Core;

namespace StayBehind.Presentation;

public partial class ActorPresenter
{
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

    private static readonly Color[] SquadColors =
    {
        new Color(0.24f, 0.56f, 0.34f),
        new Color(0.25f, 0.45f, 0.72f),
        new Color(0.72f, 0.55f, 0.24f),
        new Color(0.62f, 0.31f, 0.42f)
    };

    private static readonly Color PatrolColor = new(0.68f, 0.22f, 0.20f);
    private static readonly Color DownedColor = new(0.28f, 0.25f, 0.25f);
    private static readonly string[] PatrolTorsoBoneNames = { "Spine", "Chest", "UpperChest" };
    public const float TracerDurationSeconds = 0.18f;
    public const float MinTracerDurationSeconds = 0.06f;
    public const float TracerSpeedMetersPerSecond = 110.0f;
    public const float TracerMaxStreakLength = 1.6f;
    private const float ShotFireWindowSeconds = 0.35f;
    private const float MoveStateHoldSeconds = 0.15f;
    private const float MinMoveSpeedScale = 0.25f;
    private const float MaxMoveSpeedScale = 1.0f;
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

        if (node.GetNodeOrNull<Node3D>(CharacterRigNodeName) is Node3D rig)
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
                BindRigBoneAttachments(rig, skeleton);
            }

            if (preparePatrolDownedTorso)
            {
                PreparePatrolDownedTorsoTarget(id, rig);
            }
        }

        return node;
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

            UpdatePatrolDownedTorsoMaterial(id, hp);

            if (rig.GetNodeOrNull<BoneAttachment3D>("BergenAttachment") is BoneAttachment3D bergenAttachment)
            {
                bergenAttachment.Visible = carryingBergen;
            }

            UpdateRigAnimationTree(rig, id, moveSpeedScale, targetAnim, firedThisTick);
        }

        UpdateCoverIndicatorVisual(node, isDowned, inCover, coverNormal);

        if (node.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D shape)
        {
            shape.Disabled = disableColliderWhenDowned && isDowned;
        }

        if (node.GetNodeOrNull<CollisionShape3D>("PresenceArea/PresenceShape") is CollisionShape3D presenceShape)
        {
            presenceShape.Disabled = isDowned;
        }

        UpdateActorLabel3D(node, id, hp, revivedCap, statusSuffix, isDowned);
        UpdateActorHealthBar(node, id, hp, maxHp, showHealthBarWhenInjured);
    }

    private static void UpdateCoverIndicatorVisual(Node3D node, bool isDowned, bool inCover, Vec3 coverNormal)
    {
        if (node.GetNodeOrNull<Node3D>("CoverIndicator") is not Node3D coverIndicator)
        {
            return;
        }

        bool showCover = !isDowned && inCover;
        coverIndicator.Visible = showCover;
        if (!showCover)
        {
            return;
        }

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

    private static void UpdateActorLabel3D(
        Node3D node,
        string id,
        int hp,
        int revivedCap,
        string statusSuffix,
        bool isDowned)
    {
        if (node.GetNodeOrNull<Label3D>("Label3D") is not Label3D label)
        {
            return;
        }

        if (isDowned)
        {
            label.Text = $"{id} [DOWN]{statusSuffix}";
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

    public static bool ShouldSpawnShotTracer(AcousticTier tier)
    {
        return tier != AcousticTier.SubsonicSilent && tier != AcousticTier.MeleeSilent;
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
}
