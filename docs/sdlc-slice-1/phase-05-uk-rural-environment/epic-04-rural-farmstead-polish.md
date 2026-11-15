# Epic 04 — Rural Farmstead Dressing, Lighting, and End-to-End Verification

**Phase:** 05 UK Rural Environment
**Goal:** Complete UK rural farmstead `.glb` prop dressing and overcast daylight/material polish on `FarmsteadSlice1`, validate final `NavigationMesh` alignment for every `DefaultSlice1Config` coordinate, and verify the live desktop HUD and mission loop (`ISS-1`).
**Done criteria covered:** DC-7, DC-8

## Behaviour

After this epic, `FarmsteadSlice1` reads unmistakably as an occupied rural British farmstead — wooden field gateposts at hedgerow gaps, timber fencing/troughs/stacked bales in the farmyard, cohesive muted UK pasture/stone/slate `StandardMaterial3D` palettes, and overcast UK sky/shadow lighting tuned so squad capsules (and future Phase 06 rigs), `[COV]` indicators, selection rings, tracers, and `BergenStashActor` stand out clearly against the environment. Every `DefaultSlice1Config` squad spawn, patrol spawn, patrol waypoint, retreat exit, and cutaway interior point sits cleanly on the final baked `NavigationRegion3D` mesh, `StayBehind.Core` and `Interop.fs` remain untouched, and a live desktop walkthrough closes `ISS-1` (`docs/sdlc/issues.md`).

## Acceptance criteria

- **AC-1** — Given the completed `FarmsteadSlice1.tscn` scene and `src/StayBehind/Assets/Environment/`, when inspected by automated tests, then zero greybox environment `BoxMesh` sub-resources remain under `NavigationRegion3D`, `.glb` UK rural farmstead dressing props (gateposts, yard props) and `WorldEnvironment`/`DirectionalLight3D` overcast UK lighting parameters are wired, and `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-2** — Given `Interop.DefaultSlice1Config()` and the final baked `NavigationMesh_farmstead` in `FarmsteadSlice1.tscn`, when checked by automated geometry tests, then all four squad spawns, all six patrol spawns, all patrol loop waypoints, `PatrolRetreatExit`, and the cutaway outbuilding interior project within `0.6m` XZ of a baked `NavigationMesh` polygon without overlapping `Obstacles` (`layer 4`) or `Cover` (`layer 16`) footprints.
- **AC-3** — Given `godot --path src/StayBehind` running in a rendered desktop window, when `TacticalHud` panels (`TopLeft` status, `TopRight` squad roster, `BottomLeft` selected-soldier card, `BottomRight` control legend, and `TopCenter` banners) are inspected over the UK rural farmstead, then every label is legible without clipping or panel overlap and all HUD controls keep `mouse_filter = 2` (`Ignore`) so world clicks never get swallowed, closing `ISS-1` as `fixed` in `docs/sdlc/issues.md`.
- **AC-4** — Given `godot --path src/StayBehind` on the finished Phase 05 UK rural environment, when the player runs a full Slice 1 mission from sunken-lane entry through bergen caching (`B`), quadcopter recon (`Q`/`G`), weather shifts (`V`), hedgerow/stone-wall/cutaway-outbuilding firefight (>50% patrol rout), and rally extraction (`E`), then the mission completes cleanly with `MISSION COMPLETE — EXTRACTED`.

## Tests

- `RuralEnvironmentTests.Completed_FarmsteadSlice1_has_zero_greybox_environment_boxes_and_keeps_all_Slice1_spawns_and_waypoints_on_navmesh` — verifies zero remaining greybox environment `BoxMesh` resources under `NavigationRegion3D`, `.glb` rural prop presence, mathematical `<= 0.6m` XZ projection onto baked `NavigationMesh_farmstead` triangles for every `DefaultSlice1Config` spawn/waypoint/`PatrolRetreatExit` and cutaway interior floor, and untouched `StayBehind.Core` (`AC-1`, `AC-2`).
- `Manual: DC-8 walkthrough (test-plan.md)` — runs a desktop Godot session (`godot --path src/StayBehind`) verifying rural UK prop/lighting readability, `TacticalHud` four-corner legibility and non-overlap (`ISS-1`), and a complete Slice 1 tactical run through extraction (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Assets/Environment/` (CC0 `.glb` UK field gateposts/yard props and tuned `StandardMaterial3D` resources)
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `docs/sdlc/issues.md` (update `ISS-1` status to `fixed` once verified)
- `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`

