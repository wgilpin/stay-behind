using System;
using System.Collections.Generic;
using Godot;
using StayBehind.Core;

namespace StayBehind.Presentation;

public enum HatchSequencePhase
{
    IdleClosed = 0,
    IntroOpening = 1,
    IntroEmerging = 2,
    IntroClosing = 3,
    OutroOpening = 4,
    OutroDescending = 5,
    OutroClosing = 6,
}

public readonly struct HatchSoldierPose
{
    public HatchSoldierPose(string soldierId, bool isVisible, Vec3 position, bool isMoving, Vec3 facing)
    {
        SoldierId = soldierId;
        IsVisible = isVisible;
        Position = position;
        IsMoving = isMoving;
        Facing = facing;
    }

    public string SoldierId { get; }
    public bool IsVisible { get; }
    public Vec3 Position { get; }
    public bool IsMoving { get; }
    public Vec3 Facing { get; }
}

/// <summary>
/// Deterministic presentation state machine for the woodland hideout 1.5m hatch:
/// closed -> open -> 4 soldiers climb out -> close on start, and open -> climb down -> close on extraction.
/// </summary>
public sealed class HatchSequenceState
{
    public const float OpenDurationSeconds = 0.28f;
    public const float CloseDurationSeconds = 0.28f;
    public const float ClimbDurationSeconds = 0.24f;
    public const float RunDurationSeconds = 0.42f;
    public const float IntroStaggerSeconds = 0.10f;
    public const float OutroStaggerSeconds = 0.08f;
    public const float ShaftSubmergeDepthMeters = 1.35f;
    public const float ShaftExitRimOffsetZ = -0.45f;

    private readonly Dictionary<string, int> _soldierIndexById = new(StringComparer.Ordinal);
    private readonly HashSet<string> _hiddenAfterOutro = new(StringComparer.Ordinal);
    private string[] _soldierIds = Array.Empty<string>();
    private Vec3 _hatchCenter;
    private Vec3[] _anchorPositions = Array.Empty<Vec3>();
    private float _phaseElapsedSeconds;

    public HatchSequencePhase Phase { get; private set; } = HatchSequencePhase.IdleClosed;
    public float HatchOpenFraction { get; private set; }
    public bool IsActive => Phase != HatchSequencePhase.IdleClosed;
    public bool ShouldHoldSimulation => Phase == HatchSequencePhase.IntroOpening || Phase == HatchSequencePhase.IntroEmerging;
    public bool ShouldOverrideSoldiers => IsActive || _hiddenAfterOutro.Count > 0;

    public void Reset()
    {
        Phase = HatchSequencePhase.IdleClosed;
        HatchOpenFraction = 0.0f;
        _phaseElapsedSeconds = 0.0f;
        _soldierIds = Array.Empty<string>();
        _anchorPositions = Array.Empty<Vec3>();
        _soldierIndexById.Clear();
        _hiddenAfterOutro.Clear();
    }

    public void BeginIntro(string[] soldierIds, Vec3 hatchCenter, Vec3[] spawnPositions)
    {
        Reset();
        if (soldierIds == null || spawnPositions == null || soldierIds.Length == 0 || soldierIds.Length != spawnPositions.Length)
        {
            return;
        }

        _soldierIds = (string[])soldierIds.Clone();
        _anchorPositions = (Vec3[])spawnPositions.Clone();
        _hatchCenter = hatchCenter;
        for (int i = 0; i < _soldierIds.Length; i++)
        {
            _soldierIndexById[_soldierIds[i]] = i;
        }

        Phase = HatchSequencePhase.IntroOpening;
        HatchOpenFraction = 0.0f;
        _phaseElapsedSeconds = 0.0f;
    }

    public void BeginExtraction(string[] extractedSoldierIds, Vec3 hatchCenter, Vec3[] currentPositions)
    {
        Reset();
        if (extractedSoldierIds == null || currentPositions == null || extractedSoldierIds.Length == 0 || extractedSoldierIds.Length != currentPositions.Length)
        {
            return;
        }

        _soldierIds = (string[])extractedSoldierIds.Clone();
        _anchorPositions = (Vec3[])currentPositions.Clone();
        _hatchCenter = hatchCenter;
        for (int i = 0; i < _soldierIds.Length; i++)
        {
            _soldierIndexById[_soldierIds[i]] = i;
        }

        Phase = HatchSequencePhase.OutroOpening;
        HatchOpenFraction = 0.0f;
        _phaseElapsedSeconds = 0.0f;
    }

