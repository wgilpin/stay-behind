using Godot;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Deterministic offline mesh optimization algorithms:
/// 1) Garland-Heckbert Quadric Error Metrics (QEM) edge-collapse simplification (seam-locked or welded).
/// 2) Connected-component foliage island subsampling with local-centroid scaling.
/// </summary>
public static class MeshSimplifier
{
    public readonly record struct SimpleMeshData(
        Vector3[] Positions,
        Vector3[] Normals,
        Vector2[] Uvs,
        int[] Indices,
        int OriginalTriangles,
        int FinalTriangles,
        bool UvSeamsPreserved);

    private struct Quadric
    {
        public double A00, A01, A02, A03;
        public double A11, A12, A13;
        public double A22, A23;
        public double A33;

        public void AddPlane(double a, double b, double c, double d)
        {
            A00 += a * a; A01 += a * b; A02 += a * c; A03 += a * d;
            A11 += b * b; A12 += b * c; A13 += b * d;
            A22 += c * c; A23 += c * d;
            A33 += d * d;
        }

        public static Quadric operator +(Quadric q, Quadric r) => new()
        {
            A00 = q.A00 + r.A00, A01 = q.A01 + r.A01, A02 = q.A02 + r.A02, A03 = q.A03 + r.A03,
            A11 = q.A11 + r.A11, A12 = q.A12 + r.A12, A13 = q.A13 + r.A13,
            A22 = q.A22 + r.A22, A23 = q.A23 + r.A23,
            A33 = q.A33 + r.A33,
        };

        public double Evaluate(Vector3 p)
        {
            double x = p.X, y = p.Y, z = p.Z;
            double val =
                A00 * x * x + 2.0 * A01 * x * y + 2.0 * A02 * x * z + 2.0 * A03 * x +
                A11 * y * y + 2.0 * A12 * y * z + 2.0 * A13 * y +
                A22 * z * z + 2.0 * A23 * z +
                A33;
            return val < 0.0 ? 0.0 : val;
        }

        public bool TrySolveOptimal(out Vector3 optimal)
        {
            double det =
                A00 * (A11 * A22 - A12 * A12) -
                A01 * (A01 * A22 - A12 * A02) +
                A02 * (A01 * A12 - A11 * A02);

            if (Math.Abs(det) < 1e-10)
            {
                optimal = Vector3.Zero;
                return false;
            }

            double invDet = 1.0 / det;
            double x = -(
                A03 * (A11 * A22 - A12 * A12) -
                A01 * (A13 * A22 - A12 * A23) +
                A02 * (A13 * A12 - A11 * A23)) * invDet;
            double y = -(
                A00 * (A13 * A22 - A12 * A23) -
                A03 * (A01 * A22 - A12 * A02) +
                A02 * (A01 * A23 - A13 * A02)) * invDet;
            double z = -(
                A00 * (A11 * A23 - A12 * A13) -
                A01 * (A01 * A23 - A13 * A02) +
                A03 * (A01 * A12 - A11 * A02)) * invDet;

            if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(z))
            {
                optimal = Vector3.Zero;
                return false;
            }

