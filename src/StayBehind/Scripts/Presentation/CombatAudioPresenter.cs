using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class CombatAudioPresenter : Node3D
{
    public const string CombatSfxBusName = "CombatSfx";
    public const string StingsBusName = "Stings";

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    [Export]
    public NodePath CameraPath { get; set; } = new("../IsometricCameraRig/Camera3D");

    [Export]
    public int Pool3DSize { get; set; } = 16;

    [Export]
    public int Pool2DSize { get; set; } = 4;

    private readonly List<AudioStreamPlayer3D> _pool3D = new();
    private readonly List<AudioStreamPlayer> _pool2D = new();
    private readonly Dictionary<string, AudioStream> _streams = new();
    private readonly List<string> _playedCueHistory = new();

    private SimulationHost _simulationHost;
    private ActorPresenter _actorPresenter;
    private Camera3D _camera;
    private int _next3DIndex;
    private int _next2DIndex;
    private bool _areStreamsPaused;

    public int Active3DPlayerCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _pool3D.Count; i++)
            {
                if (_pool3D[i].Playing)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public bool AreStreamsPaused => _areStreamsPaused;

    public IReadOnlyList<string> PlayedCueHistory => _playedCueHistory;

    private static readonly (string Key, string Path)[] AudioCuePaths =
    {
        ("sfx_rifle_uk", "res://Assets/Audio/sfx_rifle_uk.wav"),
        ("sfx_rifle_patrol", "res://Assets/Audio/sfx_rifle_patrol.wav"),
        ("sfx_impact_hit", "res://Assets/Audio/sfx_impact_hit.wav"),
        ("sfx_impact_miss", "res://Assets/Audio/sfx_impact_miss.wav")
    };

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _actorPresenter = GetNodeOrNull<ActorPresenter>(ActorPresenterPath);
        _camera = GetNodeOrNull<Camera3D>(CameraPath);

        InitializePools();
        LoadStreams();

        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched += OnStepEventsDispatched;
            _simulationHost.PauseChanged += OnPauseChanged;
            OnPauseChanged(_simulationHost.IsPaused);
        }
    }

    public override void _ExitTree()
    {
        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched -= OnStepEventsDispatched;
            _simulationHost.PauseChanged -= OnPauseChanged;
        }
    }

    public static string[] ResolveShotFiredCueKeys(
        SimulationSnapshotDto snapshot,
        SimEventDto ev,
        bool isPatrolShooterOnScreen)
    {
        if (ev.Kind != SimEventKind.ShotFired)
        {
            return Array.Empty<string>();
        }

        var cues = new List<string>(2);
        string actorId = ev.ActorId ?? "";

        if (actorId.StartsWith("soldier-", StringComparison.Ordinal))
        {
            cues.Add("sfx_rifle_uk");
        }
        else if (actorId.StartsWith("patrol-", StringComparison.Ordinal))
        {
            if (isPatrolShooterOnScreen && IsPatrolSpotted(snapshot, actorId))
            {
                cues.Add("sfx_rifle_patrol");
            }
        }

        cues.Add(ev.Hit ? "sfx_impact_hit" : "sfx_impact_miss");
        return cues.ToArray();
    }

    private static bool IsPatrolSpotted(SimulationSnapshotDto snapshot, string patrolId)
    {
        if (snapshot?.Patrol == null || string.IsNullOrEmpty(patrolId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            if (string.Equals(snapshot.Patrol[i].Id, patrolId, StringComparison.Ordinal))
            {
                return snapshot.Patrol[i].IsSpotted;
            }
        }

        return false;
    }

    private void InitializePools()
    {
        int count3D = Math.Max(1, Pool3DSize);
        for (int i = 0; i < count3D; i++)
        {
            var player = new AudioStreamPlayer3D
            {
                Name = $"Sfx3D_{i}",
                Bus = CombatSfxBusName,
                UnitSize = 10.0f,
                MaxDistance = 90.0f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
            };
            AddChild(player);
            _pool3D.Add(player);
        }

        int count2D = Math.Max(1, Pool2DSize);
        for (int i = 0; i < count2D; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"Sting2D_{i}",
                Bus = StingsBusName
            };
            AddChild(player);
            _pool2D.Add(player);
        }
    }

    private void LoadStreams()
    {
        for (int i = 0; i < AudioCuePaths.Length; i++)
        {
            var (key, path) = AudioCuePaths[i];
            if (ResourceLoader.Exists(path))
            {
                var stream = ResourceLoader.Load<AudioStream>(path);
                if (stream != null)
                {
                    _streams[key] = stream;
                }
            }
        }
    }

    private void OnPauseChanged(bool isPaused)
    {
        _areStreamsPaused = isPaused;

        for (int i = 0; i < _pool3D.Count; i++)
        {
            _pool3D[i].StreamPaused = isPaused;
        }

        for (int i = 0; i < _pool2D.Count; i++)
        {
            _pool2D[i].StreamPaused = isPaused;
        }
    }

    private void OnStepEventsDispatched(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        if (events == null || events.Length == 0)
        {
            return;
        }

        for (int i = 0; i < events.Length; i++)
        {
            var ev = events[i];
            if (ev.Kind == SimEventKind.ShotFired)
            {
                HandleShotFired(snapshot, ev);
            }
        }
    }

    private void HandleShotFired(SimulationSnapshotDto snapshot, SimEventDto ev)
    {
        Vector3 shooterPos = ResolveShooterWorldPosition(ev.ActorId, ev.Position);
        bool isPatrolShooter = (ev.ActorId ?? "").StartsWith("patrol-", StringComparison.Ordinal);
        bool isPatrolOnScreen = !isPatrolShooter || IsPositionOnScreen(shooterPos);

        string[] cueKeys = ResolveShotFiredCueKeys(snapshot, ev, isPatrolOnScreen);
        if (cueKeys.Length == 0)
        {
            return;
        }

        Vector3 targetPos = ResolveTargetWorldPosition(ev.TargetPosition);

        for (int i = 0; i < cueKeys.Length; i++)
        {
            string cueKey = cueKeys[i];
            bool isImpact = cueKey.StartsWith("sfx_impact_", StringComparison.Ordinal);
            Play3DCue(cueKey, isImpact ? targetPos : shooterPos);
        }
    }

    private Vector3 ResolveShooterWorldPosition(string actorId, Vec3 fallbackPos)
    {
        if (_actorPresenter != null && !string.IsNullOrEmpty(actorId))
        {
            Node3D actorNode = _actorPresenter.GetSoldierNode(actorId) ?? _actorPresenter.GetPatrolNode(actorId);
            if (actorNode != null)
            {
                if (actorNode.FindChild("MuzzlePoint", recursive: true, owned: false) is Node3D muzzle)
                {
                    return muzzle.GlobalPosition;
                }

                return actorNode.GlobalPosition + new Vector3(0.0f, 1.1f, 0.0f);
            }
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(GetWorld3D()?.DirectSpaceState, fallbackPos.X, fallbackPos.Z);
        return new Vector3(fallbackPos.X, groundY + 1.1f, fallbackPos.Z);
    }

    private Vector3 ResolveTargetWorldPosition(Vec3 targetPos)
    {
        float groundY = SpatialSensorService.SampleTerrainHeight(GetWorld3D()?.DirectSpaceState, targetPos.X, targetPos.Z);
        return new Vector3(targetPos.X, groundY + 0.9f, targetPos.Z);
    }

    private bool IsPositionOnScreen(Vector3 worldPos)
    {
        if (_camera == null)
        {
            return false;
        }

        return _camera.IsPositionInFrustum(worldPos);
    }

    private void Play3DCue(string cueKey, Vector3 worldPos)
    {
        _playedCueHistory.Add(cueKey);

        if (_pool3D.Count == 0 || !_streams.TryGetValue(cueKey, out var stream))
        {
            return;
        }

        var player = _pool3D[_next3DIndex];
        _next3DIndex = (_next3DIndex + 1) % _pool3D.Count;

        player.Stop();
        player.Stream = stream;
        player.GlobalPosition = worldPos;
        player.StreamPaused = _areStreamsPaused;
        player.Play();
    }
}
