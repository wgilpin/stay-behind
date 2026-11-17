using Godot;
using StayBehind.Core;
using StayBehind.Sensors;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ActorPresenter
{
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
