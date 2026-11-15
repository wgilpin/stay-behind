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

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Generated procedural CC0 low-poly binary glTF 2.0 (`.glb`) bergen assets and external `StandardMaterial3D` `.tres` materials under `src/StayBehind/Assets/Gear/` (`AC-1`):
  - `uk_bergen_pack.glb` (+ `uk_bergen_pack.glb.import` remapping `mat_uk_bergen_canvas.tres` and `mat_uk_webbing_strap.tres`) — olive-drab British PLCE rucksack with side rocket pouches, rear map pouch, top valise & rolled bivvy mat, and dark webbing shoulder/compression straps oriented cleanly behind `UpperChest`.
  - `uk_bergen_stash.glb` (+ `uk_bergen_stash.glb.import` remapping `mat_uk_bergen_canvas.tres` and `mat_uk_webbing_strap.tres`) — grounded tactical cache cluster of four UK bergen rucksacks resting cleanly on `y >= 0`.
  - `mat_uk_bergen_canvas.tres`, `mat_uk_webbing_strap.tres`, and updated `src/StayBehind/Assets/Gear/PROVENANCE.md`.
  - Imported cleanly via `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --import --quit`.
- Wired `BergenAttachment` (`BoneAttachment3D`, `bone_name = "UpperChest"`, `use_external_skeleton = true`, `external_skeleton = NodePath("../Model/GeneralSkeleton")`) instancing `BergenMesh` (`uk_bergen_pack.glb`) into `src/StayBehind/Scenes/Actors/SoldierActor.tscn` (`AC-2`).
- Replaced `BoxMesh_bergen_pack` in `src/StayBehind/Scenes/Actors/BergenStashActor.tscn` with `RucksackStashMesh` (`uk_bergen_stash.glb`) while preserving `InteractionBody` (`StaticBody3D`, `collision_layer = 32`, `collision_mask = 0`, `metadata/bergen_cache = true`), `CollisionShape3D`, and `Label3D` (`AC-2`). Confirmed zero `CapsuleMesh` or actor-body/bergen `BoxMesh` placeholders remain across `SoldierActor.tscn`, `PatrolActor.tscn`, and `BergenStashActor.tscn` (`CoverIndicator` excepted).
- Updated `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` (`AC-3`):
  - Extracted shared `BindBoneAttachment` helper in `SpawnActorNode` to defensively bind both `RifleAttachment` (`RightHand`) and `BergenAttachment` (`UpperChest`) to `Skeleton3D`.
  - Wired `carryingBergen: soldier.CarryingBergen` into `ApplyActorStateVisuals` to toggle `BergenAttachment.Visible`.
- Verified zero modifications to `src/StayBehind.Core/` (all 9 files match Phase 04 SHA-256 baseline digests).

### Tests added

- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`:
  - `Squad_carries_BoneAttachment3D_bergens_and_BergenStashActor_replaces_greybox_box_with_glb_stash` (`AC-1`, `AC-2`, `AC-3`)

### Suite result

- `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:    66, Skipped:     0, Total:    66, Duration: 71 ms - StayBehind.Core.Tests.dll (net10.0)`
- Rendered desktop Godot 4.7.2 walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --quit-after 10000 --script /Users/will/.gemini/antigravity/brain/1ca8cc64-15b1-489b-98ac-af4b2a19694c/scratch/verify_epic04_desktop.gd`, Metal 4.0 `Forward+` on Apple M4) -> exit code `0`, `ALL_EPIC04_DESKTOP_CHECKS_PASSED (revive_limp_observed=true)`, visually inspected `epic04_insertion_carried_bergens.png`, `epic04_cached_bergen_stash.png`, `epic04_firefight_routed.png`, and `epic04_extracted_victory.png`:
  - `PASS_INSERTION_BERGENS`: all 4 squadmates wearing `BergenAttachment` (`UpperChest`, `Visible == true`) and `RifleAttachment` (`RightHand`), `BergenStashActor` hidden, HUD `BERGEN: CARRIED`.
  - `PASS_BERGEN_CACHE`: after `CacheBergens` (`B`), `BergenAttachment.Visible == false` on all 4 squadmates; `BergenStashActor` visible at `(-4.8, -0.777523, 19.5)` snapped to `Terrain` (`y_diff=0.0000m`) with `RucksackStashMesh` and `InteractionBody` (`layer 32`, `bergen_cache = true`).
  - `PASS_REVIVE_LIMP` & `PASS_PATROL_ROUTED`: quadcopter recon (`Q`) spotted northern patrol; firefight routed >50% patrol (`step=601`, `drone_mode=2`); downed `soldier-3` revived to `revived_cap=25` and limped at `move_speed_scale=0.25`.
  - `PASS_RMB_EXTRACT` & `PASS_EXTRACTION`: right-clicking `BergenStashActor` `InteractionBody` triggered `OrderKind.Extract (6)` (`rmb_ok=true`) and squad extraction (`E`) completed cleanly at `outcome=1`, `MISSION COMPLETE — EXTRACTED`, `EXTRACTED: 4 | LOST: 0`, `BERGENS [EXTRACTED]`.

### Deviations from the plan

- **Automated rendered desktop walkthrough:** Executed `Godot --resolution 1280x720 --path src/StayBehind --quit-after 10000 --script verify_epic04_desktop.gd` (`--quit-after 10000` instead of `5500` because 120Hz `_process` ticks at 2x `60Hz` physics while the revived `15/25`-HP `soldier-3` limps 33m back to extraction) and visually inspected the captured `1280x720` PNG screenshots in place of manual mouse/keyboard clicks.

### Follow-ups

- None (Phase 06 all 4 epics complete; ready for `/sdlc:review 04` and Phase 07 shaders/atmosphere).

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RiggedSoldiersGearTests.Squad_carries_BoneAttachment3D_bergens_and_BergenStashActor_replaces_greybox_box_with_glb_stash` |
| AC-2 | yes | `RiggedSoldiersGearTests.Squad_carries_BoneAttachment3D_bergens_and_BergenStashActor_replaces_greybox_box_with_glb_stash` |
| AC-3 | yes | `RiggedSoldiersGearTests.Squad_carries_BoneAttachment3D_bergens_and_BergenStashActor_replaces_greybox_box_with_glb_stash` and `verify_epic04_desktop.gd` (`PASS_INSERTION_BERGENS`, `PASS_BERGEN_CACHE`) |
| AC-4 | yes | Rendered desktop Godot 4.7.2 (`1280x720`, Metal 4.0 `Forward+`) walkthrough (`verify_epic04_desktop.gd`: `ALL_EPIC04_DESKTOP_CHECKS_PASSED (revive_limp_observed=true)`, `EXTRACTED: 4 | LOST: 0`, `MISSION COMPLETE — EXTRACTED`) and visually inspected screenshots (`epic04_insertion_carried_bergens.png`, `epic04_cached_bergen_stash.png`, `epic04_firefight_routed.png`, `epic04_extracted_victory.png`) |

### Drift

None.

### Findings

None (non-blocking observation: `.NET` tests inspect `ActorPresenter.cs` tokens for `BergenAttachment`/`CarryingBergen` while runtime attachment visibility, `Terrain` snapping, right-click interaction, and end-to-end mission flow are verified in Godot).

### Follow-ups

- Phase 06 complete (`DC-1`..`DC-8` covered); proceed with `/sdlc:plan-phase 07` (`07-shaders-and-atmosphere`).
