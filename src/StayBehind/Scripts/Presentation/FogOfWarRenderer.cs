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
    public const float DefaultCellSizeMeters = 0.5f;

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

    private FogGridLayout _gridLayout = FogGridLayout.CreateDefault();
    private float[] _visibilityGrid;
    private float[] _exploredGrid;
    private float[] _terrainHeights;
    private float[] _obstacleMinY;
    private float[] _obstacleMaxY;
    private float[] _coverMaxY;
    private byte[] _pixelBuffer;

    private Image _fogImage;
    private ImageTexture _fogTexture;
    private NavigationRegion3D _navigationRegion;
    private bool _terrainHeightsReady;
    private bool _staticOcclusionBaked;
    private bool _overlaysBound;
    private bool _materialDuplicated;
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

    public int CellsX => _gridLayout.CellsX;

    public int CellsZ => _gridLayout.CellsZ;

    public MapBounds CurrentMapBounds => _gridLayout.Bounds;

    public FogOfWarRenderer()
    {
        AllocateGridBuffers(_gridLayout.TotalCells);
    }

    public static FogGridLayout ComputeGridLayout(MapBounds bounds)
    {
        return FogGridLayout.FromMapBounds(bounds, DefaultCellSizeMeters);
    }

    public void ConfigureMapBounds(MapBounds bounds)
    {
        _gridLayout = ComputeGridLayout(bounds);
        AllocateGridBuffers(_gridLayout.TotalCells);
        _terrainHeightsReady = false;
        _staticOcclusionBaked = false;
        _hasLastSample = false;
        _visibilityDirty = true;
        _fogImage = null;
        _fogTexture = null;

        if (FogMaterial != null)
        {
            EnsureFogMaterialInstance();
            ApplyShaderBounds();
        }

        if (IsInsideTree())
        {
            EnsureResourcesInitialized();
            BindFogOverlays();
        }
    }

    public int WorldXToGrid(float worldX) => _gridLayout.WorldXToGrid(worldX);

    public int WorldZToGrid(float worldZ) => _gridLayout.WorldZToGrid(worldZ);

    public int WorldToGridIndex(float worldX, float worldZ) => _gridLayout.WorldToGridIndex(worldX, worldZ);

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

    private void AllocateGridBuffers(int totalCells)
    {
        _visibilityGrid = new float[totalCells];
        _exploredGrid = new float[totalCells];
        _terrainHeights = new float[totalCells];
        _obstacleMinY = new float[totalCells];
        _obstacleMaxY = new float[totalCells];
        _coverMaxY = new float[totalCells];
        _pixelBuffer = new byte[totalCells * 4];

        Array.Fill(_obstacleMinY, EmptyMinY);
        Array.Fill(_obstacleMaxY, EmptyMaxY);
        Array.Fill(_coverMaxY, EmptyMaxY);
        for (int i = 0; i < totalCells; i++)
        {
            _pixelBuffer[i * 4 + 3] = 255;
        }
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

    private void EnsureFogMaterialInstance()
    {
        if (FogMaterial == null)
        {
            var loaded = ResourceLoader.Load<ShaderMaterial>("res://Shaders/mat_fog_of_war.tres");
            FogMaterial = loaded?.Duplicate() as ShaderMaterial ?? loaded;
            _materialDuplicated = FogMaterial != null;
            return;
        }

        if (!_materialDuplicated)
        {
            var duplicated = FogMaterial.Duplicate() as ShaderMaterial;
            if (duplicated != null && !ReferenceEquals(duplicated, FogMaterial))
            {
                FogMaterial = duplicated;
                _overlaysBound = false;
            }

            _materialDuplicated = true;
        }
    }

    private void ApplyShaderBounds()
    {
        if (FogMaterial == null)
        {
            return;
        }

        FogMaterial.SetShaderParameter("map_min", new Vector2(_gridLayout.BoundsMinX, _gridLayout.BoundsMinZ));
        FogMaterial.SetShaderParameter("map_size", new Vector2(_gridLayout.BoundsSizeX, _gridLayout.BoundsSizeZ));
    }

    private void EnsureResourcesInitialized()
    {
        if (_fogImage == null)
        {
            _fogImage = Image.CreateEmpty(_gridLayout.CellsX, _gridLayout.CellsZ, false, Image.Format.Rgba8);
            _fogImage.SetData(_gridLayout.CellsX, _gridLayout.CellsZ, false, Image.Format.Rgba8, _pixelBuffer);
            _fogTexture = ImageTexture.CreateFromImage(_fogImage);
        }

        EnsureFogMaterialInstance();

        if (FogMaterial != null)
        {
            FogMaterial.SetShaderParameter("fog_texture", _fogTexture);
            ApplyShaderBounds();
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

        int totalCells = _gridLayout.TotalCells;
        var terrainOverrideMask = new bool[totalCells];
        var obstacleCoverMask = new bool[totalCells];
        CollisionShape3D heightMapNode = null;
        HeightMapShape3D heightMapShape = null;
        int expectedObstacleOrCoverCells = 0;

        CollectStaticCollidersRecursive(
            _navigationRegion,
            ref heightMapNode,
            ref heightMapShape,
            terrainOverrideMask,
            obstacleCoverMask,
            ref expectedObstacleOrCoverCells,
            in _gridLayout);

        if (!_terrainHeightsReady && heightMapNode != null && heightMapShape != null)
        {
            SampleHeightMapGrid(heightMapNode, heightMapShape, _gridLayout.CellWidth, _gridLayout.CellDepth);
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

        BakeTerrainHeightsFromPhysics(spaceState, rayQuery, SpatialSensorService.TerrainLayer, terrainOverrideMask);
        int resolvedHits = BakeObstacleAndCoverCells(
            spaceState,
            rayQuery,
            SpatialSensorService.ObstacleLayer,
            SpatialSensorService.CoverLayer,
            obstacleCoverMask);

        if (expectedObstacleOrCoverCells > 0 && resolvedHits == 0)
        {
            // Physics server has not flushed static bodies yet; retry on the next frame.
            return false;
        }

        _staticOcclusionBaked = true;
        return true;
    }

    private void UpdateFogTexture(SimulationSnapshotDto snapshot)
    {
        if (!NeedsVisibilityRecompute(snapshot))
        {
            return;
        }

        int cellsX = _gridLayout.CellsX;
        int cellsZ = _gridLayout.CellsZ;
        int totalCells = _gridLayout.TotalCells;
        float cellWidth = _gridLayout.CellWidth;
        float cellDepth = _gridLayout.CellDepth;
        float minX = _gridLayout.BoundsMinX;
        float minZ = _gridLayout.BoundsMinZ;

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

        int minGx = cellsX;
        int maxGx = -1;
        int minGz = cellsZ;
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

        Array.Clear(_visibilityGrid, 0, totalCells);

        if (minGx <= maxGx && minGz <= maxGz)
        {
            for (int gz = minGz; gz <= maxGz; gz++)
            {
                float worldZ = minZ + (gz + 0.5f) * cellDepth;
                int rowOffset = gz * cellsX;

                for (int gx = minGx; gx <= maxGx; gx++)
                {
                    int idx = rowOffset + gx;
                    float worldX = minX + (gx + 0.5f) * cellWidth;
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

        for (int idx = 0; idx < totalCells; idx++)
        {
            int byteOffset = idx * 4;
            _pixelBuffer[byteOffset + 0] = (byte)(_visibilityGrid[idx] * 255.0f + 0.5f);
            _pixelBuffer[byteOffset + 1] = (byte)(_exploredGrid[idx] * 255.0f + 0.5f);
        }

        _fogImage.SetData(cellsX, cellsZ, false, Image.Format.Rgba8, _pixelBuffer);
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
