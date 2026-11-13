# Epic 02 — GridMap UK Hedgerows and Dry-Stone Walls

**Phase:** 05 UK Rural Environment
**Goal:** Replace the six greybox hedgerow and stone-wall `BoxMesh` placeholders on `FarmsteadSlice1` with CC0 `.glb`-backed `MeshLibrary` items placed via Godot `GridMap` on `Cover` layer `16` with UK rural `StandardMaterial3D` overrides.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, the six solid-colour `BoxMesh` hedgerows and walls on `FarmsteadSlice1` (`HedgerowNorth`, `HedgerowEast`, `HedgerowWest`, `StoneWallWest`, `StoneWallSouth`, `StoneWallYardEast`) are replaced by modular low-poly UK hawthorn hedgerow and dry-stone wall segments imported from `.glb` environment kit assets into a Godot `MeshLibrary` and arranged with `GridMap` (`collision_layer = 16`, `collision_mask = 0`). Tactical gameplay behaviour matches or sharpens Phase 04: deliberate flanking gaps remain walkable on the re-baked `NavigationRegion3D` mesh, stationary soldiers snap to adjacent wall and hedgerow segments for `CoverGrade.Partial` (`[COV]`), `Standing` (`1.5m`) soldiers fire over low stone walls and hedge tops, and `Kneeling` (`C`, `0.85m`) soldiers break enemy line of sight behind them.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Environment/`, when inspected by automated tests, then valid binary glTF 2.0 (`.glb`) modular UK hedgerow and dry-stone wall kit assets (with CC0 attribution/provenance notes if sourced externally or Godot `GltfDocument` generation metadata) and a `MeshLibrary` resource exist with non-empty mesh surfaces, collider shapes, and `StandardMaterial3D` foliage/stone overrides.
- **AC-2** — Given `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`, when inspected by automated tests, then all six greybox `BoxMesh` sub-resources (`Mesh_hedgerow_n`, `Mesh_hedgerow_e`, `Mesh_hedgerow_w`, `Mesh_wall_w`, `Mesh_wall_s`, `Mesh_wall_yard_e`) are removed, `GridMap` cover placement under `NavigationRegion3D` sets `collision_layer = 16` (`Cover`) and `collision_mask = 0` with `bake_navigation = false`, and `src/StayBehind.Core/` remains untouched.
- **AC-3** — Given `FarmsteadSlice1` running in Godot, when a living soldier halts within `AdjacentCoverRadius` of a `GridMap` hedgerow or dry-stone wall segment, then `SpatialSensorService` reports `CoverGrade.Partial`, `Standing` (`1.5m`) sightlines pass over the `Cover` (`layer 16`) collider while `SampleTargetCover` (`0.7m`) applies directional partial cover, and toggling `Kneeling` (`C`, `0.85m`) occludes line of sight (`HasLineOfSight = false`) through the wall or hedgerow.
- **AC-4** — Given the re-baked `NavigationMesh_farmstead` around the `GridMap` hedgerows and dry-stone walls, when soldiers or patrol members navigate across the field and farmyard, then paths route cleanly through the hedgerow and wall flanking gaps without snagging or climbing onto top surfaces of `GridMap` cells.

## Tests

- `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` — verifies `.glb` binary validity, `MeshLibrary` mesh/shape/`StandardMaterial3D` definitions, removal of `Mesh_hedgerow_*` and `Mesh_wall_*` greybox `BoxMesh` sub-resources, `GridMap` `collision_layer = 16` / `collision_mask = 0` / `bake_navigation = false` settings, and untouched `StayBehind.Core` (`AC-1`, `AC-2`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies low-poly UK hedgerow/dry-stone wall rendering, adjacent `[COV]` snapping, `Standing` fire vs `Kneeling` (`C`) sightline occlusion, and `NavigationRegion3D` routing through gaps (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Assets/Environment/` (hedgerow and dry-stone wall `.glb` kit files, `StandardMaterial3D` `.tres` overrides, and `RuralCoverMeshLibrary.tres`)
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`

## Out of scope

Terrain height sculpting (`Epic 01`), replacing `FarmShed` or `BarnOutbuilding` (`Epic 03`), farmyard prop dressing (`Epic 04`), and Blender authoring.

## Notes

- Depends on `Epic 01`; independent of `Epic 03` (can be built before or after `Epic 03`).
- **Cover collider height alignment:** Ensure `MeshLibrary` collision shapes on dry-stone wall items are `~1.15m–1.25m` tall and hawthorn hedgerow items are `~1.55m–1.65m` tall on `collision_layer = 16`. In `SpatialSensorService.cs`, `Standing` (`1.5m`) omits `CoverLayer` (`16`) from `losMask` while `SampleTargetCover` (`0.7m`), `TrySampleActorCover` (`0.6m`), and `Kneeling` (`0.85m`) include `CoverLayer` (`16`), so these heights preserve exact Phase 04 cover and stance mechanics.
- **Layout fidelity:** Align `GridMap` cell coordinates to the Phase 04 hedgerow and wall runs (`HedgerowNorth` around `Z = -2`, `HedgerowEast` around `X = 7`, `HedgerowWest` around `X = -15`, `StoneWallWest` around `(-9, 2)`, `StoneWallSouth` around `(4, -7)`, `StoneWallYardEast` around `(14.5, -11.5)`) so all tactical sightline lanes and flanking gaps stay intact, then re-bake `NavigationMesh_farmstead`.
