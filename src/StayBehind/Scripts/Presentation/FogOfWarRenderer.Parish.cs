using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Pure C# fog-grid buffer state backing <see cref="FogOfWarRenderer"/> so dynamic bounds and
/// pre-explored parish fog initialization can be exercised directly in managed tests.
/// </summary>
public sealed class FogGridBufferState
{
    private const float EmptyMinY = 1_000_000.0f;
    private const float EmptyMaxY = -1_000_000.0f;

    public FogGridLayout Layout { get; private set; } = FogGridLayout.CreateDefault();
    public bool IsParishPreExploredFog { get; private set; }
    public float[] VisibilityGrid { get; private set; }
    public float[] ExploredGrid { get; private set; }
    public float[] TerrainHeights { get; private set; }
    public float[] ObstacleMinY { get; private set; }
    public float[] ObstacleMaxY { get; private set; }
    public float[] CoverMaxY { get; private set; }
    public byte[] PixelBuffer { get; private set; }

    public int CellsX => Layout.CellsX;
    public int CellsZ => Layout.CellsZ;
    public MapBounds CurrentMapBounds => Layout.Bounds;

    public FogGridBufferState() => AllocateBuffers();

    public int WorldXToGrid(float worldX) => Layout.WorldXToGrid(worldX);
    public int WorldZToGrid(float worldZ) => Layout.WorldZToGrid(worldZ);
    public int WorldToGridIndex(float worldX, float worldZ) => Layout.WorldToGridIndex(worldX, worldZ);

    public void ConfigureParishPreExploredFog(bool enabled)
    {
        IsParishPreExploredFog = enabled;
        ApplyExploredBaseline(enabled ? 1.0f : 0.0f, enabled ? (byte)255 : (byte)0);
    }

    public void ConfigureMapBounds(MapBounds bounds)
    {
        Layout = FogOfWarRenderer.ComputeGridLayout(bounds);
        AllocateBuffers();
    }

    public void AllocateBuffers()
    {
        int totalCells = Layout.TotalCells;
        VisibilityGrid = new float[totalCells];
        ExploredGrid = new float[totalCells];
        TerrainHeights = new float[totalCells];
        ObstacleMinY = new float[totalCells];
        ObstacleMaxY = new float[totalCells];
        CoverMaxY = new float[totalCells];
        PixelBuffer = new byte[totalCells * 4];

        Array.Fill(ObstacleMinY, EmptyMinY);
        Array.Fill(ObstacleMaxY, EmptyMaxY);
        Array.Fill(CoverMaxY, EmptyMaxY);
        for (int i = 0; i < totalCells; i++) PixelBuffer[i * 4 + 3] = 255;
        if (IsParishPreExploredFog) ApplyExploredBaseline(1.0f, 255);
    }

    public float GetVisibilityAt(float worldX, float worldZ) => VisibilityGrid[WorldToGridIndex(worldX, worldZ)];
    public float GetExploredAt(float worldX, float worldZ) => ExploredGrid[WorldToGridIndex(worldX, worldZ)];

    private void ApplyExploredBaseline(float value, byte pixelByte)
    {
        if (ExploredGrid == null || PixelBuffer == null) return;
        Array.Fill(ExploredGrid, value);
        for (int i = 0; i < ExploredGrid.Length; i++) PixelBuffer[i * 4 + 1] = pixelByte;
    }
}

public partial class FogOfWarRenderer
{
    private readonly struct ObserverSignature(string id, float x, float z, SoldierStance stance)
    {
        public readonly string Id = id;
        public readonly float X = x;
        public readonly float Z = z;
        public readonly SoldierStance Stance = stance;
    }

    public bool IsParishPreExploredFog => _gridState.IsParishPreExploredFog;

    public void ConfigureParishPreExploredFog(bool enabled)
    {
        _gridState.ConfigureParishPreExploredFog(enabled);
        if (_fogImage != null && _fogTexture != null)
        {
            _fogImage.SetData(_gridLayout.CellsX, _gridLayout.CellsZ, false, Image.Format.Rgba8, _pixelBuffer);
            _fogTexture.Update(_fogImage);
        }
    }

    private static float ComputeRadialFalloff(float dist, float maxRange)
    {
        float inner = MathF.Max(0.0f, maxRange - EdgeFeatherMeters);
        if (dist <= inner) return 1.0f;
        if (dist >= maxRange) return 0.0f;
        float t = (dist - inner) / MathF.Max(0.001f, maxRange - inner);
        return 1.0f - (t * t * (3.0f - 2.0f * t));
    }

