using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Sensors;

public partial class SpatialSensorService : Node
{
    public const uint TerrainLayer = 1u;
    public const uint SoldierLayer = 2u;
    public const uint ObstacleLayer = 4u;
    public const uint PatrolLayer = 8u;
    public const uint CoverLayer = 16u;
    public const float EyeHeight = 1.5f;
    public const float KneelingHeight = 0.85f;
    public const float WaistHeight = 0.7f;
    public const float CoverCheckRadius = 1.6f;
    public const float CoverSampleHeight = 0.6f;
    public const float AdjacentCoverRadius = 1.45f;
    public const string DroneObserverId = "drone";
    public const float DroneAltitude = 12.0f;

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

    [Export]
    public NodePath NavigationRegionPath { get; set; } = new("../NavigationRegion3D");

    private NavigationRegion3D _navigationRegion;
    private SensorSnapshotDto _lastSampledSnapshot;

    public override void _Ready()
    {
        _navigationRegion = GetNode<NavigationRegion3D>(NavigationRegionPath);
        if (_navigationRegion.NavigationMesh != null && _navigationRegion.NavigationMesh.GetPolygonCount() == 0)
        {
            _navigationRegion.BakeNavigationMesh(false);
        }
    }

    public static float SampleTerrainHeight(PhysicsDirectSpaceState3D spaceState, float x, float z)
    {
        if (spaceState == null)
        {
            return 0.0f;
        }

        var query = PhysicsRayQueryParameters3D.Create(
            new Vector3(x, 20.0f, z),
            new Vector3(x, -20.0f, z),
            TerrainLayer);
        var hit = spaceState.IntersectRay(query);
        if (hit.Count > 0 && hit.TryGetValue("position", out var posVariant))
        {
            return posVariant.AsVector3().Y;
        }

        return 0.0f;
    }

    private PhysicsDirectSpaceState3D GetSpaceState()
    {
        var world3d = _navigationRegion?.GetWorld3D() ?? GetViewport()?.FindWorld3D();
        return world3d?.DirectSpaceState;
    }

    private static Vector3 SnapToTerrain(PhysicsDirectSpaceState3D spaceState, Vec3 pos)
    {
        return new Vector3(pos.X, SampleTerrainHeight(spaceState, pos.X, pos.Z), pos.Z);
    }

    private static Vector3 SnapToTerrain(PhysicsDirectSpaceState3D spaceState, Vector3 pos)
    {
        return new Vector3(pos.X, SampleTerrainHeight(spaceState, pos.X, pos.Z), pos.Z);
    }

    public SensorSnapshotDto Sample(SimulationSnapshotDto snapshot)
    {
        var sightlineEntries = SampleSightlines(snapshot);
        var navEntries = SampleNavSteers(snapshot, sightlineEntries);
        var coverEntries = SampleAdjacentCover(snapshot);
        var sensorSnapshot = new SensorSnapshotDto(navEntries, sightlineEntries, coverEntries);
        _lastSampledSnapshot = sensorSnapshot;
        return sensorSnapshot;
    }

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

