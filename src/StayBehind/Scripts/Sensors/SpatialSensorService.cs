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

    public static bool ShouldProbeNearbyCoverForPatrol(
        PatrolGoalKind patrolGoal,
        PatrolMemberSnapshotDto patrol)
    {
        if (patrol.Hp <= 0
            || patrol.Posture == PatrolPostureKind.Routing
            || patrol.Posture == PatrolPostureKind.FallingBack
            || patrol.Posture == PatrolPostureKind.RunningOffMap
            || patrol.Posture == PatrolPostureKind.EscapedOffMap)
        {
            return false;
        }

        if (patrol.IsSeekingRadioCover)
        {
            return true;
        }

        if (patrolGoal == PatrolGoalKind.WaypointPatrol)
        {
            return false;
        }

        return patrol.Awareness >= 1.0f || patrol.Posture == PatrolPostureKind.Engaging;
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
            snapshot.Patrol == null ||
            snapshot.Patrol.Length == 0 ||
            snapshot.IsPatrolRouted ||
            _navigationRegion == null)
        {
            return System.Array.Empty<NearbyCoverEntryDto>();
        }

        if (snapshot.PatrolGoal == PatrolGoalKind.WaypointPatrol)
        {
            bool anySeekingRadioCover = false;
            for (int i = 0; i < snapshot.Patrol.Length; i++)
            {
                if (ShouldProbeNearbyCoverForPatrol(snapshot.PatrolGoal, snapshot.Patrol[i]))
                {
                    anySeekingRadioCover = true;
                    break;
                }
            }

            if (!anySeekingRadioCover)
            {
                return System.Array.Empty<NearbyCoverEntryDto>();
            }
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
            if (!ShouldProbeNearbyCoverForPatrol(snapshot.PatrolGoal, patrol))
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
}
