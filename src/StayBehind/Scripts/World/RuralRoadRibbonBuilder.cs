using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.World;

/// <summary>
/// Builds crowned, subdivided SurfaceTool rural road ribbons widened by 0.75m per side
/// for irregular muddy verges, encoding cross-road UV.x, world-metre UV.y, and open-endpoint
/// feathering distance in UV2, rendered with the custom rural_road_lane.gdshader.
/// </summary>
public static class RuralRoadRibbonBuilder
{
    public const string RuralRoadShaderPath = "res://Shaders/rural_road_lane.gdshader";

    public const float VergeExtraWidthPerSideMeters = 0.75f;
    public const float CrownCenterHeightMeters = 0.025f;
    public const float CrownMidHeightMeters = 0.021f;
    public const float TarmacEdgeHeightMeters = 0.012f;
    public const float OuterSkirtHeightMeters = 0.002f;
    public const float LongitudinalStepMeters = 1.5f;
    public const float EndpointDetailStepMeters = 0.6f;
    public const float EndpointDetailZoneMeters = 2.4f;
    public const float MapBoundaryMarginMeters = 1.5f;
    public const float ClosedEndpointDistanceSentinel = 100.0f;

    public const int MaxGroundShaderRoadSegments = 32;

    public readonly record struct GroundRoadSegmentUniform(
        float StartX,
        float StartZ,
        float EndX,
        float EndZ,
        float HalfWidthMeters,
        bool OpenStart,
        bool OpenEnd,
        bool IsMudTrack = false);

    /// <summary>
    /// Flattens Parish road polylines and optional chunk road visuals into up to 32 world-space
    /// capsule segments for direct splatting in woodland_ground_blend.gdshader.
    /// Pure helper for xUnit reflection verification.
    /// </summary>
    public static List<GroundRoadSegmentUniform> PackGroundRoadSegments(
        IReadOnlyList<RoadPolylineDto> roads,
        MapBounds bounds,
        IReadOnlyList<GroundRoadSegmentUniform> extraSegments = null)
    {
        var packed = new List<GroundRoadSegmentUniform>();
        if (roads != null)
        {
            for (int r = 0; r < roads.Count && packed.Count < MaxGroundShaderRoadSegments; r++)
            {
                RoadPolylineDto road = roads[r];
                if (road.Points == null || road.Points.Length < 2 || road.WidthMeters <= 0.0f)
                {
                    continue;
                }

                float halfW = road.WidthMeters * 0.5f;
                bool startOpen = IsEndpointOpen(road.Points[0], road, roads, bounds);
                bool endOpen = IsEndpointOpen(road.Points[road.Points.Length - 1], road, roads, bounds);

                for (int p = 0; p < road.Points.Length - 1 && packed.Count < MaxGroundShaderRoadSegments; p++)
                {
                    Vec3 a = road.Points[p];
                    Vec3 b = road.Points[p + 1];
                    if (DistanceXZ(a, b) <= 1e-4f)
                    {
                        continue;
                    }

                    packed.Add(new GroundRoadSegmentUniform(
                        a.X, a.Z, b.X, b.Z,
                        halfW,
                        OpenStart: p == 0 && startOpen,
                        OpenEnd: p == road.Points.Length - 2 && endOpen));
                }
            }
        }

        if (extraSegments != null)
        {
            for (int i = 0; i < extraSegments.Count && packed.Count < MaxGroundShaderRoadSegments; i++)
            {
                packed.Add(extraSegments[i]);
            }
        }

        return packed;
    }

    /// <summary>
    /// Hides any legacy separate road PlaneMesh visuals (e.g. RoadSurfaceVisual inside POI chunks)
    /// and extracts their world-space segment so they are splatted directly into the ground shader.
    /// </summary>
    public static void HideAndExtractChunkRoadVisuals(
        Node chunkRoot,
        Transform3D chunkWorldTransform,
        List<GroundRoadSegmentUniform> destination)
    {
        if (chunkRoot == null)
        {
            return;
        }

        ExtractChunkRoadVisualsRecursive(chunkRoot, chunkWorldTransform, destination);
    }