    private void RecordSignature(SimulationSnapshotDto snapshot, bool droneAirborne)
    {
        _hasLastSample = true;
        _lastEffectiveSightRange = snapshot.EffectiveSightRange;
        _lastDroneAirborne = droneAirborne;
        _lastDronePos = droneAirborne ? new Vector3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z) : Vector3.Zero;
        _lastDroneReconRadius = droneAirborne ? snapshot.Drone.ReconRadius : 0.0f;

        _lastObservers.Clear();
        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var s = snapshot.Soldiers[i];
            if (s.Hp > 0) _lastObservers.Add(new ObserverSignature(s.Id, s.Position.X, s.Position.Z, s.Stance));
        }
    }

    private bool DidDroneVisibilityChange(SimulationSnapshotDto snapshot, bool droneAirborne)
    {
        if (droneAirborne != _lastDroneAirborne) return true;
        if (!droneAirborne) return false;
        var dp = new Vector3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z);
        return dp.DistanceSquaredTo(_lastDronePos) > ObserverMoveEpsilonSq || !Mathf.IsEqualApprox(_lastDroneReconRadius, snapshot.Drone.ReconRadius);
    }

    private static void ApplyOverlayRecursive(Node node, ShaderMaterial fogMaterial)
    {
        if (node is MeshInstance3D meshInstance)
        {
            AssignMaterialOverlay(meshInstance, fogMaterial);
        }
        else if (node is GridMap gridMap && gridMap.MeshLibrary != null)
        {
            foreach (int itemId in gridMap.MeshLibrary.GetItemList())
            {
                var itemMesh = gridMap.MeshLibrary.GetItemMesh(itemId);
                if (itemMesh == null) continue;
                int surfaceCount = itemMesh.GetSurfaceCount();
                for (int surf = 0; surf < surfaceCount; surf++)
                {
                    var surfMat = itemMesh.SurfaceGetMaterial(surf);
                    if (surfMat != null && surfMat.NextPass == null) surfMat.NextPass = fogMaterial;
                }
            }
        }

        foreach (var child in node.GetChildren()) ApplyOverlayRecursive(child, fogMaterial);
    }

    private float EvaluateCellVisibility(
        float worldX, float worldZ, int idx,
        bool droneAirborne, Vector3 droneAirPos, float droneRadius, float droneRadiusSq,
        int soldierCount, ReadOnlySpan<Vector3> soldierEyes, ReadOnlySpan<bool> soldierCheckCover, ReadOnlySpan<bool> soldierAlive,
        float sightRange, float sightRangeSq)
    {
        float cellY = _terrainHeightsReady ? _terrainHeights[idx] + TargetEyeOffset : TargetEyeOffset;
        var targetPos = new Vector3(worldX, cellY, worldZ);
        float bestVis = 0.0f;

        if (droneAirborne)
        {
            float dx = worldX - droneAirPos.X;
            float dz = worldZ - droneAirPos.Z;
            float distSq = dx * dx + dz * dz;
            if (distSq <= droneRadiusSq && HasGridLos(droneAirPos, targetPos, idx, checkCover: false))
                bestVis = ComputeRadialFalloff(MathF.Sqrt(distSq), droneRadius);
        }

        if (bestVis < 0.999f)
        {
            for (int i = 0; i < soldierCount; i++)
            {
                if (!soldierAlive[i]) continue;
                var eye = soldierEyes[i];
                float dx = worldX - eye.X;
                float dz = worldZ - eye.Z;
                float distSq = dx * dx + dz * dz;
                if (distSq > sightRangeSq) continue;

                float candidate = ComputeRadialFalloff(MathF.Sqrt(distSq), sightRange);
                if (candidate > bestVis && HasGridLos(eye, targetPos, idx, soldierCheckCover[i]))
                {
                    bestVis = candidate;
                    if (bestVis >= 0.999f) break;
                }
            }
        }

        return bestVis;
    }

    private void CommitFogTexturePixels(SimulationSnapshotDto snapshot, bool droneAirborne)
    {
        int totalCells = _gridLayout.TotalCells;
        for (int idx = 0; idx < totalCells; idx++)
        {
            int byteOffset = idx * 4;
            _pixelBuffer[byteOffset + 0] = (byte)(_visibilityGrid[idx] * 255.0f + 0.5f);
            _pixelBuffer[byteOffset + 1] = (byte)(_exploredGrid[idx] * 255.0f + 0.5f);
        }

        _fogImage.SetData(_gridLayout.CellsX, _gridLayout.CellsZ, false, Image.Format.Rgba8, _pixelBuffer);
        _fogTexture.Update(_fogImage);
        RecordSignature(snapshot, droneAirborne);
    }
}
