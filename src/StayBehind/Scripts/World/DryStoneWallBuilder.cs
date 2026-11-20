using Godot;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Builds procedural subdivided trapezoidal dry-stone walls using SurfaceTool with
/// world-space FastNoiseLite displacement (guaranteeing gap-free shared seams between
/// adjacent segments), world-scaled UV1s, deep parallax PBR material, and MultiMeshInstance3D
/// coping stones and base rubble.
/// </summary>
public static class DryStoneWallBuilder
{
    public const string StoneWallDiffPath = "res://Assets/textures/stacked_stone_wall_diff_2k.png";
    public const string StoneWallNormalPath = "res://Assets/textures/stacked_stone_wall_nor_gl_2k.png";
    public const string StoneWallRoughPath = "res://Assets/textures/stacked_stone_wall_rough_2k.png";
    public const string StoneWallDispPath = "res://Assets/textures/stacked_stone_wall_disp_2k.png";

    public static readonly string[] RockModelPaths =
    [
        "res://Assets/models/boulder_01/boulder_01_2k.gltf",
        "res://Assets/models/rock_07/rock_07_2k.gltf",
    ];

    public static readonly string[] OptimizedRockModelPaths =
    [
        "res://Assets/models_optimized/boulder_01/boulder_01.res",
        "res://Assets/models_optimized/rock_07/rock_07.res",
    ];

    public const float DefaultBaseWidthMeters = 0.65f;
    public const float DefaultTopWidthMeters = 0.45f;
    public const float SubdivisionStepMeters = 0.30f;
    public const float DisplacementAmplitudeMeters = 0.03f; // 3cm (within 2-4cm organic range)
    public const float NoiseFrequency = 0.85f;
    public const float UvTilesPerMeter = 0.65f;
    public const float BaseEmbedMeters = 0.03f;

    public const float CopingMinDiameterMeters = 0.20f;
    public const float CopingMaxDiameterMeters = 0.35f;
    public const float CopingSpacingMeters = 0.26f;

    public const float RubbleMinDiameterMeters = 0.18f;
    public const float RubbleMaxDiameterMeters = 0.32f;
    public const float RubbleStepMeters = 0.75f;

    public readonly record struct RockScatterTransform(
        int ModelIndex,
        Vector3 LocalPosition,
        Vector3 EulerRadians,
        float TargetDiameterMeters,
        float VerticalScaleRatio);

    private sealed record CachedRockMesh(Mesh Mesh, Vector3 CenterOffset, float NormalizedScale);

    private static StandardMaterial3D _cachedWallMaterial;
    private static List<CachedRockMesh> _cachedRockMeshes;

    /// <summary>
    /// Computes deterministic subdivision counts along length and height at ~0.3m intervals.
    /// Pure helper for xUnit reflection verification.
    /// </summary>
    public static (int SegmentsLength, int SegmentsHeight) ComputeSubdivisionCounts(float lengthMeters, float heightMeters)
    {
        int segX = Math.Max(1, (int)MathF.Round(MathF.Max(0.3f, lengthMeters) / SubdivisionStepMeters));
        int segY = Math.Max(2, (int)MathF.Round(MathF.Max(0.6f, heightMeters) / SubdivisionStepMeters));
        return (segX, segY);
    }

