using System;
using System.Collections.Generic;
using StayBehind.Core;

namespace StayBehind.World;

public enum ParishPrimitiveKind
{
    Quad = 0,
    Prism = 1,
    ArrayExtrusion = 2,
    Cylinder = 3,
}

public enum ParishGeometryCategory
{
    Ground = 0,
    Road = 1,
    HouseBody = 2,
    HouseRoof = 3,
    Hedge = 4,
}

public sealed record ParishPrimitiveSpec(
    string Id,
    ParishGeometryCategory Category,
    ParishPrimitiveKind GeometryKind,
    Vec3 Center,
    float RotationYDegrees,
    float WidthMeters,
    float DepthMeters,
    float HeightMeters,
    MapBounds FootprintAabb,
    Vec3[] TriangleVertices = null)
{
    public Vec3[] TriangleVertices { get; init; } = TriangleVertices ?? Array.Empty<Vec3>();
}

public sealed record ParishGeometryPlan(
    MapBounds Bounds,
    ParishPrimitiveSpec GroundSpec,
    IReadOnlyList<ParishPrimitiveSpec> RoadSegments,
    IReadOnlyList<ParishPrimitiveSpec> HouseBodies,
    IReadOnlyList<ParishPrimitiveSpec> HouseRoofs,
    IReadOnlyList<ParishPrimitiveSpec> Hedges,
    IReadOnlyList<ParishPrimitiveSpec> AllPrimitives);

/// <summary>
/// Pure C# procedural geometry planner converting a <see cref="ParishBlueprintDto"/> into
/// managed Quad, Prism, ArrayExtrusion, and Cylinder primitive specs with road and POI clearance.
/// </summary>
public static class ParishGeometryBuilder
{
    private const float RoadElevationMeters = 0.02f;

    public static ParishGeometryPlan BuildGeometryPlan(ParishBlueprintDto blueprint)
    {
        if (blueprint.Bounds.MinX >= blueprint.Bounds.MaxX || blueprint.Bounds.MinZ >= blueprint.Bounds.MaxZ)
        {
            throw new RaidLayoutValidationException("ParishBlueprintDto must define valid Bounds before building geometry.");
        }

        float groundWidth = blueprint.Bounds.MaxX - blueprint.Bounds.MinX;
        float groundDepth = blueprint.Bounds.MaxZ - blueprint.Bounds.MinZ;
        var groundCenter = new Vec3(
            (blueprint.Bounds.MinX + blueprint.Bounds.MaxX) * 0.5f,
            0.0f,
            (blueprint.Bounds.MinZ + blueprint.Bounds.MaxZ) * 0.5f);

        var groundSpec = new ParishPrimitiveSpec(
            "parish-ground",
            ParishGeometryCategory.Ground,
            ParishPrimitiveKind.Quad,
            groundCenter,
            0.0f,
            groundWidth,
            groundDepth,
            0.0f,
            blueprint.Bounds);

        var roadSegments = BuildRoadSegments(blueprint.Roads);
        var poiBoxes = CollectPoiFootprints(blueprint);
        var houseBodies = new List<ParishPrimitiveSpec>();
        var houseRoofs = new List<ParishPrimitiveSpec>();
        var hedges = new List<ParishPrimitiveSpec>();

        if (blueprint.RoadsideShells != null)
        {
            for (int i = 0; i < blueprint.RoadsideShells.Length; i++)
            {
                RoadsideShellDto shell = blueprint.RoadsideShells[i];
                if (!IsShellClear(shell.FootprintAabb, blueprint.Bounds, poiBoxes, blueprint.Roads))
                {
                    continue;
                }

                if (shell.Kind == RoadsideShellKind.GardenHedge)
                {
                    hedges.Add(new ParishPrimitiveSpec(
                        shell.Id,
                        ParishGeometryCategory.Hedge,
                        ParishPrimitiveKind.ArrayExtrusion,
                        new Vec3(shell.Origin.X, shell.HeightMeters * 0.5f, shell.Origin.Z),
                        shell.RotationDegrees,
                        shell.WidthMeters,
                        shell.DepthMeters,
                        shell.HeightMeters,
                        shell.FootprintAabb,
                        BuildExtrudedSolidTriangles(shell.WidthMeters, shell.HeightMeters, shell.DepthMeters)));
                    continue;
                }

                float bodyHeight = MathF.Max(1.8f, shell.HeightMeters * 0.68f);
                float roofHeight = MathF.Max(0.8f, shell.HeightMeters - bodyHeight);

                houseBodies.Add(new ParishPrimitiveSpec(
                    $"{shell.Id}-body",
                    ParishGeometryCategory.HouseBody,
                    ParishPrimitiveKind.ArrayExtrusion,
                    new Vec3(shell.Origin.X, bodyHeight * 0.5f, shell.Origin.Z),
                    shell.RotationDegrees,
                    shell.WidthMeters,
                    shell.DepthMeters,
                    bodyHeight,
                    shell.FootprintAabb,
                    BuildExtrudedSolidTriangles(shell.WidthMeters, bodyHeight, shell.DepthMeters)));

                houseRoofs.Add(new ParishPrimitiveSpec(
                    $"{shell.Id}-roof",
                    ParishGeometryCategory.HouseRoof,
                    ParishPrimitiveKind.Prism,
                    new Vec3(shell.Origin.X, bodyHeight + roofHeight * 0.5f, shell.Origin.Z),
                    shell.RotationDegrees,
                    shell.WidthMeters + 0.3f,
                    shell.DepthMeters + 0.3f,
                    roofHeight,
                    shell.FootprintAabb));
            }
        }

        var all = new List<ParishPrimitiveSpec>(1 + roadSegments.Count + houseBodies.Count + houseRoofs.Count + hedges.Count)
        {
            groundSpec
        };
        all.AddRange(roadSegments);
        all.AddRange(houseBodies);
        all.AddRange(houseRoofs);
        all.AddRange(hedges);

        return new ParishGeometryPlan(blueprint.Bounds, groundSpec, roadSegments, houseBodies, houseRoofs, hedges, all);
    }

