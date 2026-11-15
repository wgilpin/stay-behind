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

    /// <summary>
    /// Tracks drone airborne transition history and scenario reset detection across snapshots.
    /// </summary>
    public sealed class DroneAudioTrackerState
    {
        public bool HasInitialized { get; set; }
        public float LastElapsedSeconds { get; set; } = -1.0f;
        public PatrolGoalKind LastPatrolGoal { get; set; } = PatrolGoalKind.Bivouac;
        public bool WasAirborne { get; set; }
        public DroneFlightMode LastFlightMode { get; set; } = DroneFlightMode.Grounded;

        public void Reset()
        {
            HasInitialized = false;
            LastElapsedSeconds = -1.0f;
            LastPatrolGoal = PatrolGoalKind.Bivouac;
            WasAirborne = false;
            LastFlightMode = DroneFlightMode.Grounded;
        }
    }

    /// <summary>
    /// Immutable evaluation of 3D drone rotor loop and takeoff/land transition audio state.
    /// </summary>
    public readonly struct DroneAudioEvaluation
    {
        public DroneAudioEvaluation(
            bool isRotorActive,
            Vec3 worldPosition,
            float pitchScale,
            float volumeDb,
            string transitionCueKey,
            DroneFlightMode flightMode)
        {
            IsRotorActive = isRotorActive;
            WorldPosition = worldPosition;
            PitchScale = pitchScale;
            VolumeDb = volumeDb;
            TransitionCueKey = transitionCueKey ?? "";
            FlightMode = flightMode;
        }

        public bool IsRotorActive { get; }
        public Vec3 WorldPosition { get; }
        public float PitchScale { get; }
        public float VolumeDb { get; }
        public string TransitionCueKey { get; }
        public DroneFlightMode FlightMode { get; }
    }

    /// <summary>
    /// Tracks per-soldier positions, phase accumulators, cue variant cycling, and limp step alternation.
    /// </summary>
    public sealed class SquadMovementTrackerState
    {
        public float LastElapsedSeconds { get; set; } = -1.0f;
        public Dictionary<string, Vec3> PreviousPositions { get; } = new();
        public Dictionary<string, float> PhaseAccumulators { get; } = new();
        public Dictionary<string, int> VariantIndices { get; } = new();
        public Dictionary<string, bool> LimpDragStepNext { get; } = new();

        public void Reset()
        {
            LastElapsedSeconds = -1.0f;
            PreviousPositions.Clear();
            PhaseAccumulators.Clear();
            VariantIndices.Clear();
            LimpDragStepNext.Clear();
        }
    }

    /// <summary>
    /// Immutable description of a single resolved on-screen squad movement cue.
    /// </summary>
    public readonly struct SquadMovementCue
    {
        public SquadMovementCue(
            string actorId,
            string cueKey,
            Vec3 position,
            float intervalSeconds,
            float volumeDb,
            bool isSprintCadence,
            bool isLimpScuff,
            SoldierStance stance)
        {
            ActorId = actorId;
            CueKey = cueKey;
            Position = position;
            IntervalSeconds = intervalSeconds;
            VolumeDb = volumeDb;
            IsSprintCadence = isSprintCadence;
            IsLimpScuff = isLimpScuff;
            Stance = stance;
        }

        public string ActorId { get; }
        public string CueKey { get; }
        public Vec3 Position { get; }
        public float IntervalSeconds { get; }
        public float VolumeDb { get; }
        public bool IsSprintCadence { get; }
        public bool IsLimpScuff { get; }
        public SoldierStance Stance { get; }
    }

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

    /// <summary>
    /// Maps an accepted PlayerCommandDto to its crisp UiSfx cue key (empty for SetWeather).
    /// </summary>
    public static string ResolveCommandUiCueKey(PlayerCommandDto command)
    {
        return ResolveUiCueKeyForCommand(command.Kind);
    }

    /// <summary>
    /// Maps a PlayerCommandKind to its UiSfx cue key (empty for SetWeather).
    /// </summary>
    public static string ResolveUiCueKeyForCommand(PlayerCommandKind kind)
    {
        return kind switch
        {
            PlayerCommandKind.MoveSoldier => UiOrderMoveCueKey,
            PlayerCommandKind.SetSprint => UiOrderMoveCueKey,
            PlayerCommandKind.CacheBergens => UiOrderMoveCueKey,
            PlayerCommandKind.Revive => UiOrderMoveCueKey,
            PlayerCommandKind.Extract => UiOrderMoveCueKey,
            PlayerCommandKind.RetreatMapEdge => UiOrderMoveCueKey,
            PlayerCommandKind.PilotDrone => UiOrderMoveCueKey,
            PlayerCommandKind.GroundDrone => UiOrderMoveCueKey,
            PlayerCommandKind.Interact => UiOrderMoveCueKey,
            PlayerCommandKind.RetrieveBergens => UiOrderMoveCueKey,
            PlayerCommandKind.AttackTarget => UiOrderAttackCueKey,
            PlayerCommandKind.SetStance => UiStanceCueKey,
            PlayerCommandKind.SetSquadRoe => UiRoeCueKey,
            PlayerCommandKind.SetWeather => "",
            _ => ""
        };
    }

    /// <summary>
    /// Resolves selection UI feedback while suppressing redundant re-selects,
    /// empty-ground clicks with no prior selection, and 0-HP casualty auto-deselects.
    /// </summary>
    public static string ResolveSelectionUiCueKey(
        SimulationSnapshotDto snapshot,
        string previousSelectedId,
        string nextSelectedId)
    {
        string prev = previousSelectedId ?? "";
        string next = nextSelectedId ?? "";
        if (string.Equals(prev, next, StringComparison.Ordinal))
        {
            return "";
        }

        if (!string.IsNullOrEmpty(next))
        {
            return IsSoldierAlive(snapshot, next) ? UiSelectCueKey : "";
        }

        return IsSoldierAlive(snapshot, prev) ? UiSelectCueKey : "";
    }

    /// <summary>
    /// Maps a Spacebar pause toggle state to its distinct UiSfx engage/resume cue key.
    /// </summary>
    public static string ResolvePauseUiCueKey(bool isPaused)
    {
        return isPaused ? UiPauseOnCueKey : UiPauseOffCueKey;
    }

    private static bool IsSoldierAlive(SimulationSnapshotDto snapshot, string actorId)
    {
        if (snapshot?.Soldiers == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Id == actorId)
            {
                return snapshot.Soldiers[i].Hp > 0;
            }
        }

        return false;
    }

    /// <summary>
    /// Computes a deterministic per-soldier initial phase offset in [0, intervalSeconds)
    /// so squadmates moving together do not step in unison.
    /// </summary>
    public static float ComputeInitialMovementPhase(string actorId, float intervalSeconds)
    {
        if (intervalSeconds <= 0.0f)
        {
            return 0.0f;
        }

        uint hash = 2166136261u;
        if (!string.IsNullOrEmpty(actorId))
        {
            for (int i = 0; i < actorId.Length; i++)
            {
                hash ^= actorId[i];
                hash *= 16777619u;
            }
        }

        float unit = (hash % 997u) / 997.0f;
        return unit * intervalSeconds;
    }

    /// <summary>
    /// Resolves step/crawl interval seconds from stance, sprint, bergen weight, and wounded HP ratio.
    /// </summary>
    public static float ResolveSquadMovementIntervalSeconds(SoldierSnapshotDto soldier, bool isDragLimpStep = false)
    {
        float interval = soldier.Stance switch
        {
            SoldierStance.Prone => SquadCrawlIntervalSeconds,
            SoldierStance.Kneeling => SquadCrouchIntervalSeconds,
            _ => soldier.IsSprinting ? SquadSprintIntervalSeconds : SquadWalkIntervalSeconds
        };

        if (soldier.CarryingBergen && soldier.Stance != SoldierStance.Prone)
        {
            interval *= SquadBergenCadenceSlowdownMultiplier;
        }

        if (soldier.HpRatio <= SquadWoundedLimpThresholdHpRatio)
        {
            float clampedHp = Math.Clamp(soldier.HpRatio, 0.25f, 1.0f);
            // Scale speed between 0.475x at 25% HP (~2.1x slower) and 0.65x at 50% HP (~1.54x slower).
            float speedFactor = 0.30f + 0.70f * clampedHp;
            interval /= speedFactor;

            if (soldier.Stance != SoldierStance.Prone)
            {
                interval *= isDragLimpStep ? 1.28f : 0.72f;
            }
        }

        return interval;
    }

    /// <summary>
    /// Resolves relative gain in dB for the soldier's stance, pace, load, and limp scuff state.
    /// </summary>
    public static float ResolveSquadMovementVolumeDb(SoldierSnapshotDto soldier, bool isLimpScuff = false)
    {
        if (soldier.Stance == SoldierStance.Prone)
        {
            return SquadCrawlVolumeDb;
        }

        if (soldier.Stance == SoldierStance.Kneeling)
        {
            return isLimpScuff ? SquadCrouchVolumeDb - 0.5f : SquadCrouchVolumeDb;
        }

        if (isLimpScuff)
        {
            return SquadLimpScuffVolumeDb;
        }

        if (soldier.IsSprinting)
        {
            return SquadSprintVolumeDb;
        }

        return soldier.CarryingBergen ? SquadBergenVolumeDb : SquadStandingVolumeDb;
    }

    /// <summary>
    /// Evaluates one simulation snapshot delta to emit staggered, stance/pace/limp-matched
    /// 3D movement cues exclusively for living, displaced, on-screen squadmates.
    /// </summary>
    public static List<SquadMovementCue> EvaluateSquadMovementCues(
        SquadMovementTrackerState state,
        SimulationSnapshotDto snapshot,
        Func<Vec3, bool> isPositionOnScreen)
    {
        var cues = new List<SquadMovementCue>();
        if (state == null || snapshot == null || snapshot.Soldiers == null)
        {
            return cues;
        }

        bool hasPriorSnapshot = state.LastElapsedSeconds >= 0.0f;
        if (hasPriorSnapshot && snapshot.ElapsedSeconds < state.LastElapsedSeconds - 1e-4f)
        {
            state.Reset();
            hasPriorSnapshot = false;
        }

        float snapshotDt = hasPriorSnapshot
            ? Math.Max(0.0f, snapshot.ElapsedSeconds - state.LastElapsedSeconds)
            : 0.0f;

        if (hasPriorSnapshot && snapshotDt <= 1e-6f)
        {
            return cues;
        }

        state.LastElapsedSeconds = snapshot.ElapsedSeconds;

        if (snapshot.Outcome != MissionOutcomeKind.InProgress)
        {
            return cues;
        }

        if (!hasPriorSnapshot)
        {
            SeedInitialSoldiers(state, snapshot.Soldiers);
            return cues;
        }

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (string.IsNullOrEmpty(soldier.Id))
            {
                continue;
            }

            if (!state.PreviousPositions.TryGetValue(soldier.Id, out Vec3 prevPos))
            {
                SeedSoldier(state, soldier);
                continue;
            }

            float dx = soldier.Position.X - prevPos.X;
            float dz = soldier.Position.Z - prevPos.Z;
            float distSq = dx * dx + dz * dz;
            state.PreviousPositions[soldier.Id] = soldier.Position;

            if (soldier.Hp <= 0 || distSq <= SquadMovementMinDisplacementSq)
            {
                continue;
            }

            bool isLimping = soldier.HpRatio <= SquadWoundedLimpThresholdHpRatio && soldier.Stance != SoldierStance.Prone;
            bool isDragLimpStep = isLimping && state.LimpDragStepNext.TryGetValue(soldier.Id, out bool dragNext) && dragNext;
            if (!isLimping)
            {
                state.LimpDragStepNext[soldier.Id] = false;
            }

            float interval = ResolveSquadMovementIntervalSeconds(soldier, isDragLimpStep);
            float acc = state.PhaseAccumulators.TryGetValue(soldier.Id, out float existingAcc)
                ? existingAcc
                : ComputeInitialMovementPhase(soldier.Id, interval);
            acc += snapshotDt;

            if (acc < interval)
            {
                state.PhaseAccumulators[soldier.Id] = acc;
                continue;
            }

            acc = (acc - interval) % interval;
            state.PhaseAccumulators[soldier.Id] = acc;

            if (isLimping)
            {
                state.LimpDragStepNext[soldier.Id] = !isDragLimpStep;
            }

            bool onScreen = isPositionOnScreen != null && isPositionOnScreen(soldier.Position);
            if (!onScreen)
            {
                continue;
            }

            bool emitLimpScuff = isLimping && isDragLimpStep;
            string cueKey = ResolveSquadMovementCueKey(state, soldier.Id, soldier.Stance, emitLimpScuff);
            float volumeDb = ResolveSquadMovementVolumeDb(soldier, emitLimpScuff);
            bool isSprintCadence = soldier.Stance == SoldierStance.Standing && soldier.IsSprinting && !isLimping;

            cues.Add(new SquadMovementCue(
                soldier.Id,
                cueKey,
                soldier.Position,
                interval,
                volumeDb,
                isSprintCadence,
                emitLimpScuff,
                soldier.Stance));
        }

        return cues;
    }

    private static void SeedInitialSoldiers(SquadMovementTrackerState state, SoldierSnapshotDto[] soldiers)
    {
        for (int i = 0; i < soldiers.Length; i++)
        {
            SeedSoldier(state, soldiers[i]);
        }
    }

    private static void SeedSoldier(SquadMovementTrackerState state, SoldierSnapshotDto soldier)
    {
        if (string.IsNullOrEmpty(soldier.Id))
        {
            return;
        }

        state.PreviousPositions[soldier.Id] = soldier.Position;
        if (!state.PhaseAccumulators.ContainsKey(soldier.Id))
        {
            float initialInterval = ResolveSquadMovementIntervalSeconds(soldier, isDragLimpStep: false);
            state.PhaseAccumulators[soldier.Id] = ComputeInitialMovementPhase(soldier.Id, initialInterval);
        }
    }

    private static string ResolveSquadMovementCueKey(
        SquadMovementTrackerState state,
        string actorId,
        SoldierStance stance,
        bool isLimpScuff)
    {
        if (isLimpScuff)
        {
            return LimpScuffCueKey;
        }

        (string Key, string Path)[] family = stance switch
        {
            SoldierStance.Prone => SquadCrawlCuePaths,
            SoldierStance.Kneeling => SquadCrouchCuePaths,
            _ => SquadFootstepCuePaths
        };

        int variantIdx = state.VariantIndices.TryGetValue(actorId, out int idx) ? idx : 0;
        string cueKey = family[variantIdx % family.Length].Key;
        state.VariantIndices[actorId] = variantIdx + 1;
        return cueKey;
    }

    /// <summary>
    /// Evaluates visible 3D drone rotor hum activity, altitude-accurate world position,
    /// flight-mode pitch scaling, and one-shot takeoff/land transitions across snapshots.
    /// </summary>
    public static DroneAudioEvaluation EvaluateDroneAudioState(
        DroneAudioTrackerState state,
        SimulationSnapshotDto snapshot,
        Func<Vec3, bool> isWorldPositionOnScreen)
    {
        if (state == null || snapshot == null)
        {
            return new DroneAudioEvaluation(
                false,
                new Vec3(0.0f, 0.0f, 0.0f),
                DroneHoverLockedPitchScale,
                DroneRotorVolumeDb,
                "",
                DroneFlightMode.Grounded);
        }

        bool isScenarioReset =
            state.HasInitialized &&
            (snapshot.ElapsedSeconds < state.LastElapsedSeconds - 1e-4f ||
             snapshot.PatrolGoal != state.LastPatrolGoal);
        if (isScenarioReset)
        {
            state.Reset();
        }

        bool hasDrone = snapshot.HasDrone;
        var drone = hasDrone ? snapshot.Drone : DroneSnapshotDto.Empty;
        Vec3 worldPosition = hasDrone
            ? new Vec3(drone.Position.X, SpatialSensorService.DroneAltitude, drone.Position.Z)
            : new Vec3(0.0f, 0.0f, 0.0f);

        bool isInProgress = snapshot.Outcome == MissionOutcomeKind.InProgress;
        bool isAirborne =
            hasDrone &&
            isInProgress &&
            (drone.FlightMode == DroneFlightMode.Piloted ||
             drone.FlightMode == DroneFlightMode.HoverLocked) &&
            drone.Battery > 0.0f;

        bool isDroneOnScreen =
            hasDrone &&
            isWorldPositionOnScreen != null &&
            isWorldPositionOnScreen(worldPosition);

        string transitionCueKey = "";
        if (!state.HasInitialized)
        {
            state.HasInitialized = true;
        }
        else if (isInProgress && hasDrone)
        {
            if (!state.WasAirborne && isAirborne && isDroneOnScreen)
            {
                transitionCueKey = DroneTakeoffCueKey;
            }
            else if (state.WasAirborne && !isAirborne && isDroneOnScreen)
            {
                transitionCueKey = DroneLandCueKey;
            }
        }

        state.LastElapsedSeconds = snapshot.ElapsedSeconds;
        state.LastPatrolGoal = snapshot.PatrolGoal;
        state.WasAirborne = isAirborne;
        state.LastFlightMode = drone.FlightMode;

        bool isRotorActive = isAirborne && isDroneOnScreen;
        float pitchScale = drone.FlightMode == DroneFlightMode.Piloted
            ? DronePilotedPitchScale
            : DroneHoverLockedPitchScale;

        return new DroneAudioEvaluation(
            isRotorActive,
            worldPosition,
            pitchScale,
            DroneRotorVolumeDb,
            transitionCueKey,
            drone.FlightMode);
    }

    private void InitializeDronePlayers()
    {
        _droneRotorPlayer = CreateDroneAudioPlayer3D("DroneRotor3DPlayer");
        _droneRotorPlayer.Finished += OnDroneRotorFinished;
        _droneTransitionPlayer = CreateDroneAudioPlayer3D("DroneTransition3DPlayer");
    }

    private AudioStreamPlayer3D CreateDroneAudioPlayer3D(string name)
    {
        var player = new AudioStreamPlayer3D
        {
            Name = name,
            Bus = SquadSfxBusName,
            UnitSize = DroneRotorUnitSize,
            MaxDistance = DroneRotorMaxDistance,
            MaxDb = 0.0f,
            AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
        };
        AddChild(player);
        return player;
    }

    private void InitializeSquadMovementPool()
    {
        int count = Math.Max(1, SquadMovementPoolSize);
        for (int i = 0; i < count; i++)
        {
            var player = new AudioStreamPlayer3D
            {
                Name = $"SquadMovement3D_{i}",
                Bus = SquadSfxBusName,
                UnitSize = SquadMovementUnitSize,
                MaxDistance = SquadMovementMaxDistance,
                MaxDb = 0.0f,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
            };
            AddChild(player);
            _squadMovementPool.Add(player);
        }
    }

    private void InitializeUiSfxPool()
    {
        for (int i = 0; i < UiPoolSize; i++)
        {
            var player = new AudioStreamPlayer
            {
                Name = $"UiSfx2D_{i}",
                Bus = UiSfxBusName,
                VolumeDb = UiSfxVolumeDb,
                StreamPaused = false
            };
            AddChild(player);
            _uiPool.Add(player);
        }
    }

    private void LoadUiStreams()
    {
        LoadStreamGroup(UiCuePaths, _uiStreams);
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

    private void LoadDroneStreams()
    {
        LoadStreamGroup(DroneCuePaths, _droneStreams);
        if (_droneStreams.TryGetValue(DroneRotorLoopCueKey, out var rotorStream))
        {
            ConfigureForwardLoopIfWav(rotorStream);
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

    private void LoadSquadMovementStreams()
    {
        LoadStreamGroup(SquadFootstepCuePaths, _squadMovementStreams);
        LoadStreamGroup(SquadCrouchCuePaths, _squadMovementStreams);
        LoadStreamGroup(SquadCrawlCuePaths, _squadMovementStreams);
        LoadStreamGroup(SquadLimpCuePaths, _squadMovementStreams);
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
            if (!string.IsNullOrEmpty(_pendingPausedDroneTransitionCueKey))
            {
                string queuedCue = _pendingPausedDroneTransitionCueKey;
                Vec3 queuedPos = _pendingPausedDroneTransitionWorldPos;
                _pendingPausedDroneTransitionCueKey = "";
                PlayDroneTransitionCueImmediate(queuedCue, queuedPos);
            }

            if (_isDroneRotorExpectedActive &&
                _droneRotorPlayer != null &&
                !_droneRotorPlayer.Playing &&
                _droneStreams.TryGetValue(DroneRotorLoopCueKey, out var rotorStream))
            {
                StartDroneRotorPlayback(rotorStream, _lastDroneWorldPosition, _lastDronePitchScale, _lastDroneVolumeDb);
            }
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

    private void OnCommandEnqueued(PlayerCommandDto command)
    {
        PlayUiCue(ResolveCommandUiCueKey(command));
    }

    private void OnSelectionChanged(string actorId)
    {
        string nextSelected = actorId ?? "";
        string cueKey = ResolveSelectionUiCueKey(
            _simulationHost?.CurrentSnapshot,
            _lastSelectedSoldierId,
            nextSelected);
        _lastSelectedSoldierId = nextSelected;
        PlayUiCue(cueKey);
    }

    private void PlayUiCue(string cueKey)
    {
        if (string.IsNullOrEmpty(cueKey))
        {
            return;
        }

        _playedCueHistory.Add(cueKey);

        if (_uiPool.Count == 0 || !_uiStreams.TryGetValue(cueKey, out var stream))
        {
            return;
        }

        var player = _uiPool[_nextUiPoolIndex];
        _nextUiPoolIndex = (_nextUiPoolIndex + 1) % _uiPool.Count;

        player.Stop();
        player.Stream = stream;
        player.VolumeDb = UiSfxVolumeDb;
        player.PitchScale = 1.0f;
        player.StreamPaused = false;
        player.Play();
        player.StreamPaused = false;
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

    private void ApplyPauseStateToDronePlayers(bool isPaused)
    {
        if (_droneRotorPlayer != null && _droneRotorPlayer.StreamPaused != isPaused)
        {
            _droneRotorPlayer.StreamPaused = isPaused;
        }

        if (_droneTransitionPlayer != null && _droneTransitionPlayer.StreamPaused != isPaused)
        {
            _droneTransitionPlayer.StreamPaused = isPaused;
        }
    }

    private void OnDroneRotorFinished()
    {
        if (!_areWorldStreamsPaused &&
            _isDroneRotorExpectedActive &&
            _droneRotorPlayer != null &&
            _droneStreams.TryGetValue(DroneRotorLoopCueKey, out var stream))
        {
            StartDroneRotorPlayback(stream, _lastDroneWorldPosition, _lastDronePitchScale, _lastDroneVolumeDb);
        }
    }

    private void ApplyPauseStateToSquadMovementPool(bool isPaused)
    {
        for (int i = 0; i < _squadMovementPool.Count; i++)
        {
            if (_squadMovementPool[i].StreamPaused != isPaused)
            {
                _squadMovementPool[i].StreamPaused = isPaused;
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

    private void SyncSquadMovementFromSnapshot(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        bool isScenarioReset =
            _squadMovementTracker.LastElapsedSeconds >= 0.0f &&
            snapshot.ElapsedSeconds < _squadMovementTracker.LastElapsedSeconds - 1e-4f;
        if (isScenarioReset)
        {
            StopAllSquadMovementPlayers();
            _squadMovementTracker.Reset();
        }

        if (_areWorldStreamsPaused)
        {
            return;
        }

        var cues = EvaluateSquadMovementCues(_squadMovementTracker, snapshot, IsSimPositionOnScreen);
        for (int i = 0; i < cues.Count; i++)
        {
            PlaySquadMovementCue(cues[i]);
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

    private void PlaySquadMovementCue(SquadMovementCue cue)
    {
        _playedCueHistory.Add(cue.CueKey);

        if (_squadMovementPool.Count == 0 || !_squadMovementStreams.TryGetValue(cue.CueKey, out var stream))
        {
            return;
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(
            GetWorld3D()?.DirectSpaceState,
            cue.Position.X,
            cue.Position.Z);

        var player = _squadMovementPool[_nextSquadMovementPoolIndex];
        _nextSquadMovementPoolIndex = (_nextSquadMovementPoolIndex + 1) % _squadMovementPool.Count;

        player.Stop();
        player.Stream = stream;
        player.VolumeDb = cue.VolumeDb;
        player.GlobalPosition = new Vector3(cue.Position.X, groundY + SquadMovementHeightOffsetY, cue.Position.Z);
        player.PitchScale = cue.IsLimpScuff
            ? 0.90f + Random.Shared.NextSingle() * 0.08f
            : 0.94f + Random.Shared.NextSingle() * 0.12f;
        player.StreamPaused = _areWorldStreamsPaused;
        player.Play();
        player.StreamPaused = _areWorldStreamsPaused;
    }

    private void StopAllSquadMovementPlayers()
    {
        for (int i = 0; i < _squadMovementPool.Count; i++)
        {
            if (_squadMovementPool[i].Playing)
            {
                _squadMovementPool[i].Stop();
            }

            _squadMovementPool[i].StreamPaused = _areWorldStreamsPaused;
        }
    }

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

    private void SyncDroneFromSnapshot(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        bool isScenarioReset =
            _droneAudioTracker.HasInitialized &&
            (snapshot.ElapsedSeconds < _droneAudioTracker.LastElapsedSeconds - 1e-4f ||
             snapshot.PatrolGoal != _droneAudioTracker.LastPatrolGoal);
        if (isScenarioReset)
        {
            StopDronePlayers();
        }

        var eval = EvaluateDroneAudioState(_droneAudioTracker, snapshot, IsWorldPositionOnScreen);
        _isDroneRotorExpectedActive = eval.IsRotorActive;
        _lastDroneWorldPosition = eval.WorldPosition;
        _lastDronePitchScale = eval.PitchScale;
        _lastDroneVolumeDb = eval.VolumeDb;

        if (!string.IsNullOrEmpty(eval.TransitionCueKey))
        {
            PlayDroneTransitionCue(eval.TransitionCueKey, eval.WorldPosition);
        }

        if (_droneRotorPlayer == null)
        {
            return;
        }

        if (!eval.IsRotorActive)
        {
            if (_droneRotorPlayer.Playing)
            {
                _droneRotorPlayer.Stop();
            }

            _droneRotorPlayer.StreamPaused = _areWorldStreamsPaused;
            return;
        }

        _droneRotorPlayer.GlobalPosition = new Vector3(eval.WorldPosition.X, eval.WorldPosition.Y, eval.WorldPosition.Z);
        _droneRotorPlayer.PitchScale = eval.PitchScale;
        _droneRotorPlayer.VolumeDb = eval.VolumeDb;

        if (!_areWorldStreamsPaused &&
            !_droneRotorPlayer.Playing &&
            _droneStreams.TryGetValue(DroneRotorLoopCueKey, out var rotorStream))
        {
            StartDroneRotorPlayback(rotorStream, eval.WorldPosition, eval.PitchScale, eval.VolumeDb);
        }
        else
        {
            _droneRotorPlayer.StreamPaused = _areWorldStreamsPaused;
        }
    }

    private bool IsWorldPositionOnScreen(Vec3 worldPos)
    {
        if (_camera == null)
        {
            return false;
        }

        return _camera.IsPositionInFrustum(new Vector3(worldPos.X, worldPos.Y, worldPos.Z));
    }

    private void PlayDroneTransitionCue(string cueKey, Vec3 worldPos)
    {
        _playedCueHistory.Add(cueKey);

        if (_areWorldStreamsPaused)
        {
            _pendingPausedDroneTransitionCueKey = cueKey;
            _pendingPausedDroneTransitionWorldPos = worldPos;
            if (_droneTransitionPlayer != null)
            {
                _droneTransitionPlayer.StreamPaused = true;
            }
            return;
        }

        _pendingPausedDroneTransitionCueKey = "";
        PlayDroneTransitionCueImmediate(cueKey, worldPos);
    }

    private void PlayDroneTransitionCueImmediate(string cueKey, Vec3 worldPos)
    {
        if (_droneTransitionPlayer == null || !_droneStreams.TryGetValue(cueKey, out var stream))
        {
            return;
        }

        _droneTransitionPlayer.Stop();
        _droneTransitionPlayer.Stream = stream;
        _droneTransitionPlayer.VolumeDb = DroneTransitionVolumeDb;
        _droneTransitionPlayer.PitchScale = 1.0f;
        _droneTransitionPlayer.GlobalPosition = new Vector3(worldPos.X, worldPos.Y, worldPos.Z);
        _droneTransitionPlayer.StreamPaused = false;
        _droneTransitionPlayer.Play();
    }

    private void StartDroneRotorPlayback(AudioStream stream, Vec3 worldPos, float pitchScale, float volumeDb)
    {
        if (_droneRotorPlayer == null || stream == null || _areWorldStreamsPaused)
        {
            return;
        }

        _droneRotorPlayer.Stream = stream;
        _droneRotorPlayer.GlobalPosition = new Vector3(worldPos.X, worldPos.Y, worldPos.Z);
        _droneRotorPlayer.PitchScale = pitchScale;
        _droneRotorPlayer.VolumeDb = volumeDb;
        _droneRotorPlayer.StreamPaused = false;
        _droneRotorPlayer.Play();
    }

    private void StopDronePlayers()
    {
        _isDroneRotorExpectedActive = false;
        _pendingPausedDroneTransitionCueKey = "";

        if (_droneRotorPlayer != null)
        {
            if (_droneRotorPlayer.Playing)
            {
                _droneRotorPlayer.Stop();
            }

            _droneRotorPlayer.StreamPaused = _areWorldStreamsPaused;
        }

        if (_droneTransitionPlayer != null)
        {
            if (_droneTransitionPlayer.Playing)
            {
                _droneTransitionPlayer.Stop();
            }

            _droneTransitionPlayer.StreamPaused = _areWorldStreamsPaused;
        }
    }
}
