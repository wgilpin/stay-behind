using Godot;
using StayBehind.Core;
using StayBehind.CoreBridge;
using StayBehind.Sensors;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

/// <summary>
/// Renders buildings semi-transparently when the active camera's sightline to any
/// visible squad soldier, spotted enemy, or in-LOS object passes through them.
/// Preserves FogOfWarRenderer.MaterialOverlay via the occlusion_opacity instance shader parameter
/// and leaves RoofCutawayController roof visibility untouched.
/// </summary>
public partial class BuildingOcclusionController : Node
{
    public const float DefaultOccludedTransparency = 0.74f;
    public const float DefaultOccludedOverlayOpacity = 0.10f;
    public const float TargetLowSampleOffsetY = 0.35f;
    public const float TargetHighSampleOffsetY = 1.15f;
    public const string OcclusionOpacityShaderParam = "occlusion_opacity";
    private const uint ObstacleCollisionLayer = 4u;

    [Export]
    public NodePath SimulationHostPath { get; set; } = new("../SimulationHost");

    [Export]
    public NodePath FogOfWarRendererPath { get; set; } = new("../FogOfWarRenderer");

    [Export]
    public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    [Export]
    public float OccludedTransparency { get; set; } = DefaultOccludedTransparency;

    [Export]
    public float OccludedOverlayOpacity { get; set; } = DefaultOccludedOverlayOpacity;

    private SimulationHost _simulationHost;
    private FogOfWarRenderer _fogOfWarRenderer;
    private NavigationRegion3D _navigationRegion;
    private readonly List<TrackedBuilding> _buildings = new();
    private readonly List<Vec3> _targetPositions = new();
    private readonly List<Vector3> _targetSamplePoints = new();

    private sealed class TrackedBuilding
    {
        public string Name;
        public List<MeshInstance3D> AllMeshes;
        public List<MeshInstance3D> RoofMeshes;
        public List<CollisionShape3D> WallColliders;
        public bool? LastOccludedState;
    }

    public readonly struct OcclusionAabb
    {
        public OcclusionAabb(Vec3 min, Vec3 max)
        {
            Min = min;
            Max = max;
        }

        public Vec3 Min { get; }
        public Vec3 Max { get; }
    }

    public int TrackedBuildingCount => _buildings.Count;

    public override void _Ready()
    {
        _simulationHost = GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _fogOfWarRenderer = GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
        _navigationRegion = GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
        DiscoverBuildings();
    }

    public override void _Process(double delta)
    {
        if (_buildings.Count == 0)
        {
            _navigationRegion ??= GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
            DiscoverBuildings();
            if (_buildings.Count == 0)
            {
                return;
            }
        }

        _simulationHost ??= GetNodeOrNull<SimulationHost>(SimulationHostPath);
        _fogOfWarRenderer ??= GetNodeOrNull<FogOfWarRenderer>(FogOfWarRendererPath);
        var camera = GetViewport()?.GetCamera3D();
        if (_simulationHost == null || camera == null)
        {
            ResetAllBuildingsOpaque();
            return;
        }

        var snapshot = _simulationHost.CurrentSnapshot;
        if (snapshot == null)
        {
            ResetAllBuildingsOpaque();
            return;
        }

        _targetPositions.Clear();
        CollectVisibleTargetPositions(
            snapshot,
            _fogOfWarRenderer != null ? (x, z) => _fogOfWarRenderer.IsVisibleAt(x, z) : null,
            _targetPositions);

        if (_targetPositions.Count == 0)
        {
            ResetAllBuildingsOpaque();
            return;
        }

        var spaceState = camera.GetWorld3D()?.DirectSpaceState;
        _targetSamplePoints.Clear();
        for (int i = 0; i < _targetPositions.Count; i++)
        {
            var pos = _targetPositions[i];
            float groundY = spaceState != null
                ? SpatialSensorService.SampleTerrainHeight(spaceState, pos.X, pos.Z)
                : pos.Y;
            _targetSamplePoints.Add(new Vector3(pos.X, groundY + TargetLowSampleOffsetY, pos.Z));
            _targetSamplePoints.Add(new Vector3(pos.X, groundY + TargetHighSampleOffsetY, pos.Z));
        }

        bool isOrtho = camera.Projection == Camera3D.ProjectionType.Orthogonal;
        Vec3 camPos = ToVec3(camera.GlobalPosition);
        Vec3 camForward = ToVec3(-camera.GlobalBasis.Z);

        for (int b = 0; b < _buildings.Count; b++)
        {
            var building = _buildings[b];
            bool occluded = IsBuildingOccludingAnyTarget(
                building,
                isOrtho,
                camPos,
                camForward,
                _targetSamplePoints,
                spaceState);
            ApplyBuildingTransparency(building, occluded);
        }
    }

