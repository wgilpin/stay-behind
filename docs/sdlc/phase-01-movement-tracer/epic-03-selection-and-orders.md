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
