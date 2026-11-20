using Godot;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Loads and configures Poly Haven CC0 photogrammetry PBR materials and 3D botanical glTF trees.
/// Pure deterministic math helpers are kept free of Godot native state so xUnit reflection suites
/// can test them outside the engine.
/// </summary>
public static class EnvironmentVisualAssets
{
    public const string WoodlandGroundShaderPath = "res://Shaders/woodland_ground_blend.gdshader";

    public const string WoodlandDiffPath = "res://Assets/textures/leafy_grass_diff_2k.png";
    public const string WoodlandNormalPath = "res://Assets/textures/leafy_grass_nor_gl_2k.png";
    public const string WoodlandRoughPath = "res://Assets/textures/leafy_grass_rough_2k.png";

    public const string SoilDiffPath = "res://Assets/textures/forest_floor_diff_2k.png";
    public const string SoilNormalPath = "res://Assets/textures/forest_floor_nor_gl_2k.png";
    public const string SoilRoughPath = "res://Assets/textures/forest_floor_rough_2k.png";

    public const string RoadDiffPath = "res://Assets/textures/worn_asphalt_diff_2k.png";
    public const string RoadNormalPath = "res://Assets/textures/worn_asphalt_nor_gl_2k.png";
    public const string RoadRoughPath = "res://Assets/textures/worn_asphalt_rough_2k.png";

    public const float WoodlandTriplanarScale = 0.35f;
    public const float RoadTriplanarScale = 0.40f;

    public const float MinTreeScaleVariation = 0.85f;
    public const float MaxTreeScaleVariation = 1.15f;
    public const float DefaultAlphaScissorThreshold = 0.24f;

    public sealed record BotanicalTreeSpec(
        string Slug,
        string ScenePath,
        float BaseScale);

    public static readonly BotanicalTreeSpec[] BotanicalTrees =
    [
        new BotanicalTreeSpec("fir_tree_01", "res://Assets/models/fir_tree_01/fir_tree_01_2k.gltf", 0.44f),
        new BotanicalTreeSpec("pine_tree_01", "res://Assets/models/pine_tree_01/pine_tree_01_2k.gltf", 0.40f),
        new BotanicalTreeSpec("tree_small_02", "res://Assets/models/tree_small_02/tree_small_02_2k.gltf", 1.25f),
    ];

    /// <summary>
    /// Deterministic FNV-1a 32-bit hash combining an instance key and seed.
    /// </summary>
    public static uint ComputeDeterministicHash(string key, uint seed)
    {
        uint hash = 2166136261u ^ seed;
        if (!string.IsNullOrEmpty(key))
        {
            for (int i = 0; i < key.Length; i++)
            {
                hash ^= key[i];
                hash *= 16777619u;
            }
        }

        hash ^= hash >> 16;
        hash *= 0x7feb352du;
        hash ^= hash >> 15;
        hash *= 0x846ca68bu;
        hash ^= hash >> 16;
        return hash;
    }

    /// <summary>
    /// Computes deterministic per-instance Y rotation in [0, 360) degrees and uniform scale
    /// multiplier in [0.85, 1.15].
    /// </summary>
    public static (float YawDegrees, float ScaleFactor) ComputeTreeTransformVariation(string treeKey, uint seed)
    {
        uint hYaw = ComputeDeterministicHash(treeKey + ":yaw", seed);
        uint hScale = ComputeDeterministicHash(treeKey + ":scale", seed);

        float yawUnit = (hYaw & 0x00FFFFFFu) / 16777216.0f;
        float scaleUnit = (hScale & 0x00FFFFFFu) / 16777215.0f;

        float yawDegrees = yawUnit * 360.0f;
        float scaleFactor = MinTreeScaleVariation + scaleUnit * (MaxTreeScaleVariation - MinTreeScaleVariation);
        return (yawDegrees, scaleFactor);
    }

