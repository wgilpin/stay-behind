using Godot;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Builds layered procedural botanical hedgerows: a tapered mossy earthen hedgebank
/// (~0.35m high, ~1.1m wide at base) topped with densely packed MultiMeshInstance3D
/// Poly Haven shrub glTF variants using AlphaScissor + two-sided leaf materials.
/// </summary>
public static class BotanicalHedgerowBuilder
{
    public const string MossyEarthDiffPath = "res://Assets/textures/forest_floor_diff_2k.png";
    public const string MossyEarthNormalPath = "res://Assets/textures/forest_floor_nor_gl_2k.png";
    public const string MossyEarthRoughPath = "res://Assets/textures/forest_floor_rough_2k.png";
    public const string MossyEarthDispPath = "res://Assets/textures/forest_floor_disp_2k.png";

    public static readonly string[] ShrubModelPaths =
    [
        "res://Assets/models/shrub_02/shrub_02_2k.gltf",
        "res://Assets/models/shrub_03/shrub_03_2k.gltf",
        "res://Assets/models/shrub_04/shrub_04_2k.gltf",
    ];

    public static readonly string[] OptimizedShrubModelPaths =
    [
        "res://Assets/models_optimized/shrub_02/variant_0.res",
        "res://Assets/models_optimized/shrub_02/variant_1.res",
        "res://Assets/models_optimized/shrub_02/variant_2.res",
        "res://Assets/models_optimized/shrub_02/variant_3.res",
        "res://Assets/models_optimized/shrub_03/variant_0.res",
        "res://Assets/models_optimized/shrub_03/variant_1.res",
        "res://Assets/models_optimized/shrub_03/variant_2.res",
        "res://Assets/models_optimized/shrub_03/variant_3.res",
        "res://Assets/models_optimized/shrub_04/variant_0.res",
    ];

    public const float BankHeightMeters = 0.35f;
    public const float BankBaseWidthMeters = 1.10f;
    public const float BankTopWidthMeters = 0.65f;
    public const float BankSubdivisionStepMeters = 0.45f;
    public const float BankNoiseAmplitudeMeters = 0.03f;
    public const float BankUvTilesPerMeter = 0.55f;

    public const float ShrubSpacingMinMeters = 0.40f;
    public const float ShrubSpacingMaxMeters = 0.60f;
    public const float LateralJitterMeters = 0.10f;
    public const float MinShrubScale = 0.85f;
    public const float MaxShrubScale = 1.25f;
    public const float TallBreakMinIntervalMeters = 4.0f;
    public const float TallBreakMaxIntervalMeters = 5.0f;
    public const float MinTallShrubScale = 1.40f;
    public const float MaxTallShrubScale = 1.60f;
    public const float TargetShrubCrownHeightMeters = 1.15f;
    public const float AlphaScissorThreshold = 0.5f;

    public readonly record struct ShrubPlacement(
        int VariantIndex,
        Vector3 LocalPosition,
        float YawRadians,
        float ScaleMultiplier,
        bool IsTallBreak);

    private sealed record CachedShrubMesh(Mesh Mesh, Vector3 BaseCenterOffset, float NormalizedHeightScale);

    private static StandardMaterial3D _cachedBankMaterial;
    private static List<CachedShrubMesh> _cachedShrubMeshes;

