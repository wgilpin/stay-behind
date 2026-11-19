using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Sensors;

public partial class SpatialSensorService
{
    private const float NearbyCoverStandOff = 0.70f;
    private const float NearbyCoverBackProbeDepth = 2.6f;
    private const float NearbyCoverMaxNavProjectionOffset = 0.75f;
    private const float NearbyCoverMaxPathLength = 14.0f;
    private const float NearbyCoverArrivalSnapMargin = 1.30f;

    private static readonly Vector3[] NearbyCoverProbeDirections = BuildNearbyCoverProbeDirections(16);

    private static readonly Vector3[] CoverProbeDirections =
    {
        new Vector3(1.0f, 0.0f, 0.0f),
        new Vector3(-1.0f, 0.0f, 0.0f),
        new Vector3(0.0f, 0.0f, 1.0f),
        new Vector3(0.0f, 0.0f, -1.0f),
        new Vector3(1.0f, 0.0f, 1.0f).Normalized(),
        new Vector3(1.0f, 0.0f, -1.0f).Normalized(),
        new Vector3(-1.0f, 0.0f, 1.0f).Normalized(),
        new Vector3(-1.0f, 0.0f, -1.0f).Normalized()
    };

    private static Vector3[] BuildNearbyCoverProbeDirections(int count)
    {
        var dirs = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.Tau / count;
            dirs[i] = new Vector3(Mathf.Cos(angle), 0.0f, Mathf.Sin(angle));
        }
        return dirs;
    }

    public static bool TryGetPatrolThreatPosition(
        SimulationSnapshotDto snapshot,
        SightlineEntryDto[] sightlineEntries,
        PatrolMemberSnapshotDto patrol,
        out Vec3 threatPos)
    {
        if (snapshot?.Soldiers != null &&
            sightlineEntries != null &&
            TryGetNearestVisibleSoldierPosition(snapshot, sightlineEntries, patrol, out var soldierPos, out _))
        {
            threatPos = soldierPos;
            return true;
        }

        if (patrol.HasKnownThreat)
        {
            threatPos = patrol.KnownThreatPosition;
            return true;
        }

        threatPos = default;
        return false;
    }

    private static NearbyCoverCandidate[] CollectNearbyCoverCandidates(
        Rid mapRid,
        PhysicsDirectSpaceState3D spaceState,
        Vec3 actorPos,
        Vec3 threatPos)
    {
        var candidates = new List<NearbyCoverCandidate>();
        float groundY = SampleTerrainHeight(spaceState, actorPos.X, actorPos.Z);
        var origin = new Vector3(actorPos.X, groundY + CoverSampleHeight, actorPos.Z);
        var navFrom = ProjectToNavMesh(mapRid, actorPos.X, actorPos.Z);

        for (int i = 0; i < NearbyCoverProbeDirections.Length; i++)
        {
            var dir = NearbyCoverProbeDirections[i];
            var query = PhysicsRayQueryParameters3D.Create(
                origin,
                origin + dir * Ai.NearbyCoverSearchRadius,
                CoverLayer | ObstacleLayer);
            var hit = spaceState.IntersectRay(query);
            if (hit.Count == 0 ||
                !hit.TryGetValue("collider", out var colliderVariant) ||
                !TryGetCollisionLayer(colliderVariant.AsGodotObject(), out var collisionLayer))
            {
                continue;
            }

            var hitPos = hit["position"].AsVector3();
            var hitNormal = hit["normal"].AsVector3();
            var outwardNormal = new Vector3(hitNormal.X, 0.0f, hitNormal.Z);
            if (outwardNormal.LengthSquared() < 1e-6f)
            {
                outwardNormal = -dir;
            }
            else
            {
                outwardNormal = outwardNormal.Normalized();
            }

            var coverGrade = (collisionLayer & ObstacleLayer) != 0
                ? CoverGrade.High
                : CoverGrade.Partial;

            if (TryBuildWalkableCoverCandidate(
                    mapRid,
                    navFrom,
                    actorPos,
                    threatPos,
                    hitPos,
                    outwardNormal,
                    coverGrade,
                    out var frontCandidate))
            {
                candidates.Add(frontCandidate);
            }
            else
            {
                // If patrol is on the exposed side of thin cover, probe the sheltered reverse face.
                var reverseFrom = new Vector3(
                    hitPos.X - outwardNormal.X * NearbyCoverBackProbeDepth,
                    hitPos.Y,
                    hitPos.Z - outwardNormal.Z * NearbyCoverBackProbeDepth);
                var reverseTo = new Vector3(
                    hitPos.X + outwardNormal.X * 0.05f,
                    hitPos.Y,
                    hitPos.Z + outwardNormal.Z * 0.05f);
                var backQuery = PhysicsRayQueryParameters3D.Create(
                    reverseFrom,
                    reverseTo,
                    CoverLayer | ObstacleLayer);
                var backHit = spaceState.IntersectRay(backQuery);
                if (backHit.Count > 0 &&
                    backHit.TryGetValue("collider", out var backColliderVariant) &&
                    TryGetCollisionLayer(backColliderVariant.AsGodotObject(), out var backLayer))
                {
                    var backHitPos = backHit["position"].AsVector3();
                    var backNormal = backHit["normal"].AsVector3();
                    var backOutward = new Vector3(backNormal.X, 0.0f, backNormal.Z);
                    if (backOutward.LengthSquared() >= 1e-6f)
                    {
                        backOutward = backOutward.Normalized();
                        var backGrade = (backLayer & ObstacleLayer) != 0
                            ? CoverGrade.High
                            : CoverGrade.Partial;
                        if (TryBuildWalkableCoverCandidate(
                                mapRid,
                                navFrom,
                                actorPos,
                                threatPos,
                                backHitPos,
                                backOutward,
                                backGrade,
                                out var backCandidate))
                        {
                            candidates.Add(backCandidate);
                        }
                    }
                }
            }
        }

        return candidates.ToArray();
    }

    private static bool TryBuildWalkableCoverCandidate(
        Rid mapRid,
        Vector3 navFrom,
        Vec3 actorPos,
        Vec3 threatPos,
        Vector3 hitPos,
        Vector3 outwardNormalXZ,
        CoverGrade grade,
        out NearbyCoverCandidate candidate)
    {
        candidate = default;
        if (grade == CoverGrade.None)
        {
            return false;
        }

        var coverSlotNormal = new Vec3(-outwardNormalXZ.X, 0.0f, -outwardNormalXZ.Z);
        var rawStandpoint = new Vector3(
            hitPos.X + outwardNormalXZ.X * NearbyCoverStandOff,
            hitPos.Y,
            hitPos.Z + outwardNormalXZ.Z * NearbyCoverStandOff);

        var navCand = ProjectToNavMesh(mapRid, rawStandpoint.X, rawStandpoint.Z);
        float projDx = navCand.X - rawStandpoint.X;
        float projDz = navCand.Z - rawStandpoint.Z;
        if (projDx * projDx + projDz * projDz > NearbyCoverMaxNavProjectionOffset * NearbyCoverMaxNavProjectionOffset)
        {
            return false;
        }

        float snapDx = navCand.X - hitPos.X;
        float snapDz = navCand.Z - hitPos.Z;
        if (snapDx * snapDx + snapDz * snapDz > NearbyCoverArrivalSnapMargin * NearbyCoverArrivalSnapMargin)
        {
            return false;
        }

        float searchDx = navCand.X - actorPos.X;
        float searchDz = navCand.Z - actorPos.Z;
        if (searchDx * searchDx + searchDz * searchDz > Ai.NearbyCoverSearchRadius * Ai.NearbyCoverSearchRadius)
        {
            return false;
        }

        var candVec3 = new Vec3(navCand.X, 0.0f, navCand.Z);
        if (!Ai.IsCoverAlignedWithThreat(candVec3, threatPos, grade, coverSlotNormal))
        {
            return false;
        }

        var path = NavigationServer3D.MapGetPath(mapRid, navFrom, navCand, true);
        if (path.Length < 2)
        {
            return false;
        }

        var pathEnd = path[path.Length - 1];
        float endDx = pathEnd.X - navCand.X;
        float endDz = pathEnd.Z - navCand.Z;
        if (endDx * endDx + endDz * endDz > NearbyCoverMaxNavProjectionOffset * NearbyCoverMaxNavProjectionOffset)
        {
            return false;
        }

        float pathLength = 0.0f;
        for (int i = 1; i < path.Length; i++)
        {
            float segDx = path[i].X - path[i - 1].X;
            float segDz = path[i].Z - path[i - 1].Z;
            pathLength += Mathf.Sqrt(segDx * segDx + segDz * segDz);
            if (pathLength > NearbyCoverMaxPathLength)
            {
                return false;
            }
        }

        candidate = new NearbyCoverCandidate(candVec3, grade, coverSlotNormal);
        return true;
    }

    private static CoverGrade SampleTargetCover(PhysicsDirectSpaceState3D spaceState, Vector3 observerPos, Vector3 targetPos)
    {
        var toObserver = observerPos - targetPos;
        toObserver.Y = 0.0f;
        if (toObserver.LengthSquared() < 1e-6f)
        {
            return CoverGrade.None;
        }

        var dir = toObserver.Normalized();
        var waistTarget = targetPos + new Vector3(0.0f, WaistHeight, 0.0f);
        var waistProbe = waistTarget + dir * CoverCheckRadius;
        var coverQuery = PhysicsRayQueryParameters3D.Create(waistProbe, waistTarget, CoverLayer | ObstacleLayer);
        coverQuery.HitFromInside = true;
        var hit = spaceState.IntersectRay(coverQuery);
        if (hit.Count == 0 ||
            !hit.TryGetValue("collider", out var colliderVariant) ||
            !TryGetCollisionLayer(colliderVariant.AsGodotObject(), out var collisionLayer))
        {
            return CoverGrade.None;
        }

        if ((collisionLayer & ObstacleLayer) != 0)
        {
            return CoverGrade.High;
        }

        if ((collisionLayer & CoverLayer) != 0)
        {
            return CoverGrade.Partial;
        }

        return CoverGrade.None;
    }

    private static bool TryGetCollisionLayer(GodotObject obj, out uint collisionLayer)
    {
        if (obj is CollisionObject3D collisionObject)
        {
            collisionLayer = collisionObject.CollisionLayer;
            return true;
        }

        if (obj is GridMap gridMap)
        {
            collisionLayer = gridMap.CollisionLayer;
            return true;
        }

        collisionLayer = 0u;
        return false;
    }

    private AdjacentCoverEntryDto[] SampleAdjacentCover(SimulationSnapshotDto snapshot)
    {
        var world3d = _navigationRegion?.GetWorld3D() ?? GetViewport()?.FindWorld3D();
        if (world3d == null)
        {
            return System.Array.Empty<AdjacentCoverEntryDto>();
        }

        var spaceState = world3d.DirectSpaceState;
        var entries = new List<AdjacentCoverEntryDto>(snapshot.Soldiers.Length + snapshot.Patrol.Length);

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            if (soldier.Hp > 0 && TrySampleActorCover(spaceState, soldier.Id, soldier.Position, out var entry))
            {
                entries.Add(entry);
            }
        }

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Hp > 0 &&
                patrol.Posture != PatrolPostureKind.EscapedOffMap &&
                TrySampleActorCover(spaceState, patrol.Id, patrol.Position, out var entry))
            {
                entries.Add(entry);
            }
        }

        return entries.ToArray();
    }

    private static bool TrySampleActorCover(
        PhysicsDirectSpaceState3D spaceState,
        string actorId,
        Vec3 position,
        out AdjacentCoverEntryDto entry)
    {
        float groundY = SampleTerrainHeight(spaceState, position.X, position.Z);
        var origin = new Vector3(position.X, groundY + CoverSampleHeight, position.Z);
        float bestDistSq = float.MaxValue;
        CoverGrade bestGrade = CoverGrade.None;
        Vector3 bestNormal = Vector3.Zero;

        for (int i = 0; i < CoverProbeDirections.Length; i++)
        {
            var dir = CoverProbeDirections[i];
            var query = PhysicsRayQueryParameters3D.Create(
                origin,
                origin + dir * AdjacentCoverRadius,
                CoverLayer | ObstacleLayer);
            var hit = spaceState.IntersectRay(query);
            if (hit.Count == 0 ||
                !hit.TryGetValue("collider", out var colliderVariant) ||
                !TryGetCollisionLayer(colliderVariant.AsGodotObject(), out var collisionLayer))
            {
                continue;
            }

            var hitPos = hit["position"].AsVector3();
            float distSq = origin.DistanceSquaredTo(hitPos);
            if (distSq >= bestDistSq)
            {
                continue;
            }

            var grade = (collisionLayer & ObstacleLayer) != 0
                ? CoverGrade.High
                : CoverGrade.Partial;

            var hitNormal = hit["normal"].AsVector3();
            // CoverSlot.Normal points from the actor toward the cover obstacle (-hitNormal on XZ).
            var toCover = new Vector3(-hitNormal.X, 0.0f, -hitNormal.Z);
            if (toCover.LengthSquared() < 1e-6f)
            {
                toCover = dir;
            }
            else
            {
                toCover = toCover.Normalized();
            }

            bestDistSq = distSq;
            bestGrade = grade;
            bestNormal = toCover;
        }

        if (bestGrade == CoverGrade.None)
        {
            entry = default;
            return false;
        }

        entry = new AdjacentCoverEntryDto(actorId, bestGrade, new Vec3(bestNormal.X, 0.0f, bestNormal.Z));
        return true;
    }
}
