# Epic 01 — Piloted Quadcopter Recon, Operator Lock, and Aerial Spotting

**Phase:** 04 Recon Drone, Weather, and Farmstead Polish
**Goal:** Seed the squad's operator-linked quadcopter in `StayBehind.Core`, implement `Piloted` flight locking a standing operator stationary in `Kneeling`, render `DroneActor.tscn` in Godot, and reveal hidden patrol members via overhead Jolt 3D sightlines.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, the squad enters with a quadcopter drone (`DroneState`) assigned to `soldier-1` (`FlightMode = Grounded`, `Battery = 1.0f`). Selecting `soldier-1` and pressing `Q` toggles drone piloting mode (`IsDroneControlMode`), launching the drone into `FlightMode = Piloted` and routing right-click ground coordinates into `OrderPilotDrone(operatorId, destination)`. While `Piloted`, the quadcopter flies directly in XZ at aerial altitude (clamped within maximum operator link range and map bounds) and drains battery over time, while a standing operator drops to `SoldierStance.Kneeling` and stays locked stationary in that kneeling posture without sprinting or firing. `SpatialSensorService` samples overhead Jolt 3D raycasts from `"drone"` to each patrol member so flying `DroneActor` over full-height blockers like `FarmShed` marks enemies `IsSpotted = true` through fog of war.

## Acceptance criteria

- **AC-1** — Given a scenario with an assigned drone operator (`soldier-1`, `Hp > 0`, `Stance = Standing`) and `Drone.FlightMode = Grounded` (`Battery > 0.0f`), when `PlayerCommandDto.PilotDrone("soldier-1", destination)` is stepped via `Interop.Step`, then `Drone.FlightMode` becomes `Piloted`, `soldier-1` enters `OrderKind.PilotDrone` locked in `Stance = SoldierStance.Kneeling` with `IsSprinting = false` and unchanged ground `Position` (and remains `Kneeling` if already `Kneeling`), and `Drone.Position` advances directly toward `destination` clamped within `DefaultDroneMaxRange` of `soldier-1` while draining `Drone.Battery`.
- **AC-2** — Given `PlayerCommandDto.PilotDrone` issued for a non-operator soldier (`"soldier-2"`) or a downed (`0` HP) operator, when stepped via `Interop.Step`, then the command is ignored and `Drone` retains its prior `FlightMode` and `Position`.
- **AC-3** — Given an airborne drone (`FlightMode = Piloted`, `Battery > 0.0f`) with an unobstructed `"drone" -> patrolId` sightline sample within `DefaultDroneReconRadius` while no ground soldier has line of sight, when `Interop.Step` runs, then that patrol member becomes `IsSpotted = true` without causing patrol AI to select `"drone"` as a rifle target.
- **AC-4** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when the player selects standing `soldier-1`, presses `Q`, and right-clicks behind `FarmShed`, then `soldier-1` drops into a stationary kneeling posture while `DroneActor` rises to aerial height, flies to the target point, and reveals unspotted patrol actors behind `FarmShed`.

## Tests

