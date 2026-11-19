using Godot;
using StayBehind.Core;
using System;
using System.Collections.Generic;

namespace StayBehind.Presentation;

public partial class BuildingOcclusionController
{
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