    private NavSteerEntryDto[] SampleNavSteers(
        SimulationSnapshotDto snapshot,
        SightlineEntryDto[] sightlineEntries)
    {
        var entries = new List<NavSteerEntryDto>();
        if (_navigationRegion == null)
        {
            return entries.ToArray();
        }

        var mapRid = _navigationRegion.GetNavigationMap();
        if (!mapRid.IsValid || NavigationServer3D.MapGetIterationId(mapRid) == 0)
        {
            return entries.ToArray();
        }

        var spaceState = GetSpaceState();

        foreach (var soldier in snapshot.Soldiers)
        {
            if (soldier.Hp <= 0)
            {
                continue;
            }

            Vector3 to;
            if (soldier.OrderKind == OrderKind.MoveTo)
            {
                to = SnapToTerrain(spaceState, soldier.MoveTarget);
            }
            else if (soldier.OrderKind == OrderKind.AttackTarget &&
                     TryGetLivingPatrolPosition(snapshot, soldier.AttackTargetId, out var targetPos))
            {
                to = SnapToTerrain(spaceState, targetPos);
            }
            else if (soldier.OrderKind == OrderKind.ReviveAlly &&
                     TryGetDownedSoldierPosition(snapshot, soldier.ReviveTargetId, out var allyPos))
            {
                to = SnapToTerrain(spaceState, allyPos);
            }
            else if (soldier.OrderKind == OrderKind.Extract && snapshot.HasBergenCache)
            {
                to = SnapToTerrain(spaceState, snapshot.BergenCachePosition);
            }
            else
            {
                continue;
            }

            var from = SnapToTerrain(spaceState, soldier.Position);
            entries.Add(new NavSteerEntryDto(soldier.Id, ComputeNavSteer(mapRid, from, to)));
        }

        foreach (var patrol in snapshot.Patrol)
        {
            if (patrol.Hp <= 0)
            {
                continue;
            }

            Vector3 to;
            if (patrol.Posture == PatrolPostureKind.Routing)
            {
                to = SnapToTerrain(spaceState, snapshot.PatrolRetreatExit);
            }
            else if (patrol.Posture == PatrolPostureKind.Engaging &&
                     TryGetNearestVisibleSoldierPosition(
                         snapshot,
                         sightlineEntries,
                         patrol.Id,
                         out var soldierTargetPos))
            {
                to = SnapToTerrain(spaceState, soldierTargetPos);
            }
            else if (patrol.Posture == PatrolPostureKind.Patrolling && patrol.HasWaypoint)
            {
                to = SnapToTerrain(spaceState, patrol.CurrentWaypoint);
            }
            else
            {
                continue;
            }

            var from = SnapToTerrain(spaceState, patrol.Position);
            entries.Add(new NavSteerEntryDto(patrol.Id, ComputeNavSteer(mapRid, from, to)));
        }

        return entries.ToArray();
    }

    private static Vec3 ComputeNavSteer(Rid mapRid, Vector3 from, Vector3 to)
    {
        var path = NavigationServer3D.MapGetPath(mapRid, from, to, true);
        if (path.Length < 2)
        {
            return new Vec3(0.0f, 0.0f, 0.0f);
        }

        Vector3 delta = Vector3.Zero;
        for (int i = 1; i < path.Length; i++)
        {
            var candidate = path[i] - from;
            candidate.Y = 0.0f;
            bool isLast = i == path.Length - 1;
            if (isLast || candidate.LengthSquared() > 0.0025f)
            {
                delta = candidate;
                break;
            }
        }

        if (delta.LengthSquared() > 1e-6f)
        {
            var dir = delta.Normalized();
            return new Vec3(dir.X, dir.Y, dir.Z);
        }

        return new Vec3(0.0f, 0.0f, 0.0f);
    }

    private static bool TryGetNearestVisibleSoldierPosition(
        SimulationSnapshotDto snapshot,
        SightlineEntryDto[] sightlineEntries,
        string patrolId,
        out Vector3 position)
    {
        float bestDistance = float.MaxValue;
        bool found = false;
        Vector3 bestPos = Vector3.Zero;

        for (int i = 0; i < sightlineEntries.Length; i++)
        {
            var entry = sightlineEntries[i];
            if (!entry.HasLineOfSight || entry.ObserverId != patrolId || entry.Distance >= bestDistance)
            {
                continue;
            }

            for (int j = 0; j < snapshot.Soldiers.Length; j++)
            {
                var soldier = snapshot.Soldiers[j];
                if (soldier.Id == entry.TargetId && soldier.Hp > 0)
                {
                    bestDistance = entry.Distance;
                    bestPos = new Vector3(soldier.Position.X, soldier.Position.Y, soldier.Position.Z);
                    found = true;
                    break;
                }
            }
        }

        position = bestPos;
        return found;
    }

    private static bool TryGetLivingPatrolPosition(
        SimulationSnapshotDto snapshot,
        string patrolId,
        out Vector3 position)
    {
        if (!string.IsNullOrEmpty(patrolId))
        {
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                var patrol = snapshot.Patrol[i];
                if (patrol.Id == patrolId && patrol.Hp > 0)
                {
                    position = new Vector3(patrol.Position.X, patrol.Position.Y, patrol.Position.Z);
                    return true;
                }
            }
        }