    public bool IsBuildingOccluded(string buildingName)
    {
        for (int i = 0; i < _buildings.Count; i++)
        {
            if (string.Equals(_buildings[i].Name, buildingName, StringComparison.Ordinal))
            {
                return _buildings[i].LastOccludedState == true;
            }
        }

        return false;
    }

    public static List<Vec3> CollectVisibleTargetPositions(
        SimulationSnapshotDto snapshot,
        Func<float, float, bool> isFogVisibleAt)
    {
        var targets = new List<Vec3>();
        CollectVisibleTargetPositions(snapshot, isFogVisibleAt, targets);
        return targets;
    }

    public static void CollectVisibleTargetPositions(
        SimulationSnapshotDto snapshot,
        Func<float, float, bool> isFogVisibleAt,
        List<Vec3> results)
    {
        if (snapshot == null || results == null)
        {
            return;
        }

        var soldiers = snapshot.Soldiers;
        if (soldiers != null)
        {
            for (int i = 0; i < soldiers.Length; i++)
            {
                var soldier = soldiers[i];
                if (soldier.Hp > 0 || isFogVisibleAt == null || isFogVisibleAt(soldier.Position.X, soldier.Position.Z))
                {
                    results.Add(soldier.Position);
                }
            }
        }

        var patrol = snapshot.Patrol;
        if (patrol != null)
        {
            for (int i = 0; i < patrol.Length; i++)
            {
                var member = patrol[i];
                if (member.Hp > 0 &&
                    member.Posture != PatrolPostureKind.EscapedOffMap &&
                    member.IsSpotted)
                {
                    results.Add(member.Position);
                }
            }
        }

        if (snapshot.HasBergenCache)
        {
            results.Add(snapshot.BergenCachePosition);
        }

        var lootNodes = snapshot.LootNodes;
        if (lootNodes != null)
        {
            for (int i = 0; i < lootNodes.Length; i++)
            {
                var loot = lootNodes[i];
                if (!LootInteractablePresenter.ShouldDisplayLootNode(loot))
                {
                    continue;
                }

                if (isFogVisibleAt == null || isFogVisibleAt(loot.Position.X, loot.Position.Z))
                {
                    results.Add(loot.Position);
                }
            }
        }

        if (snapshot.HasCampfire &&
            (isFogVisibleAt == null || isFogVisibleAt(snapshot.CampfirePosition.X, snapshot.CampfirePosition.Z)))
        {
            results.Add(snapshot.CampfirePosition);
        }
    }

    public static bool TryComputeCameraRayToTarget(
        bool isOrthographic,
        Vec3 cameraPosition,
        Vec3 cameraForward,
        Vec3 targetPosition,
        out Vec3 rayOrigin,
        out Vec3 rayEnd)
    {
        rayOrigin = default;
        rayEnd = default;

        float fwdLenSq =
            cameraForward.X * cameraForward.X +
            cameraForward.Y * cameraForward.Y +
            cameraForward.Z * cameraForward.Z;
        if (fwdLenSq < 1e-6f)
        {
            return false;
        }

        float invFwdLen = 1.0f / MathF.Sqrt(fwdLenSq);
        Vec3 fwd = new(
            cameraForward.X * invFwdLen,
            cameraForward.Y * invFwdLen,
            cameraForward.Z * invFwdLen);

        if (isOrthographic)
        {
            float dx = targetPosition.X - cameraPosition.X;
            float dy = targetPosition.Y - cameraPosition.Y;
            float dz = targetPosition.Z - cameraPosition.Z;
            float distAlongFwd = dx * fwd.X + dy * fwd.Y + dz * fwd.Z;
            if (distAlongFwd <= 0.1f)
            {
                return false;
            }

            rayOrigin = new Vec3(
                targetPosition.X - fwd.X * distAlongFwd,
                targetPosition.Y - fwd.Y * distAlongFwd,
                targetPosition.Z - fwd.Z * distAlongFwd);
            rayEnd = new Vec3(
                targetPosition.X - fwd.X * 0.05f,
                targetPosition.Y - fwd.Y * 0.05f,
                targetPosition.Z - fwd.Z * 0.05f);
            return true;
        }

        float toX = targetPosition.X - cameraPosition.X;
        float toY = targetPosition.Y - cameraPosition.Y;
        float toZ = targetPosition.Z - cameraPosition.Z;
        float distSq = toX * toX + toY * toY + toZ * toZ;
        if (distSq <= 0.01f)
        {
            return false;
        }

        float dist = MathF.Sqrt(distSq);
        float invDist = 1.0f / dist;
        rayOrigin = cameraPosition;
        rayEnd = new Vec3(
            targetPosition.X - toX * invDist * 0.05f,
            targetPosition.Y - toY * invDist * 0.05f,
            targetPosition.Z - toZ * invDist * 0.05f);
        return true;
    }

