using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Sensors;

public partial class SpatialSensorService
{
    public readonly struct CorpseSightlinePair
    {
        public CorpseSightlinePair(PatrolMemberSnapshotDto patrol, LootNodeSnapshotDto corpseNode)
        {
            Patrol = patrol;
            CorpseNode = corpseNode;
        }

        public PatrolMemberSnapshotDto Patrol { get; }
        public LootNodeSnapshotDto CorpseNode { get; }
    }

    public readonly struct PatrolMateSightlinePair
    {
        public PatrolMateSightlinePair(PatrolMemberSnapshotDto observer, PatrolMemberSnapshotDto comrade)
        {
            Observer = observer;
            Comrade = comrade;
        }

        public PatrolMemberSnapshotDto Observer { get; }
        public PatrolMemberSnapshotDto Comrade { get; }
    }

    /// <summary>
    /// Computes the worst-case ground detection envelope across bergen and snow modifiers.
    /// </summary>
    public static float ComputeGroundSightlineEnvelope(float effectiveSightRange)
    {
        return Mathf.Max(0.0f, effectiveSightRange)
            * Ai.BergenDetectionRangeMultiplier
            * Weather.SnowTrackDetectionMultiplier;
    }

    /// <summary>
    /// Computes the bidirectional detection envelope for a soldier-patrol pair.
    /// </summary>
    public static float ComputePairSightlineEnvelope(
        SimulationSnapshotDto snapshot,
        SoldierSnapshotDto soldier)
    {
        if (snapshot == null)
        {
            return 0.0f;
        }

        float baseSight = Mathf.Max(0.0f, snapshot.EffectiveSightRange);
        if (soldier.PrimaryWeapon == PrimaryWeaponKind.Suppressed22Lr)
        {
            float opticSight = Acoustics.Varmint22LrRangeMeters * Weather.sightMultiplier(snapshot.Weather);
            baseSight = Mathf.Max(baseSight, opticSight);
        }

        float floodlightMult = snapshot.HasActiveFloodlights ? snapshot.MaxFloodlightSightMultiplier : 1.0f;
        float soldierDetectionRange = ComputeSoldierDetectionRange(snapshot, soldier) * floodlightMult;
        return Mathf.Max(baseSight, soldierDetectionRange);
    }

    /// <summary>
    /// Selects living non-escaped patrol and undiscovered corpse pairs within 0.25x ground-concealment range.
    /// </summary>
    public static CorpseSightlinePair[] SelectUndiscoveredCorpseSightlinePairs(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null
            || snapshot.Patrol == null
            || snapshot.LootNodes == null
            || snapshot.Patrol.Length == 0
            || snapshot.LootNodes.Length == 0
            || snapshot.EffectiveSightRange <= 0.0f)
        {
            return System.Array.Empty<CorpseSightlinePair>();
        }

        float corpseDetectionRange = Ai.effectiveCorpseDetectionRange(snapshot.EffectiveSightRange) * (snapshot.HasActiveFloodlights ? snapshot.MaxFloodlightSightMultiplier : 1.0f);
        if (corpseDetectionRange <= 0.0f)
        {
            return System.Array.Empty<CorpseSightlinePair>();
        }

        var pairs = new List<CorpseSightlinePair>();
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var patrol = snapshot.Patrol[i];
            if (patrol.Hp <= 0 || patrol.Posture == PatrolPostureKind.EscapedOffMap)
            {
                continue;
            }