    private static List<ParishPrimitiveSpec> BuildRoadSegments(RoadPolylineDto[] roads)
    {
        var segments = new List<ParishPrimitiveSpec>();
        if (roads == null)
        {
            return segments;
        }

        for (int r = 0; r < roads.Length; r++)
        {
            RoadPolylineDto road = roads[r];
            if (road.Points == null || road.Points.Length < 2 || road.WidthMeters <= 0.0f)
            {
                continue;
            }

            float halfWidth = road.WidthMeters * 0.5f;
            for (int p = 0; p < road.Points.Length - 1; p++)
            {
                Vec3 a = road.Points[p];
                Vec3 b = road.Points[p + 1];
                float dx = b.X - a.X;
                float dz = b.Z - a.Z;
                float length = MathF.Sqrt(dx * dx + dz * dz);
                if (length <= 1e-4f)
                {
                    continue;
                }

                float yawDeg = MathF.Atan2(dx, dz) * (180.0f / MathF.PI);
                var center = new Vec3((a.X + b.X) * 0.5f, RoadElevationMeters, (a.Z + b.Z) * 0.5f);
                var bounds = new MapBounds(
                    MathF.Min(a.X, b.X) - halfWidth,
                    MathF.Max(a.X, b.X) + halfWidth,
                    MathF.Min(a.Z, b.Z) - halfWidth,
                    MathF.Max(a.Z, b.Z) + halfWidth);

                segments.Add(new ParishPrimitiveSpec(
                    $"{road.Id}-seg-{p}",
                    ParishGeometryCategory.Road,
                    ParishPrimitiveKind.Quad,
                    center,
                    yawDeg,
                    road.WidthMeters,
                    length,
                    0.0f,
                    bounds));
            }
        }

        return segments;
    }

    public static Vec3[] BuildExtrudedSolidTriangles(float widthMeters, float heightMeters, float depthMeters)
    {
        float hx = widthMeters * 0.5f;
        float hy = heightMeters * 0.5f;
        float hz = depthMeters * 0.5f;

        Vec3 p000 = new(-hx, -hy, -hz);
        Vec3 p100 = new(hx, -hy, -hz);
        Vec3 p101 = new(hx, -hy, hz);
        Vec3 p001 = new(-hx, -hy, hz);
        Vec3 p010 = new(-hx, hy, -hz);
        Vec3 p110 = new(hx, hy, -hz);
        Vec3 p111 = new(hx, hy, hz);
        Vec3 p011 = new(-hx, hy, hz);

        return
        [
            p010, p110, p111, p010, p111, p011, // Top (+Y)
            p000, p101, p100, p000, p001, p101, // Bottom (-Y)
            p000, p100, p110, p000, p110, p010, // North (-Z)
            p001, p111, p101, p001, p011, p111, // South (+Z)
            p000, p011, p001, p000, p010, p011, // West (-X)
            p100, p101, p111, p100, p111, p110, // East (+X)
        ];
    }

