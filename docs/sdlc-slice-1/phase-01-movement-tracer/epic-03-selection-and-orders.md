# Epic 03 — Squad Selection and Navigation Orders

**Phase:** 01 Isometric Squad Movement Tracer
**Goal:** Let the player select any of the four squad soldiers individually and issue right-click `MoveTo` orders that navigate around greybox obstacles on `NavigationRegion3D`.
**Done criteria covered:** DC-3, DC-6

## Behaviour

After this epic, left-clicking any of the four squad soldiers highlights that soldier with a visible selection ring (while pressing `Escape` or left-clicking empty ground clears selection). Right-clicking walkable terrain while a soldier is selected issues a `MoveSoldier` command through `CommandController.cs`, steering that soldier around greybox hedgerows, walls, and sheds via `NavigationServer3D` to stop at the clicked point while uncommanded squadmates hold position and other squadmates can be ordered to separate destinations simultaneously.

## Acceptance criteria

- **AC-1** — Given four squad soldiers in `Hold`, when `MoveSoldier` commands are dispatched to two different soldiers across one or successive steps, then both commanded soldiers transition to `MoveTo` and advance independently along their respective `NavSteer` vectors while the remaining two stay in `Hold`.
- **AC-2** — Given a soldier already moving toward destination A, when a new `MoveSoldier` command for that same soldier targets destination B, then its `ActiveOrder` immediately updates to `MoveTo B` without altering any other squadmate's order or position.
- **AC-3** — Given a soldier at position P, when a `MoveSoldier` command targets a point already within the arrival radius of P or references an unknown `ActorId`, then a near-zero move keeps the soldier in `Hold` at P and an unknown `ActorId` leaves state unchanged without throwing.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player left-clicks a soldier (or presses `Escape` / clicks empty ground) and right-clicks walkable ground behind a greybox obstacle, then only the selected soldier displays a selection indicator and walks around the obstacle along `NavigationRegion3D` to stop at the clicked point.

## Tests

