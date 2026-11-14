using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Drives non-positional UK weather ambience loops on the Ambience bus
/// (and establishes the presentation seam for Phase 10 SquadSfx and UiSfx cues)
/// without modifying StayBehind.Core.
/// </summary>
public partial class AmbienceAndUiAudioPresenter : Node3D
{
    public const string AmbienceBusName = "Ambience";
    public const string SquadSfxBusName = "SquadSfx";
    public const string UiSfxBusName = "UiSfx";
    public const float WeatherAmbienceVolumeDb = -8.5f;

    public const string ClearWeatherCueKey = "amb_weather_clear";
    public const string RainWeatherCueKey = "amb_weather_rain";
    public const string FogWeatherCueKey = "amb_weather_fog";
    public const string SnowWeatherCueKey = "amb_weather_snow";

    private static readonly (string Key, string Path)[] WeatherCuePaths =
    {
        (ClearWeatherCueKey, "res://Assets/Audio/amb_weather_clear.wav"),
        (RainWeatherCueKey, "res://Assets/Audio/amb_weather_rain.wav"),
        (FogWeatherCueKey, "res://Assets/Audio/amb_weather_fog.wav"),
        (SnowWeatherCueKey, "res://Assets/Audio/amb_weather_snow.wav")
    };

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    [Export]
    public NodePath CameraPath { get; set; } = new("../IsometricCameraRig/Camera3D");

    [Export]
    public NodePath CommandControllerPath { get; set; } = new("../CommandController");

    private readonly Dictionary<string, AudioStream> _weatherStreams = new();
    private readonly List<string> _playedCueHistory = new();

    private SimulationHost _simulationHost;
    private AudioStreamPlayer _weatherPlayer;
    private string _activeWeatherCueKey = "";
    private bool _areWorldStreamsPaused;

    public string ActiveWeatherCueKey => _activeWeatherCueKey;

    public bool IsWeatherAmbiencePlaying =>
        _weatherPlayer != null && _weatherPlayer.Playing && !_weatherPlayer.StreamPaused;

    public bool AreWorldStreamsPaused => _areWorldStreamsPaused;

    public IReadOnlyList<string> PlayedCueHistory => _playedCueHistory;

    public AudioStreamPlayer WeatherPlayer => _weatherPlayer;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);

        _weatherPlayer = new AudioStreamPlayer
        {
            Name = "WeatherAmbiencePlayer",
            Bus = AmbienceBusName,
            VolumeDb = WeatherAmbienceVolumeDb
        };
        AddChild(_weatherPlayer);
        _weatherPlayer.Finished += OnWeatherFinished;

        LoadWeatherStreams();

        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched += OnStepEventsDispatched;
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            _simulationHost.PauseChanged += OnPauseChanged;
            OnPauseChanged(_simulationHost.IsPaused);
            SyncFromSnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    public override void _Process(double delta)
    {
        if (_areWorldStreamsPaused && _weatherPlayer != null && !_weatherPlayer.StreamPaused)
        {
            _weatherPlayer.StreamPaused = true;
        }
    }

    public override void _ExitTree()
    {
        if (_weatherPlayer != null)
        {
            _weatherPlayer.Finished -= OnWeatherFinished;
        }

        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched -= OnStepEventsDispatched;
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
            _simulationHost.PauseChanged -= OnPauseChanged;
        }
    }

    public static string ResolveWeatherAmbienceCueKey(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || snapshot.Outcome != MissionOutcomeKind.InProgress)
        {
            return "";
        }

        return snapshot.Weather switch
        {
            WeatherCondition.Clear => ClearWeatherCueKey,
            WeatherCondition.Rain => RainWeatherCueKey,
            WeatherCondition.Fog => FogWeatherCueKey,
            WeatherCondition.Snow => SnowWeatherCueKey,
            _ => ""
        };
    }

    private void LoadWeatherStreams()
    {
        for (int i = 0; i < WeatherCuePaths.Length; i++)
        {
            var (key, path) = WeatherCuePaths[i];
            if (!ResourceLoader.Exists(path))
            {
                continue;
            }

            var stream = ResourceLoader.Load<AudioStream>(path);
            if (stream is AudioStreamWav wavStream)
            {
                wavStream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
                wavStream.LoopBegin = 0;
                if (wavStream.MixRate > 0 && wavStream.GetLength() > 0.0)
                {
                    wavStream.LoopEnd = (int)Math.Round(wavStream.GetLength() * wavStream.MixRate);
                }
            }

            if (stream != null)
            {
                _weatherStreams[key] = stream;
            }
        }
    }

    private void OnPauseChanged(bool isPaused)
    {
        _areWorldStreamsPaused = isPaused;

        if (_weatherPlayer == null)
        {
            return;
        }

        _weatherPlayer.StreamPaused = isPaused;
        if (!isPaused &&
            !string.IsNullOrEmpty(_activeWeatherCueKey) &&
            !_weatherPlayer.Playing &&
            _weatherStreams.TryGetValue(_activeWeatherCueKey, out var stream))
        {
            StartWeatherPlayback(stream);
        }
    }

    private void OnSnapshotChanged()
    {
        if (_simulationHost != null)
        {
            SyncFromSnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    private void OnStepEventsDispatched(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        SyncFromSnapshot(snapshot);
    }

    private void OnWeatherFinished()
    {
        if (!_areWorldStreamsPaused &&
            !string.IsNullOrEmpty(_activeWeatherCueKey) &&
            _weatherPlayer != null &&
            _weatherStreams.TryGetValue(_activeWeatherCueKey, out var stream))
        {
            StartWeatherPlayback(stream);
        }
    }

    private void SyncFromSnapshot(SimulationSnapshotDto snapshot)
    {
        SyncWeatherFromSnapshot(snapshot);
    }

    private void SyncWeatherFromSnapshot(SimulationSnapshotDto snapshot)
    {
        string targetKey = ResolveWeatherAmbienceCueKey(snapshot);
        if (_weatherPlayer == null)
        {
            return;
        }

        if (string.IsNullOrEmpty(targetKey))
        {
            _activeWeatherCueKey = "";
            if (_weatherPlayer.Playing)
            {
                _weatherPlayer.Stop();
            }

            _weatherPlayer.StreamPaused = _areWorldStreamsPaused;
            return;
        }

        if (!string.Equals(_activeWeatherCueKey, targetKey, StringComparison.Ordinal))
        {
            if (_weatherPlayer.Playing)
            {
                _weatherPlayer.Stop();
            }

            _activeWeatherCueKey = targetKey;
            _playedCueHistory.Add(targetKey);

            if (_weatherStreams.TryGetValue(targetKey, out var stream))
            {
                StartWeatherPlayback(stream);
            }

            return;
        }

        if (!_areWorldStreamsPaused &&
            !_weatherPlayer.Playing &&
            _weatherStreams.TryGetValue(targetKey, out var activeStream))
        {
            StartWeatherPlayback(activeStream);
        }
    }

    private void StartWeatherPlayback(AudioStream stream)
    {
        if (_weatherPlayer == null || stream == null)
        {
            return;
        }

        _weatherPlayer.Stream = stream;
        _weatherPlayer.VolumeDb = WeatherAmbienceVolumeDb;
        _weatherPlayer.StreamPaused = _areWorldStreamsPaused;
        _weatherPlayer.Play();
        _weatherPlayer.StreamPaused = _areWorldStreamsPaused;
    }
}
