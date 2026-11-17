using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ActorPresenter
{
    private sealed class ActiveExplosionEffect
    {
        public Node3D Root;
        public MeshInstance3D FlashMesh;
        public StandardMaterial3D FlashMaterial;
        public MeshInstance3D RingMesh;
        public StandardMaterial3D RingMaterial;
        public float ElapsedSeconds;
        public float DurationSeconds;
    }

    private const float GrenadeMeshRadius = 0.09f;
    private const float ExplosionDurationSeconds = 0.45f;
    private static readonly Color GrenadeOliveColor = new(0.24f, 0.30f, 0.18f);
    private static readonly Color ExplosionFlashColor = new(1.0f, 0.62f, 0.16f, 0.95f);
    private static readonly Color ExplosionRingColor = new(0.98f, 0.42f, 0.14f, 0.85f);

    private readonly Dictionary<int, Node3D> _activeGrenadeNodes = new();
    private readonly List<ActiveExplosionEffect> _activeExplosions = new();
    private readonly List<int> _removedGrenadeIds = new();
    private readonly HashSet<int> _seenGrenadeIds = new();

    public int ActiveGrenadeVisualCount => _activeGrenadeNodes.Count;
    public int ActiveExplosionVisualCount => _activeExplosions.Count;

    public static Vector3 ComputeGrenadeArcPosition(
        Vec3 origin,
        Vec3 target,
        float remainingSeconds,
        float totalSeconds,
        float originGroundY,
        float targetGroundY)
    {
        float progress = totalSeconds > 0.0f
            ? Mathf.Clamp(1.0f - (remainingSeconds / totalSeconds), 0.0f, 1.0f)
            : 1.0f;
        float x = Mathf.Lerp(origin.X, target.X, progress);
        float z = Mathf.Lerp(origin.Z, target.Z, progress);
        float dx = target.X - origin.X;
        float dz = target.Z - origin.Z;
        float xzDist = Mathf.Sqrt(dx * dx + dz * dz);
        float arcHeight = Mathf.Clamp(1.2f + xzDist * 0.22f, 1.4f, 4.2f);
        float baseY = Mathf.Lerp(originGroundY + 1.15f, targetGroundY + 0.08f, progress);
        float y = baseY + 4.0f * arcHeight * progress * (1.0f - progress);
        return new Vector3(x, y, z);
    }

    private void PresentGrenades(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        _seenGrenadeIds.Clear();
        var grenades = snapshot?.ActiveGrenades;
        if (grenades != null)
        {
            for (int i = 0; i < grenades.Length; i++)
            {
                var g = grenades[i];
                _seenGrenadeIds.Add(g.Id);
                if (!_activeGrenadeNodes.TryGetValue(g.Id, out var node))
                {
                    node = BuildGrenadeProjectileNode(g.Id);
                    AddChild(node);
                    _activeGrenadeNodes[g.Id] = node;
                }

                float originGroundY = SampleGroundY(g.Origin.X, g.Origin.Z);
                float targetGroundY = SampleGroundY(g.Target.X, g.Target.Z);
                node.GlobalPosition = ComputeGrenadeArcPosition(
                    g.Origin,
                    g.Target,
                    g.RemainingSeconds,
                    g.TotalSeconds,
                    originGroundY,
                    targetGroundY);
            }
        }

        _removedGrenadeIds.Clear();
        foreach (var kvp in _activeGrenadeNodes)
        {
            if (!_seenGrenadeIds.Contains(kvp.Key))
            {
                _removedGrenadeIds.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _removedGrenadeIds.Count; i++)
        {
            int id = _removedGrenadeIds[i];
            _activeGrenadeNodes[id].QueueFree();
            _activeGrenadeNodes.Remove(id);
        }

        if (events != null)
        {
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind == SimEventKind.GrenadeDetonated)
                {
                    SpawnExplosionEffect(events[i].Position);
                }
            }
        }
    }

    private static Node3D BuildGrenadeProjectileNode(int grenadeId)
    {
        var root = new Node3D { Name = $"Grenade_{grenadeId}" };
        var body = new MeshInstance3D
        {
            Name = "GrenadeBody",
            Mesh = new SphereMesh
            {
                Radius = GrenadeMeshRadius,
                Height = GrenadeMeshRadius * 2.1f,
                RadialSegments = 10,
                Rings = 6
            },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = GrenadeOliveColor,
                Roughness = 0.62f
            },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        };
        root.AddChild(body);
        return root;
    }

    private void SpawnExplosionEffect(Vec3 simPosition)
    {
        float groundY = SampleGroundY(simPosition.X, simPosition.Z);
        var root = new Node3D
        {
            Name = $"Explosion_{Time.GetTicksMsec()}_{_activeExplosions.Count}",
            Position = new Vector3(simPosition.X, groundY + 0.12f, simPosition.Z)
        };

        var flashMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = ExplosionFlashColor
        };
        var flashMesh = new MeshInstance3D
        {
            Name = "BlastFlash",
            Mesh = new SphereMesh
            {
                Radius = 0.85f,
                Height = 1.70f,
                RadialSegments = 14,
                Rings = 8
            },
            MaterialOverride = flashMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        var ringMat = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = ExplosionRingColor
        };
        var ringMesh = new MeshInstance3D
        {
            Name = "BlastRing",
            Mesh = new TorusMesh
            {
                InnerRadius = 0.72f,
                OuterRadius = 0.96f,
                Rings = 18,
                RingSegments = 8
            },
            MaterialOverride = ringMat,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };

        root.AddChild(flashMesh);
        root.AddChild(ringMesh);
        AddChild(root);

        _activeExplosions.Add(new ActiveExplosionEffect
        {
            Root = root,
            FlashMesh = flashMesh,
            FlashMaterial = flashMat,
            RingMesh = ringMesh,
            RingMaterial = ringMat,
            ElapsedSeconds = 0.0f,
            DurationSeconds = ExplosionDurationSeconds
        });
    }

    private void UpdateExplosionEffects(float dt)
    {
        for (int i = _activeExplosions.Count - 1; i >= 0; i--)
        {
            var fx = _activeExplosions[i];
            fx.ElapsedSeconds += dt;
            if (fx.ElapsedSeconds >= fx.DurationSeconds)
            {
                fx.Root.QueueFree();
                _activeExplosions.RemoveAt(i);
                continue;
            }

            float t = Mathf.Clamp(fx.ElapsedSeconds / fx.DurationSeconds, 0.0f, 1.0f);
            float flashScale = Mathf.Lerp(0.45f, 2.8f, t);
            float ringScale = Mathf.Lerp(0.6f, Grenades.ShrapnelRadiusMeters, t);
            fx.FlashMesh.Scale = new Vector3(flashScale, flashScale * 0.8f, flashScale);
            fx.RingMesh.Scale = new Vector3(ringScale, 1.0f, ringScale);

            var fc = ExplosionFlashColor;
            fc.A = (1.0f - t) * ExplosionFlashColor.A;
            fx.FlashMaterial.AlbedoColor = fc;

            var rc = ExplosionRingColor;
            rc.A = (1.0f - t) * ExplosionRingColor.A;
            fx.RingMaterial.AlbedoColor = rc;
        }
    }

    private void ResetGrenadePresentationCaches()
    {
        foreach (var kvp in _activeGrenadeNodes)
        {
            kvp.Value.QueueFree();
        }
        _activeGrenadeNodes.Clear();

        for (int i = 0; i < _activeExplosions.Count; i++)
        {
            _activeExplosions[i].Root.QueueFree();
        }
        _activeExplosions.Clear();
        ResetCovertOrdnanceCaches();
    }
}