            optimal = new Vector3((float)x, (float)y, (float)z);
            return true;
        }
    }

    private readonly record struct CollapseCandidate(int V0, int V1, int Ver0, int Ver1, Vector3 Pos, Vector2 Uv);

    /// <summary>
    /// Simplifies a triangle mesh via Garland-Heckbert QEM edge collapse.
    /// When <paramref name="lockUvSeams"/> is true, vertices on UV seams or open boundaries are pinned
    /// to preserve UV atlases; when false, coincident positions are welded for aggressive decimation.
    /// </summary>
    public static SimpleMeshData SimplifyQem(
        Vector3[] srcPositions,
        Vector2[] srcUvs,
        int[] srcIndices,
        int targetTriangles,
        bool lockUvSeams)
    {
        int origTris = srcIndices.Length / 3;
        if (origTris <= targetTriangles || origTris == 0)
        {
            return new SimpleMeshData(srcPositions, Array.Empty<Vector3>(), srcUvs, srcIndices, origTris, origTris, lockUvSeams);
        }

        // Step 1: Weld identical vertices (position+UV when locking seams, position-only when unconstrained)
        (Vector3[] pos, Vector2[] uv, int[] tris, bool[] locked) = WeldVertices(srcPositions, srcUvs, srcIndices, lockUvSeams);
        int vertCount = pos.Length;
        int triCount = tris.Length / 3;
        if (triCount <= targetTriangles)
        {
            return new SimpleMeshData(pos, Array.Empty<Vector3>(), uv, tris, origTris, triCount, lockUvSeams);
        }

        bool[] triAlive = new bool[triCount];
        bool[] vertAlive = new bool[vertCount];
        Array.Fill(triAlive, true);
        Array.Fill(vertAlive, true);

        var vertTris = new List<int>[vertCount];
        for (int i = 0; i < vertCount; i++) vertTris[i] = new List<int>(6);

        var quadrics = new Quadric[vertCount];
        var edgeCounts = new Dictionary<long, int>(triCount * 3 / 2);

        for (int t = 0; t < triCount; t++)
        {
            int i0 = tris[t * 3];
            int i1 = tris[t * 3 + 1];
            int i2 = tris[t * 3 + 2];
            if (i0 == i1 || i1 == i2 || i2 == i0)
            {
                triAlive[t] = false;
                continue;
            }

            vertTris[i0].Add(t);
            vertTris[i1].Add(t);
            vertTris[i2].Add(t);

            Vector3 n = (pos[i1] - pos[i0]).Cross(pos[i2] - pos[i0]);
            float len = n.Length();
            if (len > 1e-8f)
            {
                n /= len;
                double d = -(n.X * (double)pos[i0].X + n.Y * (double)pos[i0].Y + n.Z * (double)pos[i0].Z);
                quadrics[i0].AddPlane(n.X, n.Y, n.Z, d);
                quadrics[i1].AddPlane(n.X, n.Y, n.Z, d);
                quadrics[i2].AddPlane(n.X, n.Y, n.Z, d);
            }

            IncrementEdge(edgeCounts, i0, i1);
            IncrementEdge(edgeCounts, i1, i2);
            IncrementEdge(edgeCounts, i2, i0);
        }

        if (lockUvSeams)
        {
            foreach (KeyValuePair<long, int> kv in edgeCounts)
            {
                if (kv.Value == 1)
                {
                    locked[(int)(kv.Key >> 32)] = true;
                    locked[(int)(kv.Key & 0xFFFFFFFFL)] = true;
                }
            }
        }

        int[] version = new int[vertCount];
        var pq = new PriorityQueue<CollapseCandidate, double>(edgeCounts.Count);
        foreach (long edgeKey in edgeCounts.Keys)
        {
            int a = (int)(edgeKey >> 32);
            int b = (int)(edgeKey & 0xFFFFFFFFL);
            TryEnqueueEdge(a, b, pos, uv, quadrics, locked, version, pq);
        }

        int aliveTris = 0;
        for (int t = 0; t < triCount; t++) if (triAlive[t]) aliveTris++;

        var neighborSet = new HashSet<int>(16);
        while (aliveTris > targetTriangles && pq.TryDequeue(out CollapseCandidate c, out _))
        {
            if (!vertAlive[c.V0] || !vertAlive[c.V1] || version[c.V0] != c.Ver0 || version[c.V1] != c.Ver1)
            {
                continue;
            }

            if (WouldFlipNormal(c.V0, c.V1, c.Pos, pos, tris, triAlive, vertTris) ||
                WouldFlipNormal(c.V1, c.V0, c.Pos, pos, tris, triAlive, vertTris))
            {
                continue;
            }

            // Commit collapse: merge V1 into V0
            pos[c.V0] = c.Pos;
            uv[c.V0] = c.Uv;
            quadrics[c.V0] = quadrics[c.V0] + quadrics[c.V1];
            locked[c.V0] = locked[c.V0] || locked[c.V1];
            vertAlive[c.V1] = false;
            version[c.V0]++;

            List<int> v1Tris = vertTris[c.V1];
            List<int> v0Tris = vertTris[c.V0];
            for (int k = 0; k < v1Tris.Count; k++)
            {
                int t = v1Tris[k];
                if (!triAlive[t]) continue;
                int bIdx = t * 3;
                if (tris[bIdx] == c.V1) tris[bIdx] = c.V0;
                if (tris[bIdx + 1] == c.V1) tris[bIdx + 1] = c.V0;
                if (tris[bIdx + 2] == c.V1) tris[bIdx + 2] = c.V0;

                int i0 = tris[bIdx], i1 = tris[bIdx + 1], i2 = tris[bIdx + 2];
                if (i0 == i1 || i1 == i2 || i2 == i0)
                {
                    triAlive[t] = false;
                    aliveTris--;
                }
                else
                {
                    v0Tris.Add(t);
                }
            }

            v1Tris.Clear();

            // Compact V0's triangle list and re-enqueue incident edges
            neighborSet.Clear();
            int writeIdx = 0;
            for (int k = 0; k < v0Tris.Count; k++)
            {
                int t = v0Tris[k];
                if (!triAlive[t]) continue;
                v0Tris[writeIdx++] = t;
                int bIdx = t * 3;
                if (tris[bIdx] != c.V0) neighborSet.Add(tris[bIdx]);
                if (tris[bIdx + 1] != c.V0) neighborSet.Add(tris[bIdx + 1]);
                if (tris[bIdx + 2] != c.V0) neighborSet.Add(tris[bIdx + 2]);
            }

            if (writeIdx < v0Tris.Count)
            {
                v0Tris.RemoveRange(writeIdx, v0Tris.Count - writeIdx);
            }

            foreach (int nb in neighborSet)
            {
                if (vertAlive[nb])
                {
                    TryEnqueueEdge(c.V0, nb, pos, uv, quadrics, locked, version, pq);
                }
            }
        }

        // Pack surviving vertices & triangles
        return PackSurvivingMesh(pos, uv, tris, triAlive, origTris, lockUvSeams);
    }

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

    private static (Vector3[] Pos, Vector2[] Uv, int[] Tris, bool[] Locked) WeldVertices(
        Vector3[] srcPos,
        Vector2[] srcUv,
        int[] srcIndices,
        bool lockUvSeams)
    {
        bool hasUv = srcUv != null && srcUv.Length == srcPos.Length;
        var posList = new List<Vector3>(srcPos.Length);
        var uvList = new List<Vector2>(srcPos.Length);
        int[] remap = new int[srcPos.Length];

        var keyMap = new Dictionary<(int, int, int, int, int), int>(srcPos.Length);
        var spatialUvGroups = lockUvSeams ? new Dictionary<(int, int, int), List<int>>(srcPos.Length) : null;

        for (int i = 0; i < srcPos.Length; i++)
        {
            Vector3 p = srcPos[i];
            Vector2 u = hasUv ? srcUv[i] : Vector2.Zero;
            int px = (int)MathF.Round(p.X * 10000f);
            int py = (int)MathF.Round(p.Y * 10000f);
            int pz = (int)MathF.Round(p.Z * 10000f);
            int ux = lockUvSeams ? (int)MathF.Round(u.X * 10000f) : 0;
            int uy = lockUvSeams ? (int)MathF.Round(u.Y * 10000f) : 0;

            var key = (px, py, pz, ux, uy);
            if (!keyMap.TryGetValue(key, out int newIdx))
            {
                newIdx = posList.Count;
                keyMap[key] = newIdx;
                posList.Add(p);
                uvList.Add(u);

                if (spatialUvGroups != null)
                {
                    var sKey = (px, py, pz);
                    if (!spatialUvGroups.TryGetValue(sKey, out List<int> group))
                    {
                        group = new List<int>(2);
                        spatialUvGroups[sKey] = group;
                    }

                    group.Add(newIdx);
                }
            }

            remap[i] = newIdx;
        }

        int[] newTris = new int[srcIndices.Length];
        for (int i = 0; i < srcIndices.Length; i++) newTris[i] = remap[srcIndices[i]];

        bool[] locked = new bool[posList.Count];
        if (spatialUvGroups != null)
        {
            foreach (List<int> group in spatialUvGroups.Values)
            {
                if (group.Count > 1)
                {
                    for (int k = 0; k < group.Count; k++) locked[group[k]] = true;
                }
            }
        }

        return (posList.ToArray(), uvList.ToArray(), newTris, locked);
    }

    private static void IncrementEdge(Dictionary<long, int> edgeCounts, int a, int b)
    {
        if (a > b) (a, b) = (b, a);
        long key = ((long)a << 32) | (uint)b;
        edgeCounts.TryGetValue(key, out int count);
        edgeCounts[key] = count + 1;
    }

    private static void TryEnqueueEdge(
        int a,
        int b,
        Vector3[] pos,
        Vector2[] uv,
        Quadric[] quadrics,
        bool[] locked,
        int[] version,
        PriorityQueue<CollapseCandidate, double> pq)
    {
        if (locked[a] && locked[b]) return;

        Quadric q = quadrics[a] + quadrics[b];
        Vector3 pA = pos[a], pB = pos[b];
        Vector2 uA = uv[a], uB = uv[b];
        Vector3 bestPos;
        Vector2 bestUv;
        double bestCost;

        if (locked[a])
        {
            bestPos = pA;
            bestUv = uA;
            bestCost = q.Evaluate(pA);
        }
        else if (locked[b])
        {
            bestPos = pB;
            bestUv = uB;
            bestCost = q.Evaluate(pB);
        }
        else
        {
            Vector3 mid = (pA + pB) * 0.5f;
            double cA = q.Evaluate(pA);
            double cB = q.Evaluate(pB);
            double cM = q.Evaluate(mid);
            bestPos = mid;
            bestUv = (uA + uB) * 0.5f;
            bestCost = cM;

            if (cA < bestCost) { bestCost = cA; bestPos = pA; bestUv = uA; }
            if (cB < bestCost) { bestCost = cB; bestPos = pB; bestUv = uB; }

            if (q.TrySolveOptimal(out Vector3 opt))
            {
                float edgeLenSq = MathF.Max(1e-10f, pA.DistanceSquaredTo(pB));
                if (opt.DistanceSquaredTo(mid) <= edgeLenSq * 2.25f)
                {
                    double cOpt = q.Evaluate(opt);
                    if (cOpt < bestCost)
                    {
                        float t = Math.Clamp((opt - pA).Dot(pB - pA) / edgeLenSq, 0f, 1f);
                        bestCost = cOpt;
                        bestPos = opt;
                        bestUv = uA.Lerp(uB, t);
                    }
                }
            }
        }

        pq.Enqueue(new CollapseCandidate(a, b, version[a], version[b], bestPos, bestUv), bestCost);
    }

    private static bool WouldFlipNormal(
        int movingVert,
        int otherVert,
        Vector3 newPos,
        Vector3[] pos,
        int[] tris,
        bool[] triAlive,
        List<int>[] vertTris)
    {
        List<int> list = vertTris[movingVert];
        for (int k = 0; k < list.Count; k++)
        {
            int t = list[k];
            if (!triAlive[t]) continue;
            int i0 = tris[t * 3], i1 = tris[t * 3 + 1], i2 = tris[t * 3 + 2];
            if (i0 == otherVert || i1 == otherVert || i2 == otherVert) continue;

            Vector3 p0 = pos[i0], p1 = pos[i1], p2 = pos[i2];
            Vector3 oldN = (p1 - p0).Cross(p2 - p0);

            Vector3 n0 = i0 == movingVert ? newPos : p0;
            Vector3 n1 = i1 == movingVert ? newPos : p1;
            Vector3 n2 = i2 == movingVert ? newPos : p2;
            Vector3 newN = (n1 - n0).Cross(n2 - n0);

            if (oldN.Dot(newN) <= 0.0f) return true;
        }

        return false;
    }

    private static SimpleMeshData PackSurvivingMesh(
        Vector3[] pos,
        Vector2[] uv,
        int[] tris,
        bool[] triAlive,
        int origTris,
        bool uvSeamsPreserved)
    {
        int[] remap = new int[pos.Length];
        Array.Fill(remap, -1);
        var outPos = new List<Vector3>();
        var outUv = new List<Vector2>();
        var outIdx = new List<int>();

        for (int t = 0; t < triAlive.Length; t++)
        {
            if (!triAlive[t]) continue;
            for (int c = 0; c < 3; c++)
            {
                int v = tris[t * 3 + c];
                if (remap[v] < 0)
                {
                    remap[v] = outPos.Count;
                    outPos.Add(pos[v]);
                    outUv.Add(uv[v]);
                }

                outIdx.Add(remap[v]);
            }
        }

        return new SimpleMeshData(
            outPos.ToArray(),
            Array.Empty<Vector3>(),
            outUv.ToArray(),
            outIdx.ToArray(),
            origTris,
            outIdx.Count / 3,
            uvSeamsPreserved);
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