- `SquadOrderTests.MoveSoldier_routes_multiple_selected_soldiers_independently` — verifies simultaneous independent movement for two commanded soldiers while two hold (`AC-1`).
- `SquadOrderTests.MoveSoldier_replaces_in_flight_destination_for_same_soldier` — verifies mid-movement destination override from A to B (`AC-2`).
- `SquadOrderTests.MoveSoldier_ignores_unknown_actor_and_holds_when_target_is_within_arrival_radius` — verifies safe handling of near-zero destinations and unknown actor IDs (`AC-3`).
- `Manual: DC-6 walkthrough (test-plan.md)` — verifies left-click soldier selection highlight, deselection, and right-click obstacle pathfinding in `godot --path src/StayBehind` (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/SquadOrderTests.fs`

## Out of scope

Box/marquee multi-selection, squad formation offsets, attack/revive/bergen/drone orders, and spacebar pause (`Epic 04`).

## Notes

- Use dedicated Jolt 3D collision layers on `SoldierActor.tscn` vs walkable terrain/obstacles so left-click raycasts cleanly pick soldiers and right-click raycasts cleanly hit walkable ground without colliding with actor capsules.
- Query `GetViewport().GetCamera3D()` in `CommandController.cs` rather than hard-coding a camera script type so `Epic 02` and `Epic 03` remain independent after `Epic 01`.
- Ensure `SpatialSensorService.cs` computes the next path waypoint on `NavigationServer3D` (`MapGetPath` or `NavigationAgent3D`) and feeds a normalized horizontal XZ `NavSteer` vector into `SensorSnapshotDto` each tick.

---

## Build note — 2026-11-12

**Result:** green

### Tasks done

- Updated `Simulation.applyCommand` in `src/StayBehind.Core/Simulation.fs` to check `Vec3.distance soldier.Position destination <= arrivalRadius`, keeping near-zero `MoveSoldier` targets in `Hold` at the soldier's current position without altering state for unknown `ActorId`s.
- Added `SelectionRing` (`TorusMesh` with unshaded gold material, hidden by default) to `src/StayBehind/Scenes/Actors/SoldierActor.tscn` and updated `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` to tag `SelectionBody` with `actor_id` metadata and toggle selection ring visibility via `SetSelectedSoldier`.
- Configured 3D physics layer names (`Terrain` layer 1, `Soldiers` layer 2, `Obstacles` layer 3) and `clear_selection` (`Escape`) input mapping in `src/StayBehind/project.godot`, and updated `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` collision layers (`Ground` on layer 1, hedgerows/walls/shed on layer 3 = value 4) plus the `CommandController` node.
- Implemented `src/StayBehind/Scripts/Input/CommandController.cs` (namespace `StayBehind.PlayerInput` so `Godot.Input` is not shadowed) using `GetViewport().GetCamera3D()` for left-click soldier selection, `Escape`/empty-ground deselection, and right-click walkable-terrain `MoveSoldier` commands projected onto `NavigationRegion3D`.
- Updated `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` to advance past already-reached intermediate waypoints along `NavigationServer3D.MapGetPath` instead of jumping to `path[^1]`, and added `SimulationHost.GetSoldierOrderKind` in `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` for Godot-side order state inspection.

### Tests added

- `tests/StayBehind.Core.Tests/SquadOrderTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
  - `MoveSoldier_routes_multiple_selected_soldiers_independently` (`AC-1`)
  - `MoveSoldier_replaces_in_flight_destination_for_same_soldier` (`AC-2`)
  - `MoveSoldier_ignores_unknown_actor_and_holds_when_target_is_within_arrival_radius` (`AC-3`)

### Suite result

- Build: `DOTNET_CLI_HOME=/tmp/dotnet_home NUGET_PACKAGES=/Users/will/.nuget/packages /usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false -p:UseSharedCompilation=false -m:1` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- Unit tests: `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:    12, Skipped:     0, Total:    12, Duration: 28 ms - StayBehind.Core.Tests.dll (net10.0)`
- Headless Godot DC-6 walkthrough: `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/4398cdea-72f2-4e7b-a344-b14159c99b2f/scratch/verify_dc6.gd` -> exited `0` with zero warnings/errors:
  - `DC-6 [init] selected=`
  - `DC-6 [select soldier-1] ok`
  - `DC-6 [switch soldier-2] ok`
  - `DC-6 [escape clear] ok`
  - `DC-6 [ground click clear] ok`
  - `DC-6 [obstacle route] arrived at (-3.999998, 0.0, -5.999999) tick=253 min_x=-3.99999809265137 max_x=3.73883104324341`
  - `DC-6 [multi-order] s1=(-1.000001, 0.0, 10.0) s3=(10.0, 0.0, 0.999999) tick=139`
  - `DC-6 VERIFICATION PASSED`

### Deviations from the plan

- Used `namespace StayBehind.PlayerInput` in `src/StayBehind/Scripts/Input/CommandController.cs` instead of `StayBehind.Input` so sibling `StayBehind.*` scripts (such as `IsometricCameraRig.cs`) do not have `Godot.Input` shadowed.
- Added `GetSoldierOrderKind(string actorId)` on `SimulationHost.cs` to allow GDScript verification (`verify_dc6.gd`) to inspect soldier `OrderKind` without needing C# DTO reflection in GDScript.

### Follow-ups

- None.

---

## Review — 2026-11-12

**Verdict:** pass

### Acceptance criteria

| Criterion | Met | Proved by | Reason |
|---|---|---|---|
| AC-1 | yes | `SquadOrderTests.MoveSoldier_routes_multiple_selected_soldiers_independently` | — |
| AC-2 | yes | `SquadOrderTests.MoveSoldier_replaces_in_flight_destination_for_same_soldier` | — |
| AC-3 | yes | `SquadOrderTests.MoveSoldier_ignores_unknown_actor_and_holds_when_target_is_within_arrival_radius` | — |
| AC-4 | yes | `Manual: DC-6 walkthrough (test-plan.md)` (`verify_dc6.gd` passed) | — |

### Drift

None.

### Correctness & security

None.

### Follow-ups

None.
