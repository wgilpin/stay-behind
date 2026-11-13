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
