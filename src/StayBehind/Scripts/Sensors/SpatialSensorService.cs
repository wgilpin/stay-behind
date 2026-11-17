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

        if (soldier.OrderKind == OrderKind.Extract)
        {
            if (snapshot.HasBaseEntrance)
            {
                target = snapshot.BaseEntranceZone.Center;
                return true;
            }

            if (snapshot.HasBergenCache)
            {
                target = snapshot.BergenCachePosition;
                return true;
            }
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
