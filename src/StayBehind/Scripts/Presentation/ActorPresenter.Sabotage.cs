using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Presents sabotage fixtures (phase 04): a pulsing armed PE8 charge, a burning thermite glow and a wreck.
/// Visuals are cylinders and spheres only and carry no collision, so they never bake into navigation.
/// </summary>
public partial class ActorPresenter
{
    public const string FixtureLookNone = "";
    public const string FixtureLookArmed = "armed";
    public const string FixtureLookBurning = "burning";
    public const string FixtureLookWrecked = "wrecked";

    private const float FixtureBlastFlashSeconds = 0.5f;
    private static readonly Color FixtureArmedColor = new(0.95f, 0.18f, 0.12f, 0.85f);
    private static readonly Color FixtureBurningColor = new(1.0f, 0.62f, 0.15f, 0.8f);
    private static readonly Color FixtureWreckColor = new(0.10f, 0.09f, 0.08f, 0.95f);
    private static readonly Color FixtureBlastColor = new(1.0f, 0.78f, 0.34f, 0.85f);

    private sealed class SabotageFixtureVisual
    {
        public Node3D Root;
        public StandardMaterial3D Material;
        public string Look;
    }

    private readonly Dictionary<string, SabotageFixtureVisual> _sabotageFixtureNodes = new();
    private readonly HashSet<string> _seenSabotageFixtureIds = new();
    private readonly List<string> _removedSabotageFixtureIds = new();

    public int ActiveSabotageFixtureVisualCount => _sabotageFixtureNodes.Count;

    /// <summary>Look key for a fixture state: armed, burning, wrecked, or none for untouched fixtures.</summary>
    public static string ResolveSabotageFixtureLook(TacticalFixtureStateKind state) => state switch
    {
        TacticalFixtureStateKind.DelayArmed => FixtureLookArmed,
        TacticalFixtureStateKind.BurningThermite => FixtureLookBurning,
        TacticalFixtureStateKind.DestroyedSilent => FixtureLookWrecked,
        TacticalFixtureStateKind.DestroyedBlast => FixtureLookWrecked,
        _ => FixtureLookNone,
    };

    /// <summary>Armed charges pulse faster as the fuse runs down.</summary>
    public static float ComputeFixturePulseScale(float timerRemainingSeconds)
    {
        float rate = timerRemainingSeconds <= 10.0f ? 14.0f : 6.0f;
        return 1.0f + 0.18f * Mathf.Sin(timerRemainingSeconds * rate);
    }

    private static Color ResolveFixtureLookColor(string look) => look switch
    {
        FixtureLookArmed => FixtureArmedColor,
        FixtureLookBurning => FixtureBurningColor,
        _ => FixtureWreckColor,
    };

    private void PresentSabotageFixtures(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        _seenSabotageFixtureIds.Clear();
        var fixtures = snapshot?.TacticalFixtures;
        if (fixtures != null)
        {
            for (int i = 0; i < fixtures.Length; i++)
            {
                var fixture = fixtures[i];
                string look = ResolveSabotageFixtureLook(fixture.State);
                if (look == FixtureLookNone)
                {
                    continue;
                }

                _seenSabotageFixtureIds.Add(fixture.Id);
                if (!_sabotageFixtureNodes.TryGetValue(fixture.Id, out var visual) || visual.Look != look)
                {
                    visual?.Root.QueueFree();
                    visual = BuildSabotageFixtureVisual(fixture.Id, look);
                    AddChild(visual.Root);
                    _sabotageFixtureNodes[fixture.Id] = visual;
                }

                float y = fixture.Position.Y > 0.0f ? fixture.Position.Y : SampleGroundY(fixture.Position.X, fixture.Position.Z);
                visual.Root.Position = new Vector3(fixture.Position.X, y + 0.1f, fixture.Position.Z);
                float scale = look == FixtureLookArmed ? ComputeFixturePulseScale(fixture.TimerRemainingSeconds) : 1.0f;
                visual.Root.Scale = new Vector3(scale, scale, scale);
            }
        }

        if (events != null)
        {
            for (int i = 0; i < events.Length; i++)
            {
                if (events[i].Kind == SimEventKind.FixtureDestroyed && events[i].AcousticTier == AcousticTier.LoudUnsuppressed)
                {
                    SpawnFixtureBlastFlash(events[i].Position);
                }
            }
        }

        _removedSabotageFixtureIds.Clear();
        foreach (var kvp in _sabotageFixtureNodes)
        {
            if (!_seenSabotageFixtureIds.Contains(kvp.Key))
            {
                _removedSabotageFixtureIds.Add(kvp.Key);
            }
        }

        for (int i = 0; i < _removedSabotageFixtureIds.Count; i++)
        {
            _sabotageFixtureNodes[_removedSabotageFixtureIds[i]].Root.QueueFree();
            _sabotageFixtureNodes.Remove(_removedSabotageFixtureIds[i]);
        }
    }

    private static SabotageFixtureVisual BuildSabotageFixtureVisual(string fixtureId, string look)
    {
        bool wrecked = look == FixtureLookWrecked;
        var material = new StandardMaterial3D
        {
            ShadingMode = wrecked ? BaseMaterial3D.ShadingModeEnum.PerPixel : BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = ResolveFixtureLookColor(look)
        };
        Mesh mesh = look == FixtureLookBurning
            ? new SphereMesh { Radius = 0.35f, Height = 0.6f, RadialSegments = 12, Rings = 6 }
            : new CylinderMesh
            {
                TopRadius = wrecked ? 0.55f : 0.14f,
                BottomRadius = wrecked ? 0.7f : 0.2f,
                Height = wrecked ? 0.25f : 0.22f,
                RadialSegments = 12,
                Rings = 1
            };
        var root = new Node3D { Name = $"SabotageFixture_{fixtureId}" };
        root.AddChild(new MeshInstance3D
        {
            Name = "FixtureLook",
            Mesh = mesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        return new SabotageFixtureVisual { Root = root, Material = material, Look = look };
    }

    private void SpawnFixtureBlastFlash(Vec3 simPosition)
    {
        float groundY = SampleGroundY(simPosition.X, simPosition.Z);
        var material = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = FixtureBlastColor
        };
        var root = new Node3D
        {
            Name = $"FixtureBlast_{Time.GetTicksMsec()}_{GetChildCount()}",
            Position = new Vector3(simPosition.X, groundY + 0.8f, simPosition.Z)
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "BlastFlash",
            Mesh = new SphereMesh { Radius = 2.2f, Height = 3.4f, RadialSegments = 16, Rings = 8 },
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        AddChild(root);
        FadeAndFree(root, material, FixtureBlastFlashSeconds);
    }

    private void ResetSabotageFixtureCaches()
    {
        foreach (var kvp in _sabotageFixtureNodes)
        {
            kvp.Value.Root.QueueFree();
        }

        _sabotageFixtureNodes.Clear();
    }
}
