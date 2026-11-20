using Godot;
using System;
using System.Collections.Generic;
using System.IO;

namespace StayBehind.World;

/// <summary>
/// Headless offline mesh-optimization baker triggered via <c>--bake-optimized-models</c>.
/// Reads raw Poly Haven glTF assets under <c>res://Assets/models/</c>, simplifies rocks and tree
/// trunks via QEM, subsamples disconnected foliage islands with centroid scaling, and saves
/// lightweight <see cref="ArrayMesh"/> <c>.res</c> files into <c>res://Assets/models_optimized/</c>.
/// </summary>
public partial class OfflineModelOptimizer : Node
{
    public const string OptimizedRootPath = "res://Assets/models_optimized";
    private const int RockTargetTris = 170;
    private const int RockSeamFallbackLimit = 250;
    private const int TreeTrunkBudgetTris = 3200;
    private const int TreeFoliageBudgetTris = 36000;
    private const float TreeMaxLeafRadiusWorldMeters = 0.18f;
    private const float FoliageAlphaScissorThreshold = 0.24f;
    private const int ShrubTargetTris = 2100;
    private const uint BakeSeed = 19400907u;

    public static bool IsRequested()
    {
        foreach (string arg in OS.GetCmdlineArgs())
        {
            if (string.Equals(arg, "--bake-optimized-models", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (string arg in OS.GetCmdlineUserArgs())
        {
            if (string.Equals(arg, "--bake-optimized-models", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public override void _Ready()
    {
        CallDeferred(nameof(RunBakeAndQuit));
    }

    private void RunBakeAndQuit()
    {
        GD.Print("================ OFFLINE MODEL OPTIMIZER ================");
        int failures = 0;

        failures += BakeRock("boulder_01", "res://Assets/models/boulder_01/boulder_01_2k.gltf");
        failures += BakeRock("rock_07", "res://Assets/models/rock_07/rock_07_2k.gltf");

        failures += BakeTree("fir_tree_01", "res://Assets/models/fir_tree_01/fir_tree_01_2k.gltf", baseScale: 0.44f);
        failures += BakeTree("pine_tree_01", "res://Assets/models/pine_tree_01/pine_tree_01_2k.gltf", baseScale: 0.40f);
        failures += BakeTree("tree_small_02", "res://Assets/models/tree_small_02/tree_small_02_2k.gltf", baseScale: 1.25f);

        failures += BakeShrub("shrub_02", "res://Assets/models/shrub_02/shrub_02_2k.gltf");
        failures += BakeShrub("shrub_03", "res://Assets/models/shrub_03/shrub_03_2k.gltf");
        failures += BakeShrub("shrub_04", "res://Assets/models/shrub_04/shrub_04_2k.gltf");

        var grassWeedNightTint = new Color(0.68f, 0.74f, 0.70f, 1.0f);
        var fernNettleNightTint = new Color(0.62f, 0.70f, 0.66f, 1.0f);
        failures += BakeClutter("grass_medium_01", "res://Assets/models/grass_medium_01/grass_medium_01_2k.gltf", maxVariants: 3, targetTris: 320, minOrigTris: 200, maxOrigTris: 900, nightTint: grassWeedNightTint);
        failures += BakeClutter("fern_02", "res://Assets/models/fern_02/fern_02_2k.gltf", maxVariants: 2, targetTris: 380, minOrigTris: 400, maxOrigTris: 1200, nightTint: fernNettleNightTint);
        failures += BakeClutter("nettle_plant", "res://Assets/models/nettle_plant/nettle_plant_2k.gltf", maxVariants: 2, targetTris: 380, minOrigTris: 500, maxOrigTris: 4000, nightTint: fernNettleNightTint);
        failures += BakeClutter("weed_plant_02", "res://Assets/models/weed_plant_02/weed_plant_02_2k.gltf", maxVariants: 2, targetTris: 360, minOrigTris: 500, maxOrigTris: 2500, nightTint: grassWeedNightTint);

        GD.Print($"================ BAKE COMPLETE (failures={failures}) ================");
        GetTree().Quit(failures == 0 ? 0 : 1);
    }

    private static int BakeRock(string slug, string gltfPath)
    {
        List<MeshInstance3D> meshes = LoadMeshInstances(gltfPath, out Node root);
        if (root == null || meshes.Count == 0)
        {
            GD.PrintErr($"[Bake] Failed to load rock: {gltfPath}");
            root?.Free();
            return 1;
        }

        try
        {
            MeshInstance3D mi = meshes[0];
            var outMesh = new ArrayMesh { ResourceName = slug };
            int surfCount = mi.Mesh.GetSurfaceCount();
            int totalBefore = 0;
            int totalAfter = 0;
            bool usedTriplanar = false;

            for (int s = 0; s < surfCount; s++)
            {
                ExtractSurface(mi.Mesh, s, out Vector3[] pos, out Vector3[] norm, out Vector2[] uv, out int[] idx);
                totalBefore += idx.Length / 3;

                MeshSimplifier.SimpleMeshData simplified = MeshSimplifier.SimplifyQem(pos, uv, idx, RockTargetTris, lockUvSeams: true);
                bool triplanar = false;
                if (simplified.FinalTriangles > RockSeamFallbackLimit)
                {
                    simplified = MeshSimplifier.SimplifyQem(pos, uv, idx, RockTargetTris, lockUvSeams: false);
                    triplanar = true;
                    usedTriplanar = true;
                }

                totalAfter += simplified.FinalTriangles;
                Material mat = CloneMaterial(mi, s);
                if (triplanar && mat is BaseMaterial3D baseMat)
                {
                    baseMat.Uv1Triplanar = true;
                    baseMat.Uv1WorldTriplanar = false;
                    baseMat.Uv1Scale = new Vector3(1.5f, 1.5f, 1.5f);
                }

                CommitSurface(outMesh, simplified, recalculateNormals: true, mat);
            }

            string outPath = $"{OptimizedRootPath}/{slug}/{slug}.res";
            Error err = SaveMeshResource(outMesh, outPath);
            GD.Print($"[Bake][Rock]  {slug,-14} {totalBefore,9:N0} -> {totalAfter,6:N0} tris  triplanar={usedTriplanar}  -> {outPath} ({err})");
            return err == Error.Ok ? 0 : 1;
        }
        finally
        {
            root.Free();
        }
    }

    private static int BakeTree(string slug, string gltfPath, float baseScale)
    {
        List<MeshInstance3D> variants = LoadDirectVariantMeshInstances(gltfPath, out Node root);
        if (root == null || variants.Count == 0)
        {
            GD.PrintErr($"[Bake] Failed to load tree: {gltfPath}");
            root?.Free();
            return 1;
        }

        float maxIslandRadiusLocal = TreeMaxLeafRadiusWorldMeters / MathF.Max(0.05f, baseScale);
        int failures = 0;
        try
        {
            for (int v = 0; v < variants.Count; v++)
            {
                // Audit variant root + any nested descendant MeshInstance3D nodes with relative Transform3D
                var variantParts = new List<(MeshInstance3D MeshNode, Transform3D RelTransform)>();
                CollectVariantPartsRecursive(variants[v], Transform3D.Identity, variantParts);

                Aabb origAabb = ComputeMergedAabb(variantParts);
                int totalTrunkOrig = 0;
                int totalFoliageOrig = 0;

                var partSurfaces = new List<(MeshInstance3D Mi, Transform3D RelXf, int SurfaceIdx, bool IsFoliage, bool HasAlpha, int OrigTris)>();
                foreach (var (mi, relXf) in variantParts)
                {
                    int surfCount = mi.Mesh.GetSurfaceCount();
                    for (int s = 0; s < surfCount; s++)
                    {
                        Material m = mi.GetActiveMaterial(s) ?? mi.Mesh.SurfaceGetMaterial(s);
                        string matName = m?.ResourceName ?? string.Empty;
                        bool hasAlpha = m is BaseMaterial3D bm && bm.Transparency != BaseMaterial3D.TransparencyEnum.Disabled;
                        bool isFol = EnvironmentVisualAssets.IsFoliageMaterialName(matName) || hasAlpha;
                        int origTris = CountSurfaceTris(mi.Mesh, s);
                        if (isFol) totalFoliageOrig += origTris;
                        else totalTrunkOrig += origTris;
                        partSurfaces.Add((mi, relXf, s, isFol, hasAlpha, origTris));
                    }
                }

                var outMesh = new ArrayMesh { ResourceName = $"{slug}_variant_{v}" };
                int trunkAfter = 0;
                int foliageAfter = 0;

                for (int idxSurf = 0; idxSurf < partSurfaces.Count; idxSurf++)
                {
                    var (mi, relXf, s, isFol, hasAlpha, origTris) = partSurfaces[idxSurf];
                    ExtractSurface(mi.Mesh, s, out Vector3[] pos, out Vector3[] norm, out Vector2[] uv, out int[] idx);
                    if (relXf != Transform3D.Identity)
                    {
                        TransformGeometry(relXf, pos, norm);
                    }

                    Material mat = CloneMaterial(mi, s);

                    if (isFol)
                    {
                        float share = totalFoliageOrig > 0 ? (float)origTris / totalFoliageOrig : 1f;
                        int budget = Math.Max(1000, (int)MathF.Round(TreeFoliageBudgetTris * share));
                        uint seed = EnvironmentVisualAssets.ComputeDeterministicHash($"{slug}:v{v}:s{idxSurf}", BakeSeed);
                        MeshSimplifier.SimpleMeshData sub = MeshSimplifier.SubsampleFoliageIslands(
                            pos, norm, uv, idx, budget, seed,
                            minIslandScale: 1.8f,
                            maxIslandScale: 4.5f,
                            maxIslandRadiusLocal: maxIslandRadiusLocal);
                        foliageAfter += sub.FinalTriangles;

                        if (mat is BaseMaterial3D baseMat)
                        {
                            baseMat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                            baseMat.AlphaScissorThreshold = FoliageAlphaScissorThreshold;
                            baseMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                        }

                        CommitSurface(outMesh, sub, recalculateNormals: sub.Normals.Length == 0, mat);
                    }
                    else
                    {
                        float share = totalTrunkOrig > 0 ? (float)origTris / totalTrunkOrig : 1f;
                        int budget = Math.Max(300, (int)MathF.Round(TreeTrunkBudgetTris * share));
                        // Always use UV-preserving simplification first; NEVER run unconstrained welding on alpha surfaces
                        MeshSimplifier.SimpleMeshData simp = MeshSimplifier.SimplifyQem(pos, uv, idx, budget, lockUvSeams: true);
                        if (!hasAlpha && simp.FinalTriangles > budget * 3)
                        {
                            simp = MeshSimplifier.SimplifyQem(pos, uv, idx, budget, lockUvSeams: false);
                            if (mat is BaseMaterial3D baseMat)
                            {
                                baseMat.Uv1Triplanar = true;
                                baseMat.Uv1WorldTriplanar = false;
                            }
                        }

                        trunkAfter += simp.FinalTriangles;
                        CommitSurface(outMesh, simp, recalculateNormals: true, mat);
                    }
                }

                Aabb bakedAabb = outMesh.GetAabb();
                float covX = origAabb.Size.X > 1e-4f ? (bakedAabb.Size.X / origAabb.Size.X) * 100f : 100f;
                float covY = origAabb.Size.Y > 1e-4f ? (bakedAabb.Size.Y / origAabb.Size.Y) * 100f : 100f;
                float covZ = origAabb.Size.Z > 1e-4f ? (bakedAabb.Size.Z / origAabb.Size.Z) * 100f : 100f;

                bool canopyValid = (totalFoliageOrig == 0 || foliageAfter > 0) && covX >= 75f && covY >= 75f && covZ >= 75f;
                string outPath = $"{OptimizedRootPath}/{slug}/variant_{v}.res";
                Error err = SaveMeshResource(outMesh, outPath);
                if (err != Error.Ok || !canopyValid) failures++;

                GD.Print(
                    $"[Bake][Tree]  {slug}[{v}]  " +
                    $"trunk: {totalTrunkOrig,7:N0} -> {trunkAfter,5:N0}, " +
                    $"foliage: {totalFoliageOrig,9:N0} -> {foliageAfter,6:N0}  " +
                    $"(total {trunkAfter + foliageAfter,6:N0} tris, AABB cov: X={covX:F0}% Y={covY:F0}% Z={covZ:F0}%, valid={canopyValid}) -> {outPath} ({err})");
            }
        }
        finally
        {
            root.Free();
        }

        return failures;
    }

    private static void CollectVariantPartsRecursive(
        Node node,
        Transform3D accumulated,
        List<(MeshInstance3D MeshNode, Transform3D RelTransform)> dest)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            dest.Add((mi, accumulated));
        }

        foreach (Node child in node.GetChildren())
        {
            Transform3D nextXf = child is Node3D n3d ? accumulated * n3d.Transform : accumulated;
            CollectVariantPartsRecursive(child, nextXf, dest);
        }
    }

    private static Aabb ComputeMergedAabb(List<(MeshInstance3D MeshNode, Transform3D RelTransform)> parts)
    {
        bool first = true;
        Aabb merged = default;
        foreach (var (mi, xf) in parts)
        {
            Aabb aabb = xf * mi.Mesh.GetAabb();
            merged = first ? aabb : merged.Merge(aabb);
            first = false;
        }

        return merged;
    }

    private static void TransformGeometry(Transform3D xf, Vector3[] positions, Vector3[] normals)
    {
        Basis normalBasis = xf.Basis.Inverse().Transposed();
        for (int i = 0; i < positions.Length; i++)
        {
            positions[i] = xf * positions[i];
        }

        for (int i = 0; i < normals.Length; i++)
        {
            normals[i] = (normalBasis * normals[i]).Normalized();
        }
    }

    private static int BakeShrub(string slug, string gltfPath)
    {
        List<MeshInstance3D> variants = LoadMeshInstances(gltfPath, out Node root);
        if (root == null || variants.Count == 0)
        {
            GD.PrintErr($"[Bake] Failed to load shrub: {gltfPath}");
            root?.Free();
            return 1;
        }

        int failures = 0;
        try
        {
            for (int v = 0; v < variants.Count; v++)
            {
                MeshInstance3D mi = variants[v];
                var outMesh = new ArrayMesh { ResourceName = $"{slug}_variant_{v}" };
                int surfCount = mi.Mesh.GetSurfaceCount();
                int totalBefore = 0;
                int totalAfter = 0;

                for (int s = 0; s < surfCount; s++)
                {
                    ExtractSurface(mi.Mesh, s, out Vector3[] pos, out Vector3[] norm, out Vector2[] uv, out int[] idx);
                    int orig = idx.Length / 3;
                    totalBefore += orig;

                    MeshSimplifier.SimpleMeshData data;
                    if (orig > ShrubTargetTris)
                    {
                        uint seed = EnvironmentVisualAssets.ComputeDeterministicHash($"{slug}:v{v}:s{s}", BakeSeed);
                        data = MeshSimplifier.SubsampleFoliageIslands(
                            pos, norm, uv, idx, ShrubTargetTris, seed, minIslandScale: 1.25f, maxIslandScale: 2.0f);
                    }
                    else
                    {
                        data = new MeshSimplifier.SimpleMeshData(pos, norm, uv, idx, orig, orig, true);
                    }

                    totalAfter += data.FinalTriangles;
                    Material mat = CloneMaterial(mi, s);
                    if (mat is BaseMaterial3D baseMat)
                    {
                        baseMat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                        baseMat.AlphaScissorThreshold = FoliageAlphaScissorThreshold;
                        baseMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                    }

                    CommitSurface(outMesh, data, recalculateNormals: data.Normals.Length == 0, mat);
                }

                string outPath = $"{OptimizedRootPath}/{slug}/variant_{v}.res";
                Error err = SaveMeshResource(outMesh, outPath);
                if (err != Error.Ok) failures++;
                GD.Print($"[Bake][Shrub] {slug}[{v}]  {totalBefore,7:N0} -> {totalAfter,5:N0} tris  -> {outPath} ({err})");
            }
        }
        finally
        {
            root.Free();
        }

        return failures;
    }

    private static int BakeClutter(
        string slug,
        string gltfPath,
        int maxVariants,
        int targetTris,
        int minOrigTris,
        int maxOrigTris,
        Color nightTint)
    {
        List<MeshInstance3D> allMeshes = LoadMeshInstances(gltfPath, out Node root);
        if (root == null || allMeshes.Count == 0)
        {
            GD.PrintErr($"[Bake] Failed to load clutter: {gltfPath}");
            root?.Free();
            return 1;
        }

        int failures = 0;
        try
        {
            var selected = new List<MeshInstance3D>();
            for (int i = 0; i < allMeshes.Count && selected.Count < maxVariants; i++)
            {
                int tris = 0;
                for (int s = 0; s < allMeshes[i].Mesh.GetSurfaceCount(); s++)
                {
                    tris += CountSurfaceTris(allMeshes[i].Mesh, s);
                }

                if (tris >= minOrigTris && tris <= maxOrigTris)
                {
                    selected.Add(allMeshes[i]);
                }
            }

            if (selected.Count == 0)
            {
                for (int i = 0; i < allMeshes.Count && selected.Count < maxVariants; i++)
                {
                    selected.Add(allMeshes[i]);
                }
            }

            for (int v = 0; v < selected.Count; v++)
            {
                MeshInstance3D mi = selected[v];
                var outMesh = new ArrayMesh { ResourceName = $"{slug}_variant_{v}" };
                int totalBefore = 0;
                int totalAfter = 0;

                for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
                {
                    ExtractSurface(mi.Mesh, s, out Vector3[] pos, out Vector3[] norm, out Vector2[] uv, out int[] idx);
                    int orig = idx.Length / 3;
                    totalBefore += orig;

                    MeshSimplifier.SimpleMeshData data;
                    if (orig > targetTris)
                    {
                        uint seed = EnvironmentVisualAssets.ComputeDeterministicHash($"{slug}:clutter:v{v}:s{s}", BakeSeed);
                        data = MeshSimplifier.SubsampleFoliageIslands(
                            pos, norm, uv, idx, targetTris, seed, minIslandScale: 1.15f, maxIslandScale: 1.85f);
                    }
                    else
                    {
                        data = new MeshSimplifier.SimpleMeshData(pos, norm, uv, idx, orig, orig, true);
                    }

                    totalAfter += data.FinalTriangles;
                    Material mat = CloneMaterial(mi, s);
                    if (mat is BaseMaterial3D baseMat)
                    {
                        baseMat.Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor;
                        baseMat.AlphaScissorThreshold = 0.25f;
                        baseMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                        baseMat.AlbedoColor = baseMat.AlbedoColor * nightTint;
                    }

                    CommitSurface(outMesh, data, recalculateNormals: data.Normals.Length == 0, mat);
                }

                string outPath = $"{OptimizedRootPath}/{slug}/variant_{v}.res";
                Error err = SaveMeshResource(outMesh, outPath);
                if (err != Error.Ok || totalAfter == 0) failures++;
                GD.Print($"[Bake][Clutter] {slug}[{v}]  {totalBefore,6:N0} -> {totalAfter,4:N0} tris  -> {outPath} ({err})");
            }
        }
        finally
        {
            root.Free();
        }

        return failures;
    }

    private static List<MeshInstance3D> LoadDirectVariantMeshInstances(string gltfPath, out Node root)
    {
        var list = new List<MeshInstance3D>();
        root = null;
        var packed = ResourceLoader.Load<PackedScene>(gltfPath);
        if (packed == null || packed.Instantiate() is not Node inst)
        {
            return list;
        }

        root = inst;
        foreach (Node child in inst.GetChildren())
        {
            if (child is MeshInstance3D mi && mi.Mesh != null)
            {
                list.Add(mi);
            }
        }

        if (list.Count == 0)
        {
            CollectMeshInstancesRecursive(inst, list);
        }

        return list;
    }

    private static List<MeshInstance3D> LoadMeshInstances(string gltfPath, out Node root)
    {
        var list = new List<MeshInstance3D>();
        root = null;
        var packed = ResourceLoader.Load<PackedScene>(gltfPath);
        if (packed == null || packed.Instantiate() is not Node inst)
        {
            return list;
        }

        root = inst;
        CollectMeshInstancesRecursive(inst, list);
        return list;
    }

    private static void CollectMeshInstancesRecursive(Node node, List<MeshInstance3D> dest)
    {
        if (node is MeshInstance3D mi && mi.Mesh != null)
        {
            dest.Add(mi);
        }

        foreach (Node child in node.GetChildren())
        {
            CollectMeshInstancesRecursive(child, dest);
        }
    }

    private static int CountSurfaceTris(Mesh mesh, int surface)
    {
        Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        Variant idxVar = arrays[(int)Mesh.ArrayType.Index];
        if (idxVar.VariantType == Variant.Type.PackedInt32Array)
        {
            return idxVar.AsInt32Array().Length / 3;
        }

        Variant vertVar = arrays[(int)Mesh.ArrayType.Vertex];
        return vertVar.VariantType == Variant.Type.PackedVector3Array ? vertVar.AsVector3Array().Length / 3 : 0;
    }

    private static void ExtractSurface(
        Mesh mesh,
        int surface,
        out Vector3[] positions,
        out Vector3[] normals,
        out Vector2[] uvs,
        out int[] indices)
    {
        Godot.Collections.Array arrays = mesh.SurfaceGetArrays(surface);
        positions = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        normals = arrays[(int)Mesh.ArrayType.Normal].VariantType == Variant.Type.PackedVector3Array
            ? arrays[(int)Mesh.ArrayType.Normal].AsVector3Array()
            : Array.Empty<Vector3>();
        uvs = arrays[(int)Mesh.ArrayType.TexUV].VariantType == Variant.Type.PackedVector2Array
            ? arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array()
            : Array.Empty<Vector2>();

        Variant idxVar = arrays[(int)Mesh.ArrayType.Index];
        if (idxVar.VariantType == Variant.Type.PackedInt32Array)
        {
            indices = idxVar.AsInt32Array();
        }
        else
        {
            indices = new int[positions.Length];
            for (int i = 0; i < positions.Length; i++) indices[i] = i;
        }
    }

    private static Material CloneMaterial(MeshInstance3D mi, int surface)
    {
        Material src = mi.GetActiveMaterial(surface) ?? mi.Mesh.SurfaceGetMaterial(surface);
        return src?.Duplicate() as Material ?? src;
    }

    private static void CommitSurface(ArrayMesh target, MeshSimplifier.SimpleMeshData data, bool recalculateNormals, Material material)
    {
        if (data.Indices.Length < 3) return;

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        bool hasUvs = data.Uvs != null && data.Uvs.Length == data.Positions.Length;
        bool hasNorms = !recalculateNormals && data.Normals != null && data.Normals.Length == data.Positions.Length;

        for (int i = 0; i < data.Indices.Length; i++)
        {
            int v = data.Indices[i];
            if (hasNorms) st.SetNormal(data.Normals[v]);
            if (hasUvs) st.SetUV(data.Uvs[v]);
            st.AddVertex(data.Positions[v]);
        }

        st.Index();
        if (recalculateNormals || !hasNorms)
        {
            st.GenerateNormals();
        }

        if (hasUvs)
        {
            st.GenerateTangents();
        }

        if (material != null)
        {
            st.SetMaterial(material);
        }

        st.Commit(target);
    }

    private static Error SaveMeshResource(ArrayMesh mesh, string resPath)
    {
        string absPath = ProjectSettings.GlobalizePath(resPath);
        string dir = Path.GetDirectoryName(absPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        return ResourceSaver.Save(mesh, resPath, ResourceSaver.SaverFlags.Compress);
    }
}