    /// <summary>
    /// Computes deterministic shrub placements along a hedge run of <paramref name="lengthMeters"/>
    /// (local X from -length/2 to +length/2, seated on top of the 0.35m earthen bank).
    /// Pure helper for xUnit reflection tests.
    /// </summary>
    public static List<ShrubPlacement> PlanShrubPlacements(
        float lengthMeters,
        int variantCount,
        string hedgeKey,
        uint seed)
    {
        var placements = new List<ShrubPlacement>();
        if (lengthMeters <= 0.15f || variantCount <= 0)
        {
            return placements;
        }

        float halfLen = lengthMeters * 0.5f;
        float cursor = 0.25f;
        float nextTallBreakDist = TallBreakMinIntervalMeters
            + HashToUnit(EnvironmentVisualAssets.ComputeDeterministicHash(hedgeKey + ":tall0", seed))
            * (TallBreakMaxIntervalMeters - TallBreakMinIntervalMeters);

        int idx = 0;
        while (cursor <= lengthMeters - 0.15f || idx == 0)
        {
            float clampedCursor = Math.Clamp(cursor, 0.15f, MathF.Max(0.15f, lengthMeters - 0.15f));
            string k = $"{hedgeKey}:shrub:{idx}";
            uint h0 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":a", seed);
            uint h1 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":b", seed);
            uint h2 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":c", seed);
            uint h3 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":d", seed);

            float x = -halfLen + clampedCursor;
            float zJitter = (HashToUnit(h0) * 2.0f - 1.0f) * LateralJitterMeters;
            float y = BankHeightMeters - 0.06f; // root slightly embedded into top of bank
            float yawRad = HashToUnit(h1) * MathF.Tau;

            bool isTallBreak = clampedCursor >= nextTallBreakDist;
            float scaleMult;
            if (isTallBreak)
            {
                scaleMult = MinTallShrubScale + HashToUnit(h2) * (MaxTallShrubScale - MinTallShrubScale);
                float nextInterval = TallBreakMinIntervalMeters
                    + HashToUnit(h3) * (TallBreakMaxIntervalMeters - TallBreakMinIntervalMeters);
                nextTallBreakDist = clampedCursor + nextInterval;
            }
            else
            {
                scaleMult = MinShrubScale + HashToUnit(h2) * (MaxShrubScale - MinShrubScale);
            }

            int variantIdx = (int)(h3 % (uint)variantCount);
            placements.Add(new ShrubPlacement(variantIdx, new Vector3(x, y, zJitter), yawRad, scaleMult, isTallBreak));

            float step = ShrubSpacingMinMeters + HashToUnit(h0 ^ 0x9E3779B9u) * (ShrubSpacingMaxMeters - ShrubSpacingMinMeters);
            cursor += step;
            idx++;
            if (lengthMeters <= 0.6f && idx >= 2)
            {
                break;
            }
        }

        return placements;
    }

    /// <summary>
    /// Creates a PBR StandardMaterial3D for the mossy earthen hedgebank using forest_floor 2K PNG maps.
    /// </summary>
    public static StandardMaterial3D CreateMossyEarthBankMaterial()
    {
        if (_cachedBankMaterial != null && GodotObject.IsInstanceValid(_cachedBankMaterial))
        {
            return _cachedBankMaterial;
        }

        var mat = new StandardMaterial3D
        {
            ResourceName = "ProceduralMossyEarthBankPbr",
            AlbedoColor = new Color(0.86f, 0.88f, 0.80f, 1.0f),
            NormalEnabled = true,
            NormalScale = 1.0f,
            HeightmapEnabled = true,
            HeightmapDeepParallax = true,
            HeightmapScale = 3.0f,
            HeightmapMinLayers = 8,
            HeightmapMaxLayers = 16,
        };

        if (ResourceLoader.Exists(MossyEarthDiffPath))
        {
            mat.AlbedoTexture = ResourceLoader.Load<Texture2D>(MossyEarthDiffPath);
        }

        if (ResourceLoader.Exists(MossyEarthNormalPath))
        {
            mat.NormalTexture = ResourceLoader.Load<Texture2D>(MossyEarthNormalPath);
        }

        if (ResourceLoader.Exists(MossyEarthRoughPath))
        {
            mat.RoughnessTexture = ResourceLoader.Load<Texture2D>(MossyEarthRoughPath);
        }

        if (ResourceLoader.Exists(MossyEarthDispPath))
        {
            mat.HeightmapTexture = ResourceLoader.Load<Texture2D>(MossyEarthDispPath);
        }

        _cachedBankMaterial = mat;
        return mat;
    }

    /// <summary>
    /// Builds a layered botanical hedgerow visual Node3D assembly:
    /// tapered earthen hedgebank + overlapping AlphaScissor shrub MultiMeshInstance3D layers.
    /// </summary>
    public static Node3D BuildHedgerowVisualAssembly(
        string hedgeKey,
        float lengthMeters,
        float targetHeightMeters,
        Transform3D worldTransform,
        uint seed,
        float bankBaseWidthMeters = BankBaseWidthMeters)
    {
        var root = new Node3D { Name = "BotanicalHedgerowVisual" };
        root.SetMeta("procedural_botanical_hedgerow", true);

        float effectiveBaseW = MathF.Max(0.85f, bankBaseWidthMeters);
        float effectiveTopW = MathF.Max(0.45f, effectiveBaseW * (BankTopWidthMeters / BankBaseWidthMeters));

        ArrayMesh bankMesh = BuildEarthenHedgebankMesh(
            lengthMeters,
            BankHeightMeters,
            effectiveBaseW,
            effectiveTopW,
            worldTransform,
            (int)(seed & 0x7FFFFFFFu));

        root.AddChild(new MeshInstance3D
        {
            Name = "EarthenHedgebankMesh",
            Mesh = bankMesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });

        List<CachedShrubMesh> shrubs = LoadShrubMeshes();
        if (shrubs.Count > 0)
        {
            List<ShrubPlacement> placements = PlanShrubPlacements(lengthMeters, shrubs.Count, hedgeKey, seed);
            float crownHeightRatio = Math.Clamp((targetHeightMeters - BankHeightMeters + 0.15f) / TargetShrubCrownHeightMeters, 0.75f, 1.35f);
            AttachShrubMultiMeshes(root, shrubs, placements, crownHeightRatio);
        }

        return root;
    }

    /// <summary>
    /// Builds a low tapered earthen mound ArrayMesh (~0.35m high, ~1.1m base width) with subtle
    /// world-space noise undulation, world-scaled UV1s, normals, and tangents.
    /// </summary>
    public static ArrayMesh BuildEarthenHedgebankMesh(
        float lengthMeters,
        float bankHeightMeters,
        float baseWidthMeters,
        float topWidthMeters,
        Transform3D worldTransform,
        int noiseSeed)
    {
        int segX = Math.Max(1, (int)MathF.Round(MathF.Max(0.4f, lengthMeters) / BankSubdivisionStepMeters));
        float halfLen = lengthMeters * 0.5f;
        float halfBaseW = baseWidthMeters * 0.5f;
        float halfTopW = topWidthMeters * 0.5f;

        var noise = new FastNoiseLite
        {
            Seed = noiseSeed + 713,
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = 0.65f,
            FractalOctaves = 2,
        };

        Basis invWorldBasis = worldTransform.Basis.Inverse();

        Vector3 DisplaceBank(Vector3 localPos, bool isBase)
        {
            Vector3 worldPos = worldTransform * localPos;
            float wx = MathF.Round(worldPos.X * 1000.0f) * 0.001f;
            float wy = MathF.Round(worldPos.Y * 1000.0f) * 0.001f;
            float wz = MathF.Round(worldPos.Z * 1000.0f) * 0.001f;

            float nx = noise.GetNoise3D(wx, wy, wz);
            float ny = noise.GetNoise3D(wx + 23.1f, wy + 11.7f, wz + 41.9f);
            float nz = noise.GetNoise3D(wx + 59.3f, wy + 31.3f, wz + 19.7f);

            var worldDisp = new Vector3(
                nx * BankNoiseAmplitudeMeters,
                isBase ? 0.0f : ny * BankNoiseAmplitudeMeters,
                nz * BankNoiseAmplitudeMeters);

            Vector3 displaced = localPos + invWorldBasis * worldDisp;
            if (isBase)
            {
                displaced.Y = -0.04f;
            }
            return displaced;
        }

        var frontBase = new Vector3[segX + 1];
        var frontTop = new Vector3[segX + 1];
        var backBase = new Vector3[segX + 1];
        var backTop = new Vector3[segX + 1];

        for (int ix = 0; ix <= segX; ix++)
        {
            float x = -halfLen + ((float)ix / segX) * lengthMeters;
            frontBase[ix] = DisplaceBank(new Vector3(x, 0.0f, halfBaseW), isBase: true);
            frontTop[ix] = DisplaceBank(new Vector3(x, bankHeightMeters, halfTopW), isBase: false);
            backBase[ix] = DisplaceBank(new Vector3(x, 0.0f, -halfBaseW), isBase: true);
            backTop[ix] = DisplaceBank(new Vector3(x, bankHeightMeters, -halfTopW), isBase: false);
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(1u);

        float slopeLen = MathF.Sqrt(bankHeightMeters * bankHeightMeters + (halfBaseW - halfTopW) * (halfBaseW - halfTopW));
        float vSlope = slopeLen * BankUvTilesPerMeter;
        float vTop = topWidthMeters * BankUvTilesPerMeter;

        for (int ix = 0; ix < segX; ix++)
        {
            float u0 = ((float)ix / segX) * lengthMeters * BankUvTilesPerMeter;
            float u1 = ((float)(ix + 1) / segX) * lengthMeters * BankUvTilesPerMeter;

            // +Z slope
            AddQuad(st,
                frontBase[ix], new Vector2(u0, 0.0f),
                frontBase[ix + 1], new Vector2(u1, 0.0f),
                frontTop[ix + 1], new Vector2(u1, vSlope),
                frontTop[ix], new Vector2(u0, vSlope));

            // Top crest
            AddQuad(st,
                frontTop[ix], new Vector2(u0, 0.0f),
                frontTop[ix + 1], new Vector2(u1, 0.0f),
                backTop[ix + 1], new Vector2(u1, vTop),
                backTop[ix], new Vector2(u0, vTop));

            // -Z slope
            AddQuad(st,
                backBase[ix + 1], new Vector2(u1, 0.0f),
                backBase[ix], new Vector2(u0, 0.0f),
                backTop[ix], new Vector2(u0, vSlope),
                backTop[ix + 1], new Vector2(u1, vSlope));
        }

        // -X and +X tapered end caps
        float uBaseW = baseWidthMeters * BankUvTilesPerMeter;
        float uTopW = topWidthMeters * BankUvTilesPerMeter;
        AddQuad(st,
            backBase[0], new Vector2(0.0f, 0.0f),
            frontBase[0], new Vector2(uBaseW, 0.0f),
            frontTop[0], new Vector2(uTopW, vSlope),
            backTop[0], new Vector2(0.0f, vSlope));

        AddQuad(st,
            frontBase[segX], new Vector2(0.0f, 0.0f),
            backBase[segX], new Vector2(uBaseW, 0.0f),
            backTop[segX], new Vector2(uTopW, vSlope),
            frontTop[segX], new Vector2(0.0f, vSlope));

        st.GenerateNormals();
        st.GenerateTangents();
        ArrayMesh mesh = st.Commit();
        if (mesh.GetSurfaceCount() > 0)
        {
            mesh.SurfaceSetMaterial(0, CreateMossyEarthBankMaterial());
        }

        return mesh;
    }

    private static void AddQuad(
        SurfaceTool st,
        Vector3 a, Vector2 uvA,
        Vector3 b, Vector2 uvB,
        Vector3 c, Vector2 uvC,
        Vector3 d, Vector2 uvD)
    {
        st.SetUV(uvA); st.AddVertex(a);
        st.SetUV(uvC); st.AddVertex(c);
        st.SetUV(uvB); st.AddVertex(b);

        st.SetUV(uvA); st.AddVertex(a);
        st.SetUV(uvD); st.AddVertex(d);
        st.SetUV(uvC); st.AddVertex(c);
    }

    private static void AttachShrubMultiMeshes(
        Node3D parent,
        List<CachedShrubMesh> shrubs,
        List<ShrubPlacement> placements,
        float crownHeightRatio)
    {
        var buckets = new List<ShrubPlacement>[shrubs.Count];
        for (int i = 0; i < buckets.Length; i++)
        {
            buckets[i] = new List<ShrubPlacement>();
        }

        for (int i = 0; i < placements.Count; i++)
        {
            int idx = Math.Clamp(placements[i].VariantIndex, 0, shrubs.Count - 1);
            buckets[idx].Add(placements[i]);
        }

        for (int s = 0; s < shrubs.Count; s++)
        {
            List<ShrubPlacement> items = buckets[s];
            if (items.Count == 0)
            {
                continue;
            }

            CachedShrubMesh cached = shrubs[s];
            var multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = cached.Mesh,
                InstanceCount = items.Count,
            };

            for (int i = 0; i < items.Count; i++)
            {
                ShrubPlacement item = items[i];
                float uniformScale = cached.NormalizedHeightScale * crownHeightRatio * item.ScaleMultiplier;
                // Slightly widen horizontal footprint so adjacent shrubs at 0.4-0.6m intersect densely.
                var scaleVec = new Vector3(uniformScale * 1.12f, uniformScale, uniformScale * 1.12f);
                Basis rotY = new Basis(Vector3.Up, item.YawRadians);
                Basis finalBasis = rotY.Scaled(scaleVec);
                Vector3 origin = item.LocalPosition + finalBasis * cached.BaseCenterOffset;
                multiMesh.SetInstanceTransform(i, new Transform3D(finalBasis, origin));
            }

            parent.AddChild(new MultiMeshInstance3D
            {
                Name = $"HedgerowShrubsMultiMesh_{s}",
                Multimesh = multiMesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });
        }
    }

    private static List<CachedShrubMesh> LoadShrubMeshes()
    {
        if (_cachedShrubMeshes != null)
        {
            return _cachedShrubMeshes;
        }

        var loaded = new List<CachedShrubMesh>();
        for (int i = 0; i < OptimizedShrubModelPaths.Length; i++)
        {
            string optPath = OptimizedShrubModelPaths[i];
            if (!ResourceLoader.Exists(optPath))
            {
                continue;
            }

            Mesh optMesh = ResourceLoader.Load<Mesh>(optPath);
            if (optMesh != null)
            {
                AddCachedShrubMesh(optMesh, loaded);
            }
        }

        if (loaded.Count > 0)
        {
            _cachedShrubMeshes = loaded;
            return loaded;
        }

        for (int i = 0; i < ShrubModelPaths.Length; i++)
        {
            string path = ShrubModelPaths[i];
            if (!ResourceLoader.Exists(path))
            {
                continue;
            }

            var packed = ResourceLoader.Load<PackedScene>(path);
            if (packed == null || packed.Instantiate() is not Node root)
            {
                continue;
            }

            try
            {
                ExtractShrubMeshesRecursive(root, loaded);
            }
            finally
            {
                root.Free();
            }
        }

        _cachedShrubMeshes = loaded;
        return loaded;
    }

    private static void AddCachedShrubMesh(Mesh preparedMesh, List<CachedShrubMesh> destination)
    {
        Aabb aabb = preparedMesh.GetAabb();
        float height = MathF.Max(0.18f, aabb.Size.Y);
        float normalizedScale = Math.Clamp(TargetShrubCrownHeightMeters / height, 0.45f, 4.5f);
        var baseCenterOffset = new Vector3(
            -(aabb.Position.X + aabb.Size.X * 0.5f),
            -aabb.Position.Y,
            -(aabb.Position.Z + aabb.Size.Z * 0.5f));

        destination.Add(new CachedShrubMesh(preparedMesh, baseCenterOffset, normalizedScale));
    }

    private static void ExtractShrubMeshesRecursive(Node node, List<CachedShrubMesh> destination)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            Mesh preparedMesh = DuplicateMeshWithAlphaScissorFoliage(mi);
            AddCachedShrubMesh(preparedMesh, destination);
        }

        foreach (Node child in node.GetChildren())
        {
            ExtractShrubMeshesRecursive(child, destination);
        }
    }

    /// <summary>
    /// Duplicates a shrub Mesh and forces AlphaScissor (threshold 0.5) + CullMode.Disabled (two-sided)
    /// on every leaf/branch surface material so isometric views look full and cast crisp leaf shadows.
    /// </summary>
    private static Mesh DuplicateMeshWithAlphaScissorFoliage(MeshInstance3D mi)
    {
        Mesh duplicated = mi.Mesh.Duplicate() as Mesh ?? mi.Mesh;
        int surfaceCount = duplicated.GetSurfaceCount();
        for (int surface = 0; surface < surfaceCount; surface++)
        {
            Material activeMat = mi.GetActiveMaterial(surface) ?? duplicated.SurfaceGetMaterial(surface);
            if (activeMat is BaseMaterial3D baseMat && baseMat.Duplicate() is BaseMaterial3D alphaMat)
            {
                alphaMat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                alphaMat.AlphaScissorThreshold = AlphaScissorThreshold;
                alphaMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                duplicated.SurfaceSetMaterial(surface, alphaMat);
            }
        }

        return duplicated;
    }

    private static float HashToUnit(uint h) => (h & 0x00FFFFFFu) / 16777215.0f;
}