    private static bool IsLegacyChunkRoadOrTrackVisual(MeshInstance3D mi, out bool isMudTrack)
    {
        string name = mi.Name.ToString();
        if (string.Equals(name, "RoadSurfaceVisual", StringComparison.OrdinalIgnoreCase))
        {
            isMudTrack = false;
            return true;
        }
        isMudTrack =
            string.Equals(name, "WoodlandTrackVisual", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "FarmTrackVisual", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "FrontGardenPath", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "CourtyardTrack", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "LaneTrackVisual", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "ApproachTrackVisual", StringComparison.OrdinalIgnoreCase);
        return isMudTrack;
    }

    private static void ExtractChunkRoadVisualsRecursive(
        Node node,
        Transform3D accumulatedTransform,
        List<GroundRoadSegmentUniform> destination)
    {
        if (node is MeshInstance3D mi && IsLegacyChunkRoadOrTrackVisual(mi, out bool isMudTrack))
        {
            mi.Visible = false;
            if (destination != null && mi.Mesh is PlaneMesh plane)
            {
                bool alongZ = plane.Size.Y >= plane.Size.X;
                float halfLen = (alongZ ? plane.Size.Y : plane.Size.X) * 0.5f;
                float halfW = (alongZ ? plane.Size.X : plane.Size.Y) * 0.5f;
                Vector3 localStart = alongZ ? new Vector3(0.0f, 0.0f, -halfLen) : new Vector3(-halfLen, 0.0f, 0.0f);
                Vector3 localEnd = alongZ ? new Vector3(0.0f, 0.0f, halfLen) : new Vector3(halfLen, 0.0f, 0.0f);
                Vector3 worldStart = accumulatedTransform * localStart;
                Vector3 worldEnd = accumulatedTransform * localEnd;
                destination.Add(new GroundRoadSegmentUniform(
                    worldStart.X, worldStart.Z, worldEnd.X, worldEnd.Z,
                    halfW, OpenStart: true, OpenEnd: true, IsMudTrack: isMudTrack));
            }
            return;
        }

        foreach (Node child in node.GetChildren())
        {
            Transform3D nextTransform = child is Node3D c3d ? accumulatedTransform * c3d.Transform : accumulatedTransform;
            ExtractChunkRoadVisualsRecursive(child, nextTransform, destination);
        }
    }

    /// <summary>
    /// Pre-bakes static soil/grass, road tarmac, muddy verge/rut, and macro variation weights into
    /// a single RGBA8 splatmap ImageTexture and binds it onto the ground ShaderMaterial.
    /// </summary>
    public static int ApplyRoadUniformsToGroundMaterial(
        ShaderMaterial groundMaterial,
        IReadOnlyList<RoadPolylineDto> roads,
        MapBounds bounds,
        IReadOnlyList<GroundRoadSegmentUniform> extraSegments = null)
    {
        if (groundMaterial == null)
        {
            return 0;
        }

        List<GroundRoadSegmentUniform> packed = PackGroundRoadSegments(roads, bounds, extraSegments);
        ImageTexture splatTex = GroundSplatmapBaker.CreateSplatmapTexture(bounds, packed);
        float width = MathF.Max(1.0f, bounds.MaxX - bounds.MinX);
        float depth = MathF.Max(1.0f, bounds.MaxZ - bounds.MinZ);

        groundMaterial.SetShaderParameter("use_splatmap", true);
        groundMaterial.SetShaderParameter("splatmap_tex", splatTex);
        groundMaterial.SetShaderParameter("splat_bounds_min", new Vector2(bounds.MinX, bounds.MinZ));
        groundMaterial.SetShaderParameter("splat_bounds_inv_size", new Vector2(1.0f / width, 1.0f / depth));
        return packed.Count;
    }

    public readonly record struct CrossSectionPoint(
        float LateralOffsetMeters,
        float HeightMeters,
        float UvX);

    public readonly record struct PolylineStation(
        Vec3 Position,
        Vec3 RightDir,
        float DistanceAlongMeters);

