using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Scatters lightweight, deterministic 3D ground clutter (<see cref="MultiMeshInstance3D"/>,
/// <c>CastShadow = Off</c>) along road verges, around tree bases &amp; dry-stone wall skirts,
/// and in sparse rough-turf pockets in open fields.
/// </summary>
public static class GroundClutterScatterBuilder
{
    private const int GrassBucket = 0;
    private const int FernBucket = 1;
    private const int NettleBucket = 2;
    private const int WeedBucket = 3;

    private static readonly (string Name, string ResPath, float TargetHeightMeters)[] ClutterSpecies =
    [
        ("ClutterGrassMultiMesh", $"{OfflineModelOptimizer.OptimizedRootPath}/grass_medium_01/variant_0.res", 0.34f),
        ("ClutterFernMultiMesh", $"{OfflineModelOptimizer.OptimizedRootPath}/fern_02/variant_0.res", 0.48f),
        ("ClutterNettleMultiMesh", $"{OfflineModelOptimizer.OptimizedRootPath}/nettle_plant/variant_0.res", 0.44f),
        ("ClutterWeedMultiMesh", $"{OfflineModelOptimizer.OptimizedRootPath}/weed_plant_02/variant_0.res", 0.36f),
    ];

    private sealed record CachedClutterMesh(Mesh Mesh, Vector3 BaseCenterOffset, float NormalizedScale);

    private static CachedClutterMesh[] _cachedMeshes;

    public static Node3D BuildParishGroundClutter(
        Node3D sceneRoot,
        MapBounds bounds,
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> roadSegments,
        IReadOnlyList<ParishPrimitiveSpec> houseBodies,
        uint seed)
    {
        CachedClutterMesh[] meshes = LoadClutterMeshes();
        var root = new Node3D { Name = "ParishGroundClutter" };
        root.SetMeta("no_building_occlusion", true);

        bool anyLoaded = false;
        for (int i = 0; i < meshes.Length; i++)
        {
            if (meshes[i] != null) anyLoaded = true;
        }

        if (!anyLoaded)
        {
            return root;
        }

        var buckets = new List<Transform3D>[ClutterSpecies.Length];
        for (int i = 0; i < buckets.Length; i++) buckets[i] = new List<Transform3D>(256);

        // 1. Road Verges: irregular coarse grass & weeds hugging the tarmac-to-mud transition band
        ScatterRoadVerges(roadSegments, houseBodies, meshes, buckets, seed);

        // 2. Tree Bases & Dry-Stone Wall Skirts: ferns, nettles, and weeds grounding vertical structures
        var treePositions = new List<Vector3>();
        var wallNodes = new List<Node3D>();
        CollectTreesAndWallsRecursive(sceneRoot, treePositions, wallNodes);

        ScatterTreeBases(treePositions, roadSegments, houseBodies, meshes, buckets, seed);
        ScatterWallSkirts(wallNodes, roadSegments, houseBodies, meshes, buckets, seed);

        // 3. Rough Field Patches: sparse coarse grass clusters inside high-soil noise pockets
        ScatterRoughFieldPatches(bounds, roadSegments, houseBodies, meshes, buckets, seed);

        // Build one MultiMeshInstance3D per clutter species (CastShadow = Off, <= 4 draw calls total)
        for (int s = 0; s < ClutterSpecies.Length; s++)
        {
            if (meshes[s] == null || buckets[s].Count == 0)
            {
                continue;
            }

            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = meshes[s].Mesh,
                InstanceCount = buckets[s].Count,
            };

            List<Transform3D> transforms = buckets[s];
            for (int i = 0; i < transforms.Count; i++)
            {
                mm.SetInstanceTransform(i, transforms[i]);
            }

            root.AddChild(new MultiMeshInstance3D
            {
                Name = ClutterSpecies[s].Name,
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        return root;
    }

    private static void ScatterRoadVerges(
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments,
        IReadOnlyList<ParishPrimitiveSpec> houses,
        CachedClutterMesh[] meshes,
        List<Transform3D>[] buckets,
        uint seed)
    {
        if (segments == null || segments.Count == 0) return;

        for (int i = 0; i < segments.Count; i++)
        {
            RuralRoadRibbonBuilder.GroundRoadSegmentUniform seg = segments[i];
            float dx = seg.EndX - seg.StartX;
            float dz = seg.EndZ - seg.StartZ;
            float len = MathF.Sqrt(dx * dx + dz * dz);
            if (len < 1.0f) continue;

            float dirX = dx / len;
            float dirZ = dz / len;
            float rightX = -dirZ;
            float rightZ = dirX;
            float hw = MathF.Max(seg.HalfWidthMeters, 0.8f);

            for (int side = -1; side <= 1; side += 2)
            {
                float cursor = 0.8f;
                int idx = 0;
                while (cursor < len - 0.8f)
                {
                    uint h = EnvironmentVisualAssets.ComputeDeterministicHash($"verge:{i}:{side}:{idx}", seed);
                    float step = 1.45f + HashUnit(h) * 1.45f; // irregular 1.45m - 2.90m spacing
                    cursor += step;
                    idx++;

                    // Skip ~22% of slots so verges feel ragged and organic rather than uniform rows
                    if ((h & 0xFFu) < 56u) continue;

                    float lateral = hw + 0.18f + HashUnit(h >> 8) * 0.78f;
                    float wx = seg.StartX + dirX * cursor + rightX * (side * lateral);
                    float wz = seg.StartZ + dirZ * cursor + rightZ * (side * lateral);

                    if (IsInsideAnyRoadCore(wx, wz, segments, extraMargin: 0.12f) || IsInsideAnyHouse(wx, wz, houses, pad: 0.5f))
                    {
                        continue;
                    }

                    int species = ((h >> 16) % 10u) < 7u ? GrassBucket : WeedBucket;
                    float scale = 0.80f + HashUnit(h >> 20) * 0.55f;
                    float yaw = HashUnit(h ^ 0x9E3779B9u) * MathF.Tau;
                    AddInstance(meshes, buckets, species, wx, wz, yaw, scale);
                }
            }
        }
    }

    private static void ScatterTreeBases(
        List<Vector3> treePositions,
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments,
        IReadOnlyList<ParishPrimitiveSpec> houses,
        CachedClutterMesh[] meshes,
        List<Transform3D>[] buckets,
        uint seed)
    {
        for (int t = 0; t < treePositions.Count; t++)
        {
            Vector3 pos = treePositions[t];
            uint ht = EnvironmentVisualAssets.ComputeDeterministicHash($"tree_base:{t}:{(int)pos.X}:{(int)pos.Z}", seed);
            int count = 5 + (int)(ht % 3u); // 5-7 undergrowth plants per tree trunk

            for (int k = 0; k < count; k++)
            {
                uint h = EnvironmentVisualAssets.ComputeDeterministicHash($"tree_clutter:{t}:{k}", seed);
                float angle = (k * (MathF.Tau / count)) + (HashUnit(h) - 0.5f) * 0.75f;
                float radius = 0.45f + HashUnit(h >> 8) * 1.35f; // 0.45m - 1.80m
                float wx = pos.X + MathF.Cos(angle) * radius;
                float wz = pos.Z + MathF.Sin(angle) * radius;

                if (IsInsideAnyRoadCore(wx, wz, segments, extraMargin: 0.25f) || IsInsideAnyHouse(wx, wz, houses, pad: 0.4f))
                {
                    continue;
                }

                uint pick = (h >> 16) % 10u;
                int species = pick < 5u ? FernBucket : (pick < 8u ? NettleBucket : WeedBucket);
                float scale = 0.85f + HashUnit(h >> 20) * 0.55f;
                float yaw = HashUnit(h ^ 0x85EBCA6Bu) * MathF.Tau;
                AddInstance(meshes, buckets, species, wx, wz, yaw, scale);
            }
        }
    }

    private static void ScatterWallSkirts(
        List<Node3D> wallNodes,
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments,
        IReadOnlyList<ParishPrimitiveSpec> houses,
        CachedClutterMesh[] meshes,
        List<Transform3D>[] buckets,
        uint seed)
    {
        for (int w = 0; w < wallNodes.Count; w++)
        {
            Node3D wall = wallNodes[w];
            MeshInstance3D body = wall.GetNodeOrNull<MeshInstance3D>("DryStoneBodyMesh");
            if (body?.Mesh == null) continue;

            Aabb aabb = body.Mesh.GetAabb();
            float length = MathF.Max(0.5f, aabb.Size.X);
            float halfW = MathF.Max(0.30f, aabb.Size.Z * 0.5f);
            Transform3D xf = wall.GlobalTransform;

            for (int side = -1; side <= 1; side += 2)
            {
                float cursor = -length * 0.5f + 0.5f;
                int idx = 0;
                while (cursor < length * 0.5f - 0.5f)
                {
                    uint h = EnvironmentVisualAssets.ComputeDeterministicHash($"wall_skirt:{w}:{side}:{idx}", seed);
                    cursor += 1.6f + HashUnit(h) * 1.8f;
                    idx++;
                    if ((h & 0xFFu) < 80u) continue;

                    Vector3 localPos = new(cursor, 0.0f, side * (halfW + 0.14f + HashUnit(h >> 8) * 0.30f));
                    Vector3 worldPos = xf * localPos;
                    if (IsInsideAnyRoadCore(worldPos.X, worldPos.Z, segments, extraMargin: 0.2f) ||
                        IsInsideAnyHouse(worldPos.X, worldPos.Z, houses, pad: 0.35f))
                    {
                        continue;
                    }

                    uint pick = (h >> 16) % 10u;
                    int species = pick < 4u ? NettleBucket : (pick < 7u ? WeedBucket : FernBucket);
                    float scale = 0.72f + HashUnit(h >> 20) * 0.45f;
                    float yaw = HashUnit(h ^ 0xC2B2AE35u) * MathF.Tau;
                    AddInstance(meshes, buckets, species, worldPos.X, worldPos.Z, yaw, scale);
                }
            }
        }
    }

    private static void ScatterRoughFieldPatches(
        MapBounds bounds,
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments,
        IReadOnlyList<ParishPrimitiveSpec> houses,
        CachedClutterMesh[] meshes,
        List<Transform3D>[] buckets,
        uint seed)
    {
        const float cellStep = 6.5f;
        int gx = 0;
        for (float x = bounds.MinX + 4.0f; x < bounds.MaxX - 4.0f; x += cellStep, gx++)
        {
            int gz = 0;
            for (float z = bounds.MinZ + 4.0f; z < bounds.MaxZ - 4.0f; z += cellStep, gz++)
            {
                uint h = EnvironmentVisualAssets.ComputeDeterministicHash($"field:{gx}:{gz}", seed);
                if ((h & 0xFFu) > 95u) continue; // keep open fields readable & uncluttered

                float wx = x + (HashUnit(h) - 0.5f) * 4.2f;
                float wz = z + (HashUnit(h >> 8) - 0.5f) * 4.2f;

                if (GroundSplatmapBaker.SampleSoilWeight(wx, wz) < 0.56f) continue;
                if (IsInsideAnyRoadCore(wx, wz, segments, extraMargin: 1.4f) || IsInsideAnyHouse(wx, wz, houses, pad: 1.5f))
                {
                    continue;
                }

                int clusterCount = 2 + (int)((h >> 16) % 2u);
                for (int c = 0; c < clusterCount; c++)
                {
                    uint hc = EnvironmentVisualAssets.ComputeDeterministicHash($"field_tuft:{gx}:{gz}:{c}", seed);
                    float tx = wx + (HashUnit(hc) - 0.5f) * 1.15f;
                    float tz = wz + (HashUnit(hc >> 8) - 0.5f) * 1.15f;
                    float scale = 0.72f + HashUnit(hc >> 16) * 0.45f;
                    float yaw = HashUnit(hc >> 20) * MathF.Tau;
                    AddInstance(meshes, buckets, GrassBucket, tx, tz, yaw, scale);
                }
            }
        }
    }

    private static void CollectTreesAndWallsRecursive(Node node, List<Vector3> treePositions, List<Node3D> wallNodes)
    {
        if (node is Node3D n3d)
        {
            string name = n3d.Name.ToString();
            if (string.Equals(name, "TreeVisual", StringComparison.Ordinal))
            {
                treePositions.Add(n3d.GlobalPosition);
            }
            else if (string.Equals(name, "DryStoneWallVisual", StringComparison.Ordinal))
            {
                wallNodes.Add(n3d);
            }
        }

        foreach (Node child in node.GetChildren())
        {
            CollectTreesAndWallsRecursive(child, treePositions, wallNodes);
        }
    }

    private static void AddInstance(
        CachedClutterMesh[] meshes,
        List<Transform3D>[] buckets,
        int species,
        float wx,
        float wz,
        float yawRad,
        float scaleMult)
    {
        CachedClutterMesh cached = meshes[species];
        if (cached == null) return;

        float s = cached.NormalizedScale * scaleMult;
        Basis basis = Basis.FromEuler(new Vector3(0.0f, yawRad, 0.0f)).Scaled(new Vector3(s, s, s));
        Vector3 origin = new Vector3(wx, -0.02f, wz) + basis * cached.BaseCenterOffset;
        buckets[species].Add(new Transform3D(basis, origin));
    }

    private static bool IsInsideAnyRoadCore(
        float wx,
        float wz,
        IReadOnlyList<RuralRoadRibbonBuilder.GroundRoadSegmentUniform> segments,
        float extraMargin)
    {
        if (segments == null) return false;
        for (int i = 0; i < segments.Count; i++)
        {
            RuralRoadRibbonBuilder.GroundRoadSegmentUniform seg = segments[i];
            float bax = seg.EndX - seg.StartX;
            float baz = seg.EndZ - seg.StartZ;
            float lenSq = MathF.Max(bax * bax + baz * baz, 0.0001f);
            float h = Math.Clamp(((wx - seg.StartX) * bax + (wz - seg.StartZ) * baz) / lenSq, 0.0f, 1.0f);
            float dx = (wx - seg.StartX) - bax * h;
            float dz = (wz - seg.StartZ) - baz * h;
            float limit = MathF.Max(seg.HalfWidthMeters, 0.6f) + extraMargin;
            if (dx * dx + dz * dz < limit * limit)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideAnyHouse(float wx, float wz, IReadOnlyList<ParishPrimitiveSpec> houses, float pad)
    {
        if (houses == null) return false;
        for (int i = 0; i < houses.Count; i++)
        {
            MapBounds b = houses[i].FootprintAabb;
            if (wx >= b.MinX - pad && wx <= b.MaxX + pad && wz >= b.MinZ - pad && wz <= b.MaxZ + pad)
            {
                return true;
            }
        }

        return false;
    }

    private static CachedClutterMesh[] LoadClutterMeshes()
    {
        if (_cachedMeshes != null) return _cachedMeshes;

        var loaded = new CachedClutterMesh[ClutterSpecies.Length];
        for (int i = 0; i < ClutterSpecies.Length; i++)
        {
            string path = ClutterSpecies[i].ResPath;
            if (!ResourceLoader.Exists(path)) continue;

            Mesh mesh = ResourceLoader.Load<Mesh>(path);
            if (mesh == null) continue;

            Aabb aabb = mesh.GetAabb();
            float height = MathF.Max(0.08f, aabb.Size.Y);
            float normScale = Math.Clamp(ClutterSpecies[i].TargetHeightMeters / height, 0.25f, 4.0f);
            var baseOffset = new Vector3(
                -(aabb.Position.X + aabb.Size.X * 0.5f),
                -aabb.Position.Y,
                -(aabb.Position.Z + aabb.Size.Z * 0.5f));
            loaded[i] = new CachedClutterMesh(mesh, baseOffset, normScale);
        }

        _cachedMeshes = loaded;
        return loaded;
    }

    private static float HashUnit(uint h) => (h & 0x00FFFFFFu) / 16777215.0f;
}