    private static List<MapBounds> CollectPoiFootprints(ParishBlueprintDto blueprint)
    {
        var boxes = new List<MapBounds> { blueprint.WoodlandOb.FootprintAabb, blueprint.RussianGarrison.FootprintAabb };
        if (blueprint.Pois != null)
        {
            for (int i = 0; i < blueprint.Pois.Length; i++)
            {
                boxes.Add(blueprint.Pois[i].FootprintAabb);
            }
        }

        return boxes;
    }

    private static bool IsShellClear(MapBounds box, MapBounds outerBounds, IReadOnlyList<MapBounds> poiBoxes, RoadPolylineDto[] roads)
    {
        if (box.MinX < outerBounds.MinX || box.MaxX > outerBounds.MaxX || box.MinZ < outerBounds.MinZ || box.MaxZ > outerBounds.MaxZ)
        {
            return false;
        }

        for (int i = 0; i < poiBoxes.Count; i++)
        {
            MapBounds p = poiBoxes[i];
            if (box.MinX < p.MaxX && box.MaxX > p.MinX && box.MinZ < p.MaxZ && box.MaxZ > p.MinZ)
            {
                return false;
            }
        }

        if (roads != null)
        {
            for (int i = 0; i < roads.Length; i++)
            {
                if (!ClearsRoad(box, roads[i]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool ClearsRoad(MapBounds box, RoadPolylineDto road)
    {
        if (road.Points == null || road.Points.Length < 2)
        {
            return true;
        }

        float halfW = road.WidthMeters * 0.5f;
        Span<Vec3> corners =
        [
            new Vec3(box.MinX, 0.0f, box.MinZ),
            new Vec3(box.MaxX, 0.0f, box.MinZ),
            new Vec3(box.MaxX, 0.0f, box.MaxZ),
            new Vec3(box.MinX, 0.0f, box.MaxZ),
            new Vec3((box.MinX + box.MaxX) * 0.5f, 0.0f, (box.MinZ + box.MaxZ) * 0.5f),
        ];

        for (int i = 0; i < road.Points.Length - 1; i++)
        {
            Vec3 a = road.Points[i];
            Vec3 b = road.Points[i + 1];
            if (SegmentIntersectsAabbXZ(a, b, box))
            {
                return false;
            }

            for (int c = 0; c < corners.Length; c++)
            {
                if (PointToSegmentDistanceXZ(corners[c], a, b) < halfW)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static float PointToSegmentDistanceXZ(Vec3 p, Vec3 a, Vec3 b)
    {
        float abx = b.X - a.X;
        float abz = b.Z - a.Z;
        float lenSq = abx * abx + abz * abz;
        if (lenSq <= 1e-6f)
        {
            float dx = p.X - a.X;
            float dz = p.Z - a.Z;
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        float t = Math.Clamp(((p.X - a.X) * abx + (p.Z - a.Z) * abz) / lenSq, 0.0f, 1.0f);
        float cx = a.X + abx * t;
        float cz = a.Z + abz * t;
        float rdx = p.X - cx;
        float rdz = p.Z - cz;
        return MathF.Sqrt(rdx * rdx + rdz * rdz);
    }

    private static bool SegmentIntersectsAabbXZ(Vec3 a, Vec3 b, MapBounds box)
    {
        float tMin = 0.0f;
        float tMax = 1.0f;
        float dx = b.X - a.X;
        float dz = b.Z - a.Z;

        bool Clip(float p, float q)
        {
            if (MathF.Abs(p) <= 1e-6f)
            {
                return q >= 0.0f;
            }

            float r = q / p;
            if (p < 0.0f)
            {
                if (r > tMax) return false;
                if (r > tMin) tMin = r;
                return true;
            }

            if (r < tMin) return false;
            if (r < tMax) tMax = r;
            return true;
        }

        return Clip(-dx, a.X - box.MinX)
            && Clip(dx, box.MaxX - a.X)
            && Clip(-dz, a.Z - box.MinZ)
            && Clip(dz, box.MaxZ - a.Z);
    }
}
