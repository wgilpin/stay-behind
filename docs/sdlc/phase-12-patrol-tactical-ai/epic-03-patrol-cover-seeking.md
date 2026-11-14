# Epic 03 — Nearby Cover-Seeking and Open-Ground Kneeling

**Phase:** 12 Patrol Goals, Awareness, and Fallback AI
**Goal:** Let alerted and engaging Russian patrol members scramble to non-overlapping nearby cover (`~6–8m`) aligned against `KnownThreatPosition`, or drop into a `Kneeling` firing posture when caught in open ground.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, alerted Russian patrol members no longer stand upright in the open trading shots or running straight down the barrel when cover is a few steps away. Each unpaused tick, `SpatialSensorService.SampleNearbyCover` probes walkable Jolt `CoverLayer | ObstacleLayer` standpoints within `~6–8m` of alerted/engaging patrol members lacking aligned `AdjacentCover`, selecting reachable positions on the sheltered side of stone walls, hedgerows, troughs, hay bales, or building corners (`dot(coverNormal, toThreat) > Combat.CoverAlignmentThreshold`) while reserving chosen standpoints (`>= 1.2m` apart) so multiple enemies spread along cover instead of stacking on one spot. In `StayBehind.Core`, an alerted/engaging patrol member without aligned `AdjacentCover` sets `MoveTarget` to its `SensorSnapshot.NearbyCover` position, scrambles there, and snaps into directional cover on arrival; if no `NearbyCover` exists and the enemy is fighting in open ground, it drops to `SoldierStance.Kneeling` (`0.85m` crouch pose with ranged `CoverGrade.Partial` hit reduction when fired upon by the squad).

## Acceptance criteria

- **AC-1** — Given an alerted/engaging patrol member lacking aligned `AdjacentCover` against `KnownThreatPosition` (or visible target) and a reachable `NearbyCover` entry within `8.0m` whose `CoverSlot.Normal` aligns toward the threat (`dot > 0.35`), when `Simulation.step` runs, then the patrol member sets `HasMoveTarget = true` (`MoveTarget = coverPos`), advances along `NavSteer` to `coverPos`, snaps into directional `Cover` on arrival, and engages from cover.
- **AC-2** — Given multiple alerted patrol members near the same wall or hedgerow segment, when `SpatialSensorService` (and pure cover-assignment helper logic) selects `NearbyCover` candidates, then assigned cover standpoints maintain at least `1.2m` XZ separation so patrol members spread across distinct cover slots rather than stacking on identical coordinates.
- **AC-3** — Given an engaging patrol member within weapon range in open ground with neither aligned `AdjacentCover` nor `NearbyCover`, when `Simulation.step` runs, then the patrol member adopts `Stance = SoldierStance.Kneeling`, `Combat.resolveSoldierShot` / hit-probability calculation grants ranged `Kneeling` open-ground targets without cover a low-silhouette hit-chance reduction (or crouch profile), and `ActorPresenter` renders the patrol rig in lowered crouch/cover posture.
- **AC-4** — Given existing 1-, 2-, and 3-argument `SensorSnapshotDto` constructors used across Phase 01–11 tests, when `NearbyCoverEntryDto[]` is added as an optional 4th parameter on `SensorSnapshotDto` and wired into `SpatialSensorService.Sample`, then all existing `SensorSnapshotDto` call sites remain source- and binary-compatible with `NearbyCover = Map.empty` by default.

## Tests

- `PatrolCoverSeekingTests.Alerted_patrol_scrambles_to_NearbyCover_aligned_against_KnownThreatPosition_and_snaps_on_arrival` — proves `NearbyCover` selection, `MoveTarget` scramble movement, arrival snap, and directional cover protection (`AC-1`).
- `PatrolCoverSeekingTests.NearbyCover_assigns_distinct_non_overlapping_standpoints_across_patrol_members` — proves `>= 1.2m` deconfliction so multiple patrol members take adjacent wall cells instead of stacking (`AC-2`).
- `PatrolCoverSeekingTests.Open_ground_patrol_without_NearbyCover_drops_to_Kneeling_with_ranged_partial_cover_floor` — proves open-ground `SoldierStance.Kneeling` fallback, reduced hit probability vs standing open targets, and `ActorPresenter` crouch presentation (`AC-3`).
- `PatrolCoverSeekingTests.SpatialSensorService_SampleNearbyCover_and_MoveTarget_nav_steering_are_wired` — proves 4-arg `SensorSnapshotDto` compatibility, `SpatialSensorService.SampleNearbyCover` Jolt/navmesh candidate filtering, and unified `MoveTarget` navigation steering (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PatrolCoverSeekingTests.fs`

## Out of scope

`60 HP` two-hit patrol durability, `2+` casualty fallback-and-regroup to deeper farmstead rally points, and replacing the `>50%` rout rule with `100%` full-wipe extraction (Epic 04).

## Notes

- Preserve existing `CoverCombatTests` and `SquadRoeTests` exact hit-probability math for `Standing` patrol targets (`CoverGrade.None` -> `0.80 - 0.20 * rangeRatio`); apply open-ground `Kneeling` posture and its ranged silhouette modifier (`e.g. 0.75x` hit multiplier when `CoverGrade.None` and `distance >= 4.0m`) specifically when a tactical patrol member adopts `SoldierStance.Kneeling` in open ground.
- Once initial contact-shock freeze (`~0.35s` flinch) clears, a shocked patrol member with `NearbyCover` can begin scrambling to cover during the remainder of its shock window while still holding fire until `ShockRemainingSeconds` reaches `0.0`.