    /// <summary>
    /// Selects a botanical tree model index deterministically, matching conifer/deciduous
    /// naming hints when present.
    /// </summary>
    public static int SelectBotanicalSpeciesIndex(string treeName, uint seed)
    {
        if (!string.IsNullOrEmpty(treeName))
        {
            if (treeName.Contains("Fir", StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            if (treeName.Contains("Pine", StringComparison.OrdinalIgnoreCase))
            {
                return (int)(ComputeDeterministicHash(treeName + ":conifer", seed) % 2u);
            }

            if (treeName.Contains("Oak", StringComparison.OrdinalIgnoreCase) ||
                treeName.Contains("Beech", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }
        }

        return (int)(ComputeDeterministicHash(treeName ?? string.Empty, seed) % (uint)BotanicalTrees.Length);
    }

    /// <summary>
    /// Identifies foliage/leaf/twig material names that must use AlphaScissor transparency.
    /// </summary>
    public static bool IsFoliageMaterialName(string materialName)
    {
        if (string.IsNullOrWhiteSpace(materialName))
        {
            return false;
        }

        return materialName.Contains("leaf", StringComparison.OrdinalIgnoreCase)
            || materialName.Contains("leaves", StringComparison.OrdinalIgnoreCase)
            || materialName.Contains("twig", StringComparison.OrdinalIgnoreCase)
            || materialName.Contains("foliage", StringComparison.OrdinalIgnoreCase)
            || materialName.Contains("needle", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Creates a multi-layer world-XZ blended ShaderMaterial combining woodland grass/mossy turf
    /// and damp forest soil/leaf litter with dual-scale anti-tiling UVs, seamless NoiseTexture2D
    /// patch masks (18m macro + 4m medium), ±15% macro albedo variation, damp soil sheen, and
    /// enhanced normal-map relief.
    /// </summary>
    public static Material CreateWoodlandFloorMaterial()
    {
        if (!ResourceLoader.Exists(WoodlandGroundShaderPath))
        {
            return CreateTriplanarPbrMaterial(
                WoodlandDiffPath, WoodlandNormalPath, WoodlandRoughPath,
                WoodlandTriplanarScale, new Color(0.92f, 0.95f, 0.90f, 1.0f), normalScale: 1.5f);
        }

        var mat = new ShaderMaterial { Shader = ResourceLoader.Load<Shader>(WoodlandGroundShaderPath) };
        BindRequiredTextureParam(mat, "grass_albedo", WoodlandDiffPath);
        BindRequiredTextureParam(mat, "grass_normal", WoodlandNormalPath);
        BindRequiredTextureParam(mat, "grass_roughness", WoodlandRoughPath);
        BindRequiredTextureParam(mat, "soil_albedo", SoilDiffPath);
        BindRequiredTextureParam(mat, "soil_normal", SoilNormalPath);
        BindRequiredTextureParam(mat, "soil_roughness", SoilRoughPath);
        BindRequiredTextureParam(mat, "asphalt_albedo", RoadDiffPath);
        BindRequiredTextureParam(mat, "asphalt_normal", RoadNormalPath);
        BindRequiredTextureParam(mat, "asphalt_roughness", RoadRoughPath);

        mat.SetShaderParameter("macro_mask_noise", CreateSeamlessNoiseTexture(seed: 1047, frequency: 0.012f, octaves: 3));
        mat.SetShaderParameter("medium_mask_noise", CreateSeamlessNoiseTexture(seed: 2089, frequency: 0.024f, octaves: 3));
        mat.SetShaderParameter("variation_noise", CreateSeamlessNoiseTexture(seed: 3191, frequency: 0.014f, octaves: 2));
        mat.SetShaderParameter("road_count", 0);
        mat.SetShaderParameter("detail_uv_scale", 0.45f);
        mat.SetShaderParameter("macro_uv_scale", 0.13f);
        mat.SetShaderParameter("macro_patch_size", 18.0f);
        mat.SetShaderParameter("medium_patch_size", 4.0f);
        mat.SetShaderParameter("variation_patch_size", 25.0f);
        mat.SetShaderParameter("albedo_variation_strength", 0.15f);
        mat.SetShaderParameter("grass_roughness_target", 0.85f);
        mat.SetShaderParameter("soil_roughness_min", 0.35f);
        mat.SetShaderParameter("soil_roughness_max", 0.45f);
        mat.SetShaderParameter("normal_depth", 1.08f);
        return mat;
    }

    private static void BindRequiredTextureParam(ShaderMaterial mat, string paramName, string path)
    {
        if (!ResourceLoader.Exists(path))
        {
            throw new InvalidOperationException($"Required ground PBR texture missing at '{path}' for shader parameter '{paramName}'.");
        }

        Texture2D tex = ResourceLoader.Load<Texture2D>(path)
            ?? throw new InvalidOperationException($"Failed to load ground PBR Texture2D at '{path}' for shader parameter '{paramName}'.");
        mat.SetShaderParameter(paramName, tex);
    }

    private static NoiseTexture2D CreateSeamlessNoiseTexture(int seed, float frequency, int octaves) =>
        new()
        {
            Width = 256,
            Height = 256,
            Seamless = true,
            Noise = new FastNoiseLite
            {
                Seed = seed,
                NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin,
                Frequency = frequency,
                FractalOctaves = octaves,
            },
        };

    /// <summary>
    /// Creates a custom ShaderMaterial for weathered rural tarmac lanes with muddy verges.
    /// </summary>
    public static Material CreateRuralRoadMaterial() =>
        RuralRoadRibbonBuilder.CreateRuralRoadShaderMaterial();

    private static StandardMaterial3D CreateTriplanarPbrMaterial(
        string diffPath,
        string normalPath,
        string roughPath,
        float triplanarScale,
        Color albedoTint,
        float normalScale)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = albedoTint,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = new Vector3(triplanarScale, triplanarScale, triplanarScale),
            NormalEnabled = true,
            NormalScale = normalScale,
        };

        if (ResourceLoader.Exists(diffPath))
        {
            material.AlbedoTexture = ResourceLoader.Load<Texture2D>(diffPath);
        }

        if (ResourceLoader.Exists(normalPath))
        {
            material.NormalTexture = ResourceLoader.Load<Texture2D>(normalPath);
        }

        if (ResourceLoader.Exists(roughPath))
        {
            material.RoughnessTexture = ResourceLoader.Load<Texture2D>(roughPath);
        }

        return material;
    }

    /// <summary>
    /// Replaces placeholder TreeVisual children inside any WoodlandTrees containers under root
    /// with imported Poly Haven botanical glTF scenes, deterministic transform variation, and
    /// AlphaScissor foliage materials.
    /// </summary>
    public static int ReplacePlaceholderTreesInHierarchy(Node root, uint seed)
    {
        if (root == null)
        {
            return 0;
        }

        int replacedCount = 0;
        ReplaceTreesRecursive(root, seed, ref replacedCount);
        return replacedCount;
    }

    private static void ReplaceTreesRecursive(Node node, uint seed, ref int replacedCount)
    {
        if (string.Equals(node.Name.ToString(), "WoodlandTrees", StringComparison.OrdinalIgnoreCase))
        {
            foreach (Node child in node.GetChildren())
            {
                if (child is not Node3D treeRoot)
                {
                    continue;
                }

                string treeKey = treeRoot.Name.ToString();
                Node3D botanicalVisual = InstantiateBotanicalTree(treeKey, seed);
                if (botanicalVisual == null)
                {
                    continue;
                }

                Node existingVisual = treeRoot.GetNodeOrNull("TreeVisual");
                if (existingVisual != null)
                {
                    treeRoot.RemoveChild(existingVisual);
                    existingVisual.QueueFree();
                }

                botanicalVisual.Name = "TreeVisual";
                treeRoot.AddChild(botanicalVisual);
                replacedCount++;
            }

            return;
        }

        foreach (Node child in node.GetChildren())
        {
            ReplaceTreesRecursive(child, seed, ref replacedCount);
        }
    }

    private static readonly Dictionary<string, Mesh[]> _cachedOptimizedTreeVariants = new(StringComparer.OrdinalIgnoreCase);
    private static Mesh[] _cachedUnderstoreyBushes;

    /// <summary>
    /// Instantiates a broadleaf woodland tree or multi-stem coppice cluster from pre-baked
    /// optimized <c>.res</c> meshes under <c>res://Assets/models_optimized/</c> (eliminating
    /// bare-pole conifers). Former conifer slots become varied coppice clusters pairing
    /// <c>tree_small_02</c> with 2-3 scaled <c>shrub_02</c>/<c>shrub_04</c> understorey bushes.
    /// </summary>
    public static Node3D InstantiateBotanicalTree(string treeKey, uint seed)
    {
        int speciesIndex = SelectBotanicalSpeciesIndex(treeKey, seed);
        bool isCoppiceCluster = speciesIndex != 2;
        BotanicalTreeSpec broadleafSpec = BotanicalTrees[2]; // tree_small_02
        (float yawDeg, float scaleVar) = ComputeTreeTransformVariation(treeKey, seed);
        float finalScale = broadleafSpec.BaseScale * scaleVar * (isCoppiceCluster ? 1.04f : 1.0f);

        Mesh[] broadleafVariants = LoadOptimizedTreeVariants(broadleafSpec.Slug);
        if (broadleafVariants.Length > 0)
        {
            int chosenIndex = (int)(ComputeDeterministicHash(treeKey + ":variant", seed) % (uint)broadleafVariants.Length);
            var root = new Node3D
            {
                RotationDegrees = new Vector3(0.0f, yawDeg, 0.0f),
                Scale = new Vector3(finalScale, finalScale, finalScale),
            };
            root.AddChild(new MeshInstance3D
            {
                Name = $"{broadleafSpec.Slug}_v{chosenIndex}",
                Mesh = broadleafVariants[chosenIndex],
            });

            if (isCoppiceCluster)
            {
                AttachCoppiceStemsAndUnderstorey(root, broadleafVariants[chosenIndex], treeKey, seed);
            }

            return root;
        }

        if (!ResourceLoader.Exists(broadleafSpec.ScenePath))
        {
            return null;
        }

        var packed = ResourceLoader.Load<PackedScene>(broadleafSpec.ScenePath);
        if (packed == null)
        {
            return null;
        }

        if (packed.Instantiate() is not Node3D instance)
        {
            return null;
        }

        SelectSingleTreeVariant(instance, treeKey, seed);

        instance.RotationDegrees = new Vector3(0.0f, yawDeg, 0.0f);
        instance.Scale = new Vector3(finalScale, finalScale, finalScale);

        ConfigureFoliageMaterialsRecursive(instance);
        return instance;
    }

    private static void AttachCoppiceStemsAndUnderstorey(Node3D root, Mesh broadleafMesh, string treeKey, uint seed)
    {
        uint hStem = ComputeDeterministicHash(treeKey + ":coppice_stem", seed);
        // Add a secondary leaning coppice stem on ~50% of coppice slots for organic multi-stem silhouette
        if ((hStem & 1u) == 0u)
        {
            float stemAngle = ((hStem >> 1) & 0xFFFFu) / 65535.0f * MathF.Tau;
            float stemScale = 0.68f + (((hStem >> 17) & 0xFFu) / 255.0f) * 0.14f;
            float offsetDist = 0.32f;
            root.AddChild(new MeshInstance3D
            {
                Name = "CoppiceSecondaryStem",
                Mesh = broadleafMesh,
                Position = new Vector3(MathF.Cos(stemAngle) * offsetDist, -0.05f, MathF.Sin(stemAngle) * offsetDist),
                RotationDegrees = new Vector3(5.5f, stemAngle * (180.0f / MathF.PI) + 125.0f, -4.0f),
                Scale = new Vector3(stemScale, stemScale, stemScale),
            });
        }

        Mesh[] bushes = LoadUnderstoreyBushMeshes();
        if (bushes.Length == 0)
        {
            return;
        }

        int bushCount = 2 + (int)(ComputeDeterministicHash(treeKey + ":bush_cnt", seed) % 2u); // 2-3 bushes
        for (int i = 0; i < bushCount; i++)
        {
            uint hb = ComputeDeterministicHash($"{treeKey}:understorey:{i}", seed);
            Mesh bushMesh = bushes[(int)(hb % (uint)bushes.Length)];
            float angle = (i * (MathF.Tau / bushCount)) + (((hb >> 4) & 0xFFu) / 255.0f) * 1.1f;
            float radius = 0.42f + (((hb >> 12) & 0xFFu) / 255.0f) * 0.55f;
            float bushScale = 0.58f + (((hb >> 20) & 0xFFu) / 255.0f) * 0.42f;
            float bushYaw = (((hb >> 24) & 0xFFu) / 255.0f) * 360.0f;

            root.AddChild(new MeshInstance3D
            {
                Name = $"CoppiceUnderstorey_{i}",
                Mesh = bushMesh,
                Position = new Vector3(MathF.Cos(angle) * radius, -0.03f, MathF.Sin(angle) * radius),
                RotationDegrees = new Vector3(0.0f, bushYaw, 0.0f),
                Scale = new Vector3(bushScale, bushScale, bushScale),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }
    }

    private static Mesh[] LoadUnderstoreyBushMeshes()
    {
        if (_cachedUnderstoreyBushes != null)
        {
            return _cachedUnderstoreyBushes;
        }

        string[] paths =
        [
            $"{OfflineModelOptimizer.OptimizedRootPath}/shrub_02/variant_0.res",
            $"{OfflineModelOptimizer.OptimizedRootPath}/shrub_02/variant_2.res",
            $"{OfflineModelOptimizer.OptimizedRootPath}/shrub_04/variant_0.res",
        ];

        var list = new List<Mesh>();
        for (int i = 0; i < paths.Length; i++)
        {
            if (ResourceLoader.Exists(paths[i]))
            {
                Mesh m = ResourceLoader.Load<Mesh>(paths[i]);
                if (m != null) list.Add(m);
            }
        }

        _cachedUnderstoreyBushes = list.ToArray();
        return _cachedUnderstoreyBushes;
    }

    private static Mesh[] LoadOptimizedTreeVariants(string slug)
    {
        if (_cachedOptimizedTreeVariants.TryGetValue(slug, out Mesh[] cached))
        {
            return cached;
        }

        var variants = new List<Mesh>();
        for (int i = 0; i < 8; i++)
        {
            string resPath = $"{OfflineModelOptimizer.OptimizedRootPath}/{slug}/variant_{i}.res";
            if (!ResourceLoader.Exists(resPath))
            {
                break;
            }

            Mesh mesh = ResourceLoader.Load<Mesh>(resPath);
            if (mesh != null)
            {
                variants.Add(mesh);
            }
        }

        Mesh[] arr = variants.ToArray();
        _cachedOptimizedTreeVariants[slug] = arr;
        return arr;
    }

    private static void SelectSingleTreeVariant(Node3D instance, string treeKey, uint seed)
    {
        var directMeshes = new List<MeshInstance3D>();
        foreach (Node child in instance.GetChildren())
        {
            if (child is MeshInstance3D meshInstance)
            {
                directMeshes.Add(meshInstance);
            }
        }

        if (directMeshes.Count <= 1)
        {
            if (directMeshes.Count == 1)
            {
                directMeshes[0].Position = Vector3.Zero;
            }
            return;
        }

        int chosenIndex = (int)(ComputeDeterministicHash(treeKey + ":variant", seed) % (uint)directMeshes.Count);
        for (int i = 0; i < directMeshes.Count; i++)
        {
            MeshInstance3D mesh = directMeshes[i];
            if (i == chosenIndex)
            {
                mesh.Position = Vector3.Zero;
            }
            else
            {
                instance.RemoveChild(mesh);
                mesh.QueueFree();
            }
        }
    }

    /// <summary>
    /// Walks all descendant MeshInstance3D nodes and ensures every foliage material uses
    /// Transparency = AlphaScissor so leaf cards cast and receive crisp shadows without
    /// depth-sorting artifacts.
    /// </summary>
    public static void ConfigureFoliageMaterialsRecursive(Node node)
    {
        if (node is MeshInstance3D meshInstance && meshInstance.Mesh != null)
        {
            int surfaceCount = meshInstance.Mesh.GetSurfaceCount();
            for (int surface = 0; surface < surfaceCount; surface++)
            {
                Material activeMat = meshInstance.GetActiveMaterial(surface);
                if (activeMat is not BaseMaterial3D baseMat)
                {
                    continue;
                }

                bool isFoliage =
                    baseMat.Transparency != BaseMaterial3D.TransparencyEnum.Disabled ||
                    IsFoliageMaterialName(baseMat.ResourceName);

                if (!isFoliage)
                {
                    continue;
                }

                if (baseMat.Duplicate() is BaseMaterial3D alphaScissorMat)
                {
                    alphaScissorMat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                    alphaScissorMat.AlphaScissorThreshold = DefaultAlphaScissorThreshold;
                    alphaScissorMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                    meshInstance.SetSurfaceOverrideMaterial(surface, alphaScissorMat);
                }
            }
        }

        foreach (Node child in node.GetChildren())
        {
            ConfigureFoliageMaterialsRecursive(child);
        }
    }
}
