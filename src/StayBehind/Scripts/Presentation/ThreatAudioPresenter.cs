using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Spatializes off-screen and unseen threat audio cues (starting with the Bivouac campfire loop)
/// on the ThreatCues bus without ever altering PatrolActor visibility or colliders.
/// </summary>
public partial class ThreatAudioPresenter : Node3D
{
    public const string ThreatCuesBusName = "ThreatCues";
    public const string CampfireCueKey = "sfx_campfire_crackle";
    public const float CampfireHeightOffsetY = 0.35f;
    public const float CampfireUnitSize = 7.0f;
    public const float CampfireMaxDistance = 38.0f;

    private const string CampfireWavPath = "res://Assets/Audio/sfx_campfire_crackle.wav";

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    [Export]
    public NodePath CameraPath { get; set; } = new("../IsometricCameraRig/Camera3D");

    private readonly List<string> _playedThreatCueHistory = new();

    private SimulationHost _simulationHost;
    private AudioStreamPlayer3D _campfirePlayer;
    private AudioStream _campfireStream;
    private bool _areStreamsPaused;
    private bool _shouldPlayCampfire;

    public bool IsCampfirePlaying =>
        _campfirePlayer != null && _campfirePlayer.Playing && !_campfirePlayer.StreamPaused;

    public int ActiveThreat3DPlayerCount =>
        _campfirePlayer != null && _campfirePlayer.Playing ? 1 : 0;

    public bool AreStreamsPaused => _areStreamsPaused;

    public IReadOnlyList<string> PlayedThreatCueHistory => _playedThreatCueHistory;

    public AudioStreamPlayer3D CampfirePlayer => _campfirePlayer;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);

        _campfirePlayer = new AudioStreamPlayer3D
        {
            Name = "CampfireCracklePlayer",
            Bus = ThreatCuesBusName,
            UnitSize = CampfireUnitSize,
            MaxDistance = CampfireMaxDistance,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
        };
        AddChild(_campfirePlayer);
        _campfirePlayer.Finished += OnCampfireFinished;

        LoadStreams();

        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched += OnStepEventsDispatched;
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            _simulationHost.PauseChanged += OnPauseChanged;
            OnPauseChanged(_simulationHost.IsPaused);
            SyncCampfireFromSnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    public override void _ExitTree()
    {
        if (_campfirePlayer != null)
        {
            _campfirePlayer.Finished -= OnCampfireFinished;
        }

        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched -= OnStepEventsDispatched;
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
            _simulationHost.PauseChanged -= OnPauseChanged;
        }
    }

    public static bool ShouldPlayCampfireCrackle(SimulationSnapshotDto snapshot)
    {
        return snapshot != null &&
               snapshot.HasCampfire &&
               snapshot.Outcome == MissionOutcomeKind.InProgress;
    }

    public static Vec3 ResolveCampfirePosition(SimulationSnapshotDto snapshot, float groundY)
    {
        if (snapshot == null)
        {
            return new Vec3(0.0f, groundY + CampfireHeightOffsetY, 0.0f);
        }

        return new Vec3(
            snapshot.CampfirePosition.X,
            groundY + CampfireHeightOffsetY,
            snapshot.CampfirePosition.Z);
    }

    private void LoadStreams()
    {
        if (!ResourceLoader.Exists(CampfireWavPath))
        {
            return;
        }

        _campfireStream = ResourceLoader.Load<AudioStream>(CampfireWavPath);
        if (_campfireStream is AudioStreamWav wavStream)
        {
            wavStream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wavStream.LoopBegin = 0;
            if (wavStream.MixRate > 0 && wavStream.GetLength() > 0.0)
            {
                wavStream.LoopEnd = (int)Math.Round(wavStream.GetLength() * wavStream.MixRate);
            }
        }
    }

    private void OnPauseChanged(bool isPaused)
    {
        _areStreamsPaused = isPaused;
        if (_campfirePlayer == null)
        {
            return;
        }

        _campfirePlayer.StreamPaused = isPaused;
        if (!isPaused && _shouldPlayCampfire && !_campfirePlayer.Playing && _campfireStream != null)
        {
            StartCampfirePlayback();
        }
    }

    private void OnSnapshotChanged()
    {
        if (_simulationHost != null)
        {
            SyncCampfireFromSnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    private void OnStepEventsDispatched(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        SyncCampfireFromSnapshot(snapshot);
    }

    private void OnCampfireFinished()
    {
        if (_shouldPlayCampfire && !_areStreamsPaused && _campfirePlayer != null && _campfireStream != null)
        {
            StartCampfirePlayback();
        }
    }

    private void SyncCampfireFromSnapshot(SimulationSnapshotDto snapshot)
    {
        _shouldPlayCampfire = ShouldPlayCampfireCrackle(snapshot);
        if (_campfirePlayer == null)
        {
            return;
        }

        if (!_shouldPlayCampfire)
        {
            if (_campfirePlayer.Playing)
            {
                _campfirePlayer.Stop();
            }

            _campfirePlayer.StreamPaused = _areStreamsPaused;
            return;
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(
            GetWorld3D()?.DirectSpaceState,
            snapshot.CampfirePosition.X,
            snapshot.CampfirePosition.Z);
        Vec3 pos = ResolveCampfirePosition(snapshot, groundY);
        _campfirePlayer.GlobalPosition = new Vector3(pos.X, pos.Y, pos.Z);

        if (_campfireStream != null && !_campfirePlayer.Playing)
        {
            StartCampfirePlayback();
        }
    }

    private void StartCampfirePlayback()
    {
        if (_campfirePlayer == null || _campfireStream == null)
        {
            return;
        }

        _campfirePlayer.Stream = _campfireStream;
        _campfirePlayer.StreamPaused = _areStreamsPaused;
        _campfirePlayer.Play();
        _playedThreatCueHistory.Add(CampfireCueKey);
    }
}
