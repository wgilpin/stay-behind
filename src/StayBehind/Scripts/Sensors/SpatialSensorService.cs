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
    public const uint InteractablesLayer = 32u;
    public const float EyeHeight = 1.5f;
    public const float KneelingHeight = 0.85f;
    public const float ProneHeight = 0.30f;
    public const float WaistHeight = 0.7f;
    public const float CoverCheckRadius = 1.6f;
    public const float CoverSampleHeight = 0.6f;
    public const float AdjacentCoverRadius = 1.45f;
    public const string DroneObserverId = "drone";
    public const float DroneAltitude = 12.0f;
    private const float NavVerticalProjectionHalfExtent = 20.0f;
    private const float MinWaypointAdvanceDistSq = 0.000025f;
    private const float OffMeshRejoinThresholdSq = 0.0004f;
    private const float OffMeshArrivalMarginSq = 0.5625f;
    private const float PatrolPursuitHoldSeconds = 4.0f;
    private const float NearbyCoverStandOff = 0.70f;
    private const float NearbyCoverBackProbeDepth = 2.6f;
    private const float NearbyCoverMaxNavProjectionOffset = 0.75f;
    private const float NearbyCoverMaxPathLength = 14.0f;
    private const float NearbyCoverArrivalSnapMargin = 1.30f;

    private static readonly Vector3[] NearbyCoverProbeDirections = BuildNearbyCoverProbeDirections(16);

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

    public static float GetSightlineEyeHeight(SoldierStance stance)
    {
        return stance switch
        {
            SoldierStance.Prone => ProneHeight,
            SoldierStance.Kneeling => KneelingHeight,
            _ => EyeHeight,
        };
    }

    public static uint GetSightlineCollisionMask(SoldierStance stance)
    {
        return stance != SoldierStance.Standing
            ? TerrainLayer | ObstacleLayer | CoverLayer
            : TerrainLayer | ObstacleLayer;
    }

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
    private readonly Dictionary<(string PatrolId, string SoldierId), float> _patrolPursuitExpiries = new();
    private float _lastSampledElapsedSeconds = -1.0f;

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

    public static Vector3 ProjectToNavMesh(Rid mapRid, float x, float z)
    {
        return NavigationServer3D.MapGetClosestPointToSegment(
            mapRid,
            new Vector3(x, NavVerticalProjectionHalfExtent, z),
            new Vector3(x, -NavVerticalProjectionHalfExtent, z),
            false);
    }

    public SensorSnapshotDto Sample(SimulationSnapshotDto snapshot)
    {
        if (_lastSampledElapsedSeconds >= 0.0f && snapshot.ElapsedSeconds < _lastSampledElapsedSeconds - 1e-4f)
        {
            _patrolPursuitExpiries.Clear();
        }

        _lastSampledElapsedSeconds = snapshot.ElapsedSeconds;

        var sightlineEntries = SampleSightlines(snapshot);
        var navEntries = SampleNavSteers(snapshot, sightlineEntries);
        var coverEntries = SampleAdjacentCover(snapshot);
        var nearbyCoverEntries = SampleNearbyCover(snapshot, sightlineEntries, coverEntries);
        var sensorSnapshot = new SensorSnapshotDto(navEntries, sightlineEntries, coverEntries, nearbyCoverEntries);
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

    public static bool TryResolveSoldierNavTarget(
        SimulationSnapshotDto snapshot,
        SoldierSnapshotDto soldier,
        out Vec3 target)
    {
        target = new Vec3(0.0f, 0.0f, 0.0f);
        if (snapshot == null || soldier.Hp <= 0)
        {
            return false;
        }

        if (soldier.OrderKind == OrderKind.MoveTo)
        {
            target = soldier.MoveTarget;
            return true;
        }

        if (soldier.OrderKind == OrderKind.AttackTarget &&
            TryGetLivingPatrolPosition(snapshot, soldier.AttackTargetId, out var targetPos))
        {
            target = targetPos;
            return true;
        }

        if (soldier.OrderKind == OrderKind.ReviveAlly &&
            TryGetDownedSoldierPosition(snapshot, soldier.ReviveTargetId, out var allyPos))
        {
            target = allyPos;
            return true;
        }

        if (soldier.OrderKind == OrderKind.Extract && snapshot.HasBergenCache)
        {
            target = snapshot.BergenCachePosition;
            return true;
        }

        if (soldier.OrderKind == OrderKind.Interact &&
            TryGetLootNodePosition(snapshot, soldier.InteractTargetId, out var lootPos))
        {
            target = lootPos;
            return true;
        }

        if (soldier.OrderKind == OrderKind.RetreatMapEdge)
        {
            target = Simulation.DefaultMapEdgeRetreatTarget;
            return true;
        }

        return false;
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
            if (!TryResolveSoldierNavTarget(snapshot, soldier, out var toPos))
            {
                continue;
            }

            entries.Add(new NavSteerEntryDto(soldier.Id, ComputeNavSteer(mapRid, spaceState, soldier.Position, toPos)));
        }

        float effectiveWeaponRange = Mathf.Min(Combat.DefaultWeaponRange, snapshot.EffectiveSightRange);

        foreach (var patrol in snapshot.Patrol)
        {
            if (patrol.Hp <= 0 || patrol.Posture == PatrolPostureKind.EscapedOffMap)
            {
                continue;
            }

            if (!TryResolvePatrolNavTarget(snapshot, sightlineEntries, patrol, effectiveWeaponRange, out var toPos))
            {
                continue;
            }

            entries.Add(new NavSteerEntryDto(patrol.Id, ComputeNavSteer(mapRid, spaceState, patrol.Position, toPos)));
        }

        return entries.ToArray();
    }

    public static bool TryResolvePatrolNavTarget(
        SimulationSnapshotDto snapshot,
        SightlineEntryDto[] sightlineEntries,
        PatrolMemberSnapshotDto patrol,
        float effectiveWeaponRange,
        out Vec3 toPos)
    {
        if (patrol.Hp <= 0 || patrol.Posture == PatrolPostureKind.EscapedOffMap)
        {
            toPos = default;
            return false;
        }

        if (snapshot.IsPatrolRouted ||
            patrol.Posture == PatrolPostureKind.Routing ||
            patrol.Posture == PatrolPostureKind.RunningOffMap)
        {
            toPos = snapshot.PatrolRetreatExit;
            return true;
        }

        if (patrol.Posture == PatrolPostureKind.FallingBack)
        {
            if (!patrol.HasMoveTarget)
            {
                toPos = default;
                return false;
            }

            toPos = patrol.MoveTarget;
            return true;
        }

        bool isTacticalGoal = snapshot.PatrolGoal != PatrolGoalKind.WaypointPatrol;
        if (isTacticalGoal)
        {
            if (patrol.ShockRemainingSeconds > 0.0f && !patrol.HasMoveTarget)
            {
                toPos = default;
                return false;
            }

            if (!patrol.HasMoveTarget)
            {
                toPos = default;
                return false;
            }

            toPos = patrol.MoveTarget;
            return true;
        }

        if (TryGetNearestVisibleSoldierPosition(
                snapshot,
                sightlineEntries,
                patrol,
                out var soldierTargetPos,
                out float sightDistance))
        {
            if (sightDistance <= effectiveWeaponRange)
            {
                toPos = default;
                return false;
            }

            toPos = soldierTargetPos;
            return true;
        }

        if (patrol.HasMoveTarget)
        {
            toPos = patrol.MoveTarget;
            return true;
        }

        toPos = default;
        return false;
    }

    public NearbyCoverEntryDto[] SampleNearbyCover(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null || _navigationRegion == null)
        {
            return System.Array.Empty<NearbyCoverEntryDto>();
        }

        var sightlines = SampleSightlines(snapshot);
        var adjacentCover = SampleAdjacentCover(snapshot);
        return SampleNearbyCover(snapshot, sightlines, adjacentCover);
    }

    private NearbyCoverEntryDto[] SampleNearbyCover(
        SimulationSnapshotDto snapshot,
        SightlineEntryDto[] sightlineEntries,
        AdjacentCoverEntryDto[] adjacentCoverEntries)
    {
        if (snapshot == null ||
            snapshot.PatrolGoal == PatrolGoalKind.WaypointPatrol ||
            snapshot.IsPatrolRouted ||
            _navigationRegion == null)
        {
            return System.Array.Empty<NearbyCoverEntryDto>();
        }

        var mapRid = _navigationRegion.GetNavigationMap();
        if (!mapRid.IsValid || NavigationServer3D.MapGetIterationId(mapRid) == 0)
        {
            return System.Array.Empty<NearbyCoverEntryDto>();
        }

        var spaceState = GetSpaceState();
        if (spaceState == null)
        {
            return System.Array.Empty<NearbyCoverEntryDto>();
        }

        var adjacentByActor = new Dictionary<string, AdjacentCoverEntryDto>(adjacentCoverEntries.Length);
        for (int i = 0; i < adjacentCoverEntries.Length; i++)
        {
            adjacentByActor[adjacentCoverEntries[i].ActorId] = adjacentCoverEntries[i];
        }

        var reservedPositions = new List<Vec3>();
        var requests = new List<CoverAssignmentRequest>();

        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Hp <= 0
                || patrol.Posture == PatrolPostureKind.Routing
                || patrol.Posture == PatrolPostureKind.FallingBack
                || patrol.Posture == PatrolPostureKind.RunningOffMap
                || patrol.Posture == PatrolPostureKind.EscapedOffMap)
            {
                continue;
            }

            bool isAlerted = patrol.Awareness >= 1.0f || patrol.Posture == PatrolPostureKind.Engaging;
            if (!isAlerted)
            {
                continue;
            }

            if (!TryGetPatrolThreatPosition(snapshot, sightlineEntries, patrol, out var threatPos))
            {
                continue;
            }

            if (adjacentByActor.TryGetValue(patrol.Id, out var adj) &&
                Ai.IsCoverAlignedWithThreat(patrol.Position, threatPos, adj.Grade, adj.Normal))
            {
                reservedPositions.Add(patrol.Position);
                continue;
            }

            var candidates = CollectNearbyCoverCandidates(mapRid, spaceState, patrol.Position, threatPos);
            if (candidates.Length == 0)
            {
                continue;
            }

            bool hasPreferred = patrol.HasMoveTarget && patrol.Posture == PatrolPostureKind.Engaging;
            requests.Add(new CoverAssignmentRequest(
                patrol.Id,
                patrol.Position,
                threatPos,
                hasPreferred,
                patrol.MoveTarget,
                candidates));
        }

        if (requests.Count == 0)
        {
            return System.Array.Empty<NearbyCoverEntryDto>();
        }

        var assigned = Ai.assignNonOverlappingNearbyCoverWithReserved(
            Ai.NearbyCoverMinSeparation,
            reservedPositions.ToArray(),
            requests.ToArray());

        if (assigned.Length == 0)
        {
            return System.Array.Empty<NearbyCoverEntryDto>();
        }

        var result = new NearbyCoverEntryDto[assigned.Length];
        for (int i = 0; i < assigned.Length; i++)
        {
            result[i] = new NearbyCoverEntryDto(
                assigned[i].ActorId,
                assigned[i].Position,
                assigned[i].Grade,
                assigned[i].Normal);
        }

        return result;
    }

    private static bool TryGetPatrolThreatPosition(
        SimulationSnapshotDto snapshot,
        SightlineEntryDto[] sightlineEntries,
        PatrolMemberSnapshotDto patrol,
        out Vec3 threatPos)
    {
        if (sightlineEntries != null &&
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

    private static float ComputeSoldierDetectionRange(
        SimulationSnapshotDto snapshot,
        SoldierSnapshotDto soldier)
    {
        float bergenMultiplier = soldier.CarryingBergen ? Ai.BergenDetectionRangeMultiplier : 1.0f;
        float stanceMultiplier = soldier.Stance switch
        {
            SoldierStance.Kneeling => Ai.KneelingDetectionRangeMultiplier,
            SoldierStance.Prone => Ai.ProneDetectionRangeMultiplier,
            _ => 1.0f
        };
        float weatherMultiplier = Weather.patrolDetectionMultiplier(snapshot.Weather);
        return snapshot.EffectiveSightRange * bergenMultiplier * stanceMultiplier * weatherMultiplier;
    }

    public static bool IsPatrolDetectingSoldier(
        SimulationSnapshotDto snapshot,
        PatrolMemberSnapshotDto patrol,
        SoldierSnapshotDto soldier,
        float distance,
        float soldierDetectionRange)
    {
        if (snapshot.PatrolGoal == PatrolGoalKind.WaypointPatrol)
        {
            return distance >= 0.0f && distance <= soldierDetectionRange;
        }

        return Ai.isTargetInPatrolVisionCone(
            patrol.Position,
            patrol.Facing,
            soldier.Position,
            distance,
            soldierDetectionRange);
    }

    private static bool TryGetNearestVisibleSoldierPosition(
        SimulationSnapshotDto snapshot,
        SightlineEntryDto[] sightlineEntries,
        PatrolMemberSnapshotDto patrol,
        out Vec3 position,
        out float sightDistance)
    {
        float bestDistance = float.MaxValue;
        string bestSoldierId = null;
        bool found = false;
        Vec3 bestPos = new Vec3(0.0f, 0.0f, 0.0f);

        for (int i = 0; i < sightlineEntries.Length; i++)
        {
            var entry = sightlineEntries[i];
            if (!entry.HasLineOfSight || entry.ObserverId != patrol.Id || entry.Distance < 0.0f)
            {
                continue;
            }

            for (int j = 0; j < snapshot.Soldiers.Length; j++)
            {
                var soldier = snapshot.Soldiers[j];
                if (soldier.Id == entry.TargetId && soldier.Hp > 0)
                {
                    float detectionRange = ComputeSoldierDetectionRange(snapshot, soldier);
                    if (IsPatrolDetectingSoldier(snapshot, patrol, soldier, entry.Distance, detectionRange) &&
                        (entry.Distance < bestDistance ||
                         (Mathf.IsEqualApprox(entry.Distance, bestDistance) &&
                          string.CompareOrdinal(soldier.Id, bestSoldierId) < 0)))
                    {
                        bestDistance = entry.Distance;
                        bestSoldierId = soldier.Id;
                        bestPos = soldier.Position;
                        found = true;
                    }

                    break;
                }
            }
        }

        position = bestPos;
        sightDistance = found ? bestDistance : float.MaxValue;
        return found;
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
        float effectiveWeaponRange = Mathf.Min(Combat.DefaultWeaponRange, snapshot.EffectiveSightRange);

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            var soldierPos = SnapToTerrain(spaceState, soldier.Position);
            float soldierHeight = GetSightlineEyeHeight(soldier.Stance);
            var fromEye = soldierPos + new Vector3(0.0f, soldierHeight, 0.0f);
            uint losMask = GetSightlineCollisionMask(soldier.Stance);
            float soldierDetectionRange = ComputeSoldierDetectionRange(snapshot, soldier);

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                var patrol = snapshot.Patrol[j];
                if (patrol.Posture == PatrolPostureKind.EscapedOffMap)
                {
                    _patrolPursuitExpiries.Remove((patrol.Id, soldier.Id));
                    continue;
                }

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

                bool patrolHasLos = hasLos;
                bool patrolCanDetect = IsPatrolDetectingSoldier(snapshot, patrol, soldier, distance, soldierDetectionRange);
                bool patrolAlerted =
                    snapshot.PatrolGoal == PatrolGoalKind.WaypointPatrol ||
                    patrol.Awareness >= 1.0f ||
                    patrol.Posture == PatrolPostureKind.Engaging;
                var pursuitKey = (patrol.Id, soldier.Id);
                if (soldier.Hp <= 0 || patrol.Hp <= 0 || snapshot.IsPatrolRouted || !patrolAlerted)
                {
                    _patrolPursuitExpiries.Remove(pursuitKey);
                }
                else if (hasLos && patrolCanDetect)
                {
                    _patrolPursuitExpiries[pursuitKey] = snapshot.ElapsedSeconds + PatrolPursuitHoldSeconds;
                }
                else if (!hasLos &&
                         distance > effectiveWeaponRange &&
                         patrolCanDetect &&
                         _patrolPursuitExpiries.TryGetValue(pursuitKey, out float expiry))
                {
                    if (snapshot.ElapsedSeconds <= expiry)
                    {
                        patrolHasLos = true;
                    }
                    else
                    {
                        _patrolPursuitExpiries.Remove(pursuitKey);
                    }
                }

                entries.Add(new SightlineEntryDto(soldier.Id, patrol.Id, hasLos, patrolCoverGrade, distance));
                entries.Add(new SightlineEntryDto(patrol.Id, soldier.Id, patrolHasLos, soldierCoverGrade, distance));
            }
        }

        if (droneAirborne)
        {
            var droneGroundPos = new Vector3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z);
            var droneAirPos = new Vector3(snapshot.Drone.Position.X, DroneAltitude, snapshot.Drone.Position.Z);

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                var patrol = snapshot.Patrol[j];
                if (patrol.Posture == PatrolPostureKind.EscapedOffMap)
                {
                    continue;
                }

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

    private static bool TryGetLootNodePosition(SimulationSnapshotDto snapshot, string nodeId, out Vec3 pos)
    {
        if (snapshot?.LootNodes != null && !string.IsNullOrEmpty(nodeId))
        {
            for (int i = 0; i < snapshot.LootNodes.Length; i++)
            {
                var node = snapshot.LootNodes[i];
                if (node.Id == nodeId && node.Contents != null && node.Contents.Length > 0)
                {
                    pos = node.Position;
                    return true;
                }
            }
        }

        pos = default;
        return false;
    }
}