## Out of scope

Rigged humanoid characters, Mixamo animations, `BoneAttachment3D` weapons, and physical bergen pack meshes (Phase 06), and fog-of-war terrain dimming, weather particle emitters, or drone static shaders (Phase 07).

## Notes

- Depends on `Epic 01`, `Epic 02`, and `Epic 03`.
- **Prop collision discipline:** Keep small decorative rural props (open wooden gateposts flanking hedgerow gaps, troughs/hay bales tucked beside walls) either visual-only or neatly tucked into existing `Cover` (`layer 16`) / `Obstacles` (`layer 4`) footprints so they never constrict `agent_radius = 0.5` flanking gaps or block `DefaultSlice1Config` patrol waypoint loops.
- **Re-bake and verify before manual run:** Re-bake `NavigationMesh_farmstead` after placing final props, verify `dotnet test tests/StayBehind.Core.Tests` and headless Godot scene load, then complete the rendered desktop window check to close `ISS-1` in `docs/sdlc/issues.md`.

---

## Build note — 2026-11-13

- **Tasks done:**
  - Slice A: Added CC0 procedural `StandardMaterial3D` resources (`mat_uk_ironwork.tres`, `mat_uk_straw_bale.tres`), generated CC0 binary glTF 2.0 `.glb` farmstead dressing props via Godot `GLTFDocument` (`uk_field_gatepost.glb`, `uk_yard_trough.glb`, `uk_hay_bale_stack.glb`), bound `.tres` material overrides via `.glb.import` + `--import`, documented all new entries in `src/StayBehind/Assets/Environment/PROVENANCE.md`, placed 7 terrain-flush visual-only props under `NavigationRegion3D/FarmsteadProps` in `FarmsteadSlice1.tscn` (`GatepostEastGap`, `GatepostWestGap`, `GatepostLaneNorth`, `YardTroughSouthWall`, `YardTroughEastWall`, `HayBaleStackShed`, `HayBaleStackBarn`) without obstructing `agent_radius = 0.5` gaps or `DefaultSlice1Config()` coordinates, and tuned `ProceduralSkyMaterial_uk`, `Environment_uk`, and `DirectionalLight3D` overcast UK lighting and shadows.
  - Slice B: Added `RuralEnvironmentTests.Completed_FarmsteadSlice1_has_zero_greybox_environment_boxes_and_keeps_all_Slice1_spawns_and_waypoints_on_navmesh` (with `pointToSegmentDistanceSqXZ`, `pointInTriangleXZ`, `pointToTriangleDistanceXZ`, and `decodeGridMapCells`) verifying zero `BoxMesh` sub-resources under `NavigationRegion3D`, `.glb` props + `.glb.import` material remappings + overcast lighting, `<= 0.6m` XZ projection onto baked `NavigationMesh_farmstead` triangles for all 4 soldier spawns, 6 patrol spawns, all patrol waypoints, `PatrolRetreatExit`, and cutaway outbuilding interior/doorway points, and untouched `src/StayBehind.Core/` (`StayBehind_Core_and_Interop_remain_unmodified_from_Phase_04_baseline`).
  - Slice C & `ISS-1`: Created `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic04_polish.gd`, verified `AC-1`, `AC-3` (`TacticalHud` `mouse_filter = 2` on `51` controls, non-overlapping panels, zero label clipping, unobstructed world clicks), and `AC-4` (full Slice 1 mission loop -> `MISSION COMPLETE — EXTRACTED`) in both a live rendered `1280x720` macOS Metal (`Forward+`) desktop window and headless Godot, visually inspected captured PNG screenshots (`epic04_desktop_hud.png`, `epic04_desktop_victory.png`), fixed a `MissionCompleteBanner` / `TopRight` overlap caught during inspection, and updated `ISS-1` in `docs/sdlc/issues.md` to `fixed 2026-11-13`.
