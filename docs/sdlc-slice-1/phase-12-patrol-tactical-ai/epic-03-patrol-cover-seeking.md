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

---

## Build note — 2026-11-14

**Result:** green

### Tasks done

- Extended `Domain.fs` (`PatrolMemberState.ShockFlinchRemainingSeconds`, `SensorSnapshot.NearbyCover`) and `Interop.fs` (`NearbyCoverEntryDto`, backwards-compatible 4-arg `SensorSnapshotDto` overload alongside 1-, 2-, and 3-arg constructors, wired into `PreviewCommands` and `Step`).
- Added cover-alignment, deconfliction, and stand-off assignment helpers in `Ai.fs` (`NearbyCoverCandidate`, `CoverAssignmentRequest`, `CoverAssignmentResult`, `NearbyCoverSearchRadius = 8.0f`, `NearbyCoverMinSeparation = 1.2f`, `ContactShockInitialFlinchSeconds = 0.35f`, `isCoverAlignedWithThreat`, `IsCoverAlignedWithThreat`, `tryGetAlignedNearbyCover`, `assignNonOverlappingNearbyCoverWithReserved`, `assignNonOverlappingNearbyCover`) and updated `selectAutonomousPatrolTarget` to pass `target.Stance` into hit-probability evaluation.
- Updated `Simulation.fs` to track `ShockFlinchRemainingSeconds` (`0.35f` on ambush contact shock), scramble alerted/engaging tactical patrol members lacking aligned `AdjacentCover` along `NavSteer` to aligned `NearbyCover` within `8.0m` (including post-flinch during remaining shock while still holding fire) and snap into directional `Cover` on arrival, drop open-ground engaging tactical patrol members without nearby cover to `SoldierStance.Kneeling`, and pass `target.Stance` into `Combat.resolveShotWithAccuracyForStance`.
- Added `KneelingOpenGroundHitMultiplier = 0.75f` in `Combat.fs` inside `shotHitProbabilityForStance` when `targetStance = SoldierStance.Kneeling && cover = CoverGrade.None && distance >= ProneRangedCoverMinDistance` (leaving `Standing` hit math and `effectiveCoverGradeForStance` unchanged).
- Updated `SpatialSensorService.cs` with `SampleNearbyCover` (16-ray Jolt `CoverLayer | ObstacleLayer` probing + reverse-face thin-cover check, `ProjectToNavMesh` + `MapGetPath` walkability/reachability checks, aligned-ally reservation, and `Ai.assignNonOverlappingNearbyCoverWithReserved` deconfliction), 4-arg `SensorSnapshotDto` sampling, and `TryResolvePatrolNavTarget` for unified `MoveTarget` navigation steering (`ActorPresenter.cs` already handled lowered `Kneeling` crouch/cover presentation and `Cover` indicators without needing changes).

### Tests added

- `tests/StayBehind.Core.Tests/PatrolCoverSeekingTests.fs`: `PatrolCoverSeekingTests.Alerted_patrol_scrambles_to_NearbyCover_aligned_against_KnownThreatPosition_and_snaps_on_arrival`
- `tests/StayBehind.Core.Tests/PatrolCoverSeekingTests.fs`: `PatrolCoverSeekingTests.NearbyCover_assigns_distinct_non_overlapping_standpoints_across_patrol_members`
- `tests/StayBehind.Core.Tests/PatrolCoverSeekingTests.fs`: `PatrolCoverSeekingTests.Open_ground_patrol_without_NearbyCover_drops_to_Kneeling_with_ranged_partial_cover_floor`
- `tests/StayBehind.Core.Tests/PatrolCoverSeekingTests.fs`: `PatrolCoverSeekingTests.SpatialSensorService_SampleNearbyCover_and_MoveTarget_nav_steering_are_wired`

### Suite result

`/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests`:
`Passed!  - Failed:     0, Passed:   102, Skipped:     0, Total:   102, Duration: 99 ms - StayBehind.Core.Tests.dll (net10.0)`
(`/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln`: `Build succeeded. 0 Warning(s), 0 Error(s)`)

### Deviations from the plan

None.

### Follow-ups

None.

## Review — 2026-11-14

**Verdict:** pass

### Pass 1 — Conformance
- AC-1: `PatrolCoverSeekingTests.Alerted_patrol_scrambles_to_NearbyCover_aligned_against_KnownThreatPosition_and_snaps_on_arrival` — verified (`NearbyCover` threat alignment & `8.0m` radius, `MoveTarget` scramble via `NavSteer`, arrival cover snap, post-`0.35s`-flinch scramble while holding fire).
- AC-2: `PatrolCoverSeekingTests.NearbyCover_assigns_distinct_non_overlapping_standpoints_across_patrol_members` — verified (`>= 1.2m` non-overlapping deconfliction across multi-patrol requests + reserved cover slots + hysteresis).
- AC-3: `PatrolCoverSeekingTests.Open_ground_patrol_without_NearbyCover_drops_to_Kneeling_with_ranged_partial_cover_floor` — verified (`SoldierStance.Kneeling` open-ground posture, `0.75x` ranged silhouette reduction at `>= 4.0m`, `ActorPresenter` crouch animation/offset via `StayBehind.dll`).
- AC-4: `PatrolCoverSeekingTests.SpatialSensorService_SampleNearbyCover_and_MoveTarget_nav_steering_are_wired` — verified (`SensorSnapshotDto` 1–4 arg constructors, `SpatialSensorService.SampleNearbyCover`, `TryResolvePatrolNavTarget` on `StayBehind.dll`).
- Suite: `Passed!  - Failed:     0, Passed:   102, Skipped:     0, Total:   102, Duration: 91 ms - StayBehind.Core.Tests.dll (net10.0)`

### Pass 2 — Drift
None. `StayBehind.Core` stays pure F#, `SensorSnapshotDto` remains backwards-compatible, `FarmsteadSlice1.tscn` stays untouched (`ISS-4`), and no Epic 04 mechanics were added.

### Pass 3 — Correctness & Security
None. `assignNonOverlappingNearbyCoverWithReserved` guards null arrays and zero-length vectors, applies `HasPreferredPosition` hysteresis to prevent per-frame slot thrashing, and `Combat.shotHitProbabilityForStance` isolates `Kneeling` open-ground modifier from `Standing` and `Prone` paths.

### Follow-ups
None.
