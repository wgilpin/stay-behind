using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.PlayerInput;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Drives non-positional UK weather ambience loops on the Ambience bus,
/// spatialized on-screen 3D squad movement and airborne drone cues on the SquadSfx bus,
/// and unpaused non-positional HUD/selection/order feedback on the UiSfx bus
/// without modifying StayBehind.Core.
/// </summary>
public partial class AmbienceAndUiAudioPresenter : Node3D
{
    public const string AmbienceBusName = "Ambience";
    public const string SquadSfxBusName = "SquadSfx";
    public const string UiSfxBusName = "UiSfx";
    public const float WeatherAmbienceVolumeDb = -8.5f;
    public const float RainWeatherAmbienceVolumeDb = -14.5f;

    public const string RainWeatherCueKey = "amb_weather_rain";
    public const string FogWeatherCueKey = "amb_weather_fog";
    public const string SnowWeatherCueKey = "amb_weather_snow";

    public const float SquadMovementHeightOffsetY = 0.12f;
    public const float SquadMovementUnitSize = 6.0f;
    public const float SquadMovementMaxDistance = 34.0f;
    public const float SquadWalkIntervalSeconds = 0.48f;
    public const float SquadSprintIntervalSeconds = 0.31f;
    public const float SquadCrouchIntervalSeconds = 0.62f;
    public const float SquadCrawlIntervalSeconds = 0.72f;
    public const float SquadBergenCadenceSlowdownMultiplier = 1.18f;
    public const float SquadWoundedLimpThresholdHpRatio = 0.5f;
    public const float SquadMovementMinDisplacementSq = 1e-7f;

    public const float SquadStandingVolumeDb = 0.0f;
    public const float SquadSprintVolumeDb = 1.5f;
    public const float SquadBergenVolumeDb = 1.2f;
    public const float SquadCrouchVolumeDb = -6.5f;
    public const float SquadCrawlVolumeDb = -9.5f;
    public const float SquadLimpScuffVolumeDb = -1.5f;

    public const string LimpScuffCueKey = "sfx_squad_limp_scuff";

    public const string DroneRotorLoopCueKey = "sfx_drone_rotor_loop";
    public const string DroneTakeoffCueKey = "sfx_drone_takeoff";
    public const string DroneLandCueKey = "sfx_drone_land";
    public const float DroneRotorUnitSize = 8.5f;
    public const float DroneRotorMaxDistance = 46.0f;
    public const float DroneRotorVolumeDb = -4.0f;
    public const float DroneTransitionVolumeDb = -2.0f;
    public const float DronePilotedPitchScale = 1.12f;
    public const float DroneHoverLockedPitchScale = 0.96f;

    public const int UiPoolSize = 6;
    public const float UiSfxVolumeDb = -3.0f;
    public const string UiSelectCueKey = "sfx_ui_select";
    public const string UiOrderMoveCueKey = "sfx_ui_order_move";
    public const string UiOrderAttackCueKey = "sfx_ui_order_attack";
    public const string UiStanceCueKey = "sfx_ui_stance";
    public const string UiRoeCueKey = "sfx_ui_roe";
    public const string UiPauseOnCueKey = "sfx_ui_pause_on";
    public const string UiPauseOffCueKey = "sfx_ui_pause_off";

    private static readonly (string Key, string Path)[] WeatherCuePaths =
    {
        (RainWeatherCueKey, "res://Assets/Audio/amb_weather_rain.wav"),
        (FogWeatherCueKey, "res://Assets/Audio/amb_weather_fog.wav"),
        (SnowWeatherCueKey, "res://Assets/Audio/amb_weather_snow.wav")
    };

    private static readonly (string Key, string Path)[] SquadFootstepCuePaths =
    {
        ("sfx_squad_footstep_1", "res://Assets/Audio/sfx_squad_footstep_1.wav"),
        ("sfx_squad_footstep_2", "res://Assets/Audio/sfx_squad_footstep_2.wav"),
        ("sfx_squad_footstep_3", "res://Assets/Audio/sfx_squad_footstep_3.wav")
    };