- **Tests added:**
  - `StayBehind.Core.Tests.RuralEnvironmentTests.Completed_FarmsteadSlice1_has_zero_greybox_environment_boxes_and_keeps_all_Slice1_spawns_and_waypoints_on_navmesh`
  - Godot desktop & headless verification script `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic04_polish.gd`
- **Files touched (complete working tree):**
  - Created: `src/StayBehind/Assets/Environment/mat_uk_ironwork.tres`, `src/StayBehind/Assets/Environment/mat_uk_straw_bale.tres`, `src/StayBehind/Assets/Environment/uk_field_gatepost.glb`, `src/StayBehind/Assets/Environment/uk_field_gatepost.glb.import`, `src/StayBehind/Assets/Environment/uk_hay_bale_stack.glb`, `src/StayBehind/Assets/Environment/uk_hay_bale_stack.glb.import`, `src/StayBehind/Assets/Environment/uk_yard_trough.glb`, `src/StayBehind/Assets/Environment/uk_yard_trough.glb.import`
  - Modified: `src/StayBehind/Assets/Environment/PROVENANCE.md`, `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`, `src/StayBehind/Scenes/Ui/TacticalHud.tscn`, `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`, `docs/sdlc/issues.md`, `docs/sdlc/phase-05-uk-rural-environment/epic-04-rural-farmstead-polish.md`, `docs/sdlc/state.md`
  - Scratch verification script & screenshots: `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic04_polish.gd`, `/Users/will/.gemini/antigravity/brain/5cf98d57-fd5a-47a5-a17a-6e2051194e93/scratch/{epic04_desktop_hud.png,epic04_desktop_victory.png}`
  - `git diff -- src/StayBehind.Core/`: empty (`StayBehind.Core` and `Interop.fs` remain byte-identical to Phase 04).
- **Verification results (after final code/scene/asset edit):**
  - `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln`: `Build succeeded. 0 Warning(s) 0 Error(s)` (exit code `0`).
  - `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 61, Skipped: 0, Total: 61, Duration: 127 ms - StayBehind.Core.Tests.dll (net10.0)` (exit code `0`).
  - `/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --log-file /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/godot_desktop_epic04.log --script /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic04_polish.gd` (rendered `Metal 4.0 - Forward+` on `Apple M4`): exit code `0`, `VERIFY_EPIC04_OK: rural props, overcast lighting, TacticalHud AC-3/ISS-1, and full Slice 1 mission loop verified`.
  - `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --resolution 1280x720 --path src/StayBehind --log-file /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/godot_verify_epic04.log --script /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic04_polish.gd`: exit code `0`, `VERIFY_EPIC04_OK`.
  - Epic 01 (`verify_epic01_terrain.gd`), Epic 02 (`verify_epic02_cover.gd`), Epic 03 (`verify_epic03_outbuilding.gd`) `--headless` non-regression runs: exit code `0` (`VERIFY_OK`, `VERIFY_EPIC02_OK`, `VERIFY_EPIC03_OK`).
- **Deviations from plan:**
  - Updated `src/StayBehind/Scenes/Ui/TacticalHud.tscn` (`TopRight` `offset_left = -370.0`, `MissionCompleteBanner` `margin_left/right = 18`, `MissionCompleteLabel` `font_size = 22`) after the live `1280x720` victory screenshot revealed `MissionCompleteBanner` clipping/overlapping `TopRight/SquadRosterPanel`.
  - Retained the Epic 03 `147`-vertex / `179`-polygon `NavigationMesh_farmstead` bake in `FarmsteadSlice1.tscn` after confirming all 7 `FarmsteadProps` are visual-only (`MeshInstance3D` without colliders) while `NavigationMesh_farmstead` parses static colliders (`geometry_parsed_geometry_type = 1`) and a runtime headless `bake_navigation_mesh(false)` drops the `DoorLintel` `2.0m` doorway bridge (`143` verts / `173` polys).
- **Follow-ups:**
  - None.

---

## Review — 2026-11-13

