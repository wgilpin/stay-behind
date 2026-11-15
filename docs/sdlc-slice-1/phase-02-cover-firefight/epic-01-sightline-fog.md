# Epic 01 — Jolt 3D Sightlines and Patrol Fog of War

**Phase:** 02 Sightlines, Cover, and Firefight
**Goal:** Seed the Russian patrol in `SimulationState`, sample Jolt 3D pairwise sightlines in `SpatialSensorService.cs`, and hide or reveal enemy patrol actors through squad fog of war.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, `FarmsteadSlice1` spawns a six-member Russian patrol alongside the four stay-behind squadmates. Each unpaused physics tick, `SpatialSensorService.cs` samples Jolt 3D line-of-sight rays between squad soldiers and patrol members, passing `Sightlines` into `StayBehind.Core`. Patrol members remain invisible in fog of war while occluded behind full-height obstacles like `FarmShed` or beyond sight range, and dynamically appear as soon as at least one living squad soldier establishes an unobstructed sightline.

## Acceptance criteria

- **AC-1** — Given a scenario configuration containing four squad spawns and six patrol spawns, when `Interop.CreateScenario` initializes the state, then `ToSnapshot` exposes four holding squad soldiers and six patrol members at `Hp = 100` with `IsSpotted = false` before sightlines are sampled.
- **AC-2** — Given sampled `Sightlines` in `SensorSnapshotDto`, when at least one living (`Hp > 0`) squad soldier has `HasLineOfSight = true` to a patrol member within `MaxSightRange`, then `Interop.Step` marks that patrol member `IsSpotted = true` in the snapshot, and marks it `IsSpotted = false` again on any subsequent tick where all squad sightlines are blocked or out of range.
- **AC-3** — Given a squad where the only soldier with geometric `HasLineOfSight = true` to a patrol member has `Hp = 0` while all living (`Hp > 0`) squadmates have `HasLineOfSight = false`, when `Interop.Step` runs, then the patrol member remains `IsSpotted = false`.
- **AC-4** — Given the Phase 01 test suite and Epic 01 sightline tests, when `dotnet test tests/StayBehind.Core.Tests` runs, then all tests compile and pass and `StayBehind.Core` retains zero assembly reference to `GodotSharp`.
- **AC-5** — Given `godot --path src/StayBehind` running `FarmsteadSlice1.tscn`, when patrol members spawn behind `FarmShed` and across the farmyard, then occluded patrol actors are hidden on launch, appear immediately when a squad soldier walks onto a clear Jolt 3D sightline, and hide again when all squad sightlines break.

## Tests