    public void Step(float deltaSeconds)
    {
        if (deltaSeconds <= 0.0f || Phase == HatchSequencePhase.IdleClosed)
        {
            return;
        }

        float remaining = deltaSeconds;
        while (remaining > 1e-6f && Phase != HatchSequencePhase.IdleClosed)
        {
            float duration = GetCurrentPhaseDuration();
            if (duration <= 0.0f)
            {
                AdvanceToNextPhase();
                continue;
            }

            float timeLeft = Mathf.Max(0.0f, duration - _phaseElapsedSeconds);
            if (remaining < timeLeft)
            {
                _phaseElapsedSeconds += remaining;
                remaining = 0.0f;
                UpdateOpenFraction();
            }
            else
            {
                remaining -= timeLeft;
                _phaseElapsedSeconds = duration;
                UpdateOpenFraction();
                AdvanceToNextPhase();
            }
        }
    }

    public bool TryGetSoldierPose(string soldierId, out HatchSoldierPose pose)
    {
        if (!string.IsNullOrEmpty(soldierId) && _hiddenAfterOutro.Contains(soldierId))
        {
            var hiddenPos = new Vec3(_hatchCenter.X, _hatchCenter.Y - ShaftSubmergeDepthMeters, _hatchCenter.Z);
            pose = new HatchSoldierPose(soldierId, isVisible: false, hiddenPos, isMoving: false, new Vec3(0.0f, 0.0f, -1.0f));
            return true;
        }

        if (!IsActive || string.IsNullOrEmpty(soldierId) || !_soldierIndexById.TryGetValue(soldierId, out int idx))
        {
            pose = default;
            return false;
        }

        Vec3 target = _anchorPositions[idx];
        Vec3 shaftBottom = new Vec3(_hatchCenter.X, _hatchCenter.Y - ShaftSubmergeDepthMeters, _hatchCenter.Z);
        Vec3 rimPos = new Vec3(_hatchCenter.X, _hatchCenter.Y, _hatchCenter.Z + ShaftExitRimOffsetZ);
        Vec3 northFacing = new Vec3(0.0f, 0.0f, -1.0f);

        switch (Phase)
        {
            case HatchSequencePhase.IntroOpening:
                pose = new HatchSoldierPose(soldierId, isVisible: false, shaftBottom, isMoving: false, northFacing);
                return true;

            case HatchSequencePhase.IntroEmerging:
            {
                float localTime = _phaseElapsedSeconds - idx * IntroStaggerSeconds;
                if (localTime <= 0.0f)
                {
                    pose = new HatchSoldierPose(soldierId, isVisible: false, shaftBottom, isMoving: false, northFacing);
                    return true;
                }

                if (localTime < ClimbDurationSeconds)
                {
                    float t = Mathf.Clamp(localTime / ClimbDurationSeconds, 0.0f, 1.0f);
                    var pos = LerpVec3(shaftBottom, rimPos, t);
                    pose = new HatchSoldierPose(soldierId, isVisible: t >= 0.18f, pos, isMoving: true, NormalizeHorizontalOrDefault(target, rimPos, northFacing));
                    return true;
                }

                float runT = Mathf.Clamp((localTime - ClimbDurationSeconds) / RunDurationSeconds, 0.0f, 1.0f);
                var runPos = LerpVec3(rimPos, target, runT);
                pose = new HatchSoldierPose(soldierId, isVisible: true, runPos, isMoving: runT < 0.99f, NormalizeHorizontalOrDefault(target, rimPos, northFacing));
                return true;
            }

            case HatchSequencePhase.IntroClosing:
                pose = new HatchSoldierPose(soldierId, isVisible: true, target, isMoving: false, northFacing);
                return true;

            case HatchSequencePhase.OutroOpening:
            {
                Vec3 southFacing = NormalizeHorizontalOrDefault(rimPos, target, new Vec3(0.0f, 0.0f, 1.0f));
                pose = new HatchSoldierPose(soldierId, isVisible: true, target, isMoving: false, southFacing);
                return true;
            }

            case HatchSequencePhase.OutroDescending:
            {
                float localTime = _phaseElapsedSeconds - idx * OutroStaggerSeconds;
                Vec3 toRimFacing = NormalizeHorizontalOrDefault(rimPos, target, new Vec3(0.0f, 0.0f, 1.0f));
                if (localTime <= 0.0f)
                {
                    pose = new HatchSoldierPose(soldierId, isVisible: true, target, isMoving: false, toRimFacing);
                    return true;
                }

                if (localTime < RunDurationSeconds)
                {
                    float runT = Mathf.Clamp(localTime / RunDurationSeconds, 0.0f, 1.0f);
                    var runPos = LerpVec3(target, rimPos, runT);
                    pose = new HatchSoldierPose(soldierId, isVisible: true, runPos, isMoving: true, toRimFacing);
                    return true;
                }

                float climbT = Mathf.Clamp((localTime - RunDurationSeconds) / ClimbDurationSeconds, 0.0f, 1.0f);
                var climbPos = LerpVec3(rimPos, shaftBottom, climbT);
                pose = new HatchSoldierPose(soldierId, isVisible: climbT < 0.82f, climbPos, isMoving: climbT < 0.99f, toRimFacing);
                return true;
            }

            case HatchSequencePhase.OutroClosing:
                pose = new HatchSoldierPose(soldierId, isVisible: false, shaftBottom, isMoving: false, northFacing);
                return true;

            default:
                pose = default;
                return false;
        }
    }