    public static bool RayIntersectsAabb(Vec3 rayOrigin, Vec3 rayEnd, Vec3 boxMin, Vec3 boxMax)
    {
        float tMin = 0.0f;
        float tMax = 1.0f;

        if (!ClipAxis(rayOrigin.X, rayEnd.X - rayOrigin.X, boxMin.X, boxMax.X, ref tMin, ref tMax))
        {
            return false;
        }

        if (!ClipAxis(rayOrigin.Y, rayEnd.Y - rayOrigin.Y, boxMin.Y, boxMax.Y, ref tMin, ref tMax))
        {
            return false;
        }

        if (!ClipAxis(rayOrigin.Z, rayEnd.Z - rayOrigin.Z, boxMin.Z, boxMax.Z, ref tMin, ref tMax))
        {
            return false;
        }

        return tMin <= tMax;
    }

    public static bool IsRayOccludedByVolumes(
        Vec3 rayOrigin,
        Vec3 rayEnd,
        OcclusionAabb[] wallBoxes,
        OcclusionAabb[] roofBoxes,
        bool isRoofVisible)
    {
        if (wallBoxes != null)
        {
            for (int i = 0; i < wallBoxes.Length; i++)
            {
                if (RayIntersectsAabb(rayOrigin, rayEnd, wallBoxes[i].Min, wallBoxes[i].Max))
                {
                    return true;
                }
            }
        }

        if (isRoofVisible && roofBoxes != null)
        {
            for (int i = 0; i < roofBoxes.Length; i++)
            {
                if (RayIntersectsAabb(rayOrigin, rayEnd, roofBoxes[i].Min, roofBoxes[i].Max))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static bool IsAnyTargetOccluded(
        bool isOrthographic,
        Vec3 cameraPosition,
        Vec3 cameraForward,
        IReadOnlyList<Vec3> targetGroundPositions,
        OcclusionAabb[] wallBoxes,
        OcclusionAabb[] roofBoxes,
        bool isRoofVisible)
    {
        if (targetGroundPositions == null || targetGroundPositions.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < targetGroundPositions.Count; i++)
        {
            var groundPos = targetGroundPositions[i];
            var lowPoint = new Vec3(groundPos.X, groundPos.Y + TargetLowSampleOffsetY, groundPos.Z);
            if (TryComputeCameraRayToTarget(isOrthographic, cameraPosition, cameraForward, lowPoint, out var lowOrig, out var lowEnd) &&
                IsRayOccludedByVolumes(lowOrig, lowEnd, wallBoxes, roofBoxes, isRoofVisible))
            {
                return true;
            }

            var highPoint = new Vec3(groundPos.X, groundPos.Y + TargetHighSampleOffsetY, groundPos.Z);
            if (TryComputeCameraRayToTarget(isOrthographic, cameraPosition, cameraForward, highPoint, out var highOrig, out var highEnd) &&
                IsRayOccludedByVolumes(highOrig, highEnd, wallBoxes, roofBoxes, isRoofVisible))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ClipAxis(float origin, float delta, float minVal, float maxVal, ref float tMin, ref float tMax)
    {
        if (MathF.Abs(delta) < 1e-6f)
        {
            return origin >= minVal && origin <= maxVal;
        }

        float invD = 1.0f / delta;
        float t1 = (minVal - origin) * invD;
        float t2 = (maxVal - origin) * invD;
        if (t1 > t2)
        {
            (t1, t2) = (t2, t1);
        }

        if (t1 > tMin)
        {
            tMin = t1;
        }

        if (t2 < tMax)
        {
            tMax = t2;
        }

        return tMin <= tMax;
    }

    public void DiscoverBuildings()
    {
        _buildings.Clear();
        _navigationRegion ??= GetNodeOrNull<NavigationRegion3D>(NavigationRegionPath);
        if (_navigationRegion == null)
        {
            return;
        }

        var candidates = new List<Node>();
        CollectBuildingCandidates(
            _navigationRegion,
            static n => n.GetChildren(),
            static n => n.HasMeta("chunk_id"),
            IsGodotNodeExcluded,
            static n => n is not StaticBody3D && FindFirstDescendant<RoofCutawayController>(n) == null && IsTreeGroupContainer(n.Name.ToString()),
            candidates);

        for (int i = 0; i < candidates.Count; i++)
        {
            if (TryBuildTrackedBuilding(candidates[i], out var building))
            {
                _buildings.Add(building);
                ApplyBuildingTransparency(building, occluded: false, force: true);
            }
        }
    }

    private static bool TryBuildTrackedBuilding(Node candidate, out TrackedBuilding building)
    {
        building = null;
        if (candidate == null)
        {
            return false;
        }

        var cutaway = FindFirstDescendant<RoofCutawayController>(candidate);
        if (cutaway != null)
        {
            var allMeshes = new List<MeshInstance3D>();
            CollectDescendants(candidate, allMeshes);
            if (allMeshes.Count == 0)
            {
                return false;
            }

            var roofRoot = cutaway.GetNodeOrNull<Node3D>(cutaway.RoofVisualPath)
                           ?? candidate.GetNodeOrNull<Node3D>("RoofVisual");
            var roofMeshes = new List<MeshInstance3D>();
            if (roofRoot != null)
            {
                CollectDescendants(roofRoot, roofMeshes);
            }

            SplitOpaqueFloorMeshes(allMeshes, roofMeshes);

            var wallColliders = new List<CollisionShape3D>();
            CollectObstacleCollisionShapes(candidate, wallColliders);

            building = new TrackedBuilding
            {
                Name = candidate.Name,
                AllMeshes = allMeshes,
                RoofMeshes = roofMeshes,
                WallColliders = wallColliders
            };
            return true;
        }

        if (candidate is StaticBody3D staticBody && (staticBody.CollisionLayer & ObstacleCollisionLayer) != 0)
        {
            var allMeshes = new List<MeshInstance3D>();
            CollectDescendants(staticBody, allMeshes);
            if (allMeshes.Count == 0)
            {
                return false;
            }

            var wallColliders = new List<CollisionShape3D>();
            CollectObstacleCollisionShapes(staticBody, wallColliders);

            building = new TrackedBuilding
            {
                Name = candidate.Name,
                AllMeshes = allMeshes,
                RoofMeshes = allMeshes,
                WallColliders = wallColliders
            };
            return true;
        }

        return false;
    }

    private static bool IsBuildingOccludingAnyTarget(
        TrackedBuilding building,
        bool isOrthographic,
        Vec3 camPos,
        Vec3 camForward,
        List<Vector3> targetSamplePoints,
        PhysicsDirectSpaceState3D spaceState)
    {
        for (int i = 0; i < targetSamplePoints.Count; i++)
        {
            var targetPt = targetSamplePoints[i];
            if (!TryComputeCameraRayToTarget(
                    isOrthographic,
                    camPos,
                    camForward,
                    ToVec3(targetPt),
                    out var rayOriginVec,
                    out var rayEndVec))
            {
                continue;
            }

            var rayOrigin = ToVector3(rayOriginVec);
            var rayEnd = ToVector3(rayEndVec);

            if (RayHitsWallColliders(building.WallColliders, rayOrigin, rayEnd, spaceState) ||
                RayHitsVisibleMeshAabbs(building.RoofMeshes, rayOrigin, rayEnd))
            {
                return true;
            }
        }

        return false;
    }

    private static bool RayHitsWallColliders(
        List<CollisionShape3D> wallColliders,
        Vector3 rayOrigin,
        Vector3 rayEnd,
        PhysicsDirectSpaceState3D spaceState)
    {
        for (int i = 0; i < wallColliders.Count; i++)
        {
            var cs = wallColliders[i];
            if (cs == null || !IsInstanceValid(cs) || cs.Disabled || cs.Shape == null)
            {
                continue;
            }

            if (cs.Shape is BoxShape3D box)
            {
                Transform3D inv = cs.GlobalTransform.AffineInverse();
                Vec3 localOrigin = ToVec3(inv * rayOrigin);
                Vec3 localEnd = ToVec3(inv * rayEnd);
                Vector3 half = box.Size * 0.5f;
                if (RayIntersectsAabb(
                        localOrigin,
                        localEnd,
                        new Vec3(-half.X, -half.Y, -half.Z),
                        new Vec3(half.X, half.Y, half.Z)))
                {
                    return true;
                }
            }
            else if (spaceState != null && cs.GetParent() is CollisionObject3D parentBody)
            {
                var query = PhysicsRayQueryParameters3D.Create(rayOrigin, rayEnd, ObstacleCollisionLayer);
                query.HitFromInside = false;
                var hit = spaceState.IntersectRay(query);
                if (hit.Count > 0 &&
                    hit.TryGetValue("collider", out var colliderVar) &&
                    colliderVar.AsGodotObject() == parentBody)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool RayHitsVisibleMeshAabbs(
        List<MeshInstance3D> meshes,
        Vector3 rayOrigin,
        Vector3 rayEnd)
    {
        for (int i = 0; i < meshes.Count; i++)
        {
            var mesh = meshes[i];
            if (mesh == null || !IsInstanceValid(mesh) || !mesh.IsVisibleInTree())
            {
                continue;
            }

            Transform3D inv = mesh.GlobalTransform.AffineInverse();
            Vec3 localOrigin = ToVec3(inv * rayOrigin);
            Vec3 localEnd = ToVec3(inv * rayEnd);
            Aabb aabb = mesh.GetAabb();
            if (RayIntersectsAabb(
                    localOrigin,
                    localEnd,
                    ToVec3(aabb.Position),
                    ToVec3(aabb.End)))
            {
                return true;
            }
        }

        return false;
    }

    private void ResetAllBuildingsOpaque()
    {
        for (int i = 0; i < _buildings.Count; i++)
        {
            ApplyBuildingTransparency(_buildings[i], occluded: false);
        }
    }

    private void ApplyBuildingTransparency(TrackedBuilding building, bool occluded, bool force = false)
    {
        if (!force && building.LastOccludedState.HasValue && building.LastOccludedState.Value == occluded)
        {
            return;
        }

        building.LastOccludedState = occluded;
        float transparency = occluded ? Mathf.Clamp(OccludedTransparency, 0.0f, 1.0f) : 0.0f;
        float overlayOpacity = occluded ? Mathf.Clamp(OccludedOverlayOpacity, 0.0f, 1.0f) : 1.0f;

        for (int i = 0; i < building.AllMeshes.Count; i++)
        {
            var mesh = building.AllMeshes[i];
            if (mesh == null || !IsInstanceValid(mesh))
            {
                continue;
            }

            mesh.Transparency = transparency;
            mesh.SetInstanceShaderParameter(OcclusionOpacityShaderParam, overlayOpacity);
        }
    }

    private static T FindFirstDescendant<T>(Node root) where T : Node
    {
        foreach (var child in root.GetChildren())
        {
            if (child is T match)
            {
                return match;
            }

            var nested = FindFirstDescendant<T>(child);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private static void CollectDescendants<T>(Node root, List<T> results) where T : Node
    {
        if (root is T match)
        {
            results.Add(match);
        }

        foreach (var child in root.GetChildren())
        {
            CollectDescendants(child, results);
        }
    }

    private static void CollectObstacleCollisionShapes(Node root, List<CollisionShape3D> results)
    {
        if (root is CollisionShape3D cs &&
            cs.GetParent() is StaticBody3D body &&
            (body.CollisionLayer & ObstacleCollisionLayer) != 0)
        {
            results.Add(cs);
        }

        foreach (var child in root.GetChildren())
        {
            CollectObstacleCollisionShapes(child, results);
        }
    }

    private static Vec3 ToVec3(Vector3 v) => new(v.X, v.Y, v.Z);

    private static Vector3 ToVector3(Vec3 v) => new(v.X, v.Y, v.Z);
}