    private static readonly (string Key, string Path)[] SquadCrouchCuePaths =
    {
        ("sfx_squad_crouch_step_1", "res://Assets/Audio/sfx_squad_crouch_step_1.wav"),
        ("sfx_squad_crouch_step_2", "res://Assets/Audio/sfx_squad_crouch_step_2.wav")
    };

    private static readonly (string Key, string Path)[] SquadCrawlCuePaths =
    {
        ("sfx_squad_crawl_1", "res://Assets/Audio/sfx_squad_crawl_1.wav"),
        ("sfx_squad_crawl_2", "res://Assets/Audio/sfx_squad_crawl_2.wav")
    };

    private static readonly (string Key, string Path)[] SquadLimpCuePaths =
    {
        (LimpScuffCueKey, "res://Assets/Audio/sfx_squad_limp_scuff.wav")
    };

    private static readonly (string Key, string Path)[] DroneCuePaths =
    {
        (DroneRotorLoopCueKey, "res://Assets/Audio/sfx_drone_rotor_loop.wav"),
        (DroneTakeoffCueKey, "res://Assets/Audio/sfx_drone_takeoff.wav"),
        (DroneLandCueKey, "res://Assets/Audio/sfx_drone_land.wav")
    };

    private static readonly (string Key, string Path)[] UiCuePaths =
    {
        (UiSelectCueKey, "res://Assets/Audio/sfx_ui_select.wav"),
        (UiOrderMoveCueKey, "res://Assets/Audio/sfx_ui_order_move.wav"),
        (UiOrderAttackCueKey, "res://Assets/Audio/sfx_ui_order_attack.wav"),
        (UiStanceCueKey, "res://Assets/Audio/sfx_ui_stance.wav"),
        (UiRoeCueKey, "res://Assets/Audio/sfx_ui_roe.wav"),
        (UiPauseOnCueKey, "res://Assets/Audio/sfx_ui_pause_on.wav"),
        (UiPauseOffCueKey, "res://Assets/Audio/sfx_ui_pause_off.wav")
    };

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    [Export]
    public NodePath CameraPath { get; set; } = new("../IsometricCameraRig/Camera3D");

    [Export]
    public NodePath CommandControllerPath { get; set; } = new("../CommandController");

    [Export]
    public int SquadMovementPoolSize { get; set; } = 10;

    private readonly Dictionary<string, AudioStream> _weatherStreams = new();
    private readonly Dictionary<string, AudioStream> _squadMovementStreams = new();
    private readonly Dictionary<string, AudioStream> _droneStreams = new();
    private readonly Dictionary<string, AudioStream> _uiStreams = new();
    private readonly List<AudioStreamPlayer3D> _squadMovementPool = new();
    private readonly List<AudioStreamPlayer> _uiPool = new();
    private readonly SquadMovementTrackerState _squadMovementTracker = new();
    private readonly DroneAudioTrackerState _droneAudioTracker = new();
    private readonly List<string> _playedCueHistory = new();

    private SimulationHost _simulationHost;
    private CommandController _commandController;
    private Camera3D _camera;
    private AudioStreamPlayer _weatherPlayer;
    private AudioStreamPlayer3D _droneRotorPlayer;
    private AudioStreamPlayer3D _droneTransitionPlayer;
    private string _activeWeatherCueKey = "";
    private WeatherCondition _activeWeather = WeatherCondition.Clear;
    private int _nextSquadMovementPoolIndex;
    private int _nextUiPoolIndex;
    private string _lastSelectedSoldierId = "";
    private bool _areWorldStreamsPaused;
    private bool _isDroneRotorExpectedActive;
    private Vec3 _lastDroneWorldPosition;
    private float _lastDronePitchScale = DroneHoverLockedPitchScale;
    private float _lastDroneVolumeDb = DroneRotorVolumeDb;
    private string _pendingPausedDroneTransitionCueKey = "";
    private Vec3 _pendingPausedDroneTransitionWorldPos;

    public string ActiveWeatherCueKey => _activeWeatherCueKey;

