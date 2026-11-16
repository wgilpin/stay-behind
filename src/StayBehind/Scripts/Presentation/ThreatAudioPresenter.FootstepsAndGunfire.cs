using Godot;
using StayBehind.Core;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class ThreatAudioPresenter
{
    public static QrfWaveArrivalCue ResolveQrfWaveArrivalCue(SimEventDto ev, float groundY)
    {
        if (ev.Kind != SimEventKind.QrfWaveSpawned || ev.RemainingHp <= 0)
        {
            return new QrfWaveArrivalCue(false, 0, 0, "", new Vec3(0.0f, 0.0f, 0.0f));
        }

        return new QrfWaveArrivalCue(
            shouldPlay: true,
            waveIndex: Math.Max(1, ev.Damage),
            spawnedCount: ev.RemainingHp,
            cueKey: QrfWaveArrivalCueKey,
            position: new Vec3(ev.Position.X, groundY + QrfWaveArrivalHeightOffsetY, ev.Position.Z));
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

    private void InitializeQrfArrivalPool()
    {
        int count = Math.Max(1, QrfArrivalPoolSize);
        for (int i = 0; i < count; i++)
        {
            var player = new AudioStreamPlayer3D
            {
                Name = $"QrfWaveArrival3D_{i}",
                Bus = ThreatCuesBusName,
                UnitSize = QrfWaveArrivalUnitSize,
                MaxDistance = QrfWaveArrivalMaxDistance,
                AttenuationModel = AudioStreamPlayer3D.AttenuationModelEnum.InverseDistance
            };
            AddChild(player);
            _qrfArrivalPool.Add(player);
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

        if (ResourceLoader.Exists(QrfWaveArrivalWavPath))
        {
            _qrfArrivalStream = ResourceLoader.Load<AudioStream>(QrfWaveArrivalWavPath);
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
        ApplyPauseStateToPool(_footstepPool, isPaused);
        ApplyPauseStateToPool(_distantGunfirePool, isPaused);
        ApplyPauseStateToPool(_qrfArrivalPool, isPaused);
    }

    private static void ApplyPauseStateToPool(List<AudioStreamPlayer3D> pool, bool isPaused)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].StreamPaused != isPaused)
            {
                pool[i].StreamPaused = isPaused;
            }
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
            StopAllPlayers(_footstepPool);
            StopAllPlayers(_distantGunfirePool);
            StopAllPlayers(_qrfArrivalPool);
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

    private void SyncQrfWaveArrivalFromEvents(SimulationSnapshotDto snapshot, SimEventDto[] events)
    {
        if (_areStreamsPaused || snapshot == null || events == null || events.Length == 0 ||
            snapshot.Outcome != MissionOutcomeKind.InProgress)
        {
            return;
        }

        for (int i = 0; i < events.Length; i++)
        {
            var ev = events[i];
            if (ev.Kind != SimEventKind.QrfWaveSpawned)
            {
                continue;
            }

            float groundY = SpatialSensorService.SampleTerrainHeight(
                GetWorld3D()?.DirectSpaceState,
                ev.Position.X,
                ev.Position.Z);
            var cue = ResolveQrfWaveArrivalCue(ev, groundY);
            if (cue.ShouldPlay)
            {
                PlayQrfWaveArrivalCue(cue);
            }
        }
    }

    private void PlayQrfWaveArrivalCue(QrfWaveArrivalCue cue)
    {
        _playedThreatCueHistory.Add(cue.CueKey);

        if (_qrfArrivalPool.Count == 0 || _qrfArrivalStream == null)
        {
            return;
        }

        var player = _qrfArrivalPool[_nextQrfArrivalPoolIndex];
        _nextQrfArrivalPoolIndex = (_nextQrfArrivalPoolIndex + 1) % _qrfArrivalPool.Count;

        player.Stop();
        player.Stream = _qrfArrivalStream;
        player.GlobalPosition = new Vector3(cue.Position.X, cue.Position.Y, cue.Position.Z);
        player.PitchScale = 0.84f + Random.Shared.NextSingle() * 0.06f;
        player.StreamPaused = _areStreamsPaused;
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

    private void StopAllPlayers(List<AudioStreamPlayer3D> pool)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].Playing)
            {
                pool[i].Stop();
            }

            pool[i].StreamPaused = _areStreamsPaused;
        }
    }
}
