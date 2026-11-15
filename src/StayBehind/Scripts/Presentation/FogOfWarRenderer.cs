using Godot;
using StayBehind.Core;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class FogOfWarRenderer : Node
{
    public const int GridResolution = 120;
    public const float MapMinX = -30.0f;
    public const float MapMinZ = -30.0f;
    public const float MapSizeX = 60.0f;
    public const float MapSizeZ = 60.0f;

    private const int TotalCells = GridResolution * GridResolution;
    private const float EdgeFeatherMeters = 1.75f;
    private const float TargetEyeOffset = 0.55f;
    private const float ObserverMoveEpsilonSq = 0.04f;
    private const float RaymarchStepMeters = 0.35f;
    private const float EmptyMinY = 1_000_000.0f;
    private const float EmptyMaxY = -1_000_000.0f;

    [Export]
    public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    [Export]
    public ShaderMaterial FogMaterial { get; set; }

    private readonly float[] _visibilityGrid = new float[TotalCells];
    private readonly float[] _exploredGrid = new float[TotalCells];
    private readonly float[] _terrainHeights = new float[TotalCells];
    private readonly float[] _obstacleMinY = new float[TotalCells];
    private readonly float[] _obstacleMaxY = new float[TotalCells];
    private readonly float[] _coverMaxY = new float[TotalCells];
    private readonly byte[] _pixelBuffer = new byte[TotalCells * 4];

    private Image _fogImage;
    private ImageTexture _fogTexture;
    private NavigationRegion3D _navigationRegion;
    private bool _terrainHeightsReady;
    private bool _staticOcclusionBaked;
    private bool _overlaysBound;
    private bool _hasLastSample;
    private bool _visibilityDirty;
    private SimulationSnapshotDto _pendingSnapshot;

    private float _lastEffectiveSightRange = -1.0f;
    private bool _lastDroneAirborne;
    private Vector3 _lastDronePos;
    private float _lastDroneReconRadius;
    private readonly List<ObserverSignature> _lastObservers = new();

    private readonly struct ObserverSignature
    {
        public readonly string Id;
        public readonly float X;
        public readonly float Z;
        public readonly SoldierStance Stance;

        public ObserverSignature(string id, float x, float z, SoldierStance stance)
        {
            Id = id;
            X = x;
            Z = z;
            Stance = stance;
        }
    }

    public FogOfWarRenderer()
    {
        Array.Fill(_obstacleMinY, EmptyMinY);
        Array.Fill(_obstacleMaxY, EmptyMaxY);
        Array.Fill(_coverMaxY, EmptyMaxY);
        for (int i = 0; i < TotalCells; i++)
        {
            _pixelBuffer[i * 4 + 3] = 255;
        }
    }

    public override void _Ready()
    {
        EnsureResourcesInitialized();
        BindFogOverlays();
    }

    public override void _Process(double delta)
    {
        FlushPendingVisibility();
    }

    public float GetVisibilityAt(float worldX, float worldZ)
    {
        FlushPendingVisibility();
        return _visibilityGrid[WorldToGridIndex(worldX, worldZ)];
    }

    public float GetExploredAt(float worldX, float worldZ)
    {
        FlushPendingVisibility();
        return _exploredGrid[WorldToGridIndex(worldX, worldZ)];
    }

    public bool IsVisibleAt(float worldX, float worldZ) => GetVisibilityAt(worldX, worldZ) > 0.5f;

    public bool IsExploredAt(float worldX, float worldZ) => GetExploredAt(worldX, worldZ) > 0.5f;

    public void Apply(SimulationSnapshotDto snapshot, IReadOnlyDictionary<string, Node3D> patrolNodes)
    {
        if (snapshot == null)
        {
            return;
        }

        EnsureResourcesInitialized();
        BindFogOverlays();
        ApplyPatrolVisibility(snapshot, patrolNodes);

        _pendingSnapshot = snapshot;
        _visibilityDirty = true;
    }

    private void FlushPendingVisibility()
    {
        if (!_visibilityDirty && _staticOcclusionBaked)
        {
            return;
        }

        if (_pendingSnapshot == null)
        {
            return;
        }

        bool newlyBaked = EnsureStaticOcclusionBaked();
        if (newlyBaked)
        {
            _hasLastSample = false;
        }

        _visibilityDirty = false;
        UpdateFogTexture(_pendingSnapshot);
    }

    private void EnsureResourcesInitialized()
    {
        if (_fogImage == null)
        {
            _fogImage = Image.CreateEmpty(GridResolution, GridResolution, false, Image.Format.Rgba8);
            _fogImage.SetData(GridResolution, GridResolution, false, Image.Format.Rgba8, _pixelBuffer);
            _fogTexture = ImageTexture.CreateFromImage(_fogImage);
        }

        if (FogMaterial == null)
        {
            FogMaterial = ResourceLoader.Load<ShaderMaterial>("res://Shaders/mat_fog_of_war.tres");
        }

        if (FogMaterial != null)
        {
            FogMaterial.SetShaderParameter("fog_texture", _fogTexture);
            FogMaterial.SetShaderParameter("map_min", new Vector2(MapMinX, MapMinZ));
            FogMaterial.SetShaderParameter("map_size", new Vector2(MapSizeX, MapSizeZ));
        }

        if (_navigationRegion == null && NavigationRegionPath != null && !NavigationRegionPath.IsEmpty)
        {
            _navigationRegion = GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
        }
    }

    private void BindFogOverlays()
    {
        if (_overlaysBound || FogMaterial == null)
        {
            return;
        }

        if (_navigationRegion == null && NavigationRegionPath != null && !NavigationRegionPath.IsEmpty)
        {
            _navigationRegion = GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
        }

        if (_navigationRegion == null)
        {
            return;
        }

        ApplyOverlayRecursive(_navigationRegion, FogMaterial);
        _overlaysBound = true;
    }

    private static void ApplyOverlayRecursive(Node node, ShaderMaterial fogMaterial)
    {
        if (node is MeshInstance3D meshInstance)
        {
            meshInstance.MaterialOverlay = fogMaterial;
        }
        else if (node is GridMap gridMap && gridMap.MeshLibrary != null)
        {
            foreach (int itemId in gridMap.MeshLibrary.GetItemList())
            {
                var itemMesh = gridMap.MeshLibrary.GetItemMesh(itemId);
                if (itemMesh == null)
                {
                    continue;
                }

                int surfaceCount = itemMesh.GetSurfaceCount();
                for (int surf = 0; surf < surfaceCount; surf++)
                {
                    var surfMat = itemMesh.SurfaceGetMaterial(surf);
                    if (surfMat != null && surfMat.NextPass == null)
                    {
                        surfMat.NextPass = fogMaterial;
                    }
                }
            }
        }

        foreach (var child in node.GetChildren())
        {
            ApplyOverlayRecursive(child, fogMaterial);
        }
    }

    private PhysicsDirectSpaceState3D GetSpaceState()
    {
        var world3d = _navigationRegion?.GetWorld3D() ?? GetViewport()?.FindWorld3D();
        return world3d?.DirectSpaceState;
    }

    private bool EnsureStaticOcclusionBaked()
    {
        if (_staticOcclusionBaked || _navigationRegion == null)
        {
            return false;
        }

        var terrainOverrideMask = new bool[TotalCells];
        var obstacleCoverMask = new bool[TotalCells];
        CollisionShape3D heightMapNode = null;
        HeightMapShape3D heightMapShape = null;
        int expectedObstacleOrCoverCells = 0;

        CollectStaticCollidersRecursive(
            _navigationRegion,
            ref heightMapNode,
            ref heightMapShape,
            terrainOverrideMask,
            obstacleCoverMask,
            ref expectedObstacleOrCoverCells);

        float cellWidth = MapSizeX / GridResolution;
        float cellDepth = MapSizeZ / GridResolution;

        if (!_terrainHeightsReady && heightMapNode != null && heightMapShape != null)
        {
            SampleHeightMapGrid(heightMapNode, heightMapShape, cellWidth, cellDepth);
            _terrainHeightsReady = true;
        }

        var spaceState = GetSpaceState();
        if (spaceState == null)
        {
            return false;
        }

        var rayQuery = new PhysicsRayQueryParameters3D
        {
            CollideWithAreas = false,
            CollideWithBodies = true
        };

        if (!_terrainHeightsReady)
        {
            rayQuery.CollisionMask = SpatialSensorService.TerrainLayer;
            rayQuery.HitFromInside = false;
            for (int gz = 0; gz < GridResolution; gz++)
            {
                float worldZ = MapMinZ + (gz + 0.5f) * cellDepth;
                int rowOffset = gz * GridResolution;
                for (int gx = 0; gx < GridResolution; gx++)
                {
                    float worldX = MapMinX + (gx + 0.5f) * cellWidth;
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
        }
        else
        {
            rayQuery.CollisionMask = SpatialSensorService.TerrainLayer;
            rayQuery.HitFromInside = false;
            for (int idx = 0; idx < TotalCells; idx++)
            {
                if (!terrainOverrideMask[idx])
                {
                    continue;
                }

                int gx = idx % GridResolution;
                int gz = idx / GridResolution;
                float worldX = MapMinX + (gx + 0.5f) * cellWidth;
                float worldZ = MapMinZ + (gz + 0.5f) * cellDepth;
                rayQuery.From = new Vector3(worldX, 20.0f, worldZ);
                rayQuery.To = new Vector3(worldX, -20.0f, worldZ);
                var hit = spaceState.IntersectRay(rayQuery);
                if (hit.Count > 0 && hit.TryGetValue("position", out var posVar))
                {
                    _terrainHeights[idx] = posVar.AsVector3().Y;
                }
            }
        }

        int resolvedHits = 0;
        for (int idx = 0; idx < TotalCells; idx++)
        {
            if (!obstacleCoverMask[idx])
            {
                continue;
            }

            int gx = idx % GridResolution;
            int gz = idx / GridResolution;
            float worldX = MapMinX + (gx + 0.5f) * cellWidth;
            float worldZ = MapMinZ + (gz + 0.5f) * cellDepth;
            float terrainY = _terrainHeights[idx];

            rayQuery.CollisionMask = SpatialSensorService.ObstacleLayer;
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

            rayQuery.CollisionMask = SpatialSensorService.CoverLayer;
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

        if (expectedObstacleOrCoverCells > 0 && resolvedHits == 0)
        {
            // Physics server has not flushed static bodies yet; retry on the next frame.
            return false;
        }

        _staticOcclusionBaked = true;
        return true;
    }

    private void SampleHeightMapGrid(CollisionShape3D shapeNode, HeightMapShape3D heightMap, float cellWidth, float cellDepth)
    {
        int mapW = heightMap.MapWidth;
        int mapD = heightMap.MapDepth;
        float[] mapData = heightMap.MapData;
        if (mapW < 2 || mapD < 2 || mapData == null || mapData.Length < mapW * mapD)
        {
            return;
        }

        Transform3D toWorld = shapeNode.GlobalTransform;
        Transform3D toLocal = toWorld.AffineInverse();
        float halfW = (mapW - 1) * 0.5f;
        float halfD = (mapD - 1) * 0.5f;

        for (int gz = 0; gz < GridResolution; gz++)
        {
            float worldZ = MapMinZ + (gz + 0.5f) * cellDepth;
            int rowOffset = gz * GridResolution;
            for (int gx = 0; gx < GridResolution; gx++)
            {
                float worldX = MapMinX + (gx + 0.5f) * cellWidth;
                Vector3 local = toLocal * new Vector3(worldX, 0.0f, worldZ);
                float fx = Mathf.Clamp(local.X + halfW, 0.0f, mapW - 1.0001f);
                float fz = Mathf.Clamp(local.Z + halfD, 0.0f, mapD - 1.0001f);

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

                _terrainHeights[rowOffset + gx] = (toWorld * new Vector3(local.X, localY, local.Z)).Y;
            }
        }
    }

    private static void CollectStaticCollidersRecursive(
        Node node,
        ref CollisionShape3D heightMapNode,
        ref HeightMapShape3D heightMapShape,
        bool[] terrainOverrideMask,
        bool[] obstacleCoverMask,
        ref int expectedObstacleOrCoverCells)
    {
        if (node is CollisionShape3D cs && !cs.Disabled && cs.Shape != null && cs.GetParent() is CollisionObject3D body)
        {
            uint layer = body.CollisionLayer;
            if ((layer & SpatialSensorService.TerrainLayer) != 0 && cs.Shape is HeightMapShape3D hm)
            {
                heightMapNode = cs;
                heightMapShape = hm;
            }
            else
            {
                bool isTerrain = (layer & SpatialSensorService.TerrainLayer) != 0;
                bool isObsOrCover = (layer & (SpatialSensorService.ObstacleLayer | SpatialSensorService.CoverLayer)) != 0;
                if ((isTerrain || isObsOrCover) && TryGetShapeWorldBoundsXZ(cs, out float minX, out float maxX, out float minZ, out float maxZ))
                {
                    if (isTerrain)
                    {
                        MarkCellsInRect(terrainOverrideMask, minX - 0.35f, maxX + 0.35f, minZ - 0.35f, maxZ + 0.35f);
                    }

                    if (isObsOrCover)
                    {
                        expectedObstacleOrCoverCells += MarkCellsInRect(
                            obstacleCoverMask,
                            minX - 0.35f,
                            maxX + 0.35f,
                            minZ - 0.35f,
                            maxZ + 0.35f);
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
                    worldCenter.Z + marginZ);
            }
        }

        foreach (var child in node.GetChildren())
        {
            CollectStaticCollidersRecursive(
                child,
                ref heightMapNode,
                ref heightMapShape,
                terrainOverrideMask,
                obstacleCoverMask,
                ref expectedObstacleOrCoverCells);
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

    private static int MarkCellsInRect(bool[] mask, float minX, float maxX, float minZ, float maxZ)
    {
        int gx0 = WorldXToGrid(minX);
        int gx1 = WorldXToGrid(maxX);
        int gz0 = WorldZToGrid(minZ);
        int gz1 = WorldZToGrid(maxZ);
        int newlyMarked = 0;

        for (int gz = gz0; gz <= gz1; gz++)
        {
            int row = gz * GridResolution;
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

    private void UpdateFogTexture(SimulationSnapshotDto snapshot)
    {
        if (!NeedsVisibilityRecompute(snapshot))
        {
            return;
        }

        float cellWidth = MapSizeX / GridResolution;
        float cellDepth = MapSizeZ / GridResolution;
        float sightRange = Mathf.Max(0.5f, snapshot.EffectiveSightRange);
        float sightRangeSq = sightRange * sightRange;

        bool droneAirborne =
            snapshot.HasDrone &&
            snapshot.Drone.FlightMode != DroneFlightMode.Grounded &&
            snapshot.Drone.Battery > 0.0f &&
            snapshot.Drone.ReconRadius > 0.0f;

        Vector3 droneAirPos = droneAirborne
            ? new Vector3(snapshot.Drone.Position.X, SpatialSensorService.DroneAltitude, snapshot.Drone.Position.Z)
            : Vector3.Zero;
        float droneRadius = droneAirborne ? snapshot.Drone.ReconRadius : 0.0f;
        float droneRadiusSq = droneRadius * droneRadius;

        int soldierCount = snapshot.Soldiers.Length;
        Span<Vector3> soldierEyes = soldierCount <= 16
            ? stackalloc Vector3[soldierCount]
            : new Vector3[soldierCount];
        Span<bool> soldierCheckCover = soldierCount <= 16
            ? stackalloc bool[soldierCount]
            : new bool[soldierCount];
        Span<bool> soldierAlive = soldierCount <= 16
            ? stackalloc bool[soldierCount]
            : new bool[soldierCount];

        int minGx = GridResolution;
        int maxGx = -1;
        int minGz = GridResolution;
        int maxGz = -1;

        if (droneAirborne)
        {
            minGx = Math.Min(minGx, WorldXToGrid(droneAirPos.X - droneRadius));
            maxGx = Math.Max(maxGx, WorldXToGrid(droneAirPos.X + droneRadius));
            minGz = Math.Min(minGz, WorldZToGrid(droneAirPos.Z - droneRadius));
            maxGz = Math.Max(maxGz, WorldZToGrid(droneAirPos.Z + droneRadius));
        }

        for (int i = 0; i < soldierCount; i++)
        {
            var s = snapshot.Soldiers[i];
            soldierAlive[i] = s.Hp > 0;
            if (!soldierAlive[i])
            {
                continue;
            }

            float groundY = _terrainHeightsReady
                ? _terrainHeights[WorldToGridIndex(s.Position.X, s.Position.Z)]
                : 0.0f;
            bool checkCover = s.Stance != SoldierStance.Standing;
            float eyeH = SpatialSensorService.GetSightlineEyeHeight(s.Stance);
            soldierEyes[i] = new Vector3(s.Position.X, groundY + eyeH, s.Position.Z);
            soldierCheckCover[i] = checkCover;

            minGx = Math.Min(minGx, WorldXToGrid(s.Position.X - sightRange));
            maxGx = Math.Max(maxGx, WorldXToGrid(s.Position.X + sightRange));
            minGz = Math.Min(minGz, WorldZToGrid(s.Position.Z - sightRange));
            maxGz = Math.Max(maxGz, WorldZToGrid(s.Position.Z + sightRange));
        }

        Array.Clear(_visibilityGrid, 0, TotalCells);

        if (minGx <= maxGx && minGz <= maxGz)
        {
            for (int gz = minGz; gz <= maxGz; gz++)
            {
                float worldZ = MapMinZ + (gz + 0.5f) * cellDepth;
                int rowOffset = gz * GridResolution;

                for (int gx = minGx; gx <= maxGx; gx++)
                {
                    int idx = rowOffset + gx;
                    float worldX = MapMinX + (gx + 0.5f) * cellWidth;
                    float cellY = _terrainHeightsReady
                        ? _terrainHeights[idx] + TargetEyeOffset
                        : TargetEyeOffset;
                    var targetPos = new Vector3(worldX, cellY, worldZ);

                    float bestVis = 0.0f;

                    if (droneAirborne)
                    {
                        float dx = worldX - droneAirPos.X;
                        float dz = worldZ - droneAirPos.Z;
                        float distSq = dx * dx + dz * dz;
                        if (distSq <= droneRadiusSq)
                        {
                            float dist = MathF.Sqrt(distSq);
                            if (HasGridLos(droneAirPos, targetPos, idx, checkCover: false))
                            {
                                bestVis = ComputeRadialFalloff(dist, droneRadius);
                            }
                        }
                    }

                    if (bestVis < 0.999f)
                    {
                        for (int i = 0; i < soldierCount; i++)
                        {
                            if (!soldierAlive[i])
                            {
                                continue;
                            }

                            var eye = soldierEyes[i];
                            float dx = worldX - eye.X;
                            float dz = worldZ - eye.Z;
                            float distSq = dx * dx + dz * dz;
                            if (distSq > sightRangeSq)
                            {
                                continue;
                            }

                            float dist = MathF.Sqrt(distSq);
                            float candidate = ComputeRadialFalloff(dist, sightRange);
                            if (candidate <= bestVis)
                            {
                                continue;
                            }

                            if (HasGridLos(eye, targetPos, idx, soldierCheckCover[i]))
                            {
                                bestVis = candidate;
                                if (bestVis >= 0.999f)
                                {
                                    break;
                                }
                            }
                        }
                    }

                    _visibilityGrid[idx] = bestVis;
                    if (bestVis > _exploredGrid[idx])
                    {
                        _exploredGrid[idx] = bestVis;
                    }
                }
            }
        }

        for (int idx = 0; idx < TotalCells; idx++)
        {
            int byteOffset = idx * 4;
            _pixelBuffer[byteOffset + 0] = (byte)(_visibilityGrid[idx] * 255.0f + 0.5f);
            _pixelBuffer[byteOffset + 1] = (byte)(_exploredGrid[idx] * 255.0f + 0.5f);
        }

        _fogImage.SetData(GridResolution, GridResolution, false, Image.Format.Rgba8, _pixelBuffer);
        _fogTexture.Update(_fogImage);
        RecordSignature(snapshot, droneAirborne);
    }

    private bool HasGridLos(Vector3 from, Vector3 to, int targetIdx, bool checkCover)
    {
        float dx = to.X - from.X;
        float dz = to.Z - from.Z;
        float distSq = dx * dx + dz * dz;
        if (distSq < 0.09f)
        {
            return true;
        }

        int startIdx = WorldToGridIndex(from.X, from.Z);
        if (targetIdx != startIdx && to.Y >= _obstacleMinY[targetIdx] && to.Y <= _obstacleMaxY[targetIdx])
        {
            return false;
        }

        float dist = MathF.Sqrt(distSq);
        int steps = Math.Max(2, (int)MathF.Ceiling(dist / RaymarchStepMeters));
        float invSteps = 1.0f / steps;
        float dy = to.Y - from.Y;

        for (int s = 1; s < steps; s++)
        {
            float t = s * invSteps;
            float px = from.X + dx * t;
            float pz = from.Z + dz * t;
            int cIdx = WorldToGridIndex(px, pz);
            if (cIdx == startIdx)
            {
                continue;
            }

            float py = from.Y + dy * t;
            if (py < _terrainHeights[cIdx] - 0.04f)
            {
                return false;
            }

            if (py >= _obstacleMinY[cIdx] && py <= _obstacleMaxY[cIdx])
            {
                return false;
            }

            if (checkCover && py <= _coverMaxY[cIdx])
            {
                return false;
            }
        }

        return true;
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

    private bool NeedsVisibilityRecompute(SimulationSnapshotDto snapshot)
    {
        if (!_hasLastSample)
        {
            return true;
        }

        if (!Mathf.IsEqualApprox(_lastEffectiveSightRange, snapshot.EffectiveSightRange))
        {
            return true;
        }

        bool droneAirborne =
            snapshot.HasDrone &&
            snapshot.Drone.FlightMode != DroneFlightMode.Grounded &&
            snapshot.Drone.Battery > 0.0f &&
            snapshot.Drone.ReconRadius > 0.0f;

        if (droneAirborne != _lastDroneAirborne)
        {
            return true;
        }

        if (droneAirborne)
        {
            var dp = new Vector3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z);
            if (dp.DistanceSquaredTo(_lastDronePos) > ObserverMoveEpsilonSq ||
                !Mathf.IsEqualApprox(_lastDroneReconRadius, snapshot.Drone.ReconRadius))
            {
                return true;
            }
        }

        int aliveCount = 0;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            if (snapshot.Soldiers[i].Hp > 0)
            {
                aliveCount++;
            }
        }

        if (aliveCount != _lastObservers.Count)
        {
            return true;
        }

        int idx = 0;
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp <= 0)
            {
                continue;
            }

            var prev = _lastObservers[idx++];
            if (prev.Id != s.Id || prev.Stance != s.Stance)
            {
                return true;
            }

            float dx = s.Position.X - prev.X;
            float dz = s.Position.Z - prev.Z;
            if (dx * dx + dz * dz > ObserverMoveEpsilonSq)
            {
                return true;
            }
        }

        return false;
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

    private static int WorldXToGrid(float worldX)
    {
        float u = Math.Clamp((worldX - MapMinX) / MapSizeX, 0.0f, 0.9999f);
        return Math.Clamp((int)(u * GridResolution), 0, GridResolution - 1);
    }

    private static int WorldZToGrid(float worldZ)
    {
        float v = Math.Clamp((worldZ - MapMinZ) / MapSizeZ, 0.0f, 0.9999f);
        return Math.Clamp((int)(v * GridResolution), 0, GridResolution - 1);
    }

    private static int WorldToGridIndex(float worldX, float worldZ)
    {
        return WorldZToGrid(worldZ) * GridResolution + WorldXToGrid(worldX);
    }

    private static void ApplyPatrolVisibility(SimulationSnapshotDto snapshot, IReadOnlyDictionary<string, Node3D> patrolNodes)
    {
        if (patrolNodes == null)
        {
            return;
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var member = snapshot.Patrol[i];
            if (!patrolNodes.TryGetValue(member.Id, out var node) || node == null)
            {
                continue;
            }

            bool isEscaped = member.Posture == PatrolPostureKind.EscapedOffMap;
            bool visible = !isEscaped && member.IsSpotted;
            node.Visible = visible;
            if (node.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D shape)
            {
                shape.Disabled = isEscaped || !member.IsSpotted || member.Hp <= 0;
            }
            if (node.GetNodeOrNull<CollisionShape3D>("PresenceArea/PresenceShape") is CollisionShape3D presenceShape)
            {
                presenceShape.Disabled = isEscaped || member.Hp <= 0;
            }
        }
    }
}
