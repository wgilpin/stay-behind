# Epic 04 — Carried Squad Bergens and Droppable `BergenStashActor` Cache Meshes

**Phase:** 06 Rigged Soldiers and Gear
**Goal:** Mount carried `.glb` bergen rucksacks on `SoldierActor.tscn` via a chest/spine `BoneAttachment3D` toggled by `CarryingBergen`, replace `BoxMesh_bergen_pack` in `BergenStashActor.tscn` with a `.glb` rucksack cache, and verify the complete Phase 06 Slice 1 mission loop.
**Done criteria covered:** DC-7, DC-8

## Behaviour

After this epic, the stay-behind squad enters `FarmsteadSlice1` visibly wearing heavy 3D bergen rucksacks (`uk_bergen_pack.glb`) attached to their upper torso (`BoneAttachment3D` bound to `"UpperChest"` or `"Chest"`). While `SoldierSnapshotDto.CarryingBergen` is `true`, each squadmate's attached bergen mesh is visible on their back and moves with their spine across `idle`, `move`, `cover`, and `downed` animations. As soon as the player presses `B` (`CacheBergens`), `ActorPresenter` hides the worn bergen meshes on all four squadmates (`CarryingBergen == false`) and spawns `BergenStashActor.tscn` at `BergenCachePosition` using a low-poly `.glb` cluster of cached rucksacks (`uk_bergen_stash.glb`) styled with olive drab canvas and webbing `StandardMaterial3D` `.tres` materials instead of the greybox `BoxMesh_bergen_pack`. `InteractionBody` (`collision_layer = 32`, `metadata/bergen_cache = true`) and `Label3D` remain intact so right-clicking the 3D bergen stash or pressing `E` after patrol rout extracts the squad.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Gear/`, when inspected by automated tests, then valid binary glTF 2.0 (`.glb`) bergen assets (`uk_bergen_pack.glb` and `uk_bergen_stash.glb`), external `StandardMaterial3D` `.tres` materials (`mat_uk_bergen_canvas.tres`, `mat_uk_webbing_strap.tres`), `.glb.import` external material remappings, and entries in `PROVENANCE.md` exist on disk.
- **AC-2** — Given `src/StayBehind/Scenes/Actors/SoldierActor.tscn` and `src/StayBehind/Scenes/Actors/BergenStashActor.tscn`, when inspected by automated tests, then `SoldierActor.tscn` configures a `BoneAttachment3D` node (`BergenAttachment`) bound to `"UpperChest"` (or `"Chest"`) instancing `uk_bergen_pack.glb`, `BergenStashActor.tscn` removes `BoxMesh_bergen_pack` and instances `uk_bergen_stash.glb` while preserving `InteractionBody` (`collision_layer = 32`, `metadata/bergen_cache = true`) and `Label3D`, and zero `CapsuleMesh` or actor-body/bergen `BoxMesh` placeholders remain across `SoldierActor.tscn`, `PatrolActor.tscn`, and `BergenStashActor.tscn` (`CoverIndicator` gizmos excepted).
- **AC-3** — Given `FarmsteadSlice1` running in Godot, when the mission starts with `CarryingBergen = true` on all four soldiers and the player issues `CacheBergens` (`B`), then `BergenAttachment.Visible` transitions from `true` to `false` on all four soldier nodes while `BergenStashActor` becomes visible at `BergenCachePosition` with its `.glb` rucksack stash mesh snapped to `Terrain` (`layer 1`) elevation.
- **AC-4** — Given the completed Phase 06 build running in a live desktop window (`godot --path src/StayBehind`), when the player plays a full Slice 1 mission from sunken-lane insertion through bergen caching (`B`), quadcopter recon (`Q`), firefight and >50% patrol rout, `25%`-HP ally revival limp, and extraction (`E` / right-click on `BergenStashActor`), then all rigged character animations, `BoneAttachment3D` rifles, and carried/cached bergen meshes render cleanly without errors through `MISSION COMPLETE — EXTRACTED`.

## Tests

- `RiggedSoldiersGearTests.Squad_carries_BoneAttachment3D_bergens_and_BergenStashActor_replaces_greybox_box_with_glb_stash` — verifies binary `.glb` validity and `.glb.import` material bindings for `uk_bergen_pack.glb` and `uk_bergen_stash.glb`, `BergenAttachment` (`BoneAttachment3D`) on `SoldierActor.tscn`, removal of `BoxMesh_bergen_pack` and `uk_bergen_stash.glb` wiring on `BergenStashActor.tscn` with `InteractionBody` (`collision_layer = 32`, `metadata/bergen_cache = true`), `CarryingBergen` visibility wiring in `ActorPresenter.cs`, and untouched `StayBehind.Core` (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-8 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` in a desktop window, verifies worn bergens at start, pressing `B` to drop/cache the 3D bergen stash, and completing a full Slice 1 run with rigged soldiers, rifles, and `25%`-HP limp through `MISSION COMPLETE — EXTRACTED` (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Assets/Gear/` (`uk_bergen_pack.glb`, `uk_bergen_stash.glb`, `mat_uk_bergen_canvas.tres`, `mat_uk_webbing_strap.tres`, `.glb.import` files, and `PROVENANCE.md`)
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Actors/BergenStashActor.tscn`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`

## Out of scope

 modifying `StayBehind.Core` or `Interop.fs`, `DroneActor.tscn` changes, and Phase 07 shaders/particles (`FogOfWarRenderer` shader, `GPUParticles3D` weather, drone static shader).

## Notes

- Depends on `Epic 01`, `Epic 02`, and `Epic 03`.
- **Preserving `BergenStashActor` extraction interaction:** `CommandController.HandleRightClickAt` checks `(collider.CollisionLayer & InteractablesCollisionLayer) != 0` (`32u`) and `collider.GetMeta("bergen_cache").AsBool()`. Keep `InteractionBody` (`StaticBody3D`, `collision_layer = 32`, `collision_mask = 0`, `metadata/bergen_cache = true`) and its `CollisionShape3D` on `BergenStashActor.tscn` so right-click extraction works identically to Phases 03–05.
