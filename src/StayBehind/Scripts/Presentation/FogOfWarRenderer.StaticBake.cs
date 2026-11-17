using Godot;
using StayBehind.Core;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public readonly struct HeightMapSliceInput
{
    public int MapWidth { get; }
    public int MapDepth { get; }
    public float[] MapData { get; }
    public Vec3 WorldOrigin { get; }
    public Vec3 WorldScale { get; }
    public int RotationDegrees { get; }

    public HeightMapSliceInput(
        int mapWidth,
        int mapDepth,
        float[] mapData,
        Vec3 worldOrigin,
        Vec3 worldScale,
        int rotationDegrees = 0)
    {
        MapWidth = mapWidth;
        MapDepth = mapDepth;
        MapData = mapData;
        WorldOrigin = worldOrigin;
        WorldScale = worldScale;
        RotationDegrees = rotationDegrees;
    }

    internal Transform3D ToWorldTransform()
    {
        float rad = Mathf.DegToRad(RotationDegrees);
        Basis rotBasis = Basis.FromEuler(new Vector3(0.0f, rad, 0.0f));
        Basis scaled = rotBasis.Scaled(new Vector3(WorldScale.X, WorldScale.Y, WorldScale.Z));
        return new Transform3D(scaled, new Vector3(WorldOrigin.X, WorldOrigin.Y, WorldOrigin.Z));
    }
}

public readonly struct FogGridLayout
{
    public MapBounds Bounds { get; }
    public float BoundsMinX { get; }
    public float BoundsMinZ { get; }
    public float BoundsSizeX { get; }
    public float BoundsSizeZ { get; }
    public int CellsX { get; }
    public int CellsZ { get; }
    public int TotalCells => CellsX * CellsZ;
    public float CellWidth => BoundsSizeX / CellsX;
    public float CellDepth => BoundsSizeZ / CellsZ;

    private FogGridLayout(
        MapBounds bounds,
        float minX,
        float minZ,
        float sizeX,
        float sizeZ,
        int cellsX,
        int cellsZ)
    {
        Bounds = bounds;
        BoundsMinX = minX;
        BoundsMinZ = minZ;
        BoundsSizeX = sizeX;
        BoundsSizeZ = sizeZ;
        CellsX = cellsX;
        CellsZ = cellsZ;
    }

    public static FogGridLayout CreateDefault()
    {
        return FromMapBounds(
            new MapBounds(
                FogOfWarRenderer.MapMinX,
                FogOfWarRenderer.MapMinX + FogOfWarRenderer.MapSizeX,
                FogOfWarRenderer.MapMinZ,
                FogOfWarRenderer.MapMinZ + FogOfWarRenderer.MapSizeZ),
            FogOfWarRenderer.DefaultCellSizeMeters);
    }

    public static FogGridLayout FromMapBounds(MapBounds bounds, float cellSizeMeters)
    {
        float minX = MathF.Min(bounds.MinX, bounds.MaxX);
        float maxX = MathF.Max(bounds.MinX, bounds.MaxX);
        float minZ = MathF.Min(bounds.MinZ, bounds.MaxZ);
        float maxZ = MathF.Max(bounds.MinZ, bounds.MaxZ);
        float safeCellSize = MathF.Max(0.1f, cellSizeMeters);
        float sizeX = MathF.Max(safeCellSize, maxX - minX);
        float sizeZ = MathF.Max(safeCellSize, maxZ - minZ);
        int cellsX = Math.Max(1, (int)MathF.Round(sizeX / safeCellSize));
        int cellsZ = Math.Max(1, (int)MathF.Round(sizeZ / safeCellSize));

        return new FogGridLayout(
            new MapBounds(minX, minX + sizeX, minZ, minZ + sizeZ),
            minX,
            minZ,
            sizeX,
            sizeZ,
            cellsX,
            cellsZ);
    }

    public Vec2 GetShaderMapMin() => new(BoundsMinX, BoundsMinZ);

    public Vec2 GetShaderMapSize() => new(BoundsSizeX, BoundsSizeZ);

    public int WorldXToGrid(float worldX)
    {
        float u = Math.Clamp((worldX - BoundsMinX) / BoundsSizeX, 0.0f, 0.9999f);
        return Math.Clamp((int)(u * CellsX), 0, CellsX - 1);
    }

    public int WorldZToGrid(float worldZ)
    {
        float v = Math.Clamp((worldZ - BoundsMinZ) / BoundsSizeZ, 0.0f, 0.9999f);
        return Math.Clamp((int)(v * CellsZ), 0, CellsZ - 1);
    }

    public int WorldToGridIndex(float worldX, float worldZ)
    {
        return WorldZToGrid(worldZ) * CellsX + WorldXToGrid(worldX);
    }
}