- `SightlineFogTests.CreateScenario_seeds_patrol_members_unspotted_at_full_hp` — verifies patrol seeding and default `IsSpotted = false` snapshot projection (`AC-1`).
- `SightlineFogTests.Patrol_member_is_spotted_iff_any_living_soldier_has_LOS_within_range` — verifies spotting turns true within `MaxSightRange` when any living squadmate has LOS and returns to false when occluded or beyond range (`AC-2`).
- `SightlineFogTests.Downed_zero_hp_soldier_does_not_contribute_sightlines` — verifies `0` HP squadmates cannot spot enemies (`AC-3`).
- `InteropSeamTests.Core_assembly_has_zero_GodotSharp_references` — verifies `StayBehind.Core` remains pure F# alongside all existing Phase 01 tests (`AC-4`).
- `Manual: DC-2 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies Jolt 3D occlusion behind `FarmShed` and dynamic patrol fog-of-war reveal/hide (`AC-5`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Actors/PatrolActor.tscn`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/SightlineFogTests.fs`

## Out of scope

Cover snapping, weapon firing and HP damage (`Epic 02`), right-click `AttackTarget` enemy orders (`Epic 03`), and patrol waypoint/combat/rout AI (`Epic 04`).

## Notes

- Follow [ADR 0001](../../adr/0001-fsharp-core-sensor-snapshot.md): keep `SensorSnapshotDto` constructor overloads backwards-compatible (retaining `SensorSnapshotDto(NavSteerEntryDto[])` alongside a constructor accepting `SightlineEntryDto[]`) so existing Phase 01 tests continue compiling cleanly.
- Define clean Jolt 3D physics layers in `project.godot` and `FarmsteadSlice1.tscn` now so later epics build on them without re-layering: Layer 1 (`1u`) = `Terrain`, Layer 2 (`2u`) = `Soldiers`, Layer 3 (`4u`) = `Obstacles` (full sightline blockers such as `FarmShed`), Layer 4 (`8u`) = `Patrol` (`PatrolActor/SelectionBody` with `actor_id` metadata), and Layer 5 (`16u`) = `Cover` (waist/chest-high hedgerows and stone walls that grant directional cover in `Epic 02` without blocking eye-level LOS).
- Eye-level LOS rays in `SpatialSensorService.cs` (e.g., `Y = 1.5f` between actor positions) should query `Terrain | Obstacles` (`1u | 4u`) for `HasLineOfSight` and also check `Cover` (`16u`) near the target to populate `CoverGrade` (`None | Partial | High`) ready for `Epic 02`.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `StayBehind.Core` (`Domain.fs`, `Simulation.fs`, `Interop.fs`) with `PatrolMemberState.IsSpotted`, `CoverGrade`, `SightlineSample`, `MaxSightRange` (`DefaultMaxSightRange = 28.0f`), pairwise `SensorSnapshot.Sightlines`, patrol seeding in `Simulation.createScenario`, and living-soldier (`Hp > 0`) LOS spotting evaluation in `Simulation.step`.
- Kept `SensorSnapshotDto(NavSteerEntryDto[])`, `SimulationSnapshotDto(float32, SoldierSnapshotDto[])`, and `ScenarioConfigDto` backwards-compatible while adding `SightlineEntryDto`, `PatrolMemberSnapshotDto`, `PatrolSpawnDto`, `PatrolScenarioConfigDto`, `Interop.DefaultPatrolConfig`, and `Interop.CreatePatrolScenario`.
- Defined physics layers 4 (`Patrol`) and 5 (`Cover`) in `project.godot`, moved `HedgerowNorth`, `HedgerowEast`, `StoneWallWest`, and `StoneWallSouth` to layer `16` (`Cover`) in `FarmsteadSlice1.tscn`, and kept `FarmShed` on layer `4` (`Obstacles`).
- Created `PatrolActor.tscn` and `FogOfWarRenderer.cs`, updated `SpatialSensorService.cs` to sample Jolt 3D pairwise eye-level LOS (`Terrain | Obstacles`) and waist-height `CoverGrade` (`Cover | Obstacles`), updated `ActorPresenter.cs` to spawn patrol nodes and apply fog-of-war visibility, and updated `SimulationHost.cs` to initialize the 4-soldier + 6-patrol scenario.

### Tests added

- `tests/StayBehind.Core.Tests/SightlineFogTests.fs`:
  - `SightlineFogTests.CreateScenario_seeds_patrol_members_unspotted_at_full_hp` (`AC-1`)
  - `SightlineFogTests.Patrol_member_is_spotted_iff_any_living_soldier_has_LOS_within_range` (`AC-2`)
  - `SightlineFogTests.Downed_zero_hp_soldier_does_not_contribute_sightlines` (`AC-3`)

### Suite result

- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:    18, Skipped:     0, Total:    18, Duration: 24 ms - StayBehind.Core.Tests.dll (net10.0)`
- Headless Godot 4.7.2 verification (`HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/51d47651-b9b6-4110-9bc0-9e12c29822f9/scratch/verify_dc2.gd`) -> exited 0 (`INITIAL_FOW_OK: patrol-1..3 visible, patrol-4..6 hidden`, `REVEAL_OK: patrol-4..6 revealed when soldier-1 gained LOS past FarmShed`, `REHIDE_OK: patrol-4..6 hidden again after LOS broke`) (`AC-5` / `DC-2`).

### Deviations from the plan

- Added `PatrolScenarioConfigDto` and `Interop.CreatePatrolScenario` (plus `Interop.DefaultPatrolConfig`) alongside the existing `ScenarioConfigDto` record and `Interop.CreateScenario` instead of modifying `ScenarioConfigDto` in place, so existing Phase 01 tests constructing `ScenarioConfigDto` record literals continue compiling without edits.

### Follow-ups

- None.

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `SightlineFogTests.CreateScenario_seeds_patrol_members_unspotted_at_full_hp` |
| AC-2 | yes | `SightlineFogTests.Patrol_member_is_spotted_iff_any_living_soldier_has_LOS_within_range` |
| AC-3 | yes | `SightlineFogTests.Downed_zero_hp_soldier_does_not_contribute_sightlines` |
| AC-4 | yes | `InteropSeamTests.Core_assembly_has_zero_GodotSharp_references` |
| AC-5 | yes | `Manual: DC-2 walkthrough (test-plan.md)` (`verify_dc2.gd` passed) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
