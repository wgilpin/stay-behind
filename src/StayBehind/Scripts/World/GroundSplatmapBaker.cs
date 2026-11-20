using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Pre-bakes static ground blend weights (soil/grass patches, noise-perturbed tarmac roads,
/// muddy verges + tyre-rut/crown profile, and macro brightness/warmth variation) into a single
/// <c>RGBA8</c> <see cref="ImageTexture"/> at map load so <c>woodland_ground_blend.gdshader</c>
/// avoids per-pixel noise fetches and road SDF loops.
/// </summary>
public static class GroundSplatmapBaker
{
    public const int DefaultResolution = 2048;

    private readonly record struct PreparedRoadSegment(
        float Ax,
        float Az,
        float Bax,
        float Baz,
        float InvBaLenSq,
        float SegLen,
        float HalfWidth,
        bool OpenStart,
        bool OpenEnd,
        bool IsMud,
        float MinX,
        float MaxX,
        float MinZ,
        float MaxZ);

    /// <summary>
    /// Bakes a linear <c>RGBA8</c> splatmap texture covering <paramref name="bounds"/>:
    /// <list type="bullet">
    /// <item><c>R</c>: soil/leaf-litter vs. grass weight [0..1]</item>
    /// <item><c>G</c>: tarmac road core weight [0..1]</item>
    /// <item><c>B</c>: muddy verge weight (where tarmac &lt;= 0.5) or encoded rut/crown wear (0.5 + 0.5*rut - 0.5*crown where tarmac &gt; 0.5)</item>
    /// <item><c>A</c>: macro brightness/warmth variation [0..1]</item>
    /// </list>
    /// </summary>
    public static byte[] BakeSplatmapBytes(
        MapBounds bounds,
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments,
        int resolution = DefaultResolution)
    {
        int size = Math.Clamp(resolution, 64, 2048);
        byte[] data = new byte[size * size * 4];

        float minX = bounds.MinX;
        float minZ = bounds.MinZ;
        float width = MathF.Max(1.0f, bounds.MaxX - bounds.MinX);
        float depth = MathF.Max(1.0f, bounds.MaxZ - bounds.MinZ);
        float stepX = width / size;
        float stepZ = depth / size;

        PreparedRoadSegment[] prepared = PrepareSegments(segments);
        bool hasRoads = prepared.Length > 0;

        for (int py = 0; py < size; py++)
        {
            float wz = minZ + (py + 0.5f) * stepZ;
            int rowOffset = py * size * 4;

            for (int px = 0; px < size; px++)
            {
                float wx = minX + (px + 0.5f) * stepX;

                // R: Dual-scale soil/grass mask (18m macro 70% + 4m medium 30%)
                // Tightened threshold keeps ~75-80% lush nocturnal grass and ~20-25% dark peat hollows
                float maskMacro = Fbm2D(wx / 18.0f, wz / 18.0f, 1047, octaves: 3);
                float maskMed = Fbm2D(wx / 4.0f, wz / 4.0f, 2089, octaves: 3);
                float combined = Math.Clamp(maskMacro * 0.70f + maskMed * 0.30f, 0.0f, 1.0f);
                float soilWeight = Smoothstep(0.56f, 0.78f, combined);

                // A: Macro brightness/warmth variation (25m)
                float macroVar = Fbm2D(wx / 25.0f, wz / 25.0f, 3191, octaves: 2);

                // G & B: Road tarmac, muddy verge, and tyre-rut/crown profile
                float tarmacWeight = 0.0f;
                float blueChannel = 0.0f;

                if (hasRoads)
                {
                    float bestEdgeDelta = 1000.0f;
                    float bestDist = 1000.0f;
                    float bestHw = 3.0f;
                    bool bestIsMud = false;

                    for (int i = 0; i < prepared.Length; i++)
                    {
                        ref readonly PreparedRoadSegment seg = ref prepared[i];
                        if (wx < seg.MinX || wx > seg.MaxX || wz < seg.MinZ || wz > seg.MaxZ)
                        {
                            continue;
                        }

                        float pax = wx - seg.Ax;
                        float paz = wz - seg.Az;
                        float h = Math.Clamp((pax * seg.Bax + paz * seg.Baz) * seg.InvBaLenSq, 0.0f, 1.0f);
                        float dx = pax - seg.Bax * h;
                        float dz = paz - seg.Baz * h;
                        float dist = MathF.Sqrt(dx * dx + dz * dz);

                        float effHw = seg.HalfWidth;
                        if (seg.OpenStart)
                        {
                            effHw *= Smoothstep(0.0f, 2.2f, h * seg.SegLen);
                        }

                        if (seg.OpenEnd)
                        {
                            effHw *= Smoothstep(0.0f, 2.2f, (1.0f - h) * seg.SegLen);
                        }

                        float edgeDelta = dist - effHw;
                        if (edgeDelta < bestEdgeDelta)
                        {
                            bestEdgeDelta = edgeDelta;
                            bestDist = dist;
                            bestHw = MathF.Max(effHw, 0.25f);
                            bestIsMud = seg.IsMud;
                        }
                    }

                    // Rough UK lane edge scalloping: +/-0.82m combining 6.5m macro + 1.3m detail octaves
                    if (bestEdgeDelta < 1.90f)
                    {
                        float nVergeMac = Fbm2D(wx / 6.5f, wz / 6.5f, 1047, octaves: 2);
                        float nVergeDet = Fbm2D(wx / 1.3f, wz / 1.3f, 2089, octaves: 2);
                        float vergeJitter = ((nVergeMac * 0.68f + nVergeDet * 0.32f) * 2.0f - 1.0f) * 0.82f;
                        float dPert = bestEdgeDelta + vergeJitter;

                        float coreWeight = 1.0f - Smoothstep(-0.34f, 0.10f, dPert);
                        tarmacWeight = bestIsMud ? 0.0f : coreWeight;
                        float vergeWeight = (1.0f - Smoothstep(0.06f, 0.78f, dPert)) * (1.0f - tarmacWeight);

                        if (tarmacWeight > 0.5f)
                        {
                            float normLat = Math.Clamp(bestDist / bestHw, 0.0f, 1.5f);
                            float rutArg = (normLat - 0.36f) / 0.14f;
                            float crownArg = normLat / 0.18f;
                            float rutMask = MathF.Exp(-(rutArg * rutArg));
                            float crownMask = MathF.Exp(-(crownArg * crownArg));
                            blueChannel = Math.Clamp(0.5f + 0.5f * rutMask - 0.5f * crownMask, 0.0f, 1.0f);
                        }
                        else
                        {
                            blueChannel = vergeWeight;
                        }
                    }
                }

                int idx = rowOffset + px * 4;
                data[idx] = ToByte(soilWeight);
                data[idx + 1] = ToByte(tarmacWeight);
                data[idx + 2] = ToByte(blueChannel);
                data[idx + 3] = ToByte(macroVar);
            }
        }

        return data;
    }

    /// <summary>
    /// Evaluates the exact same dual-scale soil/rough-turf weight used when baking the ground splatmap,
    /// allowing ground-clutter scatter to place coarse grass tufts inside high-soil rough field pockets.
    /// </summary>
    public static float SampleSoilWeight(float wx, float wz)
    {
        float maskMacro = Fbm2D(wx / 18.0f, wz / 18.0f, 1047, octaves: 3);
        float maskMed = Fbm2D(wx / 4.0f, wz / 4.0f, 2089, octaves: 3);
        float combined = Math.Clamp(maskMacro * 0.70f + maskMed * 0.30f, 0.0f, 1.0f);
        return Smoothstep(0.56f, 0.78f, combined);
    }

    public static ImageTexture CreateSplatmapTexture(
        MapBounds bounds,
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments,
        int resolution = DefaultResolution)
    {
        int size = Math.Clamp(resolution, 64, 2048);
        byte[] bytes = BakeSplatmapBytes(bounds, segments, size);
        Image img = Image.CreateFromData(size, size, useMipmaps: false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(img);
    }

    private static PreparedRoadSegment[] PrepareSegments(
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments)
    {
        if (segments == null || segments.Count == 0)
        {
            return Array.Empty<PreparedRoadSegment>();
        }

        var list = new PreparedRoadSegment[segments.Count];
        for (int i = 0; i < segments.Count; i++)
        {
            RuralRoadRibbonBuilder.GroundRoadSegmentUniform s = segments[i];
            float bax = s.EndX - s.StartX;
            float baz = s.EndZ - s.StartZ;
            float lenSq = MathF.Max(bax * bax + baz * baz, 0.0001f);
            float hw = MathF.Max(s.HalfWidthMeters, 0.5f);
            float pad = hw + 2.0f;

            list[i] = new PreparedRoadSegment(
                s.StartX,
                s.StartZ,
                bax,
                baz,
                1.0f / lenSq,
                MathF.Sqrt(lenSq),
                hw,
                s.OpenStart,
                s.OpenEnd,
                s.IsMudTrack,
                MathF.Min(s.StartX, s.EndX) - pad,
                MathF.Max(s.StartX, s.EndX) + pad,
                MathF.Min(s.StartZ, s.EndZ) - pad,
                MathF.Max(s.StartZ, s.EndZ) + pad);
        }

        return list;
    }

    private static float Fbm2D(float x, float z, int seed, int octaves)
    {
        float sum = 0.0f;
        float amp = 0.5f;
        float norm = 0.0f;
        float freq = 1.0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += ValueNoise2D(x * freq, z * freq, seed + o * 1013) * amp;
            norm += amp;
            amp *= 0.5f;
            freq *= 2.03f;
        }

        return norm > 0.0f ? sum / norm : 0.5f;
    }

    private static float ValueNoise2D(float x, float z, int seed)
    {
        int x0 = (int)MathF.Floor(x);
        int z0 = (int)MathF.Floor(z);
        float fx = x - x0;
        float fz = z - z0;
        float ux = fx * fx * (3.0f - 2.0f * fx);
        float uz = fz * fz * (3.0f - 2.0f * fz);

        float n00 = Hash2D(x0, z0, seed);
        float n10 = Hash2D(x0 + 1, z0, seed);
        float n01 = Hash2D(x0, z0 + 1, seed);
        float n11 = Hash2D(x0 + 1, z0 + 1, seed);

        float nx0 = n00 + (n10 - n00) * ux;
        float nx1 = n01 + (n11 - n01) * ux;
        return nx0 + (nx1 - nx0) * uz;
    }

    private static float Hash2D(int x, int z, int seed)
    {
        uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / 16777215.0f;
    }

    private static float Smoothstep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - 2.0f * t);
    }

    private static byte ToByte(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255.0f), 0, 255);
}
