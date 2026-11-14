using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Spatializes off-screen and unseen threat audio cues (Bivouac campfire loop,
/// staggered patrol footsteps, and distant patrol gunfire) on the ThreatCues bus
/// without ever altering PatrolActor visibility or colliders.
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

    private const string CampfireWavPath = "res://Assets/Audio/sfx_campfire_crackle.wav";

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

    private readonly List<string> _playedThreatCueHistory = new();
    private readonly List<AudioStreamPlayer3D> _footstepPool = new();
    private readonly Dictionary<string, AudioStream> _footstepStreams = new();
    private readonly List<AudioStreamPlayer3D> _distantGunfirePool = new();
    private readonly Dictionary<string, AudioStream> _distantGunfireStreams = new();
    private readonly PatrolFootstepTrackerState _footstepTracker = new();

    private SimulationHost _simulationHost;
    private ActorPresenter _actorPresenter;
    private Camera3D _camera;
    private AudioStreamPlayer3D _campfirePlayer;
    private AudioStream _campfireStream;
    private int _nextFootstepPoolIndex;
    private int _nextDistantGunfirePoolIndex;
    private bool _areStreamsPaused;
    private bool _shouldPlayCampfire;

    public bool IsCampfirePlaying =>
        _campfirePlayer != null && _campfirePlayer.Playing && !_campfirePlayer.StreamPaused;

    public int ActiveFootstep3DPlayerCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _footstepPool.Count; i++)
            {
                if (_footstepPool[i].Playing)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public int ActiveDistantGunfire3DPlayerCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _distantGunfirePool.Count; i++)
            {
                if (_distantGunfirePool[i].Playing)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public int ActiveThreat3DPlayerCount =>
        (_campfirePlayer != null && _campfirePlayer.Playing ? 1 : 0) +
        ActiveFootstep3DPlayerCount +
        ActiveDistantGunfire3DPlayerCount;

    public bool AreStreamsPaused => _areStreamsPaused;

    public IReadOnlyList<string> PlayedThreatCueHistory => _playedThreatCueHistory;

    public AudioStreamPlayer3D CampfirePlayer => _campfirePlayer;

    public IReadOnlyList<AudioStreamPlayer3D> FootstepPlayers => _footstepPool;

    public IReadOnlyList<AudioStreamPlayer3D> DistantGunfirePlayers => _distantGunfirePool;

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
        if (_areStreamsPaused)
        {
            ApplyPauseStateToPools(true);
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
                    float initialInterval = ResolveFootstepIntervalSeconds(patrol.Posture);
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
                float seedInterval = ResolveFootstepIntervalSeconds(patrol.Posture);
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

            float interval = ResolveFootstepIntervalSeconds(patrol.Posture);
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

    private void InitializeFootstepPool()
    {
        int count = Math.Max(1, FootstepPoolSize);
        for (int i = 0; i < count; i++)
        {
            var player = new AudioStreamPlayer3D
            {
                Name = $"PatrolFootstep3D_{i}",
                Bus = ThreatCuesBusName,
                UnitSize = FootstepUnitSize,
                MaxDistance = FootstepMaxDistance,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
            };
            AddChild(player);
            _footstepPool.Add(player);
        }
    }

    private void InitializeDistantGunfirePool()
    {
        int count = Math.Max(1, DistantGunfirePoolSize);
        for (int i = 0; i < count; i++)
        {
            var player = new AudioStreamPlayer3D
            {
                Name = $"PatrolDistantGunfire3D_{i}",
                Bus = ThreatCuesBusName,
                UnitSize = DistantGunfireUnitSize,
                MaxDistance = DistantGunfireMaxDistance,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
            };
            AddChild(player);
            _distantGunfirePool.Add(player);
        }
    }

    private void LoadStreams()
    {
        if (ResourceLoader.Exists(CampfireWavPath))
        {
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

        for (int i = 0; i < FootstepCuePaths.Length; i++)
        {
            var (key, path) = FootstepCuePaths[i];
            if (ResourceLoader.Exists(path))
            {
                var stream = ResourceLoader.Load<AudioStream>(path);
                if (stream != null)
                {
                    _footstepStreams[key] = stream;
                }
            }
        }

        for (int i = 0; i < DistantGunfireCuePaths.Length; i++)
        {
            var (key, path) = DistantGunfireCuePaths[i];
            if (ResourceLoader.Exists(path))
            {
                var stream = ResourceLoader.Load<AudioStream>(path);
                if (stream != null)
                {
                    _distantGunfireStreams[key] = stream;
                }
            }
        }
    }

    private void OnPauseChanged(bool isPaused)
    {
        _areStreamsPaused = isPaused;

        if (_campfirePlayer != null)
        {
            _campfirePlayer.StreamPaused = isPaused;
            if (!isPaused && _shouldPlayCampfire && !_campfirePlayer.Playing && _campfireStream != null)
            {
                StartCampfirePlayback();
            }
        }

        ApplyPauseStateToPools(isPaused);
    }

    private void ApplyPauseStateToPools(bool isPaused)
    {
        for (int i = 0; i < _footstepPool.Count; i++)
        {
            if (_footstepPool[i].StreamPaused != isPaused)
            {
                _footstepPool[i].StreamPaused = isPaused;
            }
        }

        for (int i = 0; i < _distantGunfirePool.Count; i++)
        {
            if (_distantGunfirePool[i].StreamPaused != isPaused)
            {
                _distantGunfirePool[i].StreamPaused = isPaused;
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

    private void SyncFootstepsFromSnapshot(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null)
        {
            return;
        }

        bool isScenarioReset =
            _footstepTracker.LastElapsedSeconds >= 0.0f &&
            snapshot.ElapsedSeconds < _footstepTracker.LastElapsedSeconds - 1e-4f;
        if (isScenarioReset)
        {
            StopAllFootstepPlayers();
            StopAllDistantGunfirePlayers();
            _footstepTracker.Reset();
        }

        if (_areStreamsPaused)
        {
            return;
        }

        var cues = EvaluatePatrolFootsteps(_footstepTracker, snapshot, IsSimPositionOnScreen);
        for (int i = 0; i < cues.Count; i++)
        {
            PlayFootstepCue(cues[i]);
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

    private void PlayFootstepCue(PatrolFootstepCue cue)
    {
        _playedThreatCueHistory.Add(cue.CueKey);

        if (_footstepPool.Count == 0 || !_footstepStreams.TryGetValue(cue.CueKey, out var stream))
        {
            return;
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(
            GetWorld3D()?.DirectSpaceState,
            cue.Position.X,
            cue.Position.Z);

        var player = _footstepPool[_nextFootstepPoolIndex];
        _nextFootstepPoolIndex = (_nextFootstepPoolIndex + 1) % _footstepPool.Count;

        player.Stop();
        player.Stream = stream;
        player.GlobalPosition = new Vector3(cue.Position.X, groundY + FootstepHeightOffsetY, cue.Position.Z);
        player.PitchScale = 0.94f + Random.Shared.NextSingle() * 0.12f;
        player.Play();
        player.StreamPaused = _areStreamsPaused;
    }

    private void SyncDistantGunfireFromEvents(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        if (_areStreamsPaused || snapshot == null || events == null || events.Length == 0)
        {
            return;
        }

        for (int i = 0; i < events.Length; i++)
        {
            var ev = events[i];
            if (ev.Kind != SimEventKind.ShotFired)
            {
                continue;
            }

            Vector3 shooterPos = ResolvePatrolShooterWorldPosition(ev);
            bool isShooterOnScreen = IsWorldPositionOnScreen(shooterPos);
            string[] cueKeys = ResolveDistantPatrolShotCueKeys(snapshot, ev, isShooterOnScreen);
            for (int j = 0; j < cueKeys.Length; j++)
            {
                string variantKey = PickDistantGunfireVariant(cueKeys[j]);
                PlayDistantGunfireCue(variantKey, shooterPos);
            }
        }
    }

    private Vector3 ResolvePatrolShooterWorldPosition(SimEventDto ev)
    {
        if (_actorPresenter != null && !string.IsNullOrEmpty(ev.ActorId))
        {
            Node3D patrolNode = _actorPresenter.GetPatrolNode(ev.ActorId);
            if (patrolNode != null)
            {
                if (patrolNode.FindChild("MuzzlePoint", recursive: true, owned: false) is Node3D muzzle)
                {
                    return muzzle.GlobalPosition;
                }

                return patrolNode.GlobalPosition + new Vector3(0.0f, DistantGunfireHeightOffsetY, 0.0f);
            }
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(
            GetWorld3D()?.DirectSpaceState,
            ev.Position.X,
            ev.Position.Z);
        Vec3 pos = ResolveThreatShooterWorldPosition(ev, groundY);
        return new Vector3(pos.X, pos.Y, pos.Z);
    }

    private bool IsWorldPositionOnScreen(Vector3 worldPos)
    {
        return _camera != null && _camera.IsPositionInFrustum(worldPos);
    }

    private void PlayDistantGunfireCue(string cueKey, Vector3 worldPos)
    {
        _playedThreatCueHistory.Add(cueKey);

        if (_distantGunfirePool.Count == 0 || !_distantGunfireStreams.TryGetValue(cueKey, out var stream))
        {
            return;
        }

        var player = _distantGunfirePool[_nextDistantGunfirePoolIndex];
        _nextDistantGunfirePoolIndex = (_nextDistantGunfirePoolIndex + 1) % _distantGunfirePool.Count;

        player.Stop();
        player.Stream = stream;
        player.GlobalPosition = worldPos;
        player.PitchScale = 0.94f + Random.Shared.NextSingle() * 0.12f;
        player.StreamPaused = _areStreamsPaused;
        player.Play();
        player.StreamPaused = _areStreamsPaused;
    }

    private void StopAllDistantGunfirePlayers()
    {
        for (int i = 0; i < _distantGunfirePool.Count; i++)
        {
            if (_distantGunfirePool[i].Playing)
            {
                _distantGunfirePool[i].Stop();
            }

            _distantGunfirePool[i].StreamPaused = _areStreamsPaused;
        }
    }

    private void StopAllFootstepPlayers()
    {
        for (int i = 0; i < _footstepPool.Count; i++)
        {
            if (_footstepPool[i].Playing)
            {
                _footstepPool[i].Stop();
            }

            _footstepPool[i].StreamPaused = _areStreamsPaused;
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
