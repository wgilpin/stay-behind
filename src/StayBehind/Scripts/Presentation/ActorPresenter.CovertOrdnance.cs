using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Presents smoke clouds and emplaced Claymores (phase 05). Visuals are transparent spheres,
/// prisms and cylinders only (never box meshes) and carry no collision, so they never bake into navigation.
/// </summary>
public partial class ActorPresenter
{
    private const float SmokeFadeOutSeconds = 0.8f;
    private const float ClaymoreFlashSeconds = 0.35f;
    private const float ClaymoreTripwireLengthMeters = 4.0f;
    private const float ClaymoreFlashHalfAngleDegrees = 30.0f;
    private const float ClaymoreFlashRangeMeters = 8.0f;
    private const float SmokeMaxAlpha = 0.62f;
    private static readonly Color SmokeGreyColor = new(0.62f, 0.64f, 0.66f, SmokeMaxAlpha);
    private static readonly Color ClaymoreOliveColor = new(0.22f, 0.28f, 0.16f);
    private static readonly Color TripwireColor = new(0.85f, 0.82f, 0.55f, 0.85f);
    private static readonly Color ClaymoreFlashColor = new(1.0f, 0.70f, 0.24f, 0.8f);

    private sealed class SmokeCloudVisual
    {
        public Node3D Root;
        public StandardMaterial3D Material;
    }

    private readonly Dictionary<int, SmokeCloudVisual> _smokeCloudNodes = new();
    private readonly Dictionary<int, Node3D> _claymoreNodes = new();
    private readonly Dictionary<int, Vector3> _claymoreFacings = new();
    private readonly HashSet<int> _seenOrdnanceIds = new();
    private readonly List<int> _removedOrdnanceIds = new();

    public int ActiveSmokeCloudVisualCount => _smokeCloudNodes.Count;
    public int ActiveClaymoreVisualCount => _claymoreNodes.Count;

    /// <summary>Smoke opacity: full while the cloud is young, fading linearly over its last seconds.</summary>
    public static float ComputeSmokeCloudAlpha(float remainingSeconds, float totalSeconds)
    {
        if (totalSeconds <= 0.0f)
        {
            return 0.0f;
        }

        float fadeWindow = Mathf.Min(3.0f, totalSeconds);
        return SmokeMaxAlpha * Mathf.Clamp(remainingSeconds / fadeWindow, 0.0f, 1.0f);
    }

    /// <summary>Yaw (radians) rotating local +Z onto the horizontal sim facing; +Z when facing is degenerate.</summary>
    public static float ComputeClaymoreYawRadians(Vec3 facing)
    {
        if (facing.X * facing.X + facing.Z * facing.Z < 1e-6f)
        {
            return 0.0f;
        }

        return Mathf.Atan2(facing.X, facing.Z);
    }

    /// <summary>Only Tripwire-mode mines draw a tripwire line.</summary>
    public static bool ClaymoreShowsTripwire(ClaymoreTriggerMode mode) => mode == ClaymoreTriggerMode.Tripwire;

    private void PresentCovertOrdnance(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        PresentSmokeClouds(snapshot);
        PresentClaymores(snapshot, events);
        PresentSabotageFixtures(snapshot, events);
    }

