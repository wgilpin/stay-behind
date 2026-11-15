# Epic 01 — Patrol Goals (`Bivouac` and `VillageSweep`) and Campfire Recon

**Phase:** 12 Patrol Goals, Awareness, and Fallback AI
**Goal:** Seed the Russian patrol with `Bivouac` (campfire rest + perimeter sentries) and `VillageSweep` (southward building-dwell sweep) goals, per-member `Facing` and `MoveTarget`, 3D campfire presentation, and `P` sandbox goal switching.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, Russian patrols in Slice 1 follow coherent pre-contact tactical goals instead of generic aimless loops. Under `PatrolGoalKind.Bivouac` (seeded on `DefaultSlice1Config()`), a 3D campfire prop with warm glow renders in the northern farmyard clearing (`CampfirePosition`), three patrol members rest/kneel around the fire facing inward (`Facing` toward `CampfirePosition`), and three perimeter sentries walk northern farmstead loops with per-waypoint scan dwells (`DwellRemainingSeconds`) facing outward. Under `PatrolGoalKind.VillageSweep` (available via `Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)` and toggled live in the sandbox by pressing `P` / `cycle_patrol_goal`), all six patrol members start in the northern farmstead (`> 35m` from the squad at `t = 0`), advance southward through `BarnOutbuilding` and `FarmShed` thresholds, pause at building/yard waypoints to scan, and sweep toward the southern entry-lane wall. `SimulationSnapshotDto` and `PatrolMemberSnapshotDto` expose `PatrolGoal`, `HasCampfire`, `CampfirePosition`, `Facing`, `Stance`, `HasMoveTarget`, and `MoveTarget` so `SpatialSensorService` steers directly to `MoveTarget`, `ActorPresenter` aligns stationary patrol rigs to `Facing` and renders the campfire, `TacticalHud` displays `BIVOUAC` / `SWEEP`, and Phase 09 can later attach off-screen campfire/footstep audio without modifying `StayBehind.Core` or `Interop.fs`.

## Acceptance criteria

- **AC-1** — Given a `SimulationState` created with `PatrolGoalKind.Bivouac`, when stepped without squad contact, then `HasCampfire` is `true` at `CampfirePosition`, campfire-resting patrol members remain stationed around the fire in `Kneeling`/`Standing` rest with `Facing` oriented toward `CampfirePosition` (`HasMoveTarget = false` once in position), and perimeter sentries advance along their patrol waypoints, pause for `WaypointDwellSeconds` on arrival while facing outward from the fire, and resume walking when the dwell expires.
- **AC-2** — Given a `SimulationState` created with `PatrolGoalKind.VillageSweep`, when stepped without squad contact, then `HasCampfire` is `false`, all six patrol members start at northern spawns (`> 35m` from sunken-lane squad spawns at `t = 0`), advance southward across `BarnOutbuilding` and `FarmShed` yard/doorway inspection waypoints toward the southern wall/entry-lane sector, dwell for `WaypointDwellSeconds` at each waypoint before advancing, and update `Facing` along their active movement or scan direction.
- **AC-3** — Given `DefaultSlice1Config()` (`Bivouac`) and `CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)`, when validated against `FarmsteadSlice1.tscn`, then every patrol spawn, waypoint, `CampfirePosition`, and `PatrolRetreatExit` projects within `<= 0.6m` XZ onto baked `NavigationMesh_farmstead` triangles and clears `FarmShed`, `BarnOutbuilding` walls/box, `SunkenLaneBank`, and `CoverGridMap` cells, while legacy `CreatePatrolAiScenario` / `CreateSurvivalScenario` keep `PatrolGoalKind.WaypointPatrol` (`WaypointDwellSeconds = 0`) backwards compatibility.
- **AC-4** — Given `FarmsteadSlice1` running in Godot, when `HasCampfire` is `true` or `P` (`cycle_patrol_goal`) is pressed, then `ActorPresenter` instantiates/toggles a visible 3D campfire node at terrain-snapped `CampfirePosition` and orients stationary patrol rigs to `PatrolMemberSnapshotDto.Facing`, `SpatialSensorService.SampleNavSteers` steers unengaged patrol members to `MoveTarget`, `TacticalHud` displays `BIVOUAC` or `SWEEP` on `PatrolStatusLabel` (and `P Goal` on `ControlLegendLabel`), and `StayBehind.Core` retains zero `GodotSharp` references.

## Tests

