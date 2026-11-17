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
    public const float PatrolVocalVolumeDb = -9.0f;

    private static readonly RandomNumberGenerator Rng = new();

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

    public int Active2DPlayerCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _pool2D.Count; i++)
            {
                if (_pool2D[i].Playing)
                {
                    count++;
                }
            }

            return count;
        }
    }

    public bool AreStreamsPaused => _areStreamsPaused;

    public IReadOnlyList<string> PlayedCueHistory => _playedCueHistory;

    public string[] GetPlayedCueHistory() => _playedCueHistory.ToArray();

    public bool HasLoadedCueStream(string cueKey) =>
        !string.IsNullOrEmpty(cueKey) && _streams.ContainsKey(cueKey);

    private static readonly string[] CovertProceduralCueKeys =
    {
        "sfx_rifle_suppressed",
        "sfx_rifle_22lr",
        "sfx_pistol_9mm",
        "sfx_dagger_fs",
        "sfx_corpse_discovered",
        "sfx_checkin_missed"
    };

    private static readonly (string Key, string Path)[] AudioCuePaths =
    {
        ("sfx_rifle_uk", "res://Assets/Audio/sfx_rifle_uk.wav"),
        ("sfx_impact_hit", "res://Assets/Audio/sfx_impact_hit.wav"),
        ("sfx_impact_miss", "res://Assets/Audio/sfx_impact_miss.wav"),
        ("sfx_hit_grunt", "res://Assets/Audio/sfx_hit_grunt.wav"),
        ("sfx_hit_grunt_2", "res://Assets/Audio/sfx_hit_grunt_2.wav"),
        ("sfx_hit_grunt_3", "res://Assets/Audio/sfx_hit_grunt_3.wav"),
        ("sfx_hit_grunt_4", "res://Assets/Audio/sfx_hit_grunt_4.wav"),
        ("sfx_downed_uk", "res://Assets/Audio/sfx_downed_uk.wav"),
        ("sfx_downed_uk_2", "res://Assets/Audio/sfx_downed_uk_2.wav"),
        ("sfx_downed_uk_3", "res://Assets/Audio/sfx_downed_uk_3.wav"),
        ("sfx_downed_uk_4", "res://Assets/Audio/sfx_downed_uk_4.wav"),
        ("sfx_ally_revived", "res://Assets/Audio/sfx_ally_revived.wav"),
        ("sfx_bergen_cache", "res://Assets/Audio/sfx_bergen_cache.wav"),
        ("sting_patrol_routed", "res://Assets/Audio/sting_patrol_routed.wav"),
        ("sting_mission_victory", "res://Assets/Audio/sting_mission_victory.wav"),
        ("sting_mission_defeat", "res://Assets/Audio/sting_mission_defeat.wav"),
        ("sfx_grenade_explode", "res://Assets/Audio/sfx_grenade_explode.wav")
    };

    private static readonly string[] GruntCueVariants =
    {
        "sfx_hit_grunt",
        "sfx_hit_grunt_2",
        "sfx_hit_grunt_3",
        "sfx_hit_grunt_4"
    };

    private static readonly string[] DownedCueVariants =
    {
        "sfx_downed_uk",
        "sfx_downed_uk_2",
        "sfx_downed_uk_3",
        "sfx_downed_uk_4"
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

        string actorId = ev.ActorId ?? "";

        if (actorId.StartsWith("soldier-", StringComparison.Ordinal))
        {
            if (snapshot?.Soldiers != null && TryFindSoldier(snapshot.Soldiers, actorId, out var soldier))
            {
                return soldier.ActiveWeaponSlot switch
                {
                    ActiveWeaponSlot.DaggerFs => new[] { "sfx_dagger_fs" },
                    ActiveWeaponSlot.Sidearm9mm => new[] { "sfx_pistol_9mm" },
                    _ => soldier.PrimaryWeapon switch
                    {
                        PrimaryWeaponKind.Suppressed556 => new[] { "sfx_rifle_suppressed" },
                        PrimaryWeaponKind.Suppressed22Lr => new[] { "sfx_rifle_22lr" },
                        _ => new[] { "sfx_rifle_uk" }
                    }
                };
            }

            return ev.AcousticTier switch
            {
                AcousticTier.MeleeSilent => new[] { "sfx_dagger_fs" },
                AcousticTier.SubsonicSilent => new[] { "sfx_rifle_22lr" },
                AcousticTier.SuppressedSupersonic => new[] { "sfx_rifle_suppressed" },
                _ => new[] { "sfx_rifle_uk" }
            };
        }

        if (actorId.StartsWith("patrol-", StringComparison.Ordinal))
        {
            return new[] { ev.Hit ? "sfx_impact_hit" : "sfx_impact_miss" };
        }

        return Array.Empty<string>();
    }

    public static string[] ResolveWoundAndRevivalCueKeys(
        SimulationSnapshotDto snapshot,
        SimEventDto[] tickEvents,
        SimEventDto ev,
        bool isPatrolActorOnScreen)
    {
        string actorId = ev.ActorId ?? "";

        switch (ev.Kind)
        {
            case SimEventKind.ActorDamaged:
                if (ev.RemainingHp <= 0 || HasActorDownedInTick(tickEvents, actorId))
                {
                    return Array.Empty<string>();
                }

                if (actorId.StartsWith("soldier-", StringComparison.Ordinal))
                {
                    return new[] { "sfx_hit_grunt" };
                }

                if (actorId.StartsWith("patrol-", StringComparison.Ordinal))
                {
                    return isPatrolActorOnScreen && IsPatrolSpotted(snapshot, actorId)
                        ? new[] { "sfx_hit_grunt" }
                        : Array.Empty<string>();
                }

                return Array.Empty<string>();

            case SimEventKind.ActorDowned:
                if (actorId.StartsWith("soldier-", StringComparison.Ordinal))
                {
                    return new[] { "sfx_downed_uk" };
                }

                if (actorId.StartsWith("patrol-", StringComparison.Ordinal))
                {
                    return isPatrolActorOnScreen && IsPatrolSpotted(snapshot, actorId)
                        ? new[] { "sfx_downed_uk" }
                        : Array.Empty<string>();
                }

                return Array.Empty<string>();

            case SimEventKind.AllyRevived:
                return new[] { "sfx_ally_revived" };

            default:
                return Array.Empty<string>();
        }
    }

    public static bool TryResolveActionOrStingCue(SimEventDto ev, out string cueKey, out bool is2DSting)
    {
        switch (ev.Kind)
        {
            case SimEventKind.BergensCached:
                cueKey = "sfx_bergen_cache";
                is2DSting = false;
                return true;

            case SimEventKind.GrenadeDetonated:
                cueKey = "sfx_grenade_explode";
                is2DSting = false;
                return true;

            case SimEventKind.PatrolRouted:
                cueKey = "sting_patrol_routed";
                is2DSting = true;
                return true;

            case SimEventKind.SquadExtracted:
                cueKey = "sting_mission_victory";
                is2DSting = true;
                return true;

            case SimEventKind.SquadDefeated:
                cueKey = "sting_mission_defeat";
                is2DSting = true;
                return true;

            case SimEventKind.CorpseDiscovered:
                cueKey = "sfx_corpse_discovered";
                is2DSting = false;
                return true;

            case SimEventKind.CheckInMissed:
                cueKey = "sfx_checkin_missed";
                is2DSting = true;
                return true;

            default:
                cueKey = string.Empty;
                is2DSting = false;
                return false;
        }
    }

    public static Vec3 ResolveAllyRevivedSimPosition(SimulationSnapshotDto snapshot, SimEventDto ev)
    {
        if (snapshot?.Soldiers != null)
        {
            if (!string.IsNullOrEmpty(ev.TargetId) && TryFindSoldierPosition(snapshot.Soldiers, ev.TargetId, out Vec3 targetPos))
            {
                return targetPos;
            }

            if (!string.IsNullOrEmpty(ev.ActorId) && TryFindSoldierPosition(snapshot.Soldiers, ev.ActorId, out Vec3 actorPos))
            {
                return actorPos;
            }
        }

        return ev.Position;
    }

    private static bool HasActorDownedInTick(SimEventDto[] tickEvents, string actorId)
    {
        if (tickEvents == null || string.IsNullOrEmpty(actorId))
        {
            return false;
        }

        for (int i = 0; i < tickEvents.Length; i++)
        {
            if (tickEvents[i].Kind == SimEventKind.ActorDowned &&
                string.Equals(tickEvents[i].ActorId, actorId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindSoldier(SoldierSnapshotDto[] soldiers, string soldierId, out SoldierSnapshotDto soldier)
    {
        for (int i = 0; i < soldiers.Length; i++)
        {
            if (string.Equals(soldiers[i].Id, soldierId, StringComparison.Ordinal))
            {
                soldier = soldiers[i];
                return true;
            }
        }

        soldier = default;
        return false;
    }

    private static bool TryFindSoldierPosition(SoldierSnapshotDto[] soldiers, string soldierId, out Vec3 position)
    {
        if (TryFindSoldier(soldiers, soldierId, out var soldier))
        {
            position = soldier.Position;
            return true;
        }

        position = default;
        return false;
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

        for (int i = 0; i < CovertProceduralCueKeys.Length; i++)
        {
            string key = CovertProceduralCueKeys[i];
            if (!_streams.ContainsKey(key))
            {
                byte[] pcm = BuildCovertProceduralPcm16Data(key);
                if (pcm.Length > 0)
                {
                    _streams[key] = new AudioStreamWav
                    {
                        Format = AudioStreamWav.FormatEnum.Format16Bits,
                        MixRate = 44100,
                        Stereo = false,
                        Data = pcm
                    };
                }
            }
        }
    }

    public static byte[] BuildCovertProceduralPcm16Data(string cueKey)
    {
        if (string.IsNullOrEmpty(cueKey))
        {
            return Array.Empty<byte>();
        }

        const int sampleRate = 44100;
        float durationSeconds = cueKey switch
        {
            "sfx_rifle_suppressed" => 0.18f,
            "sfx_rifle_22lr" => 0.14f,
            "sfx_pistol_9mm" => 0.13f,
            "sfx_dagger_fs" => 0.11f,
            "sfx_corpse_discovered" => 0.34f,
            "sfx_checkin_missed" => 0.42f,
            _ => 0.0f
        };
        if (durationSeconds <= 0.0f)
        {
            return Array.Empty<byte>();
        }

        int frameCount = Math.Max(1, (int)(sampleRate * durationSeconds));
        var data = new byte[frameCount * 2];
        uint noiseState = (uint)cueKey.GetHashCode() | 1u;

        for (int i = 0; i < frameCount; i++)
        {
            float t = (float)i / sampleRate;
            float normT = (float)i / frameCount;
            noiseState ^= noiseState << 13;
            noiseState ^= noiseState >> 17;
            noiseState ^= noiseState << 5;
            float noise = ((noiseState & 0xFFFFu) / 32768.0f) - 1.0f;

            float sample = cueKey switch
            {
                "sfx_rifle_suppressed" =>
                    (MathF.Sin(MathF.Tau * (1120.0f - 620.0f * normT) * t) * 0.45f + noise * 0.55f) * MathF.Exp(-22.0f * t),
                "sfx_rifle_22lr" =>
                    (MathF.Sin(MathF.Tau * (680.0f - 280.0f * normT) * t) * 0.50f + noise * 0.32f) * MathF.Exp(-28.0f * t),
                "sfx_pistol_9mm" =>
                    (MathF.Sin(MathF.Tau * (440.0f - 190.0f * normT) * t) * 0.55f + noise * 0.25f) * MathF.Exp(-30.0f * t),
                "sfx_dagger_fs" =>
                    noise * 0.45f * MathF.Exp(-36.0f * t) + MathF.Sin(MathF.Tau * 240.0f * t) * 0.18f * MathF.Exp(-24.0f * t),
                "sfx_corpse_discovered" =>
                    MathF.Sin(MathF.Tau * (520.0f + 160.0f * normT) * t) * 0.48f * MathF.Exp(-6.0f * t),
                "sfx_checkin_missed" =>
                    (t < 0.20f ? MathF.Sin(MathF.Tau * 740.0f * t) : MathF.Sin(MathF.Tau * 555.0f * t)) * 0.44f * (1.0f - normT),
                _ => 0.0f
            };

            short pcm = (short)Math.Clamp(sample * 24000.0f, short.MinValue, short.MaxValue);
            data[i * 2] = (byte)(pcm & 0xFF);
            data[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
        }

        return data;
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
            switch (ev.Kind)
            {
                case SimEventKind.ShotFired:
                    HandleShotFired(snapshot, ev);
                    break;
                case SimEventKind.ActorDamaged:
                case SimEventKind.ActorDowned:
                    HandleWoundOrDowned(snapshot, events, ev);
                    break;
                case SimEventKind.AllyRevived:
                    HandleAllyRevived(snapshot, events, ev);
                    break;
                case SimEventKind.BergensCached:
                case SimEventKind.GrenadeDetonated:
                case SimEventKind.PatrolRouted:
                case SimEventKind.SquadExtracted:
                case SimEventKind.SquadDefeated:
                case SimEventKind.CorpseDiscovered:
                case SimEventKind.CheckInMissed:
                    HandleActionOrStingEvent(ev);
                    break;
            }
        }
    }

    private void HandleActionOrStingEvent(SimEventDto ev)
    {
        if (!TryResolveActionOrStingCue(ev, out string cueKey, out bool is2DSting))
        {
            return;
        }

        if (is2DSting)
        {
            Play2DCue(cueKey);
            return;
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(GetWorld3D()?.DirectSpaceState, ev.Position.X, ev.Position.Z);
        Play3DCue(cueKey, new Vector3(ev.Position.X, groundY, ev.Position.Z));
    }

    private void HandleWoundOrDowned(SimulationSnapshotDto snapshot, SimEventDto[] tickEvents, SimEventDto ev)
    {
        Vector3 actorPos = ResolveActorChestWorldPosition(ev.ActorId, ev.Position);
        bool isPatrolActor = (ev.ActorId ?? "").StartsWith("patrol-", StringComparison.Ordinal);
        bool isPatrolOnScreen = !isPatrolActor || IsPositionOnScreen(actorPos);

        string[] cueKeys = ResolveWoundAndRevivalCueKeys(snapshot, tickEvents, ev, isPatrolOnScreen);
        float volumeDb = isPatrolActor ? PatrolVocalVolumeDb : 0.0f;

        for (int i = 0; i < cueKeys.Length; i++)
        {
            string cueKey = PickVocalVariant(cueKeys[i]);
            float pitch = Rng.RandfRange(0.95f, 1.05f);
            Play3DCue(cueKey, actorPos, volumeDb, pitch);
        }
    }

    private static string PickVocalVariant(string baseCueKey)
    {
        if (string.Equals(baseCueKey, "sfx_hit_grunt", StringComparison.Ordinal))
        {
            return GruntCueVariants[Rng.RandiRange(0, GruntCueVariants.Length - 1)];
        }

        if (string.Equals(baseCueKey, "sfx_downed_uk", StringComparison.Ordinal))
        {
            return DownedCueVariants[Rng.RandiRange(0, DownedCueVariants.Length - 1)];
        }

        return baseCueKey;
    }

    private void HandleAllyRevived(SimulationSnapshotDto snapshot, SimEventDto[] tickEvents, SimEventDto ev)
    {
        Vec3 simPos = ResolveAllyRevivedSimPosition(snapshot, ev);
        string posActorId = !string.IsNullOrEmpty(ev.TargetId) ? ev.TargetId : ev.ActorId;
        Vector3 revivePos = ResolveActorChestWorldPosition(posActorId, simPos);

        string[] cueKeys = ResolveWoundAndRevivalCueKeys(snapshot, tickEvents, ev, true);
        for (int i = 0; i < cueKeys.Length; i++)
        {
            Play3DCue(cueKeys[i], revivePos);
        }
    }

    private Vector3 ResolveActorChestWorldPosition(string actorId, Vec3 fallbackPos)
    {
        if (_actorPresenter != null && !string.IsNullOrEmpty(actorId))
        {
            Node3D actorNode = _actorPresenter.GetSoldierNode(actorId) ?? _actorPresenter.GetPatrolNode(actorId);
            if (actorNode != null)
            {
                return actorNode.GlobalPosition + new Vector3(0.0f, 1.0f, 0.0f);
            }
        }

        float groundY = SpatialSensorService.SampleTerrainHeight(GetWorld3D()?.DirectSpaceState, fallbackPos.X, fallbackPos.Z);
        return new Vector3(fallbackPos.X, groundY + 1.0f, fallbackPos.Z);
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

    private void Play3DCue(string cueKey, Vector3 worldPos, float volumeDb = 0.0f, float pitchScale = 1.0f)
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
        player.VolumeDb = volumeDb;
        player.PitchScale = pitchScale;
        player.StreamPaused = _areStreamsPaused;
        player.Play();
    }

    private void Play2DCue(string cueKey)
    {
        _playedCueHistory.Add(cueKey);

        if (_pool2D.Count == 0 || !_streams.TryGetValue(cueKey, out var stream))
        {
            return;
        }

        var player = _pool2D[_next2DIndex];
        _next2DIndex = (_next2DIndex + 1) % _pool2D.Count;

        player.Stop();
        player.Stream = stream;
        player.StreamPaused = _areStreamsPaused;
        player.Play();
    }
}