    private static NoiseTexture2D _cachedMacroNoise;
    private static NoiseTexture2D _cachedDetailNoise;

    /// <summary>
    /// Computes the 7-point crowned road cross-section profile (left outer skirt -> left tarmac edge ->
    /// left wheel track -> centreline crown -> right wheel track -> right tarmac edge -> right outer skirt).
    /// Pure helper for xUnit reflection tests.
    /// </summary>
    public static CrossSectionPoint[] ComputeCrossSectionProfile(float roadWidthMeters)
    {
        float halfTarmac = MathF.Max(0.5f, roadWidthMeters * 0.5f);
        float halfTotal = halfTarmac + VergeExtraWidthPerSideMeters;
        float tarmacRatio = halfTarmac / halfTotal;
        float midOffset = halfTarmac * 0.42f;
        float midRatio = midOffset / halfTotal;

        return
        [
            new CrossSectionPoint(-halfTotal, OuterSkirtHeightMeters, 0.0f),
            new CrossSectionPoint(-halfTarmac, TarmacEdgeHeightMeters, 0.5f - 0.5f * tarmacRatio),
            new CrossSectionPoint(-midOffset, CrownMidHeightMeters, 0.5f - 0.5f * midRatio),
            new CrossSectionPoint(0.0f, CrownCenterHeightMeters, 0.5f),
            new CrossSectionPoint(midOffset, CrownMidHeightMeters, 0.5f + 0.5f * midRatio),
            new CrossSectionPoint(halfTarmac, TarmacEdgeHeightMeters, 0.5f + 0.5f * tarmacRatio),
            new CrossSectionPoint(halfTotal, OuterSkirtHeightMeters, 1.0f),
        ];
    }

    /// <summary>
    /// Computes the normalized UV.x half-width of the tarmac surface (distance from UV.x = 0.5).
    /// </summary>
    public static float ComputeTarmacHalfUvWidth(float roadWidthMeters)
    {
        float halfTarmac = MathF.Max(0.5f, roadWidthMeters * 0.5f);
        float halfTotal = halfTarmac + VergeExtraWidthPerSideMeters;
        return 0.5f * (halfTarmac / halfTotal);
    }

