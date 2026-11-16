using Godot;
using StayBehind.Core;
using System.Collections.Generic;

namespace StayBehind.Sensors;

public partial class SpatialSensorService
{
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

        float soldierDetectionRange = ComputeSoldierDetectionRange(snapshot, soldier);
        return Mathf.Max(Mathf.Max(0.0f, snapshot.EffectiveSightRange), soldierDetectionRange);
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

        return entries.ToArray();
    }
}