public partial class FogOfWarRenderer
{
    public void InvalidateStaticObstacles()
    {
        Array.Fill(_obstacleMinY, EmptyMinY);
        Array.Fill(_obstacleMaxY, EmptyMaxY);
        Array.Fill(_coverMaxY, EmptyMaxY);
        _staticOcclusionBaked = false;
        _hasLastSample = false;
        _visibilityDirty = true;
    }

    private static float ComputeRadialFalloff(float dist, float maxRange)
    {
        float inner = MathF.Max(0.0f, maxRange - EdgeFeatherMeters);
        if (dist <= inner)
        {
            return 1.0f;
        }

        if (dist >= maxRange)
        {
            return 0.0f;
        }

        float t = (dist - inner) / MathF.Max(0.001f, maxRange - inner);
        return 1.0f - (t * t * (3.0f - 2.0f * t));
    }

    private void RecordSignature(SimulationSnapshotDto snapshot, bool droneAirborne)
    {
        _hasLastSample = true;
        _lastEffectiveSightRange = snapshot.EffectiveSightRange;
        _lastDroneAirborne = droneAirborne;
        _lastDronePos = droneAirborne
            ? new Vector3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z)
            : Vector3.Zero;
        _lastDroneReconRadius = droneAirborne ? snapshot.Drone.ReconRadius : 0.0f;

