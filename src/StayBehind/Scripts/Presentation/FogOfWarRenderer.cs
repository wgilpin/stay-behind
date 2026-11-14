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

    private const float EdgeFeatherMeters = 1.75f;
    private const float TargetEyeOffset = 0.55f;
    private const float ObserverMoveEpsilonSq = 0.02f;

    [Export]
    public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    [Export]
    public ShaderMaterial FogMaterial { get; set; }

    private readonly float[] _visibilityGrid = new float[GridResolution * GridResolution];
    private readonly float[] _exploredGrid = new float[GridResolution * GridResolution];
    private readonly float[] _terrainHeights = new float[GridResolution * GridResolution];
    private readonly byte[] _pixelBuffer = new byte[GridResolution * GridResolution * 4];

    private Image _fogImage;
    private ImageTexture _fogTexture;
    private NavigationRegion3D _navigationRegion;
    private bool _terrainHeightsBaked;
    private bool _overlaysBound;
    private bool _hasLastSample;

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

    public override void _Ready()
    {
        EnsureResourcesInitialized();
        BindFogOverlays();
    }

    public float GetVisibilityAt(float worldX, float worldZ)
    {
        int idx = WorldToGridIndex(worldX, worldZ);
        return _visibilityGrid[idx];
    }

    public float GetExploredAt(float worldX, float worldZ)
    {
        int idx = WorldToGridIndex(worldX, worldZ);
        return _exploredGrid[idx];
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
        UpdateFogTexture(snapshot);
        ApplyPatrolVisibility(snapshot, patrolNodes);
    }

    private void EnsureResourcesInitialized()
    {
        if (_fogImage == null)
        {
            _fogImage = Image.CreateEmpty(GridResolution, GridResolution, false, Image.Format.Rgba8);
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

    private void EnsureTerrainHeightsBaked(PhysicsDirectSpaceState3D spaceState)
    {
        if (_terrainHeightsBaked || spaceState == null)
        {
            return;
        }

        float cellWidth = MapSizeX / GridResolution;
        float cellDepth = MapSizeZ / GridResolution;

        for (int gz = 0; gz < GridResolution; gz++)
        {
            float worldZ = MapMinZ + (gz + 0.5f) * cellDepth;
            int rowOffset = gz * GridResolution;
            for (int gx = 0; gx < GridResolution; gx++)
            {
                float worldX = MapMinX + (gx + 0.5f) * cellWidth;
                _terrainHeights[rowOffset + gx] = SpatialSensorService.SampleTerrainHeight(spaceState, worldX, worldZ);
            }
        }

        _terrainHeightsBaked = true;
    }

    private void UpdateFogTexture(SimulationSnapshotDto snapshot)
    {
        var spaceState = GetSpaceState();
        EnsureTerrainHeightsBaked(spaceState);

        if (!NeedsVisibilityRecompute(snapshot))
        {
            return;
        }

        float cellWidth = MapSizeX / GridResolution;
        float cellDepth = MapSizeZ / GridResolution;
        float sightRange = Mathf.Max(0.5f, snapshot.EffectiveSightRange);

        bool droneAirborne =
            snapshot.HasDrone &&
            snapshot.Drone.FlightMode != DroneFlightMode.Grounded &&
            snapshot.Drone.Battery > 0.0f &&
            snapshot.Drone.ReconRadius > 0.0f;

        Vector3 droneAirPos = droneAirborne
            ? new Vector3(snapshot.Drone.Position.X, SpatialSensorService.DroneAltitude, snapshot.Drone.Position.Z)
            : Vector3.Zero;
        float droneRadius = droneAirborne ? snapshot.Drone.ReconRadius : 0.0f;

        int soldierCount = snapshot.Soldiers.Length;
        Span<Vector3> soldierEyes = soldierCount <= 16
            ? stackalloc Vector3[soldierCount]
            : new Vector3[soldierCount];
        Span<uint> soldierMasks = soldierCount <= 16
            ? stackalloc uint[soldierCount]
            : new uint[soldierCount];
        Span<bool> soldierAlive = soldierCount <= 16
            ? stackalloc bool[soldierCount]
            : new bool[soldierCount];

        for (int i = 0; i < soldierCount; i++)
        {
            var s = snapshot.Soldiers[i];
            soldierAlive[i] = s.Hp > 0;
            if (!soldierAlive[i])
            {
                continue;
            }

            float groundY = SampleBakedOrLiveGroundY(spaceState, s.Position.X, s.Position.Z);
            bool kneeling = s.Stance == SoldierStance.Kneeling;
            float eyeH = kneeling ? SpatialSensorService.KneelingHeight : SpatialSensorService.EyeHeight;
            soldierEyes[i] = new Vector3(s.Position.X, groundY + eyeH, s.Position.Z);
            soldierMasks[i] = kneeling
                ? SpatialSensorService.TerrainLayer | SpatialSensorService.ObstacleLayer | SpatialSensorService.CoverLayer
                : SpatialSensorService.TerrainLayer | SpatialSensorService.ObstacleLayer;
        }

        for (int gz = 0; gz < GridResolution; gz++)
        {
            float worldZ = MapMinZ + (gz + 0.5f) * cellDepth;
            int rowOffset = gz * GridResolution;

            for (int gx = 0; gx < GridResolution; gx++)
            {
                int idx = rowOffset + gx;
                float worldX = MapMinX + (gx + 0.5f) * cellWidth;
                float cellY = _terrainHeightsBaked
                    ? _terrainHeights[idx] + TargetEyeOffset
                    : TargetEyeOffset;
                var targetPos = new Vector3(worldX, cellY, worldZ);

                float bestVis = 0.0f;

                if (droneAirborne)
                {
                    float dx = worldX - droneAirPos.X;
                    float dz = worldZ - droneAirPos.Z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq <= droneRadius * droneRadius)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        bool hasLos = HasRayLos(
                            spaceState,
                            droneAirPos,
                            targetPos,
                            SpatialSensorService.TerrainLayer | SpatialSensorService.ObstacleLayer);
                        if (hasLos)
                        {
                            bestVis = Mathf.Max(bestVis, ComputeRadialFalloff(dist, droneRadius));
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
                        if (distSq > sightRange * sightRange)
                        {
                            continue;
                        }

                        float dist = Mathf.Sqrt(distSq);
                        float candidate = ComputeRadialFalloff(dist, sightRange);
                        if (candidate <= bestVis)
                        {
                            continue;
                        }

                        if (HasRayLos(spaceState, eye, targetPos, soldierMasks[i]))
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

                int byteOffset = idx * 4;
                _pixelBuffer[byteOffset + 0] = (byte)Mathf.Clamp(Mathf.RoundToInt(bestVis * 255.0f), 0, 255);
                _pixelBuffer[byteOffset + 1] = (byte)Mathf.Clamp(Mathf.RoundToInt(_exploredGrid[idx] * 255.0f), 0, 255);
                _pixelBuffer[byteOffset + 2] = 0;
                _pixelBuffer[byteOffset + 3] = 255;
            }
        }

        _fogImage.SetData(GridResolution, GridResolution, false, Image.Format.Rgba8, _pixelBuffer);
        _fogTexture.Update(_fogImage);
        RecordSignature(snapshot, droneAirborne);
    }

    private static float ComputeRadialFalloff(float dist, float maxRange)
    {
        float inner = Mathf.Max(0.0f, maxRange - EdgeFeatherMeters);
        if (dist <= inner)
        {
            return 1.0f;
        }

        if (dist >= maxRange)
        {
            return 0.0f;
        }

        float t = (dist - inner) / Mathf.Max(0.001f, maxRange - inner);
        return 1.0f - (t * t * (3.0f - 2.0f * t));
    }

    private static bool HasRayLos(PhysicsDirectSpaceState3D spaceState, Vector3 from, Vector3 to, uint mask)
    {
        if (spaceState == null || from.DistanceSquaredTo(to) < 1e-4f)
        {
            return true;
        }

        var query = PhysicsRayQueryParameters3D.Create(from, to, mask);
        var hit = spaceState.IntersectRay(query);
        return hit.Count == 0;
    }

    private float SampleBakedOrLiveGroundY(PhysicsDirectSpaceState3D spaceState, float worldX, float worldZ)
    {
        if (_terrainHeightsBaked)
        {
            return _terrainHeights[WorldToGridIndex(worldX, worldZ)];
        }

        return SpatialSensorService.SampleTerrainHeight(spaceState, worldX, worldZ);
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

    private static int WorldToGridIndex(float worldX, float worldZ)
    {
        float u = Mathf.Clamp((worldX - MapMinX) / MapSizeX, 0.0f, 0.9999f);
        float v = Mathf.Clamp((worldZ - MapMinZ) / MapSizeZ, 0.0f, 0.9999f);
        int gx = Mathf.Clamp((int)(u * GridResolution), 0, GridResolution - 1);
        int gz = Mathf.Clamp((int)(v * GridResolution), 0, GridResolution - 1);
        return gz * GridResolution + gx;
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

            node.Visible = member.IsSpotted;
            if (node.GetNodeOrNull<CollisionShape3D>("SelectionBody/CollisionShape3D") is CollisionShape3D shape)
            {
                shape.Disabled = !member.IsSpotted || member.Hp <= 0;
            }
        }
    }
}
