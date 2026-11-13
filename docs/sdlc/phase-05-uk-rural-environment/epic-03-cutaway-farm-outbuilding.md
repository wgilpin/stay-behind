# Epic 03 — Cutaway Farm Outbuilding and Rural Shed

**Phase:** 05 UK Rural Environment
**Goal:** Replace the solid greybox `FarmShed` and `BarnOutbuilding` boxes with low-poly CC0 `.glb` UK farm structures on `Obstacles` layer `4`, including an enterable single-storey farm outbuilding whose roof cuts away automatically via `Area3D`.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, both solid-colour greybox building boxes on `FarmsteadSlice1` (`FarmShed` and `BarnOutbuilding`) are replaced by low-poly `.glb` UK rural stone/slate/timber farm structures with `StandardMaterial3D` overrides. `FarmShed` remains a closed full-height sightline blocker (`Obstacles` layer `4`), while `BarnOutbuilding` becomes an enterable single-storey cutaway farm outbuilding: perimeter walls with a walkable doorway sit on `Obstacles` (`layer 4`) blocking ground-eye sightlines across the yard, the interior floor is baked into `NavigationRegion3D` on `Terrain` (`layer 1`), and walking any living squad soldier through the doorway into the interior `Area3D` triggers `RoofCutawayController.cs` to hide the roof mesh so the player can see, left-click select, and right-click move soldiers inside unobstructed — restoring the roof automatically once all living squad soldiers step back outside.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` and building sub-scenes/assets on disk, when inspected by automated tests, then greybox `Mesh_shed` and `Mesh_barn` `BoxMesh` sub-resources are absent, valid binary glTF 2.0 (`.glb`) UK farm shed and cutaway outbuilding assets with `StandardMaterial3D` overrides are wired, and `src/StayBehind.Core/` remains untouched.
- **AC-2** — Given the cutaway outbuilding scene/nodes under `NavigationRegion3D`, when inspected by automated tests, then perimeter wall colliders use `Obstacles` (`collision_layer = 4`) with a doorway opening (`>= 1.8m` wide for `agent_radius = 0.5`), the interior floor lies on baked `NavigationMesh_farmstead` polygons, an `Area3D` interior volume (`monitoring = true`, `collision_mask = 2`) is bound to `RoofCutawayController.cs`, and the cutaway roof visual carries no `Obstacles` (`layer 4`) collider.
- **AC-3** — Given `FarmsteadSlice1` running in Godot with the cutaway roof initially visible, when a living squad soldier (`SoldierActor` carrying a monitorable `Area3D` presence volume on layer `2`) enters the outbuilding's `Area3D` interior through the doorway, then `RoofCutawayController` hides the roof mesh immediately, left-clicking the soldier or right-clicking the interior floor succeeds without roof raycast interception, and moving all living squad soldiers out of the `Area3D` (or downing the last soldier inside to `0` HP) restores roof visibility.
- **AC-4** — Given `SpatialSensorService` sampling Jolt 3D sightlines across `FarmShed` and the cutaway `BarnOutbuilding`, when patrol members stand behind the north walls while squad soldiers stand to the south, then `Obstacles` (`layer 4`) wall colliders block ground-eye (`1.5m`) sightlines (`HasLineOfSight = false`) while an airborne `"drone"` at `DroneAltitude` (`12.0m`) retains unobstructed overhead line of sight to patrols outside the buildings.

## Tests

- `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_buildings_with_glb_structures_walkable_doorway_and_Area3D_roof_cutaway` — verifies `.glb` building assets, removal of `Mesh_shed`/`Mesh_barn` `BoxMesh` sub-resources, perimeter wall `collision_layer = 4`, absence of `layer 4` colliders on the cutaway roof, `Area3D` + `RoofCutawayController.cs` wiring, `SoldierActor.tscn` `Area3D` presence node, baked `NavigationMesh` polygons inside the outbuilding interior, and untouched `StayBehind.Core` (`AC-1`, `AC-2`).
- `Manual: DC-6 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies low-poly UK shed/outbuilding visuals, exterior wall LOS blocking vs overhead `"drone"` spotting, doorway entry triggering `Area3D` roof cutaway, unobstructed interior left/right clicks, and roof restoration on exit (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Assets/Environment/` (low-poly `.glb` UK farm shed and cutaway barn/outbuilding meshes + `StandardMaterial3D` `.tres` overrides)
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/RoofCutawayController.cs`
- `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`

## Out of scope

Multi-storey buildings or upper-floor cutaways (excluded by `architecture.md`), interior furniture looting, terrain sculpting (`Epic 01`), `GridMap` hedgerows/walls (`Epic 02`), and shaders (Phase 07).

## Notes

- Depends on `Epic 01`; independent of `Epic 02` (can be built before or after `Epic 02`).
- **Reliable Jolt `Area3D` detection:** `SoldierActor.tscn` currently moves by setting `Node3D.GlobalPosition` and only has a `StaticBody3D` (`SelectionBody`). Add a lightweight `PresenceArea` (`Area3D`, `collision_layer = 2`, `collision_mask = 0`, `monitorable = true`, `monitoring = false`) to `SoldierActor.tscn` (disabling its shape in `ActorPresenter.ApplyActorStateVisuals` when `hp <= 0`), and configure the outbuilding's `InteriorCutawayArea` (`Area3D`, `collision_layer = 0`, `collision_mask = 2`, `monitoring = true`) in `RoofCutawayController.cs` so Jolt `AreaEntered`/`AreaExited` + `GetOverlappingAreas()` toggles roof visibility deterministically in both GUI and `--headless` runs.
- **Preserve northern patrol sightline occlusion:** Place the cutaway `BarnOutbuilding` doorway on its southern/western yard-facing wall while keeping its northern wall solid (`Obstacles` layer `4`) so `DefaultSlice1Config` northern patrols (`Z <= -17.5`) remain occluded from southern ground sightlines at mission start.
