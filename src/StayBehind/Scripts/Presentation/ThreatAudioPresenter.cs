using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Spatializes off-screen and unseen threat audio cues (Bivouac campfire loop,
/// staggered patrol footsteps, distant patrol gunfire, and QRF wave arrivals) on
/// the ThreatCues bus without ever altering PatrolActor visibility or colliders.
/// </summary>
public partial class ThreatAudioPresenter : Node3D
{
    public const string ThreatCuesBusName = "ThreatCues";
    public const string CampfireCueKey = "sfx_campfire_crackle";
    public const float CampfireHeightOffsetY = 0.35f;
    public const float CampfireUnitSize = 7.0f;
    public const float CampfireMaxDistance = 38.0f;

    public const float FootstepHeightOffsetY = 0.12f;
    public const float FootstepUnitSize = 5.5f;
    public const float FootstepMaxDistance = 36.0f;
    public const float FootstepWalkIntervalSeconds = 0.52f;
    public const float FootstepSprintIntervalSeconds = 0.34f;
    public const float FootstepMinDisplacementSq = 1e-7f;

    public const string DistantGunfireCueKey = "sfx_patrol_distant_fire";
    public const string DistantGunfireAltCueKey = "sfx_patrol_distant_fire_2";
    public const float DistantGunfireHeightOffsetY = 1.1f;
    public const float DistantGunfireUnitSize = 13.0f;
    public const float DistantGunfireMaxDistance = 85.0f;

    public const string QrfWaveArrivalCueKey = "sfx_qrf_wave_arrival";
    public const float QrfWaveArrivalHeightOffsetY = 1.4f;
    public const float QrfWaveArrivalUnitSize = 18.0f;
    public const float QrfWaveArrivalMaxDistance = 120.0f;

    private const string CampfireWavPath = "res://Assets/Audio/sfx_campfire_crackle.wav";
    private const string QrfWaveArrivalWavPath = "res://Assets/Audio/sfx_patrol_distant_fire.wav";

    private static readonly (string Key, string Path)[] FootstepCuePaths =
    {
        ("sfx_patrol_footstep_1", "res://Assets/Audio/sfx_patrol_footstep_1.wav"),
        ("sfx_patrol_footstep_2", "res://Assets/Audio/sfx_patrol_footstep_2.wav"),
        ("sfx_patrol_footstep_3", "res://Assets/Audio/sfx_patrol_footstep_3.wav")
    };

    private static readonly (string Key, string Path)[] DistantGunfireCuePaths =
    {
        (DistantGunfireCueKey, "res://Assets/Audio/sfx_patrol_distant_fire.wav"),
        (DistantGunfireAltCueKey, "res://Assets/Audio/sfx_patrol_distant_fire_2.wav")
    };

    public sealed class PatrolFootstepTrackerState
    {
        public float LastElapsedSeconds { get; set; } = -1.0f;
        public Dictionary<string, Vec3> PreviousPositions { get; } = new();
        public Dictionary<string, float> PhaseAccumulators { get; } = new();
        public Dictionary<string, int> VariantIndices { get; } = new();

        public void Reset()
        {
            LastElapsedSeconds = -1.0f;
            PreviousPositions.Clear();
            PhaseAccumulators.Clear();
            VariantIndices.Clear();
        }
    }

    public readonly struct PatrolFootstepCue
    {
        public PatrolFootstepCue(
            string actorId,
            string cueKey,
            Vec3 position,
            float intervalSeconds,
            bool isSprintCadence)
        {
            ActorId = actorId;
            CueKey = cueKey;
            Position = position;
            IntervalSeconds = intervalSeconds;
            IsSprintCadence = isSprintCadence;
        }

        public string ActorId { get; }
        public string CueKey { get; }
        public Vec3 Position { get; }
        public float IntervalSeconds { get; }
        public bool IsSprintCadence { get; }
    }

    public readonly struct QrfWaveArrivalCue
    {
        public QrfWaveArrivalCue(
            bool shouldPlay,
            int waveIndex,
            int spawnedCount,
            string cueKey,
            Vec3 position)
        {
            ShouldPlay = shouldPlay;
            WaveIndex = waveIndex;
            SpawnedCount = spawnedCount;
            CueKey = cueKey;
            Position = position;
        }

        public bool ShouldPlay { get; }
        public int WaveIndex { get; }
        public int SpawnedCount { get; }
        public string CueKey { get; }
        public Vec3 Position { get; }
    }

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath ActorPresenterPath { get; set; } = new("../ActorPresenter");

    [Export]
    public NodePath CameraPath { get; set; } = new("../IsometricCameraRig/Camera3D");

    [Export]
    public int FootstepPoolSize { get; set; } = 12;

    [Export]
    public int DistantGunfirePoolSize { get; set; } = 8;

    [Export]
    public int QrfArrivalPoolSize { get; set; } = 3;

    private readonly List<string> _playedThreatCueHistory = new();
    private readonly List<AudioStreamPlayer3D> _footstepPool = new();
    private readonly Dictionary<string, AudioStream> _footstepStreams = new();
    private readonly List<AudioStreamPlayer3D> _distantGunfirePool = new();
    private readonly Dictionary<string, AudioStream> _distantGunfireStreams = new();
    private readonly List<AudioStreamPlayer3D> _qrfArrivalPool = new();
    private readonly PatrolFootstepTrackerState _footstepTracker = new();

    private SimulationHost _simulationHost;
    private ActorPresenter _actorPresenter;
    private Camera3D _camera;
    private AudioStreamPlayer3D _campfirePlayer;
    private AudioStream _campfireStream;
    private AudioStream _qrfArrivalStream;
    private int _nextFootstepPoolIndex;
    private int _nextDistantGunfirePoolIndex;
    private int _nextQrfArrivalPoolIndex;
    private bool _areStreamsPaused;
    private bool _shouldPlayCampfire;

    public bool IsCampfirePlaying =>
        _campfirePlayer != null && _campfirePlayer.Playing && !_campfirePlayer.StreamPaused;

    public int ActiveFootstep3DPlayerCount => CountPlayingPlayers(_footstepPool);

    public int ActiveDistantGunfire3DPlayerCount => CountPlayingPlayers(_distantGunfirePool);

    public int ActiveQrfArrival3DPlayerCount => CountPlayingPlayers(_qrfArrivalPool);

    public int ActiveThreat3DPlayerCount =>
        (_campfirePlayer != null && _campfirePlayer.Playing ? 1 : 0) +
        ActiveFootstep3DPlayerCount +
        ActiveDistantGunfire3DPlayerCount +
        ActiveQrfArrival3DPlayerCount;

    public bool AreStreamsPaused => _areStreamsPaused;

    public IReadOnlyList<string> PlayedThreatCueHistory => _playedThreatCueHistory;

    public AudioStreamPlayer3D CampfirePlayer => _campfirePlayer;

    public IReadOnlyList<AudioStreamPlayer3D> FootstepPlayers => _footstepPool;

    public IReadOnlyList<AudioStreamPlayer3D> DistantGunfirePlayers => _distantGunfirePool;

    public IReadOnlyList<AudioStreamPlayer3D> QrfArrivalPlayers => _qrfArrivalPool;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _actorPresenter = GetNodeOrNull<ActorPresenter>(ActorPresenterPath);
        _camera = GetNodeOrNull<Camera3D>(CameraPath);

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

        InitializeFootstepPool();
        InitializeDistantGunfirePool();
        InitializeQrfArrivalPool();
        LoadStreams();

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
        long t0 = StayBehind.CoreBridge.PerfProbeController.BeginMethodSample();
        try
        {
            if (_areStreamsPaused)
            {
                ApplyPauseStateToPools(true);
            }
        }
        finally
        {
            StayBehind.CoreBridge.PerfProbeController.EndMethodSample("ThreatAudioPresenter._Process", t0);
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

    public static bool IsPatrolSpotted(SimulationSnapshotDto snapshot, string patrolId)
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

    public static string[] ResolveDistantPatrolShotCueKeys(
        SimulationSnapshotDto snapshot,
        SimEventDto ev,
        bool isPatrolShooterOnScreen)
    {
        if (ev.Kind != SimEventKind.ShotFired)
        {
            return Array.Empty<string>();
        }

        string actorId = ev.ActorId ?? "";
        if (!actorId.StartsWith("patrol-", StringComparison.Ordinal))
        {
            return Array.Empty<string>();
        }

        if (IsPatrolSpotted(snapshot, actorId) && isPatrolShooterOnScreen)
        {
            return Array.Empty<string>();
        }

        return new[] { DistantGunfireCueKey };
    }

    public static Vec3 ResolveThreatShooterWorldPosition(SimEventDto ev, float groundY)
    {
        return new Vec3(
            ev.Position.X,
            groundY + DistantGunfireHeightOffsetY,
            ev.Position.Z);
    }

    public static string PickDistantGunfireVariant(string baseCueKey)
    {
        if (string.Equals(baseCueKey, DistantGunfireCueKey, StringComparison.Ordinal))
        {
            return Random.Shared.Next(2) == 0 ? DistantGunfireCueKey : DistantGunfireAltCueKey;
        }

        return baseCueKey;
    }

    public static float ResolveFootstepIntervalSeconds(PatrolPostureKind posture)
    {
        return posture == PatrolPostureKind.FallingBack || posture == PatrolPostureKind.Routing
            ? FootstepSprintIntervalSeconds
            : FootstepWalkIntervalSeconds;
    }

    public static float ResolvePatrolMemberFootstepIntervalSeconds(PatrolMemberSnapshotDto patrol)
    {
        if (patrol.IsQrfMember && patrol.HasMoveTarget)
        {
            return FootstepSprintIntervalSeconds;
        }

        return ResolveFootstepIntervalSeconds(patrol.Posture);
    }

    public static float ComputeInitialFootstepPhase(string actorId, float intervalSeconds)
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

    public static List<PatrolFootstepCue> EvaluatePatrolFootsteps(
        PatrolFootstepTrackerState state,
        SimulationSnapshotDto snapshot,
        Func<Vec3, bool> isPositionOnScreen)
    {
        var cues = new List<PatrolFootstepCue>();
        if (state == null || snapshot == null || snapshot.Patrol == null)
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
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                var patrol = snapshot.Patrol[i];
                if (string.IsNullOrEmpty(patrol.Id))
                {
                    continue;
                }

                state.PreviousPositions[patrol.Id] = patrol.Position;
                if (!state.PhaseAccumulators.ContainsKey(patrol.Id))
                {
                    float initialInterval = ResolvePatrolMemberFootstepIntervalSeconds(patrol);
                    state.PhaseAccumulators[patrol.Id] = ComputeInitialFootstepPhase(patrol.Id, initialInterval);
                }
            }

            return cues;
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (string.IsNullOrEmpty(patrol.Id))
            {
                continue;
            }

            if (!state.PreviousPositions.TryGetValue(patrol.Id, out Vec3 prevPos))
            {
                state.PreviousPositions[patrol.Id] = patrol.Position;
                float seedInterval = ResolvePatrolMemberFootstepIntervalSeconds(patrol);
                state.PhaseAccumulators[patrol.Id] = ComputeInitialFootstepPhase(patrol.Id, seedInterval);
                continue;
            }

            float dx = patrol.Position.X - prevPos.X;
            float dz = patrol.Position.Z - prevPos.Z;
            float distSq = dx * dx + dz * dz;
            state.PreviousPositions[patrol.Id] = patrol.Position;

            if (patrol.Hp <= 0 || !patrol.HasMoveTarget || distSq <= FootstepMinDisplacementSq)
            {
                continue;
            }

            float interval = ResolvePatrolMemberFootstepIntervalSeconds(patrol);
            bool isSprint = interval < FootstepWalkIntervalSeconds - 1e-4f;
            float acc = state.PhaseAccumulators.TryGetValue(patrol.Id, out float existingAcc)
                ? existingAcc
                : ComputeInitialFootstepPhase(patrol.Id, interval);
            acc += snapshotDt;

            if (acc >= interval)
            {
                acc = (acc - interval) % interval;
                state.PhaseAccumulators[patrol.Id] = acc;

                bool onScreen = isPositionOnScreen != null && isPositionOnScreen(patrol.Position);
                if (!patrol.IsSpotted || !onScreen)
                {
                    int variantIdx = state.VariantIndices.TryGetValue(patrol.Id, out int idx) ? idx : 0;
                    string cueKey = FootstepCuePaths[variantIdx % FootstepCuePaths.Length].Key;
                    state.VariantIndices[patrol.Id] = (variantIdx + 1) % FootstepCuePaths.Length;
                    cues.Add(new PatrolFootstepCue(patrol.Id, cueKey, patrol.Position, interval, isSprint));
                }
            }
            else
            {
                state.PhaseAccumulators[patrol.Id] = acc;
            }
        }

        return cues;
    }

    private static int CountPlayingPlayers(List<AudioStreamPlayer3D> pool)
    {
        int count = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].Playing)
            {
                count++;
            }
        }

        return count;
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
        SyncQrfWaveArrivalFromEvents(snapshot, events);
        SyncDistantGunfireFromEvents(snapshot, events);
    }

    private void OnCampfireFinished()
    {
        if (_shouldPlayCampfire && !_areStreamsPaused && _campfirePlayer != null && _campfireStream != null)
        {
            StartCampfirePlayback();
        }
    }

    private void SyncFromSnapshot(SimulationSnapshotDto snapshot)
    {
        SyncCampfireFromSnapshot(snapshot);
        SyncFootstepsFromSnapshot(snapshot);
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
