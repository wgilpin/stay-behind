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

## Build note — 2026-11-13

- **Tasks done:**
  - **Slice A (`.glb` UK farm structures + `StandardMaterial3D` `.tres` overrides):**
    - Generated valid binary glTF 2.0 assets in `src/StayBehind/Assets/Environment/` via Godot headless `GLTFDocument` + `SurfaceTool` and documented them in `PROVENANCE.md`: `uk_farm_shed.glb` (`6.0m x 4.5m` closed UK stone/slate/timber shed), `uk_cutaway_outbuilding_shell.glb` (`7.0m x 5.0m` single-storey stone/timber perimeter walls with `2.2m`-wide south yard doorway, solid north wall, stone flagstone floor, and exterior threshold apron), and `uk_cutaway_outbuilding_roof.glb` (pitched slate roof with timber ridge/bargeboards and gable infill, carrying zero colliders).
    - Created procedural `NoiseTexture2D` `StandardMaterial3D` overrides (`mat_uk_farm_stone.tres`, `mat_uk_slate_roof.tres`, `mat_uk_weathered_timber.tres`), bound them via `.glb.import` `_subresources["materials"]`, and reimported via `godot --headless --import`.
  - **Slice B (`FarmsteadSlice1.tscn`, `SoldierActor.tscn`, `ActorPresenter.cs`, `RoofCutawayController.cs`, `CommandController.cs`, and re-baked `NavigationMesh_farmstead`):**
    - Removed greybox `Mesh_shed`, `Shape_shed`, `Mat_shed`, `Mesh_barn`, `Shape_barn`, and `Mat_barn` sub-resources from `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`.
    - Wired `FarmShed` (`uk_farm_shed.glb` + `Obstacles` `collision_layer = 4`) and cutaway `BarnOutbuilding` (`ShellVisual`, collider-free `RoofVisual`, `WallsBody` on `Obstacles` `collision_layer = 4` with solid `NorthWall` and `2.2m` south doorway, `FloorBody` on `Terrain` `collision_layer = 1` flush at `y = 0.21m`, and `InteriorCutawayArea` `Area3D` with `monitoring = true`, `monitorable = false`, `collision_layer = 0`, `collision_mask = 2`).
    - Added `PresenceArea` (`Area3D`, `collision_layer = 2`, `collision_mask = 0`, `monitorable = true`, `monitoring = false`) + `PresenceShape` to `src/StayBehind/Scenes/Actors/SoldierActor.tscn`, and updated `ActorPresenter.ApplyActorStateVisuals` to set `PresenceShape.Disabled = isDowned`.
    - Implemented `src/StayBehind/Scripts/Presentation/RoofCutawayController.cs` (attached to `InteriorCutawayArea`) to toggle `RoofVisual.Visible` immediately on `AreaEntered`/`AreaExited` and `_PhysicsProcess` living-overlap checks (restoring on exit or `PresenceShape.Disabled = true`), and tag `WallsBody` metadata (`cutaway_building`, `cutaway_active`) so `CommandController.RaycastFromScreen` supports unobstructed isometric interior left-click selection and right-click floor movement without disabling `Obstacles` (`layer 4`) LOS/cover colliders.
    - Re-baked `NavigationMesh_farmstead` (`147` vertices, `179` polygons) cleanly extending through the `2.2m` south doorway onto the outbuilding's stone floor.
  - **Slice C (Automated F# contract test + headless Godot verification):**
    - Added `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_buildings_with_glb_structures_walkable_doorway_and_Area3D_roof_cutaway` in `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs` (verified RED before implementation, GREEN after).
    - Created and ran `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic03_outbuilding.gd`, plus Epic 01 and Epic 02 non-regression checks.
- **Files created & modified:**
  - Created: `src/StayBehind/Assets/Environment/mat_uk_farm_stone.tres`, `src/StayBehind/Assets/Environment/mat_uk_slate_roof.tres`, `src/StayBehind/Assets/Environment/mat_uk_weathered_timber.tres`, `src/StayBehind/Assets/Environment/uk_farm_shed.glb`, `src/StayBehind/Assets/Environment/uk_farm_shed.glb.import`, `src/StayBehind/Assets/Environment/uk_cutaway_outbuilding_shell.glb`, `src/StayBehind/Assets/Environment/uk_cutaway_outbuilding_shell.glb.import`, `src/StayBehind/Assets/Environment/uk_cutaway_outbuilding_roof.glb`, `src/StayBehind/Assets/Environment/uk_cutaway_outbuilding_roof.glb.import`, `src/StayBehind/Scripts/Presentation/RoofCutawayController.cs`, `src/StayBehind/Scripts/Presentation/RoofCutawayController.cs.uid`.
  - Modified: `src/StayBehind/Assets/Environment/PROVENANCE.md`, `src/StayBehind/Scenes/Actors/SoldierActor.tscn`, `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`, `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`, `src/StayBehind/Scripts/Input/CommandController.cs`, `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`, `docs/sdlc/phase-05-uk-rural-environment/epic-03-cutaway-farm-outbuilding.md`, `docs/sdlc/state.md`.
  - Scratch verification script created: `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic03_outbuilding.gd`.
  - `git diff -- src/StayBehind.Core/`: empty (`StayBehind.Core` and `Interop.fs` remain byte-identical to Phase 04).
- **Verification results (after final edit):**
  - `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln`: `Build succeeded. 0 Warning(s), 0 Error(s)` (exit code `0`).
  - `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 60, Skipped: 0, Total: 60, Duration: 113 ms - StayBehind.Core.Tests.dll (net10.0)` (exit code `0`).
  - `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --log-file /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/godot_verify_epic03.log --script /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic03_outbuilding.gd`: exit code `0`, `VERIFY_EPIC03_OK: FarmShed + cutaway BarnOutbuilding .glbs, materials, doorway navmesh, Area3D roof cutaway, interior LMB/RMB, and ground-eye vs drone LOS verified`.
  - Epic 01 (`verify_epic01_terrain.gd`) & Epic 02 (`verify_epic02_cover.gd`) non-regression checks: exit code `0`, `VERIFY_OK` and `VERIFY_EPIC02_OK`.
- **Deviations from plan:**
  - `CommandController.RaycastFromScreen` was updated alongside `RoofCutawayController.cs` so isometric camera rays pass through cutaway `BarnOutbuilding/WallsBody` colliders onto `FloorBody` (on right-click interior entry) and onto soldiers/interior floor when `cutaway_active` is true, without disabling `Obstacles` (`layer 4`) sightline/cover colliders.
- **Follow-ups:**
  - None (desktop live visual check of `DC-6` tracked with Phase 05 Epic 04 live playtest).

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_buildings_with_glb_structures_walkable_doorway_and_Area3D_roof_cutaway` + `StayBehind_Core_and_Interop_remain_unmodified_from_Phase_04_baseline` + `verify_epic03_outbuilding.gd` (`[AC-1+AC-2/Materials+Colliders]`) |
| AC-2 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_buildings_with_glb_structures_walkable_doorway_and_Area3D_roof_cutaway` + `verify_epic03_outbuilding.gd` (`[AC-1+AC-2/Materials+Colliders]`, `[AC-2/NavDoorway]` `7` points onto `floor_y=0.210`, `RoofVisual` collider-free) |
| AC-3 | yes | `verify_epic03_outbuilding.gd` (`[AC-3/EnterCutaway]`, `[AC-3/InteriorInput]` LMB soldier select & RMB interior floor `MoveTo`, `[AC-3/ExitRestore]`, `[AC-3/DownedRestore]`) + `ActorPresenter.ApplyActorStateVisuals` setting `PresenceShape.Disabled = isDowned` |
| AC-4 | yes | `verify_epic03_outbuilding.gd` (`[AC-4/GroundEyeOcclusion]` `FarmShed` & `BarnOutbuilding` blocking `1.5m` rays and hiding `patrol-6`, `[AC-4/DroneOverhead]` airborne `12.0m` drone spotting `patrol-6`) |

### Suite result

- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed! - Failed: 0, Passed: 60, Skipped: 0, Total: 60, Duration: 66 ms`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --log-file /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/godot_verify_epic03_review.log --script /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic03_outbuilding.gd` -> exit code `0`, `0` errors/warnings, `VERIFY_EPIC03_OK`

### Drift check

- `clean` — `.glb.import` external `StandardMaterial3D` bindings (`mat_uk_farm_stone.tres`, `mat_uk_slate_roof.tres`, `mat_uk_weathered_timber.tres`), `PROVENANCE.md`, `RoofCutawayController.cs`, `ActorPresenter.cs`, `CommandController.RaycastFromScreen` deviation note, untouched `src/StayBehind.Core/` / `Interop.fs`, and all 19 working-tree entries match `architecture.md` and `Build note — 2026-11-13` 1:1.

### Correctness & security

- `RoofCutawayController` combines `AreaEntered`/`AreaExited` and `_PhysicsProcess` living-overlap evaluation (`IsLivingSoldierPresence` checks `area.Monitorable` and `!presenceShape.Disabled`) cleanly.
- `CommandController.RaycastFromScreen` bounds exclusions to `4` attempts and restricts pre-entry interior floor pass-through (`allowCutawayBuildingInteriorEntry`) strictly to `FloorBody` children of the same `buildingRoot` on `TerrainCollisionLayer`, keeping `Obstacles` (`layer 4`) intact for LOS/cover. Zero defects or security issues found.

### Follow-ups

- None (optional live desktop visual walkthrough `DC-6` tracked with Epic 04 / `ISS-1`).