    /// <summary>
    /// Returns true if a road endpoint terminates inside the playable map without connecting
    /// to another road polyline, meaning it should be feathered into mud and alpha 0.0.
    /// </summary>
    public static bool IsEndpointOpen(
        Vec3 endpoint,
        RoadPolylineDto ownRoad,
        IReadOnlyList<RoadPolylineDto> allRoads,
        MapBounds bounds)
    {
        bool nearMapEdge =
            endpoint.X <= bounds.MinX + MapBoundaryMarginMeters ||
            endpoint.X >= bounds.MaxX - MapBoundaryMarginMeters ||
            endpoint.Z <= bounds.MinZ + MapBoundaryMarginMeters ||
            endpoint.Z >= bounds.MaxZ - MapBoundaryMarginMeters;

        if (nearMapEdge)
        {
            return false;
        }

        if (allRoads != null)
        {
            for (int i = 0; i < allRoads.Count; i++)
            {
                RoadPolylineDto other = allRoads[i];
                if (string.Equals(other.Id, ownRoad.Id, StringComparison.Ordinal) ||
                    other.Points == null || other.Points.Length < 2)
                {
                    continue;
                }

                float connectThreshold = (ownRoad.WidthMeters + other.WidthMeters) * 0.65f;
                for (int p = 0; p < other.Points.Length - 1; p++)
                {
                    if (PointToSegmentDistanceXZ(endpoint, other.Points[p], other.Points[p + 1]) <= connectThreshold)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Resamples a road polyline into longitudinally subdivided stations with smooth mitered
    /// lateral right vectors and cumulative world-metre distances.
    /// </summary>
    public static List<PolylineStation> SamplePolylineStations(Vec3[] points)
    {
        var rawPoints = new List<Vec3>();
        if (points == null || points.Length < 2)
        {
            return new List<PolylineStation>();
        }

        // First compute total length so we can place denser stations near endpoints.
        float totalLen = 0.0f;
        for (int i = 0; i < points.Length - 1; i++)
        {
            totalLen += DistanceXZ(points[i], points[i + 1]);
        }

        if (totalLen <= 1e-4f)
        {
            return new List<PolylineStation>();
        }

        rawPoints.Add(points[0]);
        float walked = 0.0f;
        for (int i = 0; i < points.Length - 1; i++)
        {
            Vec3 a = points[i];
            Vec3 b = points[i + 1];
            float segLen = DistanceXZ(a, b);
            if (segLen <= 1e-4f)
            {
                continue;
            }

            float localWalk = 0.0f;
            while (localWalk < segLen)
            {
                float distFromStart = walked + localWalk;
                float distFromEnd = totalLen - distFromStart;
                bool nearEnd = distFromStart < EndpointDetailZoneMeters || distFromEnd < EndpointDetailZoneMeters;
                float step = nearEnd ? EndpointDetailStepMeters : LongitudinalStepMeters;
                float nextLocal = MathF.Min(segLen, localWalk + step);
                if (segLen - nextLocal < 0.25f)
                {
                    nextLocal = segLen;
                }

                float t = nextLocal / segLen;
                rawPoints.Add(new Vec3(a.X + (b.X - a.X) * t, 0.0f, a.Z + (b.Z - a.Z) * t));
                localWalk = nextLocal;
            }

            walked += segLen;
        }

        var stations = new List<PolylineStation>(rawPoints.Count);
        float cumulative = 0.0f;
        for (int i = 0; i < rawPoints.Count; i++)
        {
            if (i > 0)
            {
                cumulative += DistanceXZ(rawPoints[i - 1], rawPoints[i]);
            }

            Vec3 tangent = ComputeMiteredTangent(rawPoints, i);
            // Right vector perpendicular to forward tangent on XZ plane
            var right = new Vec3(-tangent.Z, 0.0f, tangent.X);
            stations.Add(new PolylineStation(rawPoints[i], right, cumulative));
        }

        return stations;
    }

    /// <summary>
    /// Creates a ShaderMaterial configured for rural_road_lane.gdshader with 2K Poly Haven
    /// weathered asphalt and damp forest floor PBR maps plus seamless multi-scale noise masks.
    /// </summary>
    public static ShaderMaterial CreateRuralRoadShaderMaterial(float tarmacEdgeUv = 0.39f)
    {
        var mat = new ShaderMaterial();
        if (ResourceLoader.Exists(RuralRoadShaderPath))
        {
            mat.Shader = ResourceLoader.Load<Shader>(RuralRoadShaderPath);
        }

        SetTex(mat, "asphalt_albedo", EnvironmentVisualAssets.RoadDiffPath);
        SetTex(mat, "asphalt_normal", EnvironmentVisualAssets.RoadNormalPath);
        SetTex(mat, "asphalt_roughness", EnvironmentVisualAssets.RoadRoughPath);
        SetTex(mat, "mud_albedo", EnvironmentVisualAssets.SoilDiffPath);
        SetTex(mat, "mud_normal", EnvironmentVisualAssets.SoilNormalPath);
        SetTex(mat, "mud_roughness", EnvironmentVisualAssets.SoilRoughPath);

        mat.SetShaderParameter("verge_noise_macro", GetOrCreateMacroNoise());
        mat.SetShaderParameter("verge_noise_detail", GetOrCreateDetailNoise());
        mat.SetShaderParameter("tarmac_edge_uv", tarmacEdgeUv);
        mat.SetShaderParameter("verge_noise_macro_scale", 3.0f);
        mat.SetShaderParameter("verge_noise_detail_scale", 0.6f);
        mat.SetShaderParameter("endpoint_fade_meters", 1.8f);
        mat.SetShaderParameter("rut_roughness", 0.45f);
        mat.SetShaderParameter("normal_depth", 1.1f);
        return mat;
    }

    /// <summary>
    /// Builds a crowned, subdivided SurfaceTool ArrayMesh for a continuous road polyline with
    /// UV1 (cross-road, world-metres), UV2 (distance to nearest open endpoint, normalized progress),
    /// generated normals and tangents, and the rural_road_lane ShaderMaterial.
    /// </summary>
    public static ArrayMesh BuildRoadRibbonMesh(
        RoadPolylineDto road,
        IReadOnlyList<RoadPolylineDto> allRoads,
        MapBounds bounds,
        float verticalBiasMeters = 0.0f)
    {
        List<PolylineStation> stations = SamplePolylineStations(road.Points);
        if (stations.Count < 2)
        {
            return new ArrayMesh();
        }

        CrossSectionPoint[] profile = ComputeCrossSectionProfile(road.WidthMeters);
        float totalLen = MathF.Max(0.01f, stations[stations.Count - 1].DistanceAlongMeters);
        bool startOpen = IsEndpointOpen(road.Points[0], road, allRoads, bounds);
        bool endOpen = IsEndpointOpen(road.Points[road.Points.Length - 1], road, allRoads, bounds);

        int rows = stations.Count;
        int cols = profile.Length;

        var verts = new Vector3[rows, cols];
        var uv1s = new Vector2[rows, cols];
        var uv2s = new Vector2[rows, cols];

        for (int r = 0; r < rows; r++)
        {
            PolylineStation stn = stations[r];
            float distStart = stn.DistanceAlongMeters;
            float distEnd = totalLen - distStart;

            float openEndDist = ClosedEndpointDistanceSentinel;
            if (startOpen) openEndDist = MathF.Min(openEndDist, distStart);
            if (endOpen) openEndDist = MathF.Min(openEndDist, distEnd);

            float normProgress = distStart / totalLen;

            for (int c = 0; c < cols; c++)
            {
                CrossSectionPoint cp = profile[c];
                float wx = stn.Position.X + stn.RightDir.X * cp.LateralOffsetMeters;
                float wz = stn.Position.Z + stn.RightDir.Z * cp.LateralOffsetMeters;
                float wy = cp.HeightMeters + verticalBiasMeters;

                verts[r, c] = new Vector3(wx, wy, wz);
                uv1s[r, c] = new Vector2(cp.UvX, distStart);
                uv2s[r, c] = new Vector2(openEndDist, normProgress);
            }
        }

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetSmoothGroup(1u);

        for (int r = 0; r < rows - 1; r++)
        {
            for (int c = 0; c < cols - 1; c++)
            {
                // Upward-facing (+Y) clockwise winding when viewed from above
                Vector3 a = verts[r, c];
                Vector3 b = verts[r, c + 1];
                Vector3 d = verts[r + 1, c];
                Vector3 e = verts[r + 1, c + 1];

                // Ensure normal points +Y regardless of polyline direction
                Vector3 triNormal = (e - a).Cross(b - a);
                if (triNormal.Y >= 0.0f)
                {
                    EmitVertex(st, a, uv1s[r, c], uv2s[r, c]);
                    EmitVertex(st, e, uv1s[r + 1, c + 1], uv2s[r + 1, c + 1]);
                    EmitVertex(st, b, uv1s[r, c + 1], uv2s[r, c + 1]);

                    EmitVertex(st, a, uv1s[r, c], uv2s[r, c]);
                    EmitVertex(st, d, uv1s[r + 1, c], uv2s[r + 1, c]);
                    EmitVertex(st, e, uv1s[r + 1, c + 1], uv2s[r + 1, c + 1]);
                }
                else
                {
                    EmitVertex(st, a, uv1s[r, c], uv2s[r, c]);
                    EmitVertex(st, b, uv1s[r, c + 1], uv2s[r, c + 1]);
                    EmitVertex(st, e, uv1s[r + 1, c + 1], uv2s[r + 1, c + 1]);

                    EmitVertex(st, a, uv1s[r, c], uv2s[r, c]);
                    EmitVertex(st, e, uv1s[r + 1, c + 1], uv2s[r + 1, c + 1]);
                    EmitVertex(st, d, uv1s[r + 1, c], uv2s[r + 1, c]);
                }
            }
        }

        st.GenerateNormals();
        st.GenerateTangents();
        ArrayMesh mesh = st.Commit();
        if (mesh.GetSurfaceCount() > 0)
        {
            mesh.SurfaceSetMaterial(0, CreateRuralRoadShaderMaterial(ComputeTarmacHalfUvWidth(road.WidthMeters)));
        }

        return mesh;
    }

    private static void EmitVertex(SurfaceTool st, Vector3 pos, Vector2 uv1, Vector2 uv2)
    {
        st.SetUV(uv1);
        st.SetUV2(uv2);
        st.AddVertex(pos);
    }

    private static Vec3 ComputeMiteredTangent(List<Vec3> pts, int idx)
    {
        Vec3 dirA = idx > 0 ? NormalizeXZ(pts[idx].X - pts[idx - 1].X, pts[idx].Z - pts[idx - 1].Z) : new Vec3(0.0f, 0.0f, 0.0f);
        Vec3 dirB = idx < pts.Count - 1 ? NormalizeXZ(pts[idx + 1].X - pts[idx].X, pts[idx + 1].Z - pts[idx].Z) : new Vec3(0.0f, 0.0f, 0.0f);
        if (idx == 0) return dirB;
        if (idx == pts.Count - 1) return dirA;
        Vec3 sum = NormalizeXZ(dirA.X + dirB.X, dirA.Z + dirB.Z);
        return (sum.X * sum.X + sum.Z * sum.Z) > 1e-4f ? sum : dirB;
    }

    private static Vec3 NormalizeXZ(float x, float z)
    {
        float len = MathF.Sqrt(x * x + z * z);
        return len > 1e-5f ? new Vec3(x / len, 0.0f, z / len) : new Vec3(0.0f, 0.0f, 1.0f);
    }

    private static float DistanceXZ(Vec3 a, Vec3 b)
    {
        float dx = b.X - a.X;
        float dz = b.Z - a.Z;
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    private static float PointToSegmentDistanceXZ(Vec3 p, Vec3 a, Vec3 b)
    {
        float abx = b.X - a.X;
        float abz = b.Z - a.Z;
        float lenSq = abx * abx + abz * abz;
        if (lenSq <= 1e-6f) return DistanceXZ(p, a);
        float t = Math.Clamp(((p.X - a.X) * abx + (p.Z - a.Z) * abz) / lenSq, 0.0f, 1.0f);
        float dx = p.X - (a.X + abx * t);
        float dz = p.Z - (a.Z + abz * t);
        return MathF.Sqrt(dx * dx + dz * dz);
    }

    private static void SetTex(ShaderMaterial mat, string param, string path)
    {
        if (ResourceLoader.Exists(path))
        {
            mat.SetShaderParameter(param, ResourceLoader.Load<Texture2D>(path));
        }
    }

    private static NoiseTexture2D GetOrCreateMacroNoise()
    {
        if (_cachedMacroNoise != null && GodotObject.IsInstanceValid(_cachedMacroNoise))
        {
            return _cachedMacroNoise;
        }

        _cachedMacroNoise = new NoiseTexture2D
        {
            Width = 256,
            Height = 256,
            Seamless = true,
            Noise = new FastNoiseLite
            {
                Seed = 4099,
                NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin,
                Frequency = 0.018f,
                FractalOctaves = 3,
            },
        };
        return _cachedMacroNoise;
    }

    private static NoiseTexture2D GetOrCreateDetailNoise()
    {
        if (_cachedDetailNoise != null && GodotObject.IsInstanceValid(_cachedDetailNoise))
        {
            return _cachedDetailNoise;
        }

        _cachedDetailNoise = new NoiseTexture2D
        {
            Width = 256,
            Height = 256,
            Seamless = true,
            Noise = new FastNoiseLite
            {
                Seed = 5113,
                NoiseType = FastNoiseLite.NoiseTypeEnum.Perlin,
                Frequency = 0.036f,
                FractalOctaves = 3,
            },
        };
        return _cachedDetailNoise;
    }
}