    private void PresentSmokeClouds(SimulationSnapshotDto snapshot)
    {
        _seenOrdnanceIds.Clear();
        var clouds = snapshot?.SmokeClouds;
        if (clouds != null)
        {
            for (int i = 0; i < clouds.Length; i++)
            {
                var cloud = clouds[i];
                _seenOrdnanceIds.Add(cloud.Id);
                if (!_smokeCloudNodes.TryGetValue(cloud.Id, out var visual))
                {
                    visual = BuildSmokeCloudVisual(cloud.Id, cloud.Radius);
                    AddChild(visual.Root);
                    _smokeCloudNodes[cloud.Id] = visual;
                }

                float groundY = SampleGroundY(cloud.Center.X, cloud.Center.Z);
                visual.Root.Position = new Vector3(cloud.Center.X, groundY + cloud.Radius * 0.35f, cloud.Center.Z);
                var c = SmokeGreyColor;
                c.A = ComputeSmokeCloudAlpha(cloud.RemainingSeconds, cloud.TotalSeconds);
                visual.Material.AlbedoColor = c;
            }
        }

        _removedOrdnanceIds.Clear();
        foreach (var kvp in _smokeCloudNodes)
        {
            if (!_seenOrdnanceIds.Contains(kvp.Key))
            {
                _removedOrdnanceIds.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _removedOrdnanceIds.Count; i++)
        {
            var visual = _smokeCloudNodes[_removedOrdnanceIds[i]];
            _smokeCloudNodes.Remove(_removedOrdnanceIds[i]);
            FadeAndFree(visual.Root, visual.Material, SmokeFadeOutSeconds);
        }
    }

    private static SmokeCloudVisual BuildSmokeCloudVisual(int cloudId, float radius)
    {
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = SmokeGreyColor
        };
        var root = new Node3D { Name = $"SmokeCloud_{cloudId}" };
        root.AddChild(new MeshInstance3D
        {
            Name = "SmokeVolume",
            Mesh = new SphereMesh { Radius = radius, Height = radius * 1.4f, RadialSegments = 20, Rings = 10 },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        return new SmokeCloudVisual { Root = root, Material = material };
    }

    private void PresentClaymores(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        _seenOrdnanceIds.Clear();
        var mines = snapshot?.EmplacedClaymores;
        if (mines != null)
        {
            for (int i = 0; i < mines.Length; i++)
            {
                var mine = mines[i];
                _seenOrdnanceIds.Add(mine.Id);
                if (!_claymoreNodes.TryGetValue(mine.Id, out var node))
                {
                    node = BuildClaymoreNode(mine.Id, ClaymoreShowsTripwire(mine.Mode));
                    AddChild(node);
                    _claymoreNodes[mine.Id] = node;
                }

                float yaw = ComputeClaymoreYawRadians(mine.Facing);
                float groundY = SampleGroundY(mine.Position.X, mine.Position.Z);
                node.Position = new Vector3(mine.Position.X, groundY + 0.05f, mine.Position.Z);
                node.Rotation = new Vector3(0.0f, yaw, 0.0f);
                _claymoreFacings[mine.Id] = new Vector3(Mathf.Sin(yaw), 0.0f, Mathf.Cos(yaw));
            }
        }

        if (events != null)
        {
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind != SimEventKind.ClaymoreDetonated)
                {
                    continue;
                }

                int mineId = -1;
                int.TryParse(events[i].TargetId, out mineId);
                Vector3 facing = _claymoreFacings.TryGetValue(mineId, out var f) ? f : new Vector3(0.0f, 0.0f, 1.0f);
                SpawnClaymoreFlash(events[i].Position, facing);
                if (_claymoreNodes.TryGetValue(mineId, out var gone))
                {
                    gone.QueueFree();
                    _claymoreNodes.Remove(mineId);
                    _claymoreFacings.Remove(mineId);
                }
            }
        }

        _removedOrdnanceIds.Clear();
        foreach (var kvp in _claymoreNodes)
        {
            if (!_seenOrdnanceIds.Contains(kvp.Key))
            {
                _removedOrdnanceIds.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _removedOrdnanceIds.Count; i++)
        {
            int id = _removedOrdnanceIds[i];
            _claymoreNodes[id].QueueFree();
            _claymoreNodes.Remove(id);
            _claymoreFacings.Remove(id);
        }
    }

    private static Node3D BuildClaymoreNode(int mineId, bool withTripwire)
    {
        var root = new Node3D { Name = $"Claymore_{mineId}" };
        root.AddChild(new MeshInstance3D
        {
            Name = "ClaymoreBody",
            Mesh = new PrismMesh { Size = new Vector3(0.36f, 0.14f, 0.1f) },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = ClaymoreOliveColor, Roughness = 0.7f },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On
        });

        if (withTripwire)
        {
            // Thin cylinder laid along local X (perpendicular to the facing), floating just above ground.
            root.AddChild(new MeshInstance3D
            {
                Name = "Tripwire",
                Mesh = new CylinderMesh
                {
                    TopRadius = 0.01f,
                    BottomRadius = 0.01f,
                    Height = ClaymoreTripwireLengthMeters,
                    RadialSegments = 4,
                    Rings = 1
                },
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoColor = TripwireColor
                },
                Position = new Vector3(0.0f, 0.12f, 0.8f),
                Rotation = new Vector3(0.0f, 0.0f, Mathf.Pi * 0.5f),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
        }

        return root;
    }

    private void SpawnClaymoreFlash(Vec3 simPosition, Vector3 facing)
    {
        float groundY = SampleGroundY(simPosition.X, simPosition.Z);
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            AlbedoColor = ClaymoreFlashColor
        };
        float coneRadius = ClaymoreFlashRangeMeters * Mathf.Tan(Mathf.DegToRad(ClaymoreFlashHalfAngleDegrees));
        var root = new Node3D
        {
            Name = $"ClaymoreFlash_{Time.GetTicksMsec()}_{GetChildCount()}",
            Position = new Vector3(simPosition.X, groundY + 0.4f, simPosition.Z),
            Rotation = new Vector3(0.0f, Mathf.Atan2(facing.X, facing.Z), 0.0f)
        };
        // Cone with its wide end forward (+Z after rotating the cylinder's +Y axis onto +Z).
        root.AddChild(new MeshInstance3D
        {
            Name = "ArcFlash",
            Mesh = new CylinderMesh
            {
                TopRadius = coneRadius,
                BottomRadius = 0.0f,
                Height = ClaymoreFlashRangeMeters,
                RadialSegments = 16,
                Rings = 1
            },
            MaterialOverride = material,
            Position = new Vector3(0.0f, 0.0f, ClaymoreFlashRangeMeters * 0.5f),
            Rotation = new Vector3(Mathf.Pi * 0.5f, 0.0f, 0.0f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        AddChild(root);
        FadeAndFree(root, material, ClaymoreFlashSeconds);
    }

    private void FadeAndFree(Node3D root, StandardMaterial3D material, float seconds)
    {
        var tween = root.CreateTween();
        tween.TweenProperty(material, "albedo_color:a", 0.0f, seconds);
        tween.TweenCallback(Callable.From(root.QueueFree));
    }

    private void ResetCovertOrdnanceCaches()
    {
        foreach (var kvp in _smokeCloudNodes)
        {
            kvp.Value.Root.QueueFree();
        }
        _smokeCloudNodes.Clear();

        foreach (var kvp in _claymoreNodes)
        {
            kvp.Value.QueueFree();
        }
        _claymoreNodes.Clear();
        _claymoreFacings.Clear();
        ResetSabotageFixtureCaches();
    }
}
