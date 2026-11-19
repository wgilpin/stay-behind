using Godot;
using StayBehind.Core;
using StayBehind.Sensors;
using System;

namespace StayBehind.Presentation;

public partial class CombatAudioPresenter
{
    public static readonly string[] CovertProceduralCueKeys =
    {
        "sfx_rifle_suppressed",
        "sfx_rifle_22lr",
        "sfx_pistol_9mm",
        "sfx_dagger_fs",
        "sfx_corpse_discovered",
        "sfx_checkin_missed",
        "sfx_radio_call",
        "sfx_breach_wire",
        "sfx_breach_pry",
        "sfx_smoke_pop",
        "sfx_claymore_arm",
        "sfx_claymore_blast",
        "sfx_pe8_arm",
        "sfx_thermite_hiss",
        "sfx_fixture_blast",
        "sfx_fixture_collapse"
    };

    /// <summary>Sabotage cues; a destroyed fixture is a blast when its acoustic tier is loud, else a quiet collapse.</summary>
    public static bool TryResolveSabotageCue(SimEventKind kind, AcousticTier tier, out string cueKey)
    {
        switch (kind)
        {
            case SimEventKind.Pe8Armed:
                cueKey = "sfx_pe8_arm";
                return true;
            case SimEventKind.ThermiteStarted:
                cueKey = "sfx_thermite_hiss";
                return true;
            case SimEventKind.FixtureDestroyed:
                cueKey = tier == AcousticTier.LoudUnsuppressed ? "sfx_fixture_blast" : "sfx_fixture_collapse";
                return true;
            default:
                cueKey = string.Empty;
                return false;
        }
    }

    public static bool TryResolveCovertOrdnanceCue(SimEventKind kind, out string cueKey)
    {
        switch (kind)
        {
            case SimEventKind.SmokeThrown:
                cueKey = "sfx_smoke_pop";
                return true;
            case SimEventKind.ClaymoreEmplaced:
                cueKey = "sfx_claymore_arm";
                return true;
            case SimEventKind.ClaymoreDetonated:
                cueKey = "sfx_claymore_blast";
                return true;
            default:
                cueKey = string.Empty;
                return false;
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
            "sfx_radio_call" => 0.48f,
            "sfx_breach_wire" => 0.22f,
            "sfx_breach_pry" => 0.32f,
            "sfx_smoke_pop" => 0.30f,
            "sfx_claymore_arm" => 0.09f,
            "sfx_claymore_blast" => 0.65f,
            "sfx_pe8_arm" => 0.20f,
            "sfx_thermite_hiss" => 0.55f,
            "sfx_fixture_blast" => 0.85f,
            "sfx_fixture_collapse" => 0.30f,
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
                "sfx_radio_call" =>
                    t < 0.07f
                        ? (MathF.Sin(MathF.Tau * 1850.0f * t) * 0.35f
                           + MathF.Sin(MathF.Tau * 2420.0f * t) * 0.28f
                           + noise * 0.25f) * (1.0f - 0.35f * (t / 0.07f))
                        : t < 0.42f
                            ? (MathF.Sin(MathF.Tau * (165.0f + 22.0f * MathF.Sin(MathF.Tau * 6.0f * t)) * t) * 0.38f
                               + MathF.Sin(MathF.Tau * 495.0f * t) * 0.22f
                               + MathF.Sin(MathF.Tau * 980.0f * t) * 0.14f
                               + noise * 0.14f) * (0.55f + 0.45f * MathF.Sin(MathF.Tau * 11.0f * t))
                            : (MathF.Sin(MathF.Tau * 2100.0f * t) * 0.32f + noise * 0.26f) * MathF.Exp(-45.0f * (t - 0.42f)),
                "sfx_breach_wire" =>
                    (MathF.Sin(MathF.Tau * (1640.0f - 780.0f * normT) * t) * 0.52f
                     + MathF.Sin(MathF.Tau * 2380.0f * t) * 0.22f
                     + noise * 0.26f) * MathF.Exp(-19.0f * t),
                "sfx_breach_pry" =>
                    (MathF.Sin(MathF.Tau * (190.0f + 130.0f * normT) * t) * 0.54f
                     + (t > 0.16f ? noise * 0.42f * MathF.Exp(-28.0f * (t - 0.16f)) : noise * 0.16f)) * (1.0f - 0.65f * normT),
                "sfx_smoke_pop" =>
                    (MathF.Sin(MathF.Tau * (260.0f - 140.0f * normT) * t) * 0.40f + noise * 0.45f) * MathF.Exp(-9.0f * t),
                "sfx_claymore_arm" =>
                    MathF.Sin(MathF.Tau * 1900.0f * t) * 0.50f * MathF.Exp(-55.0f * t)
                    + MathF.Sin(MathF.Tau * 1250.0f * t) * 0.30f * MathF.Exp(-40.0f * t),
                "sfx_claymore_blast" =>
                    (MathF.Sin(MathF.Tau * (120.0f - 70.0f * normT) * t) * 0.60f + noise * 0.50f) * MathF.Exp(-7.0f * t),
                "sfx_pe8_arm" =>
                    (t < 0.08f || (t > 0.12f && t < 0.2f) ? MathF.Sin(MathF.Tau * 1450.0f * t) * 0.45f : 0.0f),
                "sfx_thermite_hiss" =>
                    noise * 0.30f * MathF.Min(1.0f, t * 30.0f) * (1.0f - 0.6f * normT),
                "sfx_fixture_blast" =>
                    (MathF.Sin(MathF.Tau * (95.0f - 55.0f * normT) * t) * 0.65f + noise * 0.55f) * MathF.Exp(-5.5f * t),
                "sfx_fixture_collapse" =>
                    (MathF.Sin(MathF.Tau * (150.0f - 80.0f * normT) * t) * 0.45f + noise * 0.20f) * MathF.Exp(-12.0f * t),
                _ => 0.0f
            };

            short pcm = (short)Math.Clamp(sample * 24000.0f, short.MinValue, short.MaxValue);
            data[i * 2] = (byte)(pcm & 0xFF);
            data[i * 2 + 1] = (byte)((pcm >> 8) & 0xFF);
        }

        return data;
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
}
