using Godot;
using StayBehind.Core;
using System;

namespace StayBehind.Presentation;

public partial class AmbienceAndUiAudioPresenter
{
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
    /// Maps a PlayerCommandKind to its UiSfx cue key (empty for SetWeather).
    /// </summary>
    private static string ResolveUiCueKeyForCommandCore(PlayerCommandKind kind)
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
            PlayerCommandKind.UseKitItem => UiOrderMoveCueKey,
            PlayerCommandKind.AttackTarget => UiOrderAttackCueKey,
            PlayerCommandKind.ThrowGrenade => UiOrderAttackCueKey,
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
    private static string ResolveSelectionUiCueKeyCore(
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
    /// Evaluates visible 3D drone rotor hum activity, altitude-accurate world position,
    /// flight-mode pitch scaling, and one-shot takeoff/land transitions across snapshots.
    /// </summary>
    private static DroneAudioEvaluation EvaluateDroneAudioStateCore(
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
            ? ResolveDroneWorldPosition(drone)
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
        _droneRotorPlayer = CreateSquadBusPlayer3D("DroneRotor3DPlayer", DroneRotorUnitSize, DroneRotorMaxDistance);
        _droneRotorPlayer.Finished += OnDroneRotorFinished;
        _droneTransitionPlayer = CreateSquadBusPlayer3D("DroneTransition3DPlayer", DroneRotorUnitSize, DroneRotorMaxDistance);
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

    private void LoadDroneStreams()
    {
        LoadStreamGroup(DroneCuePaths, _droneStreams);
        if (_droneStreams.TryGetValue(DroneRotorLoopCueKey, out var rotorStream))
        {
            ConfigureForwardLoopIfWav(rotorStream);
        }
    }

    private void ResumePendingDroneAudioOnUnpause()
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

    private void OnCommandEnqueued(PlayerCommandDto command)
    {
        PlayUiCue(ResolveCommandUiCueKey(command));
    }

    private void OnSelectionChanged(string actorId)
    {
        string nextSelected = actorId ?? "";
        string cueKey = ResolveSelectionUiCueKeyCore(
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

        var eval = EvaluateDroneAudioStateCore(_droneAudioTracker, snapshot, IsWorldPositionOnScreen);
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