            for (int j = 0; j < snapshot.LootNodes.Length; j++)
            {
                var node = snapshot.LootNodes[j];
                if (node.Kind != LootNodeKind.Corpse || node.IsCorpseDiscovered)
                {
                    continue;
                }

                if (ShouldSampleSightlinePair(patrol.Position, node.Position, corpseDetectionRange))
                {
                    pairs.Add(new CorpseSightlinePair(patrol, node));
                }
            }
        }

        return pairs.ToArray();
    }

    /// <summary>
    /// Selects living non-escaped patrol-mate (observer, comrade) pairs within EffectiveSightRange
    /// whose comrade lies inside the observer's active vision cone.
    /// </summary>
    public static PatrolMateSightlinePair[] SelectLivingPatrolMateSightlinePairs(SimulationSnapshotDto snapshot)
    {
        if (snapshot == null
            || snapshot.Patrol == null
            || snapshot.Patrol.Length < 2
            || snapshot.EffectiveSightRange <= 0.0f)
        {
            return System.Array.Empty<PatrolMateSightlinePair>();
        }

        float maxRange = snapshot.EffectiveSightRange;
        var pairs = new List<PatrolMateSightlinePair>();
        for (int i = 0; i < snapshot.Patrol.Length; i++)
        {
            var observer = snapshot.Patrol[i];
            if (observer.Hp <= 0 || observer.Posture == PatrolPostureKind.EscapedOffMap)
            {
                continue;
            }

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                if (i == j)
                {
                    continue;
                }

                var comrade = snapshot.Patrol[j];
                if (comrade.Hp <= 0
                    || comrade.Posture == PatrolPostureKind.EscapedOffMap
                    || observer.Id == comrade.Id)
                {
                    continue;
                }

                if (!ShouldSampleSightlinePair(observer.Position, comrade.Position, maxRange))
                {
                    continue;
                }

                float distance = Vec3Module.distance(observer.Position, comrade.Position);
                if (AiVision.isTargetInPatrolVisionCone(
                        observer.Position,
                        observer.Facing,
                        comrade.Position,
                        distance,
                        maxRange))
                {
                    pairs.Add(new PatrolMateSightlinePair(observer, comrade));
                }
            }
        }

        return pairs.ToArray();
    }

    /// <summary>
    /// Returns true when the horizontal XZ separation between observer and target falls within the detection envelope.
    /// </summary>
    public static bool ShouldSampleSightlinePair(
        Vec3 observerPos,
        Vec3 targetPos,
        float maxDetectionEnvelope)
    {
        if (maxDetectionEnvelope <= 0.0f)
        {
            return false;
        }

        float dx = targetPos.X - observerPos.X;
        float dz = targetPos.Z - observerPos.Z;
        return dx * dx + dz * dz <= maxDetectionEnvelope * maxDetectionEnvelope;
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

    /// <summary>
    /// True when the XZ segment between two points passes within a live smoke cloud's radius.
    /// </summary>
    public static bool IsSegmentThroughSmoke(SimulationSnapshotDto snapshot, Vec3 a, Vec3 b)
    {
        var clouds = snapshot?.SmokeClouds;
        if (clouds == null)
        {
            return false;
        }

        for (int i = 0; i < clouds.Length; i++)
        {
            if (AmbushOrdnance.segmentCrossesCloud(a, b, clouds[i].Center, clouds[i].Radius))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Updates the patrol pursuit-hold table for one patrol/soldier pair and returns whether the patrol keeps LOS.
    /// A pair whose sightline crosses a smoke cloud never holds or gains LOS.
    /// </summary>
    public static bool ResolvePatrolPursuitLos(
        Dictionary<(string PatrolId, string SoldierId), float> pursuitExpiries,
        SimulationSnapshotDto snapshot,
        PatrolMemberSnapshotDto patrol,
        SoldierSnapshotDto soldier,
        bool hasLos,
        float distance,
        bool patrolCanDetect,
        float effectiveWeaponRange)
    {
        bool patrolHasLos = hasLos;
        bool patrolAlerted =
            snapshot.PatrolGoal == PatrolGoalKind.WaypointPatrol ||
            patrol.Awareness >= 1.0f ||
            patrol.Posture == PatrolPostureKind.Engaging;
        var pursuitKey = (patrol.Id, soldier.Id);
        if (soldier.Hp <= 0 || patrol.Hp <= 0 || snapshot.IsPatrolRouted || !patrolAlerted ||
            IsSegmentThroughSmoke(snapshot, soldier.Position, patrol.Position))
        {
            pursuitExpiries.Remove(pursuitKey);
        }
        else if (hasLos && patrolCanDetect)
        {
            pursuitExpiries[pursuitKey] = snapshot.ElapsedSeconds + PatrolPursuitHoldSeconds;
        }
        else if (!hasLos &&
                 distance > effectiveWeaponRange &&
                 patrolCanDetect &&
                 pursuitExpiries.TryGetValue(pursuitKey, out float expiry))
        {
            if (snapshot.ElapsedSeconds <= expiry)
            {
                patrolHasLos = true;
            }
            else
            {
                pursuitExpiries.Remove(pursuitKey);
            }
        }

        return patrolHasLos;
    }

    private SightlineEntryDto[] SampleSightlines(SimulationSnapshotDto snapshot)
    {
        bool droneAirborne =
            snapshot.HasDrone &&
            snapshot.Drone.FlightMode != DroneFlightMode.Grounded &&
            snapshot.Drone.Battery > 0.0f;

        var corpsePairs = SelectUndiscoveredCorpseSightlinePairs(snapshot);
        var matePairs = SelectLivingPatrolMateSightlinePairs(snapshot);
        if (snapshot.Patrol.Length == 0
            || (snapshot.Soldiers.Length == 0 && !droneAirborne && corpsePairs.Length == 0 && matePairs.Length == 0))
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
        var entries = new List<SightlineEntryDto>(
            snapshot.Soldiers.Length * snapshot.Patrol.Length * 2 + droneCount + corpsePairs.Length + matePairs.Length);
        float effectiveWeaponRange = Mathf.Min(Combat.DefaultWeaponRange, snapshot.EffectiveSightRange);

        for (int i = 0; i < snapshot.Soldiers.Length; i++)
        {
            var soldier = snapshot.Soldiers[i];
            var soldierPos = SnapToTerrain(spaceState, soldier.Position);
            float soldierHeight = GetSightlineEyeHeight(soldier.Stance);
            var fromEye = soldierPos + new Vector3(0.0f, soldierHeight, 0.0f);
            uint losMask = GetSightlineCollisionMask(soldier.Stance);
            float soldierDetectionRange = ComputeSoldierDetectionRange(snapshot, soldier);
            float pairEnvelope = ComputePairSightlineEnvelope(snapshot, soldier);

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                var patrol = snapshot.Patrol[j];
                if (patrol.Posture == PatrolPostureKind.EscapedOffMap)
                {
                    _patrolPursuitExpiries.Remove((patrol.Id, soldier.Id));
                    continue;
                }

                if (!ShouldSampleSightlinePair(soldier.Position, patrol.Position, pairEnvelope))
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

                bool patrolCanDetect = IsPatrolDetectingSoldier(snapshot, patrol, soldier, distance, soldierDetectionRange);
                bool patrolHasLos = ResolvePatrolPursuitLos(
                    _patrolPursuitExpiries,
                    snapshot,
                    patrol,
                    soldier,
                    hasLos,
                    distance,
                    patrolCanDetect,
                    effectiveWeaponRange);

                entries.Add(new SightlineEntryDto(soldier.Id, patrol.Id, hasLos, patrolCoverGrade, distance));
                entries.Add(new SightlineEntryDto(patrol.Id, soldier.Id, patrolHasLos, soldierCoverGrade, distance));
            }
        }

        if (droneAirborne)
        {
            var droneGroundPos = new Vector3(snapshot.Drone.Position.X, 0.0f, snapshot.Drone.Position.Z);
            var droneAirPos = new Vector3(snapshot.Drone.Position.X, DroneAltitude, snapshot.Drone.Position.Z);
            float droneReconRadius = Mathf.Max(0.0f, snapshot.Drone.ReconRadius);

            for (int j = 0; j < snapshot.Patrol.Length; j++)
            {
                var patrol = snapshot.Patrol[j];
                if (patrol.Posture == PatrolPostureKind.EscapedOffMap)
                {
                    continue;
                }

                if (!ShouldSampleSightlinePair(snapshot.Drone.Position, patrol.Position, droneReconRadius))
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

        for (int i = 0; i < corpsePairs.Length; i++)
        {
            var pair = corpsePairs[i];
            var patrolPos = SnapToTerrain(spaceState, pair.Patrol.Position);
            var corpsePos = SnapToTerrain(spaceState, pair.CorpseNode.Position);
            var fromEye = patrolPos + new Vector3(0.0f, EyeHeight, 0.0f);
            var toCorpse = corpsePos + new Vector3(0.0f, ProneHeight, 0.0f);
            float distance = patrolPos.DistanceTo(corpsePos);

            bool hasLos;
            if (fromEye.DistanceSquaredTo(toCorpse) < 1e-6f)
            {
                hasLos = true;
            }
            else
            {
                var query = PhysicsRayQueryParameters3D.Create(fromEye, toCorpse, TerrainLayer | ObstacleLayer);
                var hit = spaceState.IntersectRay(query);
                hasLos = hit.Count == 0;
            }

            entries.Add(new SightlineEntryDto(pair.Patrol.Id, pair.CorpseNode.Id, hasLos, CoverGrade.None, distance));
        }

        for (int i = 0; i < matePairs.Length; i++)
        {
            var pair = matePairs[i];
            var observerPos = SnapToTerrain(spaceState, pair.Observer.Position);
            var comradePos = SnapToTerrain(spaceState, pair.Comrade.Position);
            var fromEye = observerPos + new Vector3(0.0f, EyeHeight, 0.0f);
            var toEye = comradePos + new Vector3(0.0f, EyeHeight, 0.0f);
            float distance = observerPos.DistanceTo(comradePos);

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

            entries.Add(new SightlineEntryDto(pair.Observer.Id, pair.Comrade.Id, hasLos, CoverGrade.None, distance));
        }

        return entries.ToArray();
    }
}