        position = Vector3.Zero;
        return false;
    }

    private static bool TryGetDownedSoldierPosition(
        SimulationSnapshotDto snapshot,
        string allyId,
        out Vector3 position)
    {
        if (!string.IsNullOrEmpty(allyId))
        {
            for (int i = 0; i < snapshot.Soldiers.Length; i++)
            {
                var soldier = snapshot.Soldiers[i];
                if (soldier.Id == allyId && soldier.Hp <= 0)
                {
                    position = new Vector3(soldier.Position.X, soldier.Position.Y, soldier.Position.Z);
                    return true;
                }
            }
        }

        position = Vector3.Zero;
        return false;
    }

    private SightlineEntryDto[] SampleSightlines(SimulationSnapshotDto snapshot)
    {
        bool droneAirborne =
            snapshot.HasDrone &&
            snapshot.Drone.FlightMode != DroneFlightMode.Grounded &&
            snapshot.Drone.Battery > 0.0f;

        if (snapshot.Patrol.Length == 0 || (snapshot.Soldiers.Length == 0 && !droneAirborne))
        {
            return System.Array.Empty<SightlineEntryDto>();
        }

        var world3d = _navigationRegion?.GetWorld3D() ?? GetViewport()?.FindWorld3D();
        if (world3d == null)
        {
            return System.Array.Empty<SightlineEntryDto>();
        }

        var spaceState = world3d.DirectSpaceState;
        int droneCount = droneAirborne ? snapshot.Patrol.Length : 0;
        var entries = new List<SightlineEntryDto>(snapshot.Soldiers.Length * snapshot.Patrol.Length * 2 + droneCount);

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            var soldierPos = SnapToTerrain(spaceState, soldier.Position);
            bool isKneeling = soldier.Stance == SoldierStance.Kneeling;
            float soldierHeight = isKneeling ? KneelingHeight : EyeHeight;
            var fromEye = soldierPos + new Vector3(0.0f, soldierHeight, 0.0f);
            uint losMask = isKneeling
                ? TerrainLayer | ObstacleLayer | CoverLayer
                : TerrainLayer | ObstacleLayer;

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                var patrol = snapshot.Patrol[j];
                var patrolPos = SnapToTerrain(spaceState, patrol.Position);
                var toEye = patrolPos + new Vector3(0.0f, EyeHeight, 0.0f);
                float distance = soldierPos.DistanceTo(patrolPos);

                bool hasLos;
                if (fromEye.DistanceSquaredTo(toEye) < 1e-6f)
                {
                    hasLos = true;
                }
                else
                {
                    var query = PhysicsRayQueryParameters3D.Create(fromEye, toEye, losMask);
                    var hit = spaceState.IntersectRay(query);
                    hasLos = hit.Count == 0;
                }

                var patrolCoverGrade = CoverGrade.None;
                var soldierCoverGrade = CoverGrade.None;
                if (hasLos && distance > 0.25f)
                {
                    patrolCoverGrade = SampleTargetCover(spaceState, soldierPos, patrolPos);
                    soldierCoverGrade = SampleTargetCover(spaceState, patrolPos, soldierPos);
                }

                entries.Add(new SightlineEntryDto(soldier.Id, patrol.Id, hasLos, patrolCoverGrade, distance));
                entries.Add(new SightlineEntryDto(patrol.Id, soldier.Id, hasLos, soldierCoverGrade, distance));
            }
        }

        if (droneAirborne)
        {
            var droneGroundPos = new Vector3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z);
            var droneAirPos = new Vector3(snapshot.Drone.Position.X, DroneAltitude, snapshot.Drone.Position.Z);

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                var patrol = snapshot.Patrol[j];
                var patrolPos = SnapToTerrain(spaceState, patrol.Position);
                var toEye = patrolPos + new Vector3(0.0f, EyeHeight, 0.0f);
                float distance = droneGroundPos.DistanceTo(new Vector3(patrolPos.X, 0.0f, patrolPos.Z));

                var query = PhysicsRayQueryParameters3D.Create(droneAirPos, toEye, TerrainLayer | ObstacleLayer);
                var hit = spaceState.IntersectRay(query);
                bool hasLos = hit.Count == 0;

                entries.Add(new SightlineEntryDto(DroneObserverId, patrol.Id, hasLos, CoverGrade.None, distance));
            }
        }

        return entries.ToArray();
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
            if (patrol.Hp > 0 && TrySampleActorCover(spaceState, patrol.Id, patrol.Position, out var entry))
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