    private float GetCurrentPhaseDuration()
    {
        return Phase switch
        {
            HatchSequencePhase.IntroOpening => OpenDurationSeconds,
            HatchSequencePhase.IntroEmerging => ComputeStaggeredTotalDuration(_soldierIds.Length, IntroStaggerSeconds),
            HatchSequencePhase.IntroClosing => CloseDurationSeconds,
            HatchSequencePhase.OutroOpening => OpenDurationSeconds,
            HatchSequencePhase.OutroDescending => ComputeStaggeredTotalDuration(_soldierIds.Length, OutroStaggerSeconds),
            HatchSequencePhase.OutroClosing => CloseDurationSeconds,
            _ => 0.0f
        };
    }

    private static float ComputeStaggeredTotalDuration(int count, float staggerSeconds)
    {
        if (count <= 0)
        {
            return 0.0f;
        }

        return (count - 1) * staggerSeconds + ClimbDurationSeconds + RunDurationSeconds;
    }

    private void UpdateOpenFraction()
    {
        switch (Phase)
        {
            case HatchSequencePhase.IntroOpening:
            case HatchSequencePhase.OutroOpening:
                HatchOpenFraction = SmoothStep01(_phaseElapsedSeconds / OpenDurationSeconds);
                break;

            case HatchSequencePhase.IntroEmerging:
            case HatchSequencePhase.OutroDescending:
                HatchOpenFraction = 1.0f;
                break;

            case HatchSequencePhase.IntroClosing:
            case HatchSequencePhase.OutroClosing:
                HatchOpenFraction = 1.0f - SmoothStep01(_phaseElapsedSeconds / CloseDurationSeconds);
                break;

            default:
                HatchOpenFraction = 0.0f;
                break;
        }
    }

    private void AdvanceToNextPhase()
    {
        _phaseElapsedSeconds = 0.0f;
        switch (Phase)
        {
            case HatchSequencePhase.IntroOpening:
                Phase = HatchSequencePhase.IntroEmerging;
                HatchOpenFraction = 1.0f;
                break;

            case HatchSequencePhase.IntroEmerging:
                Phase = HatchSequencePhase.IntroClosing;
                HatchOpenFraction = 1.0f;
                break;

            case HatchSequencePhase.IntroClosing:
                Phase = HatchSequencePhase.IdleClosed;
                HatchOpenFraction = 0.0f;
                break;

            case HatchSequencePhase.OutroOpening:
                Phase = HatchSequencePhase.OutroDescending;
                HatchOpenFraction = 1.0f;
                break;

            case HatchSequencePhase.OutroDescending:
                for (int i = 0; i < _soldierIds.Length; i++)
                {
                    _hiddenAfterOutro.Add(_soldierIds[i]);
                }
                Phase = HatchSequencePhase.OutroClosing;
                HatchOpenFraction = 1.0f;
                break;

            case HatchSequencePhase.OutroClosing:
                Phase = HatchSequencePhase.IdleClosed;
                HatchOpenFraction = 0.0f;
                break;

            default:
                Phase = HatchSequencePhase.IdleClosed;
                HatchOpenFraction = 0.0f;
                break;
        }
    }

    private static float SmoothStep01(float raw)
    {
        float t = Mathf.Clamp(raw, 0.0f, 1.0f);
        return t * t * (3.0f - 2.0f * t);
    }

    private static Vec3 LerpVec3(Vec3 a, Vec3 b, float t)
    {
        return new Vec3(
            Mathf.Lerp(a.X, b.X, t),
            Mathf.Lerp(a.Y, b.Y, t),
            Mathf.Lerp(a.Z, b.Z, t));
    }

    private static Vec3 NormalizeHorizontalOrDefault(Vec3 to, Vec3 from, Vec3 fallback)
    {
        float dx = to.X - from.X;
        float dz = to.Z - from.Z;
        float lenSq = dx * dx + dz * dz;
        if (lenSq <= 1e-6f)
        {
            return fallback;
        }

        float inv = 1.0f / Mathf.Sqrt(lenSq);
        return new Vec3(dx * inv, 0.0f, dz * inv);
    }
}