        _lastObservers.Clear();
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp > 0)
            {
                _lastObservers.Add(new ObserverSignature(s.Id, s.Position.X, s.Position.Z, s.Stance));
            }
        }
    }
    private void BakeTerrainHeightsFromPhysics(
        PhysicsDirectSpaceState3D spaceState,
        PhysicsRayQueryParameters3D rayQuery,
        uint terrainLayer,
        bool[] terrainOverrideMask)
    {
        int cellsX = _gridLayout.CellsX;
        int cellsZ = _gridLayout.CellsZ;
        int totalCells = _gridLayout.TotalCells;
        float cellWidth = _gridLayout.CellWidth;
        float cellDepth = _gridLayout.CellDepth;
        float minX = _gridLayout.BoundsMinX;
        float minZ = _gridLayout.BoundsMinZ;

        rayQuery.CollisionMask = terrainLayer;
        rayQuery.HitFromInside = false;

        if (!_terrainHeightsReady)
        {
            for (int gz = 0; gz < cellsZ; gz++)
            {
                float worldZ = minZ + (gz + 0.5f) * cellDepth;
                int rowOffset = gz * cellsX;
                for (int gx = 0; gx < cellsX; gx++)
                {
                    float worldX = minX + (gx + 0.5f) * cellWidth;
                    rayQuery.From = new Vector3(worldX, 20.0f, worldZ);
                    rayQuery.To = new Vector3(worldX, -20.0f, worldZ);
                    var hit = spaceState.IntersectRay(rayQuery);
                    _terrainHeights[rowOffset + gx] =
                        hit.Count > 0 && hit.TryGetValue("position", out var posVar)
                            ? posVar.AsVector3().Y
                            : 0.0f;
                }
            }

            _terrainHeightsReady = true;
            return;
        }

        for (int idx = 0; idx < totalCells; idx++)
        {
            if (!terrainOverrideMask[idx])
            {
                continue;
            }

            int gx = idx % cellsX;
            int gz = idx / cellsX;
            float worldX = minX + (gx + 0.5f) * cellWidth;
            float worldZ = minZ + (gz + 0.5f) * cellDepth;
            rayQuery.From = new Vector3(worldX, 20.0f, worldZ);
            rayQuery.To = new Vector3(worldX, -20.0f, worldZ);
            var hit = spaceState.IntersectRay(rayQuery);
            if (hit.Count > 0 && hit.TryGetValue("position", out var posVar))
            {
                _terrainHeights[idx] = posVar.AsVector3().Y;
            }
        }
    }

    private int BakeObstacleAndCoverCells(
        PhysicsDirectSpaceState3D spaceState,
        PhysicsRayQueryParameters3D rayQuery,
        uint obstacleLayer,
        uint coverLayer,
        bool[] obstacleCoverMask)
    {
        int cellsX = _gridLayout.CellsX;
        int totalCells = _gridLayout.TotalCells;
        float cellWidth = _gridLayout.CellWidth;
        float cellDepth = _gridLayout.CellDepth;
        float minX = _gridLayout.BoundsMinX;
        float minZ = _gridLayout.BoundsMinZ;
        int resolvedHits = 0;

        for (int idx = 0; idx < totalCells; idx++)
        {
            if (!obstacleCoverMask[idx])
            {
                continue;
            }

            int gx = idx % cellsX;
            int gz = idx / cellsX;
            float worldX = minX + (gx + 0.5f) * cellWidth;
            float worldZ = minZ + (gz + 0.5f) * cellDepth;
            float terrainY = _terrainHeights[idx];

            rayQuery.CollisionMask = obstacleLayer;
            rayQuery.HitFromInside = false;
            rayQuery.From = new Vector3(worldX, 16.0f, worldZ);
            rayQuery.To = new Vector3(worldX, terrainY - 0.5f, worldZ);
            var obsTopHit = spaceState.IntersectRay(rayQuery);
            if (obsTopHit.Count > 0 && obsTopHit.TryGetValue("position", out var topVar))
            {
                float topY = topVar.AsVector3().Y;
                _obstacleMaxY[idx] = topY;
                resolvedHits++;

                rayQuery.HitFromInside = true;
                rayQuery.From = new Vector3(worldX, terrainY + 0.05f, worldZ);
                rayQuery.To = new Vector3(worldX, topY + 0.05f, worldZ);
                var obsBotHit = spaceState.IntersectRay(rayQuery);
                if (obsBotHit.Count > 0 && obsBotHit.TryGetValue("position", out var botVar))
                {
                    float botY = botVar.AsVector3().Y;
                    _obstacleMinY[idx] = botY <= terrainY + 0.10f ? terrainY : botY;
                }
                else
                {
                    _obstacleMinY[idx] = terrainY;
                }
            }

            rayQuery.CollisionMask = coverLayer;
            rayQuery.HitFromInside = false;
            rayQuery.From = new Vector3(worldX, 16.0f, worldZ);
            rayQuery.To = new Vector3(worldX, terrainY - 0.5f, worldZ);
            var covHit = spaceState.IntersectRay(rayQuery);
            if (covHit.Count > 0 && covHit.TryGetValue("position", out var covVar))
            {
                _coverMaxY[idx] = covVar.AsVector3().Y;
                resolvedHits++;
            }
        }

        return resolvedHits;
    }

    public static void BakeHeightMapsIntoGrid(
        float[] terrainHeights,
        FogGridLayout layout,
        IReadOnlyList<HeightMapSliceInput> heightMaps)
    {
        if (terrainHeights == null || heightMaps == null || heightMaps.Count == 0)
        {
            return;
        }

        for (int i = 0; i < heightMaps.Count; i++)
        {
            HeightMapSliceInput hm = heightMaps[i];
            Transform3D toWorld = hm.ToWorldTransform();
            SampleHeightMapCore(terrainHeights, in layout, hm.MapWidth, hm.MapDepth, hm.MapData, in toWorld);
        }
    }

    private void SampleHeightMapGrid(
        CollisionShape3D shapeNode,
        HeightMapShape3D heightMap)
    {
        Transform3D toWorld = shapeNode.GlobalTransform;
        SampleHeightMapCore(
            _terrainHeights,
            in _gridLayout,
            heightMap.MapWidth,
            heightMap.MapDepth,
            heightMap.MapData,
            in toWorld);
    }

    private static void SampleHeightMapCore(
        float[] terrainHeights,
        in FogGridLayout layout,
        int mapW,
        int mapD,
        float[] mapData,
        in Transform3D toWorld)
    {
        if (terrainHeights == null ||
            mapW < 2 ||
            mapD < 2 ||
            mapData == null ||
            mapData.Length < mapW * mapD ||
            terrainHeights.Length < layout.TotalCells)
        {
            return;
        }

        int cellsX = layout.CellsX;
        int cellsZ = layout.CellsZ;
        float cellWidth = layout.CellWidth;
        float cellDepth = layout.CellDepth;
        float minX = layout.BoundsMinX;
        float minZ = layout.BoundsMinZ;

        Transform3D toLocal = toWorld.AffineInverse();
        float halfW = (mapW - 1) * 0.5f;
        float halfD = (mapD - 1) * 0.5f;
        const float FootprintEpsilon = 1e-3f;

        for (int gz = 0; gz < cellsZ; gz++)
        {
            float worldZ = minZ + (gz + 0.5f) * cellDepth;
            int rowOffset = gz * cellsX;
            for (int gx = 0; gx < cellsX; gx++)
            {
                float worldX = minX + (gx + 0.5f) * cellWidth;
                Vector3 local = toLocal * new Vector3(worldX, 0.0f, worldZ);
                float rawFx = local.X + halfW;
                float rawFz = local.Z + halfD;
                if (rawFx < -FootprintEpsilon ||
                    rawFx > (mapW - 1) + FootprintEpsilon ||
                    rawFz < -FootprintEpsilon ||
                    rawFz > (mapD - 1) + FootprintEpsilon)
                {
                    continue;
                }

                float fx = Mathf.Clamp(rawFx, 0.0f, mapW - 1.0001f);
                float fz = Mathf.Clamp(rawFz, 0.0f, mapD - 1.0001f);

                int x0 = (int)fx;
                int z0 = (int)fz;
                int x1 = Math.Min(x0 + 1, mapW - 1);
                int z1 = Math.Min(z0 + 1, mapD - 1);
                float tx = fx - x0;
                float tz = fz - z0;

                float h00 = mapData[z0 * mapW + x0];
                float h10 = mapData[z0 * mapW + x1];
                float h01 = mapData[z1 * mapW + x0];
                float h11 = mapData[z1 * mapW + x1];
                float h0 = h00 + (h10 - h00) * tx;
                float h1 = h01 + (h11 - h01) * tx;
                float localY = h0 + (h1 - h0) * tz;

                terrainHeights[rowOffset + gx] = (toWorld * new Vector3(local.X, localY, local.Z)).Y;
            }
        }
    }

    private static void CollectStaticCollidersRecursive(
        Node node,
        List<(CollisionShape3D Node, HeightMapShape3D Shape)> heightMaps,
        bool[] terrainOverrideMask,
        bool[] obstacleCoverMask,
        ref int expectedObstacleOrCoverCells,
        in FogGridLayout layout)
    {
        if (node is CollisionShape3D cs && !cs.Disabled && cs.Shape != null && cs.GetParent() is CollisionObject3D body)
        {
            uint layer = body.CollisionLayer;
            if ((layer & SpatialSensorService.TerrainLayer) != 0 && cs.Shape is HeightMapShape3D hm)
            {
                heightMaps.Add((cs, hm));
            }
            else
            {
                bool isTerrain = (layer & SpatialSensorService.TerrainLayer) != 0;
                bool isObsOrCover = (layer & (SpatialSensorService.ObstacleLayer | SpatialSensorService.CoverLayer)) != 0;
                if ((isTerrain || isObsOrCover) && TryGetShapeWorldBoundsXZ(cs, out float minX, out float maxX, out float minZ, out float maxZ))
                {
                    if (isTerrain)
                    {
                        MarkCellsInRect(terrainOverrideMask, minX - 0.35f, maxX + 0.35f, minZ - 0.35f, maxZ + 0.35f, in layout);
                    }

                    if (isObsOrCover)
                    {
                        expectedObstacleOrCoverCells += MarkCellsInRect(
                            obstacleCoverMask,
                            minX - 0.35f,
                            maxX + 0.35f,
                            minZ - 0.35f,
                            maxZ + 0.35f,
                            in layout);
                    }
                }
            }
        }
        else if (node is GridMap gridMap &&
                 (gridMap.CollisionLayer & (SpatialSensorService.ObstacleLayer | SpatialSensorService.CoverLayer)) != 0)
        {
            Vector3 halfCell = gridMap.CellSize * 0.5f;
            float marginX = halfCell.X + 0.5f;
            float marginZ = halfCell.Z + 0.5f;
            foreach (Vector3I cell in gridMap.GetUsedCells())
            {
                Vector3 worldCenter = gridMap.ToGlobal(gridMap.MapToLocal(cell));
                expectedObstacleOrCoverCells += MarkCellsInRect(
                    obstacleCoverMask,
                    worldCenter.X - marginX,
                    worldCenter.X + marginX,
                    worldCenter.Z - marginZ,
                    worldCenter.Z + marginZ,
                    in layout);
            }
        }

        foreach (var child in node.GetChildren())
        {
            CollectStaticCollidersRecursive(
                child,
                heightMaps,
                terrainOverrideMask,
                obstacleCoverMask,
                ref expectedObstacleOrCoverCells,
                in layout);
        }
    }

    private static bool TryGetShapeWorldBoundsXZ(
        CollisionShape3D cs,
        out float minX,
        out float maxX,
        out float minZ,
        out float maxZ)
    {
        minX = float.MaxValue;
        maxX = float.MinValue;
        minZ = float.MaxValue;
        maxZ = float.MinValue;

        Transform3D xf = cs.GlobalTransform;
        if (cs.Shape is BoxShape3D box)
        {
            Vector3 half = box.Size * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 wp = xf * new Vector3(half.X * sx, half.Y * sy, half.Z * sz);
                        if (wp.X < minX) minX = wp.X;
                        if (wp.X > maxX) maxX = wp.X;
                        if (wp.Z < minZ) minZ = wp.Z;
                        if (wp.Z > maxZ) maxZ = wp.Z;
                    }
                }
            }

            return true;
        }

        if (cs.Shape is ConcavePolygonShape3D concave)
        {
            Vector3[] faces = concave.GetFaces();
            if (faces == null || faces.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < faces.Length; i++)
            {
                Vector3 wp = xf * faces[i];
                if (wp.X < minX) minX = wp.X;
                if (wp.X > maxX) maxX = wp.X;
                if (wp.Z < minZ) minZ = wp.Z;
                if (wp.Z > maxZ) maxZ = wp.Z;
            }

            return true;
        }

        if (cs.Shape is ConvexPolygonShape3D convex)
        {
            Vector3[] points = convex.Points;
            if (points == null || points.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < points.Length; i++)
            {
                Vector3 wp = xf * points[i];
                if (wp.X < minX) minX = wp.X;
                if (wp.X > maxX) maxX = wp.X;
                if (wp.Z < minZ) minZ = wp.Z;
                if (wp.Z > maxZ) maxZ = wp.Z;
            }

            return true;
        }

        Mesh debugMesh = cs.Shape.GetDebugMesh();
        if (debugMesh == null)
        {
            return false;
        }

        Aabb aabb = debugMesh.GetAabb();
        for (int i = 0; i < 8; i++)
        {
            Vector3 wp = xf * aabb.GetEndpoint(i);
            if (wp.X < minX) minX = wp.X;
            if (wp.X > maxX) maxX = wp.X;
            if (wp.Z < minZ) minZ = wp.Z;
            if (wp.Z > maxZ) maxZ = wp.Z;
        }

        return true;
    }

    private static int MarkCellsInRect(
        bool[] mask,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        in FogGridLayout layout)
    {
        int gx0 = layout.WorldXToGrid(minX);
        int gx1 = layout.WorldXToGrid(maxX);
        int gz0 = layout.WorldZToGrid(minZ);
        int gz1 = layout.WorldZToGrid(maxZ);
        int newlyMarked = 0;

        for (int gz = gz0; gz <= gz1; gz++)
        {
            int row = gz * layout.CellsX;
            for (int gx = gx0; gx <= gx1; gx++)
            {
                int idx = row + gx;
                if (!mask[idx])
                {
                    mask[idx] = true;
                    newlyMarked++;
                }
            }
        }

        return newlyMarked;
    }
}