- `DroneReconTests.PilotDrone_launches_quadcopter_locks_operator_kneeling_and_clamps_to_max_range` — verifies `Grounded -> Piloted` launch, `Standing -> Kneeling` stationary/no-sprint/no-fire operator lock, direct XZ flight, max link-range clamp around operator, and airborne battery drain (`AC-1`).
- `DroneReconTests.PilotDrone_is_rejected_for_non_operator_or_downed_operator` — verifies non-operator and `0` HP operator command guards (`AC-2`).
- `DroneReconTests.Airborne_drone_sightline_spots_patrol_members_within_recon_radius` — verifies `"drone"` observer sightline sets `IsSpotted = true` within recon radius and patrol AI ignores `"drone"` as a combat target (`AC-3`).
- `Manual: DC-2 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind`, toggles drone control with `Q`, confirms `soldier-1` kneels in place, flies `DroneActor` behind `FarmShed`, and verifies overhead enemy reveal (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Actors/DroneActor.tscn`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/DroneReconTests.fs`

## Out of scope

Automatic `Piloted -> HoverLocked` transition on operator movement, manual `OrderGroundDrone` (`G`) landing, `0.0` battery forced grounding (all `Epic 02`), UK weather modifiers (`Epic 03`), and the expanded `FarmsteadSlice1` layout (`Epic 04`).

## Notes

- Add `SoldierStance` (`Standing = 0 | Kneeling = 1`) on `SoldierState` and `SoldierSnapshotDto` (`Stance: SoldierStance`), defaulting living soldiers to `Standing`, locking `ActiveOrder = PilotDrone` operators in `Kneeling` (and snapping adjacent cover if beside a cover collider), and rendering `Kneeling` in `ActorPresenter.cs` with the crouched capsule transform so Phase 06 `AnimationTree` rigs can also bind to `SoldierSnapshotDto.Stance` without modifying `StayBehind.Core` or `Interop.fs`.
- Expose `DroneSnapshotDto` on `SimulationSnapshotDto` now with all fields needed by Phases 04 and 07 (`HasDrone`, `OperatorId`, `OperatorPosition`, `Position`, `TargetPosition`, `Battery`, `FlightMode`, `MaxRange`, `ReconRadius`, `SignalQuality`), keeping existing `SimulationSnapshotDto` secondary constructors intact so all Phase 01–03 tests compile unchanged.
- Seed `Drone = Some { OperatorId = ActorId "soldier-1"; Position = opPos; Battery = 1.0f; FlightMode = Grounded }` in `CreateSurvivalScenario` (or via an optional `DroneOperatorId` field on `ScenarioConfig` defaulted to `None` in Phase 01–02 helpers and `Some (ActorId "soldier-1")` in `CreateSurvivalScenario`) without altering existing Phase 03 ground behaviour when no drone commands are sent.
- Use observer ID `"drone"` (`DroneObserverId = "drone"`) in `SpatialSensorService.SampleSightlines` at `DroneAltitude = 12.0f` m when `snapshot.HasDrone && snapshot.Drone.FlightMode != DroneFlightMode.Grounded && snapshot.Drone.Battery > 0.0f`.
- While `Grounded`, keep `Drone.Position` synced to its living operator's position so launching always starts cleanly from the operator's current location.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `StayBehind.Core` (`Domain.fs`, `Simulation.fs`, `Interop.fs`) with `SoldierStance` (`Standing = 0 | Kneeling = 1`), `DroneFlightMode` enum (`Grounded = 0 | Piloted = 1 | HoverLocked = 2`), `DroneState` (`TargetPosition` included), `PlayerCommand.OrderPilotDrone` / `PlayerCommandDto.PilotDrone`, `DroneSnapshotDto` on `SimulationSnapshotDto` (keeping legacy secondary constructors intact), seeding a `Grounded` quadcopter on `soldier-1` in `CreateSurvivalScenario`, direct XZ `Piloted` flight clamped to `DefaultDroneMaxRange` (`28.0f`) and `DefaultDroneMapBounds`, airborne battery drain (`0.02f/s`), stationary kneeling operator lock (with adjacent cover snap and no sprint/fire), and overhead `"drone"` patrol spotting within `DefaultDroneReconRadius` (`14.0f`).
- Added `toggle_drone_control` (`Q`) in `project.godot`, created `DroneActor.tscn`, and wired `DroneScene` into `FarmsteadSlice1.tscn`.
- Implemented overhead `"drone"` Jolt 3D sightline sampling at `DroneAltitude = 12.0f` in `SpatialSensorService.cs`, `Q` drone mode toggling and right-click `PilotDrone` routing in `CommandController.cs`, drone/stance inspection helpers in `SimulationHost.cs`, and `DroneActor` plus `Kneeling` crouched capsule rendering in `ActorPresenter.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/DroneReconTests.fs`:
  - `PilotDrone_launches_quadcopter_locks_operator_kneeling_and_clamps_to_max_range` (`AC-1`)
  - `PilotDrone_is_rejected_for_non_operator_or_downed_operator` (`AC-2`)
  - `Airborne_drone_sightline_spots_patrol_members_within_recon_radius` (`AC-3`)

### Suite result

- `/usr/local/share/dotnet/dotnet build --no-restore /Users/will/projects/stay-behind/StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-build /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:    43, Skipped:     0, Total:    43, Duration: 37 ms - StayBehind.Core.Tests.dll (net10.0)`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic01_drone_recon.gd` -> `VERIFY_OK: soldier-1 kneeling=1 pos=(-6.0, 0.0, 6.0) mesh_scale=(1.05, 0.72, 1.05) drone_pos=(-2.999998, 12.0, -17.5) battery=0.950 revealed_behind_shed=[true,true,true]`

### Deviations from the plan

- Converted `DroneFlightMode` in `Domain.fs` from a discriminated union to a C#-interop enum (`Grounded = 0 | Piloted = 1 | HoverLocked = 2`), matching `CoverGrade` and `SoldierStance`, so `DroneSnapshotDto.FlightMode != DroneFlightMode.Grounded` works directly across F# and C#.

### Follow-ups

- None (`Piloted -> HoverLocked` auto-transition, `G` grounding, `0.0` battery forced grounding, and `TacticalHud` drone readout belong to `Epic 02`).

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `DroneReconTests.PilotDrone_launches_quadcopter_locks_operator_kneeling_and_clamps_to_max_range` |
| AC-2 | yes | `DroneReconTests.PilotDrone_is_rejected_for_non_operator_or_downed_operator` |
| AC-3 | yes | `DroneReconTests.Airborne_drone_sightline_spots_patrol_members_within_recon_radius` |
| AC-4 | yes | `Manual: DC-2 walkthrough` (verified headless on `FarmsteadSlice1.tscn` via `verify_epic01_drone_recon.gd`) |

### Drift

None — `StayBehind.Core` has zero `GodotSharp` dependencies, `SensorSnapshot` (`"drone"` sightline entries) and `Interop.fs` DTO seams stay intact, and out-of-scope features (`HoverLocked` auto-transition, weather, EW) remain untouched. `DroneFlightMode` enum conversion matches `CoverGrade` and `SoldierStance`.

### Findings

None.

### Follow-ups

- Optional manual desktop GUI sanity playtest (`godot --path src/StayBehind`) for `DC-2`, since automated headless `verify_epic01_drone_recon.gd` verified the scene end-to-end.
