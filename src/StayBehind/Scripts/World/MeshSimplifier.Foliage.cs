using Godot;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

public static partial class MeshSimplifier
{
    /// <summary>
    /// Deterministically subsamples connected leaf/needle islands to fit <paramref name="targetTriangles"/>
    /// and scales each kept island around its local centroid (capped by <paramref name="maxIslandRadiusLocal"/>)
    /// so canopy density and silhouettes stay full without oversized leaves.
    /// Oversized connected components (&gt;128 tris, e.g. welded conifer boughs) are subdivided into
    /// spatial micro-clusters first so subsampling stays uniform across the entire 3D crown.
    /// </summary>
    public static SimpleMeshData SubsampleFoliageIslands(
        Vector3[] srcPositions,
        Vector3[] srcNormals,
        Vector2[] srcUvs,
        int[] srcIndices,
        int targetTriangles,
        uint seed,
        float minIslandScale = 1.5f,
        float maxIslandScale = 4.5f,
        float maxIslandRadiusLocal = 0.0f)
    {
        int triCount = srcIndices.Length / 3;
        if (triCount <= targetTriangles || triCount == 0)
        {
            return new SimpleMeshData(srcPositions, srcNormals, srcUvs, srcIndices, triCount, triCount, true);
        }

        // Group vertices by quantized spatial position (1e-4m) so split-normal faces of one leaf stay connected
        int vertCount = srcPositions.Length;
        int[] parent = new int[vertCount];
        for (int i = 0; i < vertCount; i++) parent[i] = i;

        var spatialMap = new Dictionary<(int, int, int), int>(vertCount);
        for (int i = 0; i < vertCount; i++)
        {
            Vector3 p = srcPositions[i];
            var key = ((int)MathF.Round(p.X * 10000f), (int)MathF.Round(p.Y * 10000f), (int)MathF.Round(p.Z * 10000f));
            if (spatialMap.TryGetValue(key, out int existing))
            {
                Union(parent, existing, i);
            }
            else
            {
                spatialMap[key] = i;
            }
        }

        for (int t = 0; t < triCount; t++)
        {
            int i0 = srcIndices[t * 3];
            int i1 = srcIndices[t * 3 + 1];
            int i2 = srcIndices[t * 3 + 2];
            Union(parent, i0, i1);
            Union(parent, i0, i2);
        }

        // Bucket triangles by connected component root
        var rawCompTris = new Dictionary<int, List<int>>();
        for (int t = 0; t < triCount; t++)
        {
            int root = Find(parent, srcIndices[t * 3]);
            if (!rawCompTris.TryGetValue(root, out List<int> list))
            {
                list = new List<int>(4);
                rawCompTris[root] = list;
            }

            list.Add(t);
        }

        // Split oversized welded components (>128 tris) into 0.25m spatial clusters so large conifer
        // boughs are never skipped or unevenly lopped off during subsampling.
        var candidateIslands = new List<List<int>>(rawCompTris.Count);
        foreach (List<int> comp in rawCompTris.Values)
        {
            if (comp.Count <= 128)
            {
                candidateIslands.Add(comp);
                continue;
            }

            var cellBuckets = new Dictionary<(int, int, int), List<int>>();
            for (int k = 0; k < comp.Count; k++)
            {
                int t = comp[k];
                int bIdx = t * 3;
                Vector3 cPos = (srcPositions[srcIndices[bIdx]] + srcPositions[srcIndices[bIdx + 1]] + srcPositions[srcIndices[bIdx + 2]]) * (1.0f / 3.0f);
                var cell = ((int)MathF.Floor(cPos.X * 4.0f), (int)MathF.Floor(cPos.Y * 4.0f), (int)MathF.Floor(cPos.Z * 4.0f));
                if (!cellBuckets.TryGetValue(cell, out List<int> bucket))
                {
                    bucket = new List<int>(16);
                    cellBuckets[cell] = bucket;
                }

                bucket.Add(t);
            }

            foreach (List<int> bucket in cellBuckets.Values)
            {
                candidateIslands.Add(bucket);
            }
        }

        // Order islands by deterministic hash so subsampling is spatially uniform across the entire crown
        var orderedComponents = new List<(uint Hash, List<int> Tris)>(candidateIslands.Count);
        for (int i = 0; i < candidateIslands.Count; i++)
        {
            List<int> comp = candidateIslands[i];
            int firstVert = srcIndices[comp[0] * 3];
            Vector3 p = srcPositions[firstVert];
            uint h = EnvironmentVisualAssets.ComputeDeterministicHash(
                $"{i}:{(int)(p.X * 100f)}:{(int)(p.Y * 100f)}:{(int)(p.Z * 100f)}", seed);
            orderedComponents.Add((h, comp));
        }

        orderedComponents.Sort((a, b) => a.Hash.CompareTo(b.Hash));

        var keptComponents = new List<List<int>>();
        int keptTris = 0;
        for (int i = 0; i < orderedComponents.Count; i++)
        {
            List<int> comp = orderedComponents[i].Tris;
            if (keptTris > 0 && keptTris + comp.Count > targetTriangles)
            {
                if (keptTris >= (int)(targetTriangles * 0.94f))
                {
                    break;
                }

                continue;
            }

            keptComponents.Add(comp);
            keptTris += comp.Count;
            if (keptTris >= targetTriangles)
            {
                break;
            }
        }

        float keepRatio = MathF.Max(0.0001f, (float)keptTris / triCount);
        float desiredScale = keepRatio >= 0.95f ? 1.0f : Math.Clamp(1.0f / MathF.Sqrt(keepRatio), minIslandScale, maxIslandScale);

        bool hasNormals = srcNormals != null && srcNormals.Length == vertCount;
        bool hasUvs = srcUvs != null && srcUvs.Length == vertCount;

        var outPos = new List<Vector3>(keptTris * 3);
        var outNorm = hasNormals ? new List<Vector3>(keptTris * 3) : null;
        var outUv = hasUvs ? new List<Vector2>(keptTris * 3) : null;
        var outIdx = new List<int>(keptTris * 3);
        var localVertRemap = new Dictionary<int, int>(32);

        for (int c = 0; c < keptComponents.Count; c++)
        {
            List<int> comp = keptComponents[c];
            Vector3 centroid = Vector3.Zero;
            int sampleCount = 0;
            for (int k = 0; k < comp.Count; k++)
            {
                int bIdx = comp[k] * 3;
                centroid += srcPositions[srcIndices[bIdx]];
                centroid += srcPositions[srcIndices[bIdx + 1]];
                centroid += srcPositions[srcIndices[bIdx + 2]];
                sampleCount += 3;
            }

            centroid /= Math.Max(1, sampleCount);

            float islandScale = desiredScale;
            if (maxIslandRadiusLocal > 0.0f && desiredScale > 1.0f)
            {
                float maxRadiusSq = 0.0f;
                for (int k = 0; k < comp.Count; k++)
                {
                    int bIdx = comp[k] * 3;
                    for (int corner = 0; corner < 3; corner++)
                    {
                        float dSq = srcPositions[srcIndices[bIdx + corner]].DistanceSquaredTo(centroid);
                        if (dSq > maxRadiusSq) maxRadiusSq = dSq;
                    }
                }

                float maxRadius = MathF.Sqrt(maxRadiusSq);
                if (maxRadius > 1e-5f)
                {
                    float capScale = MathF.Max(1.0f, maxIslandRadiusLocal / maxRadius);
                    islandScale = MathF.Min(desiredScale, capScale);
                }
            }

            localVertRemap.Clear();

            for (int k = 0; k < comp.Count; k++)
            {
                int bIdx = comp[k] * 3;
                for (int corner = 0; corner < 3; corner++)
                {
                    int origV = srcIndices[bIdx + corner];
                    if (!localVertRemap.TryGetValue(origV, out int newV))
                    {
                        newV = outPos.Count;
                        localVertRemap[origV] = newV;
                        Vector3 p = srcPositions[origV];
                        Vector3 scaled = centroid + (p - centroid) * islandScale;
                        outPos.Add(scaled);
                        if (outNorm != null) outNorm.Add(srcNormals[origV]);
                        if (outUv != null) outUv.Add(srcUvs[origV]);
                    }

                    outIdx.Add(newV);
                }
            }
        }

        return new SimpleMeshData(
            outPos.ToArray(),
            outNorm?.ToArray() ?? Array.Empty<Vector3>(),
            outUv?.ToArray() ?? Array.Empty<Vector2>(),
            outIdx.ToArray(),
            triCount,
            outIdx.Count / 3,
            true);
    }

    private static int Find(int[] parent, int x)
    {
        while (parent[x] != x)
        {
            parent[x] = parent[parent[x]];
            x = parent[x];
        }

        return x;
    }

    private static void Union(int[] parent, int a, int b)
    {
        int ra = Find(parent, a);
        int rb = Find(parent, b);
        if (ra != rb) parent[rb] = ra;
    }
}
