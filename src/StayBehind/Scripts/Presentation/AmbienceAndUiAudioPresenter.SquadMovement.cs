using Godot;
using StayBehind.Core;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class AmbienceAndUiAudioPresenter
{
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

    /// <summary>
    /// Computes a deterministic per-soldier initial phase offset in [0, intervalSeconds)
    /// so squadmates moving together do not step in unison.
    /// </summary>
    private static float ComputeInitialMovementPhaseCore(string actorId, float intervalSeconds)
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
    private static float ResolveSquadMovementIntervalSecondsCore(SoldierSnapshotDto soldier, bool isDragLimpStep = false)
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
    private static float ResolveSquadMovementVolumeDbCore(SoldierSnapshotDto soldier, bool isLimpScuff = false)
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
    private static List<SquadMovementCue> EvaluateSquadMovementCuesCore(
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

            float interval = ResolveSquadMovementIntervalSecondsCore(soldier, isDragLimpStep);
            float acc = state.PhaseAccumulators.TryGetValue(soldier.Id, out float existingAcc)
                ? existingAcc
                : ComputeInitialMovementPhaseCore(soldier.Id, interval);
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
            float volumeDb = ResolveSquadMovementVolumeDbCore(soldier, emitLimpScuff);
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
            float initialInterval = ResolveSquadMovementIntervalSecondsCore(soldier, isDragLimpStep: false);
            state.PhaseAccumulators[soldier.Id] = ComputeInitialMovementPhaseCore(soldier.Id, initialInterval);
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

    private void InitializeSquadMovementPool()
    {
        int count = Math.Max(1, SquadMovementPoolSize);
        for (int i = 0; i < count; i++)
        {
            _squadMovementPool.Add(
                CreateSquadBusPlayer3D(
                    $"SquadMovement3D_{i}",
                    SquadMovementUnitSize,
                    SquadMovementMaxDistance));
        }
    }

    private void LoadSquadMovementStreams()
    {
        LoadStreamGroup(SquadFootstepCuePaths, _squadMovementStreams);
        LoadStreamGroup(SquadCrouchCuePaths, _squadMovementStreams);
        LoadStreamGroup(SquadCrawlCuePaths, _squadMovementStreams);
        LoadStreamGroup(SquadLimpCuePaths, _squadMovementStreams);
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

        var cues = EvaluateSquadMovementCuesCore(_squadMovementTracker, snapshot, IsSimPositionOnScreen);
        for (int i = 0; i < cues.Count; i++)
        {
            PlaySquadMovementCue(cues[i]);
        }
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
}
