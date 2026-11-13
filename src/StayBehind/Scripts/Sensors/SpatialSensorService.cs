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
    public const float WaistHeight = 0.7f;
    public const float CoverCheckRadius = 1.6f;
    public const float CoverSampleHeight = 0.6f;
    public const float AdjacentCoverRadius = 1.45f;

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

    public override void _Ready()
    {
        _navigationRegion = GetNode<NavigationRegion3D>(NavigationRegionPath);
        if (_navigationRegion.NavigationMesh != null && _navigationRegion.NavigationMesh.GetPolygonCount() == 0)
        {
            _navigationRegion.BakeNavigationMesh(false);
        }
    }

    public SensorSnapshotDto Sample(SimulationSnapshotDto snapshot)
    {
        var navEntries = SampleNavSteers(snapshot);
        var sightlineEntries = SampleSightlines(snapshot);
        var coverEntries = SampleAdjacentCover(snapshot);
        return new SensorSnapshotDto(navEntries, sightlineEntries, coverEntries);
    }

    private NavSteerEntryDto[] SampleNavSteers(SimulationSnapshotDto snapshot)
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

        foreach (var soldier in snapshot.Soldiers)
        {
            if (soldier.Hp <= 0)
            {
                continue;
            }

            Vector3 to;
            if (soldier.OrderKind == OrderKind.MoveTo)
            {
                to = new Vector3(soldier.MoveTarget.X, soldier.MoveTarget.Y, soldier.MoveTarget.Z);
            }
            else if (soldier.OrderKind == OrderKind.AttackTarget &&
                     TryGetLivingPatrolPosition(snapshot, soldier.AttackTargetId, out var targetPos))
            {
                to = targetPos;
            }
            else
            {
                continue;
            }

            var from = new Vector3(soldier.Position.X, soldier.Position.Y, soldier.Position.Z);
            var path = NavigationServer3D.MapGetPath(mapRid, from, to, true);

            if (path.Length < 2)
            {
                entries.Add(new NavSteerEntryDto(soldier.Id, new Vec3(0.0f, 0.0f, 0.0f)));
                continue;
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

            Vec3 steer;
            if (delta.LengthSquared() > 1e-6f)
            {
                var dir = delta.Normalized();
                steer = new Vec3(dir.X, dir.Y, dir.Z);
            }
            else
            {
                steer = new Vec3(0.0f, 0.0f, 0.0f);
            }

            entries.Add(new NavSteerEntryDto(soldier.Id, steer));
        }

        return entries.ToArray();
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

    private SightlineEntryDto[] SampleSightlines(SimulationSnapshotDto snapshot)
    {
        if (snapshot.Soldiers.Length == 0 || snapshot.Patrol.Length == 0)
        {
            return System.Array.Empty<SightlineEntryDto>();
        }

        var world3d = _navigationRegion?.GetWorld3D() ?? GetViewport()?.FindWorld3D();
        if (world3d == null)
        {
            return System.Array.Empty<SightlineEntryDto>();
        }

        var spaceState = world3d.DirectSpaceState;
        var entries = new List<SightlineEntryDto>(snapshot.Soldiers.Length * snapshot.Patrol.Length);

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            var soldierPos = new Vector3(soldier.Position.X, soldier.Position.Y, soldier.Position.Z);
            var fromEye = soldierPos + new Vector3(0.0f, EyeHeight, 0.0f);

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                var patrol = snapshot.Patrol[j];
                var patrolPos = new Vector3(patrol.Position.X, patrol.Position.Y, patrol.Position.Z);
                var toEye = patrolPos + new Vector3(0.0f, EyeHeight, 0.0f);
                float distance = soldierPos.DistanceTo(patrolPos);

                bool hasLos;
                if (fromEye.DistanceSquaredTo(toEye) < 1e-6f)
                {
                    hasLos = true;
                }
                else
                {
                    var query = PhysicsRayQueryParameters3D.Create(fromEye, toEye, TerrainLayer | ObstacleLayer);
                    var hit = spaceState.IntersectRay(query);
                    hasLos = hit.Count == 0;
                }

                var coverGrade = CoverGrade.None;
                if (hasLos && distance > 0.25f)
                {
                    coverGrade = SampleTargetCover(spaceState, soldierPos, patrolPos);
                }

                entries.Add(new SightlineEntryDto(soldier.Id, patrol.Id, hasLos, coverGrade, distance));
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
        var hit = spaceState.IntersectRay(coverQuery);
        if (hit.Count == 0 ||
            !hit.TryGetValue("collider", out var colliderVariant) ||
            colliderVariant.AsGodotObject() is not CollisionObject3D collider)
        {
            return CoverGrade.None;
        }

        if ((collider.CollisionLayer & ObstacleLayer) != 0)
        {
            return CoverGrade.High;
        }

        if ((collider.CollisionLayer & CoverLayer) != 0)
        {
            return CoverGrade.Partial;
        }

        return CoverGrade.None;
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
        var origin = new Vector3(position.X, position.Y + CoverSampleHeight, position.Z);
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
                colliderVariant.AsGodotObject() is not CollisionObject3D collider)
            {
                continue;
            }

            var hitPos = hit["position"].AsVector3();
            float distSq = origin.DistanceSquaredTo(hitPos);
            if (distSq >= bestDistSq)
            {
                continue;
            }

            var grade = (collider.CollisionLayer & ObstacleLayer) != 0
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