    public bool IsWeatherAmbiencePlaying =>
        _weatherPlayer != null && _weatherPlayer.Playing && !_weatherPlayer.StreamPaused;

    public int ActiveSquadMovement3DPlayerCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _squadMovementPool.Count; i++)
            {
                if (_squadMovementPool[i].Playing)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public IReadOnlyList<AudioStreamPlayer3D> SquadMovementPlayers => _squadMovementPool;

    public IReadOnlyList<AudioStreamPlayer> UiSfxPlayers => _uiPool;

    public bool AreWorldStreamsPaused => _areWorldStreamsPaused;

    public IReadOnlyList<string> PlayedCueHistory => _playedCueHistory;

    public string[] GetPlayedCueHistory() => _playedCueHistory.ToArray();

    public AudioStreamPlayer WeatherPlayer => _weatherPlayer;

    public AudioStreamPlayer3D DroneRotorPlayer => _droneRotorPlayer;

    public AudioStreamPlayer3D DroneTransitionPlayer => _droneTransitionPlayer;

    public bool IsDroneRotorPlaying =>
        _droneRotorPlayer != null && _droneRotorPlayer.Playing && !_droneRotorPlayer.StreamPaused;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _commandController = GetNodeOrNull<CommandController>(CommandControllerPath);
        _camera = GetNodeOrNull<Camera3D>(CameraPath);

        _activeWeather = _simulationHost?.CurrentSnapshot?.Weather ?? WeatherCondition.Clear;
        _weatherPlayer = new AudioStreamPlayer
        {
            Name = "WeatherAmbiencePlayer",
            Bus = AmbienceBusName,
            VolumeDb = ResolveWeatherAmbienceVolumeDb(_activeWeather)
        };
        AddChild(_weatherPlayer);
        _weatherPlayer.Finished += OnWeatherFinished;

        InitializeDronePlayers();
        InitializeSquadMovementPool();
        InitializeUiSfxPool();
        LoadWeatherStreams();
        LoadSquadMovementStreams();
        LoadDroneStreams();
        LoadUiStreams();

        if (_commandController != null)
        {
            _lastSelectedSoldierId = _commandController.SelectedSoldierId ?? "";
            _commandController.SelectionChanged += OnSelectionChanged;
        }

        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched += OnStepEventsDispatched;
            _simulationHost.SnapshotChanged += OnSnapshotChanged;
            _simulationHost.PauseChanged += OnPauseChanged;
            _simulationHost.CommandEnqueued += OnCommandEnqueued;
            ApplyPauseState(_simulationHost.IsPaused, playUiCue: false);
            SyncFromSnapshot(_simulationHost.CurrentSnapshot);
        }
    }

    public override void _Process(double delta)
    {
        long t0 = StayBehind.CoreBridge.PerfProbeController.BeginMethodSample();
        try
        {
            ProcessAmbienceAudio();
        }
        finally
        {
            StayBehind.CoreBridge.PerfProbeController.EndMethodSample("AmbienceAndUiAudioPresenter._Process", t0);
        }
    }

    private void ProcessAmbienceAudio()
    {
        if (_simulationHost != null)
        {
            SyncDroneFromSnapshot(_simulationHost.CurrentSnapshot);
        }

        if (_areWorldStreamsPaused)
        {
            if (_weatherPlayer != null && !_weatherPlayer.StreamPaused)
            {
                _weatherPlayer.StreamPaused = true;
            }

            ApplyPauseStateToSquadMovementPool(true);
            ApplyPauseStateToDronePlayers(true);
        }

        EnsureUiSfxPlayersUnpaused();
    }

    public override void _ExitTree()
    {
        if (_weatherPlayer != null)
        {
            _weatherPlayer.Finished -= OnWeatherFinished;
        }

        if (_droneRotorPlayer != null)
        {
            _droneRotorPlayer.Finished -= OnDroneRotorFinished;
        }

        if (_commandController != null)
        {
            _commandController.SelectionChanged -= OnSelectionChanged;
        }

        if (_simulationHost != null)
        {
            _simulationHost.StepEventsDispatched -= OnStepEventsDispatched;
            _simulationHost.SnapshotChanged -= OnSnapshotChanged;
            _simulationHost.PauseChanged -= OnPauseChanged;
            _simulationHost.CommandEnqueued -= OnCommandEnqueued;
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
            WeatherCondition.Clear => "",
            WeatherCondition.Rain => RainWeatherCueKey,
            WeatherCondition.Fog => FogWeatherCueKey,
            WeatherCondition.Snow => SnowWeatherCueKey,
            _ => ""
        };
    }

    /// <summary>
    /// Resolves weather ambience loop gain in dB so Rain sits at half amplitude (-14.5 dB)
    /// while Fog and Snow remain at -8.5 dB.
    /// </summary>
    public static float ResolveWeatherAmbienceVolumeDb(WeatherCondition weather)
    {
        return weather switch
        {
            WeatherCondition.Rain => RainWeatherAmbienceVolumeDb,
            _ => WeatherAmbienceVolumeDb
        };
    }

    public static string ResolveCommandUiCueKey(PlayerCommandDto command) =>
        ResolveUiCueKeyForCommand(command.Kind);

    public static string ResolveUiCueKeyForCommand(PlayerCommandKind kind) =>
        ResolveUiCueKeyForCommandCore(kind);

    public static string ResolveSelectionUiCueKey(
        SimulationSnapshotDto snapshot,
        string previousSelectedId,
        string nextSelectedId) =>
        ResolveSelectionUiCueKeyCore(snapshot, previousSelectedId, nextSelectedId);

    public static string ResolvePauseUiCueKey(bool isPaused) =>
        isPaused ? UiPauseOnCueKey : UiPauseOffCueKey;

    public static float ComputeInitialMovementPhase(string actorId, float intervalSeconds) =>
        ComputeInitialMovementPhaseCore(actorId, intervalSeconds);

    public static float ResolveSquadMovementIntervalSeconds(SoldierSnapshotDto soldier, bool isDragLimpStep = false) =>
        ResolveSquadMovementIntervalSecondsCore(soldier, isDragLimpStep);

    public static float ResolveSquadMovementVolumeDb(SoldierSnapshotDto soldier, bool isLimpScuff = false) =>
        ResolveSquadMovementVolumeDbCore(soldier, isLimpScuff);

    public static List<SquadMovementCue> EvaluateSquadMovementCues(
        SquadMovementTrackerState state,
        SimulationSnapshotDto snapshot,
        Func<Vec3, bool> isPositionOnScreen) =>
        EvaluateSquadMovementCuesCore(state, snapshot, isPositionOnScreen);

    public static DroneAudioEvaluation EvaluateDroneAudioState(
        DroneAudioTrackerState state,
        SimulationSnapshotDto snapshot,
        Func<Vec3, bool> isWorldPositionOnScreen) =>
        EvaluateDroneAudioStateCore(state, snapshot, isWorldPositionOnScreen);

    private AudioStreamPlayer3D CreateSquadBusPlayer3D(string name, float unitSize, float maxDistance)
    {
        var player = new AudioStreamPlayer3D
        {
            Name = name,
            Bus = SquadSfxBusName,
            UnitSize = unitSize,
            MaxDistance = maxDistance,
            MaxDb = 0.0f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
        };
        AddChild(player);
        return player;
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
            ConfigureForwardLoopIfWav(stream);

            if (stream != null)
            {
                _weatherStreams[key] = stream;
            }
        }
    }

    private static void ConfigureForwardLoopIfWav(AudioStream stream)
    {
        if (stream is AudioStreamWav wavStream)
        {
            wavStream.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wavStream.LoopBegin = 0;
            if (wavStream.MixRate > 0 && wavStream.GetLength() > 0.0)
            {
                wavStream.LoopEnd = (int)Math.Round(wavStream.GetLength() * wavStream.MixRate);
            }
        }
    }

    private static void LoadStreamGroup(
        (string Key, string Path)[] entries,
        Dictionary<string, AudioStream> target)
    {
        for (int i = 0; i < entries.Length; i++)
        {
            var (key, path) = entries[i];
            if (!ResourceLoader.Exists(path))
            {
                continue;
            }

            var stream = ResourceLoader.Load<AudioStream>(path);
            if (stream != null)
            {
                target[key] = stream;
            }
        }
    }

    private void OnPauseChanged(bool isPaused)
    {
        ApplyPauseState(isPaused, playUiCue: true);
    }

    private void ApplyPauseState(bool isPaused, bool playUiCue)
    {
        _areWorldStreamsPaused = isPaused;
        ApplyPauseStateToSquadMovementPool(isPaused);
        ApplyPauseStateToDronePlayers(isPaused);
        EnsureUiSfxPlayersUnpaused();

        if (!isPaused)
        {
            ResumePendingDroneAudioOnUnpause();
        }

        if (_weatherPlayer != null)
        {
            _weatherPlayer.StreamPaused = isPaused;
            if (!isPaused &&
                !string.IsNullOrEmpty(_activeWeatherCueKey) &&
                !_weatherPlayer.Playing &&
                _weatherStreams.TryGetValue(_activeWeatherCueKey, out var stream))
            {
                StartWeatherPlayback(stream, _activeWeather);
            }
        }

        if (playUiCue)
        {
            PlayUiCue(ResolvePauseUiCueKey(isPaused));
        }
    }

    private void EnsureUiSfxPlayersUnpaused()
    {
        for (int i = 0; i < _uiPool.Count; i++)
        {
            if (_uiPool[i].StreamPaused)
            {
                _uiPool[i].StreamPaused = false;
            }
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
            StartWeatherPlayback(stream, _activeWeather);
        }
    }

    private void SyncFromSnapshot(SimulationSnapshotDto snapshot)
    {
        SyncWeatherFromSnapshot(snapshot);
        SyncSquadMovementFromSnapshot(snapshot);
        SyncDroneFromSnapshot(snapshot);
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
            _activeWeather = snapshot?.Weather ?? WeatherCondition.Clear;
            if (_weatherPlayer.Playing)
            {
                _weatherPlayer.Stop();
            }

            _weatherPlayer.StreamPaused = _areWorldStreamsPaused;
            return;
        }

        _activeWeather = snapshot.Weather;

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
                StartWeatherPlayback(stream, _activeWeather);
            }

            return;
        }

        _weatherPlayer.VolumeDb = ResolveWeatherAmbienceVolumeDb(_activeWeather);

        if (!_areWorldStreamsPaused &&
            !_weatherPlayer.Playing &&
            _weatherStreams.TryGetValue(targetKey, out var activeStream))
        {
            StartWeatherPlayback(activeStream, _activeWeather);
        }
    }

    private bool IsSimPositionOnScreen(Vec3 simPos)
    {
        if (_camera == null)
        {
            return false;
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(
            GetWorld3D()?.DirectSpaceState,
            simPos.X,
            simPos.Z);
        return _camera.IsPositionInFrustum(new Vector3(simPos.X, groundY + 0.9f, simPos.Z));
    }

    private bool IsWorldPositionOnScreen(Vec3 worldPos)
    {
        if (_camera == null)
        {
            return false;
        }

        return _camera.IsPositionInFrustum(new Vector3(worldPos.X, worldPos.Y, worldPos.Z));
    }

    private static Vec3 ResolveDroneWorldPosition(DroneSnapshotDto drone) =>
        new Vec3(drone.Position.X, SpatialSensorService.DroneAltitude, drone.Position.Z);

    private void StartWeatherPlayback(AudioStream stream, WeatherCondition weather)
    {
        if (_weatherPlayer == null || stream == null)
        {
            return;
        }

        _weatherPlayer.Stream = stream;
        _weatherPlayer.VolumeDb = ResolveWeatherAmbienceVolumeDb(weather);
        _weatherPlayer.StreamPaused = _areWorldStreamsPaused;
        _weatherPlayer.Play();
        _weatherPlayer.StreamPaused = _areWorldStreamsPaused;
    }
}