- `PatrolGoalsTests.Bivouac_seeds_campfire_warmers_facing_fire_and_perimeter_sentries_with_scan_dwells` — proves `HasCampfire`, campfire-facing stationary/kneeling warmers, and sentry waypoint dwell/scan cycling (`AC-1`).
- `PatrolGoalsTests.VillageSweep_advances_patrol_southward_with_building_inspection_dwells_and_updates_Facing_and_MoveTarget` — proves `t = 0` `> 35m` separation, southward building-sweep progression, dwell timers, `MoveTarget`, and `Facing` updates (`AC-2`).
- `PatrolGoalsTests.Bivouac_and_VillageSweep_presets_project_onto_baked_navmesh_and_clear_obstacles_and_cover` — proves all spawns, waypoints, and `CampfirePosition` satisfy `NavigationMesh_farmstead` (`<= 0.6m` XZ) and obstacle/cover clearance invariants without re-baking `NavigationMesh_farmstead`, plus legacy `WaypointPatrol` zero-dwell compatibility (`AC-3`).
- `PatrolGoalsTests.Campfire_presentation_goal_cycle_hotkey_and_HUD_wiring_preserve_ADR_0001_boundary` — proves `project.godot` `cycle_patrol_goal` (`P`), `SimulationHost` goal cycling, `ActorPresenter` campfire + `Facing` orientation, `SpatialSensorService` `MoveTarget` steering, `TacticalHud` goal text, and zero `GodotSharp` references in `StayBehind.Core` (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs`

## Out of scope

Directional vision-cone filtering, gradual `Awareness` (`0.0..1.0`), gunshot contact-shock reaction delays (Epic 02), `SensorSnapshot.NearbyCover` cover-seeking (Epic 03), and `60 HP` two-hit durability, `2+` casualty fallback-and-regroup, and `100%` full-wipe extraction (Epic 04).

## Notes

- Keep `PatrolGoalKind.WaypointPatrol = 0` as the struct-zero default on `Slice1ScenarioConfigDto` (or `WaypointDwellSeconds = 0.0f` when `Waypoints` are custom/empty) so existing unit tests that construct `{ DefaultSlice1Config() with Patrol = [| ... |] }` or call `CreatePatrolAiScenario` / `CreateSurvivalScenario` preserve exact deterministic behaviour.
- Do not call `NavigationRegion3D.bake_navigation_mesh()` on `FarmsteadSlice1.tscn` (`ISS-4`); keep `NavigationMesh_farmstead` untouched and place all `Bivouac` / `VillageSweep` coordinates on existing walkable triangles outside `BarnOutbuilding` (`[5..12] x [-18..-13]`) and `FarmShed` (`[-6..0] x [-12.25..-7.75]`), using doorway apron coordinates such as `(8.5, 0.0, -12.4)` in front of `BarnOutbuilding` and `(-3.0, 0.0, -13.1)` / `(1.2, 0.0, -10.0)` beside `FarmShed`.
- Expose `PatrolGoal`, `HasCampfire`, and `CampfirePosition` on `SimulationSnapshotDto` now (with backwards-compatible constructor overloads) so Phase 09 (`09-off-screen-cues`) can drive off-screen campfire crackle and patrol footsteps without touching `StayBehind.Core` or `Interop.fs`.

## Build note — 2026-11-14

**Result:** green

### Tasks done
- Added `PatrolGoalKind` (`WaypointPatrol = 0`, `Bivouac = 1`, `VillageSweep = 2`), `PatrolMemberState` fields (`Facing`, `Stance`, `RestStance`, `IsCampfireWarmer`, `DwellRemainingSeconds`, `MoveTarget`), and `SimulationState` fields (`PatrolGoal`, `CampfirePosition`, `WaypointDwellSeconds`) in `src/StayBehind.Core/Domain.fs`.
- Implemented patrol goal stepping, campfire warmer seating/rest stance (`Kneeling`/`Standing` facing campfire with `MoveTarget = None`), waypoint dwell timers with outward fire-facing in `Bivouac` and scan sweeps in `VillageSweep`, and `Facing`/`MoveTarget` updates in `src/StayBehind.Core/Simulation.fs`.
- Added `CreateSlice1ConfigForGoal`, updated `DefaultSlice1Config()` to `Bivouac` with 3 campfire warmers (`patrol-1..3`) and 3 perimeter sentries (`patrol-4..6`), added `VillageSweep` southward building-inspection routes, extended `Slice1ScenarioConfigDto` and `PatrolMemberSnapshotDto`, and extended `SimulationSnapshotDto` with backwards-compatible constructors in `src/StayBehind.Core/Interop.fs`.
- Bound `cycle_patrol_goal` (`P`) in `src/StayBehind/project.godot` and wired `SimulationHost.CyclePatrolGoal()`, `CommandController.HandleCyclePatrolGoal()`, `SpatialSensorService` (`HasMoveTarget`/`MoveTarget`), `ActorPresenter` (`BivouacCampfire`, `patrol.Stance`, `patrol.HasMoveTarget`, `patrol.Facing`), `TacticalHud` (`BIVOUAC`/`SWEEP` status tag), and `TacticalHud.tscn` (`P Goal` legend hint).

### Tests added
- `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs` (added to `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
  - `Bivouac_seeds_campfire_warmers_facing_fire_and_perimeter_sentries_with_scan_dwells`
  - `VillageSweep_advances_patrol_southward_with_building_inspection_dwells_and_updates_Facing_and_MoveTarget`
  - `Bivouac_and_VillageSweep_presets_project_onto_baked_navmesh_and_clear_obstacles_and_cover`
  - `Campfire_presentation_goal_cycle_hotkey_and_HUD_wiring_preserve_ADR_0001_boundary`

### Suite result
`dotnet build --no-restore StayBehind.sln` succeeded (`0 Warning(s)`, `0 Error(s)`).
`dotnet test --no-restore tests/StayBehind.Core.Tests`: `Passed!  - Failed:     0, Passed:    94, Skipped:     0, Total:    94, Duration: 103 ms - StayBehind.Core.Tests.dll (net10.0)`.

### Deviations from the plan
- `CommandController.cs` was also modified (in addition to `SimulationHost.cs`) to handle the `P` / `cycle_patrol_goal` input action and call `SimulationHost.CyclePatrolGoal()`, following the existing `CommandController` input pattern (`HandleCycleWeather` / `HandleSetSquadRoe`).
- `patrol-1..3` Bivouac campfire warmers seed 3 identical self-position waypoints (`Waypoints = [| pos; pos; pos |]`) alongside `HasMoveTarget = false` so the existing Phase 4 baseline test (`Slice1ScenarioTests.DefaultSlice1Config_seeds_sunken_lane_squad_drone_operator_and_six_farmstead_patrol_routes`) continues passing cleanly while `SpatialSensorService` and `ActorPresenter` consume `HasMoveTarget` / `MoveTarget`.

## Review — 2026-11-14

**Verdict:** pass

### Pass 1 — Conformance
- AC-1: `PatrolGoalsTests.Bivouac_seeds_campfire_warmers_facing_fire_and_perimeter_sentries_with_scan_dwells` — verified (`HasCampfire`, inward-facing resting warmers with `HasMoveTarget = false`, outward sentry scan dwells and resumption).
- AC-2: `PatrolGoalsTests.VillageSweep_advances_patrol_southward_with_building_inspection_dwells_and_updates_Facing_and_MoveTarget` — verified (`> 35m` initial separation, southward progression across `BarnOutbuilding`/`FarmShed`, dwell `Facing` sweeps, `MoveTarget` transitions).
- AC-3: `PatrolGoalsTests.Bivouac_and_VillageSweep_presets_project_onto_baked_navmesh_and_clear_obstacles_and_cover` — verified (`<= 0.6m` XZ projection onto baked `NavigationMesh_farmstead`, obstacle/cover clearance, `WaypointPatrol` legacy compatibility).
- AC-4: `PatrolGoalsTests.Campfire_presentation_goal_cycle_hotkey_and_HUD_wiring_preserve_ADR_0001_boundary` — verified (`cycle_patrol_goal` `P`, `SimulationHost`/`CommandController`/`ActorPresenter`/`SpatialSensorService`/`TacticalHud` wiring + `StayBehind.dll` reflection + zero `GodotSharp` in `StayBehind.Core`).
- Suite: `Passed!  - Failed:     0, Passed:    94, Skipped:     0, Total:    94, Duration: 108 ms - StayBehind.Core.Tests.dll (net10.0)`

### Pass 2 — Drift
None. `StayBehind.Core` keeps pure F# with zero `GodotSharp` dependencies, DTOs remain backwards-compatible, no Epic 02/03/04 mechanics or `ISS-4` navmesh re-baking were introduced.

### Pass 3 — Correctness & Security
None. `directionXZ` and `rotateXZ` guard against zero-length vectors, `SimulationHost.CyclePatrolGoal` clears pending commands and resets presenter state cleanly, and `BivouacCampfire` nodes are owned cleanly under `ActorPresenter`.

### Follow-ups
None.