    /// <summary>
    /// Computes deterministic coping stone and base rubble scatter transforms in wall-local space
    /// (wall length along X from -length/2 to +length/2, height along Y from 0 to heightMeters).
    /// </summary>
    public static List<RockScatterTransform> PlanRockScatter(
        float lengthMeters,
        float heightMeters,
        float baseWidthMeters,
        float topWidthMeters,
        int modelCount,
        string wallKey,
        uint seed)
    {
        var result = new List<RockScatterTransform>();
        if (lengthMeters <= 0.15f || modelCount <= 0)
        {
            return result;
        }

        float halfLen = lengthMeters * 0.5f;
        float copingHalfSpread = MathF.Max(0.03f, (topWidthMeters - 0.24f) * 0.5f);

        // 1. Tightly packed irregular coping stones along the top ridge
        int copingCount = Math.Max(1, (int)MathF.Ceiling(lengthMeters / CopingSpacingMeters));
        float copingStep = lengthMeters / copingCount;
        for (int i = 0; i < copingCount; i++)
        {
            string k = $"{wallKey}:cope:{i}";
            uint h0 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":a", seed);
            uint h1 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":b", seed);
            uint h2 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":c", seed);

            float jitterX = (HashToUnit(h0) - 0.5f) * copingStep * 0.35f;
            float x = Math.Clamp(-halfLen + (i + 0.5f) * copingStep + jitterX, -halfLen + 0.08f, halfLen - 0.08f);
            float z = (HashToUnit(h1) - 0.5f) * 2.0f * copingHalfSpread;
            float diameter = CopingMinDiameterMeters + HashToUnit(h2) * (CopingMaxDiameterMeters - CopingMinDiameterMeters);
            float y = heightMeters - diameter * 0.18f;

            var euler = new Vector3(
                HashToUnit(h0 ^ 0x9E3779B9u) * MathF.Tau,
                HashToUnit(h1 ^ 0x85EBCA6Bu) * MathF.Tau,
                HashToUnit(h2 ^ 0xC2B2AE35u) * MathF.Tau);

            int modelIdx = (int)(h0 % (uint)modelCount);
            result.Add(new RockScatterTransform(modelIdx, new Vector3(x, y, z), euler, diameter, VerticalScaleRatio: 0.62f));
        }

        // 2. Sparse loose rubble stones embedded along both sides of the base seam
        int rubbleSlots = Math.Max(1, (int)MathF.Floor(lengthMeters / RubbleStepMeters));
        float baseHalfW = baseWidthMeters * 0.5f;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < rubbleSlots; i++)
            {
                string k = $"{wallKey}:rubble:{side}:{i}";
                uint hKeep = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":keep", seed);
                if (HashToUnit(hKeep) > 0.42f)
                {
                    continue;
                }

                uint h0 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":a", seed);
                uint h1 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":b", seed);
                uint h2 = EnvironmentVisualAssets.ComputeDeterministicHash(k + ":c", seed);

                float x = -halfLen + (i + HashToUnit(h0)) * RubbleStepMeters;
                if (x < -halfLen + 0.1f || x > halfLen - 0.1f)
                {
                    continue;
                }

                float diameter = RubbleMinDiameterMeters + HashToUnit(h1) * (RubbleMaxDiameterMeters - RubbleMinDiameterMeters);
                float z = side * (baseHalfW + 0.03f + HashToUnit(h2) * 0.11f);
                float y = diameter * 0.18f - 0.03f;

                var euler = new Vector3(
                    HashToUnit(h0 ^ 0x27D4EB2Fu) * MathF.Tau,
                    HashToUnit(h1 ^ 0x165667B1u) * MathF.Tau,
                    HashToUnit(h2 ^ 0xD3A2646Cu) * MathF.Tau);

                int modelIdx = (int)(h1 % (uint)modelCount);
                result.Add(new RockScatterTransform(modelIdx, new Vector3(x, y, z), euler, diameter, VerticalScaleRatio: 0.72f));
            }
        }

        return result;
    }

    /// <summary>
    /// Creates a world-UV PBR StandardMaterial3D with deep parallax occlusion mapping for dry-stone walls.
    /// Explicitly keeps triplanar disabled so SurfaceTool UV1 coordinates drive texture alignment.
    /// </summary>
    public static StandardMaterial3D CreateDryStoneMaterial()
    {
        if (_cachedWallMaterial != null && GodotObject.IsInstanceValid(_cachedWallMaterial))
        {
            return _cachedWallMaterial;
        }

        var mat = new StandardMaterial3D
        {
            ResourceName = "ProceduralDryStoneWallPbr",
            AlbedoColor = new Color(0.95f, 0.94f, 0.91f, 1.0f),
            Uv1Triplanar = false,
            Uv1WorldTriplanar = false,
            NormalEnabled = true,
            NormalScale = 1.15f,
            HeightmapEnabled = true,
            HeightmapDeepParallax = true,
            HeightmapScale = 4.2f,
            HeightmapMinLayers = 8,
            HeightmapMaxLayers = 24,
        };

        if (ResourceLoader.Exists(StoneWallDiffPath))
        {
            mat.AlbedoTexture = ResourceLoader.Load<Texture2D>(StoneWallDiffPath);
        }

        if (ResourceLoader.Exists(StoneWallNormalPath))
        {
            mat.NormalTexture = ResourceLoader.Load<Texture2D>(StoneWallNormalPath);
        }

        if (ResourceLoader.Exists(StoneWallRoughPath))
        {
            mat.RoughnessTexture = ResourceLoader.Load<Texture2D>(StoneWallRoughPath);
        }

        if (ResourceLoader.Exists(StoneWallDispPath))
        {
            mat.HeightmapTexture = ResourceLoader.Load<Texture2D>(StoneWallDispPath);
        }

        _cachedWallMaterial = mat;
        return mat;
    }

    /// <summary>
    /// Builds a complete visual Node3D assembly for a dry-stone wall segment:
    /// subdivided trapezoidal SurfaceTool mesh + coping &amp; rubble MultiMeshInstance3D layers.
    /// </summary>
    public static Node3D BuildWallVisualAssembly(
        string wallKey,
        float lengthMeters,
        float heightMeters,
        Transform3D worldTransform,
        uint seed,
        float baseWidthMeters = DefaultBaseWidthMeters,
        float topWidthMeters = DefaultTopWidthMeters)
    {
        var root = new Node3D { Name = "DryStoneWallVisual" };
        root.SetMeta("procedural_dry_stone_wall", true);

        ArrayMesh wallMesh = BuildSubdividedTrapezoidalWallMesh(
            lengthMeters,
            heightMeters,
            baseWidthMeters,
            topWidthMeters,
            worldTransform,
            (int)(seed & 0x7FFFFFFFu));

        var wallMeshInstance = new MeshInstance3D
        {
            Name = "DryStoneBodyMesh",
            Mesh = wallMesh,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
        root.AddChild(wallMeshInstance);

        List<CachedRockMesh> rockMeshes = LoadRockMeshes();
        if (rockMeshes.Count > 0)
        {
            List<RockScatterTransform> scatter = PlanRockScatter(
                lengthMeters,
                heightMeters,
                baseWidthMeters,
                topWidthMeters,
                rockMeshes.Count,
                wallKey,
                seed);

            AttachRockScatterMultiMeshes(root, rockMeshes, scatter);
        }

        return root;
    }

    /// <summary>
    /// Generates a subdivided trapezoidal wall ArrayMesh with world-space FastNoiseLite displacement,
    /// world-scaled UV1s (no triplanar), and generated normals &amp; tangents.
    /// </summary>
    public static ArrayMesh BuildSubdividedTrapezoidalWallMesh(
        float lengthMeters,
        float heightMeters,
        float baseWidthMeters,
        float topWidthMeters,
        Transform3D worldTransform,
        int noiseSeed)
    {
        (int segX, int segY) = ComputeSubdivisionCounts(lengthMeters, heightMeters);
        float halfLen = lengthMeters * 0.5f;
        float halfBaseW = baseWidthMeters * 0.5f;
        float halfTopW = topWidthMeters * 0.5f;

        var noise = new FastNoiseLite
        {
            Seed = noiseSeed,
            NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth,
            Frequency = NoiseFrequency,
            FractalOctaves = 2,
        };

        Basis invWorldBasis = worldTransform.Basis.Inverse();

        Vector3 DisplaceLocal(Vector3 localPos, bool isBaseRow)
        {
            Vector3 worldPos = worldTransform * localPos;
            // Quantize to 1mm so adjacent segments sharing a boundary get identical noise samples.
            float wx = MathF.Round(worldPos.X * 1000.0f) * 0.001f;
            float wy = MathF.Round(worldPos.Y * 1000.0f) * 0.001f;
            float wz = MathF.Round(worldPos.Z * 1000.0f) * 0.001f;

            float nx = noise.GetNoise3D(wx, wy, wz);
            float ny = noise.GetNoise3D(wx + 31.7f, wy + 17.3f, wz + 53.1f);
            float nz = noise.GetNoise3D(wx + 79.1f, wy + 41.9f, wz + 13.7f);

            float yWeight = isBaseRow ? 0.0f : Math.Clamp(localPos.Y / 0.25f, 0.0f, 1.0f);
            var worldDisp = new Vector3(
                nx * DisplacementAmplitudeMeters,
                ny * DisplacementAmplitudeMeters * yWeight,
                nz * DisplacementAmplitudeMeters);

            Vector3 displaced = localPos + invWorldBasis * worldDisp;
            if (isBaseRow)
            {
                displaced.Y = -BaseEmbedMeters;
            }
            return displaced;
        }

        // Precompute displaced grid vertices for Front (+Z) and Back (-Z) faces
        var frontGrid = new Vector3[segX + 1, segY + 1];
        var backGrid = new Vector3[segX + 1, segY + 1];

        for (int ix = 0; ix <= segX; ix++)
        {
            float tx = (float)ix / segX;
            float x = -halfLen + tx * lengthMeters;
            for (int iy = 0; iy <= segY; iy++)
            {
                float ty = (float)iy / segY;
                float y = ty * heightMeters;
                float halfW = halfBaseW + (halfTopW - halfBaseW) * ty;
                bool isBase = iy == 0;

                frontGrid[ix, iy] = DisplaceLocal(new Vector3(x, y, halfW), isBase);
                backGrid[ix, iy] = DisplaceLocal(new Vector3(x, y, -halfW), isBase);
            }
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        // Face 1: +Z side
        st.SetSmoothGroup(1u);
        for (int ix = 0; ix < segX; ix++)
        {
            float u0 = ((float)ix / segX) * lengthMeters * UvTilesPerMeter;
            float u1 = ((float)(ix + 1) / segX) * lengthMeters * UvTilesPerMeter;
            for (int iy = 0; iy < segY; iy++)
            {
                float v0 = (1.0f - (float)iy / segY) * heightMeters * UvTilesPerMeter;
                float v1 = (1.0f - (float)(iy + 1) / segY) * heightMeters * UvTilesPerMeter;

                AddQuad(
                    st,
                    frontGrid[ix, iy], new Vector2(u0, v0),
                    frontGrid[ix + 1, iy], new Vector2(u1, v0),
                    frontGrid[ix + 1, iy + 1], new Vector2(u1, v1),
                    frontGrid[ix, iy + 1], new Vector2(u0, v1));
            }
        }

        // Face 2: -Z side
        st.SetSmoothGroup(2u);
        for (int ix = 0; ix < segX; ix++)
        {
            float u0 = ((float)ix / segX) * lengthMeters * UvTilesPerMeter;
            float u1 = ((float)(ix + 1) / segX) * lengthMeters * UvTilesPerMeter;
            for (int iy = 0; iy < segY; iy++)
            {
                float v0 = (1.0f - (float)iy / segY) * heightMeters * UvTilesPerMeter;
                float v1 = (1.0f - (float)(iy + 1) / segY) * heightMeters * UvTilesPerMeter;

                AddQuad(
                    st,
                    backGrid[ix + 1, iy], new Vector2(u1, v0),
                    backGrid[ix, iy], new Vector2(u0, v0),
                    backGrid[ix, iy + 1], new Vector2(u0, v1),
                    backGrid[ix + 1, iy + 1], new Vector2(u1, v1));
            }
        }

        // Face 3: Top ridge (+Y)
        st.SetSmoothGroup(3u);
        float topV = topWidthMeters * UvTilesPerMeter;
        for (int ix = 0; ix < segX; ix++)
        {
            float u0 = ((float)ix / segX) * lengthMeters * UvTilesPerMeter;
            float u1 = ((float)(ix + 1) / segX) * lengthMeters * UvTilesPerMeter;
            AddQuad(
                st,
                frontGrid[ix, segY], new Vector2(u0, 0.0f),
                frontGrid[ix + 1, segY], new Vector2(u1, 0.0f),
                backGrid[ix + 1, segY], new Vector2(u1, topV),
                backGrid[ix, segY], new Vector2(u0, topV));
        }

        // Face 4: -X end cap
        st.SetSmoothGroup(4u);
        for (int iy = 0; iy < segY; iy++)
        {
            float ty0 = (float)iy / segY;
            float ty1 = (float)(iy + 1) / segY;
            float w0 = (baseWidthMeters + (topWidthMeters - baseWidthMeters) * ty0) * UvTilesPerMeter;
            float w1 = (baseWidthMeters + (topWidthMeters - baseWidthMeters) * ty1) * UvTilesPerMeter;
            float v0 = (1.0f - ty0) * heightMeters * UvTilesPerMeter;
            float v1 = (1.0f - ty1) * heightMeters * UvTilesPerMeter;

            AddQuad(
                st,
                backGrid[0, iy], new Vector2(0.0f, v0),
                frontGrid[0, iy], new Vector2(w0, v0),
                frontGrid[0, iy + 1], new Vector2(w1, v1),
                backGrid[0, iy + 1], new Vector2(0.0f, v1));
        }

        // Face 5: +X end cap
        st.SetSmoothGroup(5u);
        for (int iy = 0; iy < segY; iy++)
        {
            float ty0 = (float)iy / segY;
            float ty1 = (float)(iy + 1) / segY;
            float w0 = (baseWidthMeters + (topWidthMeters - baseWidthMeters) * ty0) * UvTilesPerMeter;
            float w1 = (baseWidthMeters + (topWidthMeters - baseWidthMeters) * ty1) * UvTilesPerMeter;
            float v0 = (1.0f - ty0) * heightMeters * UvTilesPerMeter;
            float v1 = (1.0f - ty1) * heightMeters * UvTilesPerMeter;

            AddQuad(
                st,
                frontGrid[segX, iy], new Vector2(0.0f, v0),
                backGrid[segX, iy], new Vector2(w0, v0),
                backGrid[segX, iy + 1], new Vector2(w1, v1),
                frontGrid[segX, iy + 1], new Vector2(0.0f, v1));
        }

        st.GenerateNormals();
        st.GenerateTangents();
        ArrayMesh mesh = st.Commit();
        if (mesh.GetSurfaceCount() > 0)
        {
            mesh.SurfaceSetMaterial(0, CreateDryStoneMaterial());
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
        // Godot front-face winding is clockwise when viewed from outside.
        st.SetUV(uvA); st.AddVertex(a);
        st.SetUV(uvC); st.AddVertex(c);
        st.SetUV(uvB); st.AddVertex(b);

        st.SetUV(uvA); st.AddVertex(a);
        st.SetUV(uvD); st.AddVertex(d);
        st.SetUV(uvC); st.AddVertex(c);
    }

    private static void AttachRockScatterMultiMeshes(
        Node3D parent,
        List<CachedRockMesh> rockMeshes,
        List<RockScatterTransform> scatter)
    {
        var buckets = new List<RockScatterTransform>[rockMeshes.Count];
        for (int i = 0; i < buckets.Length; i++)
        {
            buckets[i] = new List<RockScatterTransform>();
        }

        for (int i = 0; i < scatter.Count; i++)
        {
            int idx = Math.Clamp(scatter[i].ModelIndex, 0, rockMeshes.Count - 1);
            buckets[idx].Add(scatter[i]);
        }

        for (int m = 0; m < rockMeshes.Count; m++)
        {
            List<RockScatterTransform> items = buckets[m];
            if (items.Count == 0)
            {
                continue;
            }

            CachedRockMesh cached = rockMeshes[m];
            var multiMesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = cached.Mesh,
                InstanceCount = items.Count,
            };

            for (int i = 0; i < items.Count; i++)
            {
                RockScatterTransform item = items[i];
                float uniformScale = item.TargetDiameterMeters * cached.NormalizedScale;
                var scaleVec = new Vector3(uniformScale, uniformScale * item.VerticalScaleRatio, uniformScale);
                Basis rot = Basis.FromEuler(item.EulerRadians);
                Basis finalBasis = rot.Scaled(scaleVec);
                Vector3 origin = item.LocalPosition + finalBasis * cached.CenterOffset;
                multiMesh.SetInstanceTransform(i, new Transform3D(finalBasis, origin));
            }

            parent.AddChild(new MultiMeshInstance3D
            {
                Name = $"WallRocksMultiMesh_{m}",
                Multimesh = multiMesh,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private static List<CachedRockMesh> LoadRockMeshes()
    {
        if (_cachedRockMeshes != null)
        {
            return _cachedRockMeshes;
        }

        var loaded = new List<CachedRockMesh>();
        for (int i = 0; i < RockModelPaths.Length; i++)
        {
            if (i < OptimizedRockModelPaths.Length && ResourceLoader.Exists(OptimizedRockModelPaths[i]))
            {
                Mesh optMesh = ResourceLoader.Load<Mesh>(OptimizedRockModelPaths[i]);
                if (optMesh != null)
                {
                    AddCachedRockMesh(optMesh, loaded);
                    continue;
                }
            }

            string path = RockModelPaths[i];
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
                ExtractFirstMeshRecursive(root, loaded);
            }
            finally
            {
                root.Free();
            }
        }

        _cachedRockMeshes = loaded;
        return loaded;
    }

    private static void AddCachedRockMesh(Mesh mesh, List<CachedRockMesh> destination)
    {
        Aabb aabb = mesh.GetAabb();
        float maxExtent = MathF.Max(0.05f, MathF.Max(aabb.Size.X, MathF.Max(aabb.Size.Y, aabb.Size.Z)));
        Vector3 centerOffset = -aabb.GetCenter();
        destination.Add(new CachedRockMesh(mesh, centerOffset, 1.0f / maxExtent));
    }

    private static void ExtractFirstMeshRecursive(Node node, List<CachedRockMesh> destination)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            AddCachedRockMesh(mi.Mesh, destination);
            return;
        }

        foreach (Node child in node.GetChildren())
        {
            int before = destination.Count;
            ExtractFirstMeshRecursive(child, destination);
            if (destination.Count > before)
            {
                return;
            }
        }
    }

    private static float HashToUnit(uint h) => (h & 0x00FFFFFFu) / 16777215.0f;
}
