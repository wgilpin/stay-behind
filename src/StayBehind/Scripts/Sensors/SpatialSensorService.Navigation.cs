using Godot;
using StayBehind.Core;

namespace StayBehind.Sensors;

public partial class SpatialSensorService
{
    public int GetLastAdjacentCoverGrade(string actorId)
    {
        if (_lastSampledSnapshot == null || string.IsNullOrEmpty(actorId))
        {
            return (int)CoverGrade.None;
        }

        var entries = _lastSampledSnapshot.AdjacentCover;
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].ActorId == actorId)
            {
                return (int)entries[i].Grade;
            }
        }

        return (int)CoverGrade.None;
    }

    public int GetLastSightlineTargetCover(string observerId, string targetId)
    {
        if (_lastSampledSnapshot == null ||
            string.IsNullOrEmpty(observerId) ||
            string.IsNullOrEmpty(targetId))
        {
            return (int)CoverGrade.None;
        }

        var entries = _lastSampledSnapshot.Sightlines;
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].ObserverId == observerId && entries[i].TargetId == targetId)
            {
                return (int)entries[i].TargetCover;
            }
        }

        return (int)CoverGrade.None;
    }

    private static bool HasObstacleBetween(
        PhysicsDirectSpaceState3D spaceState,
        float fromX,
        float fromZ,
        float toX,
        float toZ)
    {
        if (spaceState == null)
        {
            return false;
        }

        var a = new Vector3(fromX, SampleTerrainHeight(spaceState, fromX, fromZ) + WaistHeight, fromZ);
        var b = new Vector3(toX, SampleTerrainHeight(spaceState, toX, toZ) + WaistHeight, toZ);
        if (a.DistanceSquaredTo(b) < 1e-6f)
        {
            return false;
        }

        var query = PhysicsRayQueryParameters3D.Create(a, b, ObstacleLayer);
        query.HitFromInside = true;
        return spaceState.IntersectRay(query).Count > 0;
    }

    private static Vec3 ComputeNavSteer(
        Rid mapRid,
        PhysicsDirectSpaceState3D spaceState,
        Vec3 fromPos,
        Vec3 toPos)
    {
        var navFrom = ProjectToNavMesh(mapRid, fromPos.X, fromPos.Z);
        var navTo = ProjectToNavMesh(mapRid, toPos.X, toPos.Z);

        float toNavToDx = navTo.X - fromPos.X;
        float toNavToDz = navTo.Z - fromPos.Z;
        float toNavToDistSq = toNavToDx * toNavToDx + toNavToDz * toNavToDz;

        if (toNavToDistSq <= 0.0025f)
        {
            float rawDx = toPos.X - fromPos.X;
            float rawDz = toPos.Z - fromPos.Z;
            float rawDistSq = rawDx * rawDx + rawDz * rawDz;
            float targetOffMeshDx = toPos.X - navTo.X;
            float targetOffMeshDz = toPos.Z - navTo.Z;
            float targetOffMeshSq = targetOffMeshDx * targetOffMeshDx + targetOffMeshDz * targetOffMeshDz;

            if (rawDistSq > 1e-6f &&
                targetOffMeshSq <= OffMeshArrivalMarginSq &&
                !HasObstacleBetween(spaceState, fromPos.X, fromPos.Z, toPos.X, toPos.Z))
            {
                float invLen = 1.0f / Mathf.Sqrt(rawDistSq);
                return new Vec3(rawDx * invLen, 0.0f, rawDz * invLen);
            }

            return new Vec3(0.0f, 0.0f, 0.0f);
        }

        float offMeshDx = navFrom.X - fromPos.X;
        float offMeshDz = navFrom.Z - fromPos.Z;
        float offMeshDistSq = offMeshDx * offMeshDx + offMeshDz * offMeshDz;
        if (offMeshDistSq > OffMeshRejoinThresholdSq)
        {
            float invLen = 1.0f / Mathf.Sqrt(offMeshDistSq);
            return new Vec3(offMeshDx * invLen, 0.0f, offMeshDz * invLen);
        }

        var path = NavigationServer3D.MapGetPath(mapRid, navFrom, navTo, true);
        if (path.Length < 2)
        {
            return new Vec3(0.0f, 0.0f, 0.0f);
        }

        float deltaX = 0.0f;
        float deltaZ = 0.0f;
        for (int i = 1; i < path.Length; i++)
        {
            float cx = path[i].X - fromPos.X;
            float cz = path[i].Z - fromPos.Z;
            float lenSq = cx * cx + cz * cz;
            bool isLast = i == path.Length - 1;
            if (isLast || lenSq > MinWaypointAdvanceDistSq)
            {
                deltaX = cx;
                deltaZ = cz;
                break;
            }
        }

        float deltaLenSq = deltaX * deltaX + deltaZ * deltaZ;
        if (deltaLenSq > 1e-8f)
        {
            float invLen = 1.0f / Mathf.Sqrt(deltaLenSq);
            return new Vec3(deltaX * invLen, 0.0f, deltaZ * invLen);
        }

        return new Vec3(0.0f, 0.0f, 0.0f);
    }

    public Vector3 SampleNavSteerDirection(Vector3 fromPos, Vector3 toPos)
    {
        if (_navigationRegion == null)
        {
            return Vector3.Zero;
        }

        var mapRid = _navigationRegion.GetNavigationMap();
        if (!mapRid.IsValid || NavigationServer3D.MapGetIterationId(mapRid) == 0)
        {
            return Vector3.Zero;
        }

        var steer = ComputeNavSteer(
            mapRid,
            GetSpaceState(),
            new Vec3(fromPos.X, fromPos.Y, fromPos.Z),
            new Vec3(toPos.X, toPos.Y, toPos.Z));
        return new Vector3(steer.X, steer.Y, steer.Z);
    }

    private static bool TryGetLivingPatrolPosition(
        SimulationSnapshotDto snapshot,
        string patrolId,
        out Vec3 position)
    {
        if (!string.IsNullOrEmpty(patrolId))
        {
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                var patrol = snapshot.Patrol[i];
                if (patrol.Id == patrolId && patrol.Hp > 0 && patrol.Posture != PatrolPostureKind.EscapedOffMap)
                {
                    position = patrol.Position;
                    return true;
                }
            }
        }

        position = new Vec3(0.0f, 0.0f, 0.0f);
        return false;
    }

    private static bool TryGetDownedSoldierPosition(
        SimulationSnapshotDto snapshot,
        string allyId,
        out Vec3 position)
    {
        if (!string.IsNullOrEmpty(allyId))
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                var soldier = snapshot.Soldiers[i];
                if (soldier.Id == allyId && soldier.Hp <= 0)
                {
                    position = soldier.Position;
                    return true;
                }
            }
        }

        position = new Vec3(0.0f, 0.0f, 0.0f);
        return false;
    }

    public static bool TryGetInteractTargetPosition(SimulationSnapshotDto snapshot, string nodeId, out Vec3 pos)
    {
        if (snapshot != null && !string.IsNullOrEmpty(nodeId))
        {
            if (snapshot.LootNodes != null)
            {
                for (int i = 0; i < snapshot.LootNodes.Length; i++)
                {
                    var node = snapshot.LootNodes[i];
                    if (node.Id == nodeId)
                    {
                        if (node.Kind == LootNodeKind.CommsRelay)
                        {
                            if (snapshot.CanRigRelay)
                            {
                                pos = node.Position;
                                return true;
                            }

                            pos = default;
                            return false;
                        }

                        if (node.Contents != null && node.Contents.Length > 0)
                        {
                            pos = node.Position;
                            return true;
                        }
                    }
                }
            }

            if (snapshot.TacticalFixtures != null)
            {
                for (int i = 0; i < snapshot.TacticalFixtures.Length; i++)
                {
                    var fixture = snapshot.TacticalFixtures[i];
                    if (fixture.Id == nodeId &&
                        fixture.IsLocked &&
                        fixture.State == TacticalFixtureStateKind.Locked)
                    {
                        pos = fixture.Position;
                        return true;
                    }
                }
            }
        }

        pos = default;
        return false;
    }

    private static bool TryGetLootNodePosition(SimulationSnapshotDto snapshot, string nodeId, out Vec3 pos)
    {
        return TryGetInteractTargetPosition(snapshot, nodeId, out pos);
    }
}