**Verdict:** `pass with follow-ups`

### Acceptance criteria

| Criterion | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RuralEnvironmentTests.Completed_FarmsteadSlice1_has_zero_greybox_environment_boxes_and_keeps_all_Slice1_spawns_and_waypoints_on_navmesh` + `StayBehind_Core_and_Interop_remain_unmodified_from_Phase_04_baseline` + `verify_epic04_polish.gd` (`[AC-1/Props+Lighting]`) |
| AC-2 | yes | `RuralEnvironmentTests.Completed_FarmsteadSlice1_has_zero_greybox_environment_boxes_and_keeps_all_Slice1_spawns_and_waypoints_on_navmesh` (verifies zero `BoxMesh`, `.glb` props + `.glb.import` bindings, all `4` soldier spawns, `6` patrol spawns, all waypoints, `PatrolRetreatExit`, and `BarnOutbuilding` doorway/interior `<= 0.6m` XZ on baked `NavigationMesh_farmstead` triangles) |
| AC-3 | yes | `verify_epic04_polish.gd` (`[AC-3/HUD]`: `51` controls `mouse_filter = 2`, `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, `TopCenterPause`, `TopCenterVictory` non-overlapping with zero label clipping at `1280x720`) + `godot_desktop_epic04.log` (`Metal 4.0 - Forward+` on `Apple M4`) + `epic04_desktop_hud.png` / `epic04_desktop_victory.png` + `ISS-1` closed (`fixed 2026-11-13`) |
| AC-4 | yes | `verify_epic04_polish.gd` (`[AC-4/Setup+Recon]` + `[AC-4/MissionLoop]`: bergen cache, 4-state weather cycle, drone recon spot/ground, squad advance & firefight to `IsPatrolRouted=true`, extraction `outcome=1` -> `MISSION COMPLETE — EXTRACTED`) |

### Suite result

- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed! - Failed: 0, Passed: 61, Skipped: 0, Total: 61, Duration: 82 ms`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --log-file .../godot_desktop_epic04.log --script .../verify_epic04_polish.gd` -> exit code `0`, `0` errors/warnings, `VERIFY_EPIC04_OK`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --resolution 1280x720 --path src/StayBehind --log-file .../godot_verify_epic04_review.log --script .../verify_epic04_polish.gd` -> exit code `0`, `0` errors/warnings, `VERIFY_EPIC04_OK`
- Non-regression headless checks (`verify_epic01_terrain.gd`, `verify_epic02_cover.gd`, `verify_epic03_outbuilding.gd`) -> exit code `0`, `0` errors/warnings (`VERIFY_OK`, `VERIFY_EPIC02_OK`, `VERIFY_EPIC03_OK`)

### Drift check

- `clean` — `git diff -- src/StayBehind.Core/` is empty, `.glb` + `.glb.import` + `.tres` + `PROVENANCE.md` pipeline matches `architecture.md`, `TacticalHud.tscn` fix addresses the `1280x720` `ISS-1` banner/roster overlap cleanly, zero Phase 06/07 features touched, and all 15 working-tree files belong strictly to Epic 04.

### Correctness & security

- Visual inspection of `epic04_desktop_hud.png` and `epic04_desktop_victory.png` confirms all 4 corner HUD panels and `MISSION COMPLETE — EXTRACTED` banner render cleanly without overlap or clipping.
- Independent Godot probes verified that `FarmsteadProps` add zero static colliders; retaining Epic 03's `147`-vertex/`179`-polygon navmesh preserves intact doorway routing while keeping static-collider alignment valid. Security posture is clean.

### Follow-ups

1. **Navmesh bake non-idempotency at `BarnOutbuilding/WallsBody/DoorLintel`** (recorded as `ISS-4`): `DoorLintel` sits on the `NavigationMesh_farmstead` (`agent_height = 2.0`, `cell_height = 0.25`) voxel quantization boundary, so running `NavigationRegion3D.bake_navigation_mesh()` with `DoorLintel` enabled drops the doorway bridge (`147` -> `143` verts). Raise `DoorLintel` clearance by `~0.25m` (or tune bake height) before any future navmesh re-bake.
