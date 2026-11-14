# Epic 01 — 2D Fog-of-War Terrain Dimming Shader

**Phase:** 07 Shaders and Atmosphere
**Goal:** Add `fog_of_war.gdshader`, `mat_fog_of_war.tres`, and a dynamic 2D world-XZ visibility/explored `ImageTexture` in `FogOfWarRenderer.cs` that dims unexplored and unseen terrain on `FarmsteadSlice1` while keeping `StayBehind.Core` and `Interop.fs` untouched.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, launching `godot --path src/StayBehind` renders `FarmsteadSlice1` under a live 2D tactical fog-of-war shader (`src/StayBehind/Shaders/fog_of_war.gdshader`). Unexplored areas of the northern farmstead are visibly darkened under a deep tactical shroud, terrain currently inside any living squadmate's `EffectiveSightRange` (respecting `Kneeling` vs `Standing` height and Jolt `Obstacles`/`Terrain` line-of-sight occlusion) or inside an airborne quadcopter's `ReconRadius` renders at full clarity, and previously scouted ground transitions to an intermediate explored-but-unseen dim level once observers move away or weather narrows `EffectiveSightRange`. `FogOfWarRenderer.cs` continues hiding unspotted `PatrolActor` nodes and disabling their `SelectionBody` colliders while keeping squad actors, tactical rings/labels, Jolt raycasts, and `StayBehind.Core` completely unchanged.

## Acceptance criteria

- **AC-1** — Given the Phase 04 `StayBehind.Core` baseline, when `dotnet test tests/StayBehind.Core.Tests` runs, then every file under `src/StayBehind.Core/` (including `Interop.fs` and `StayBehind.Core.fsproj`) matches its Phase 04 SHA-256 digest with zero `GodotSharp` assembly references and all prior tests pass.
- **AC-2** — Given `src/StayBehind/Shaders/`, when inspected by automated tests, then `fog_of_war.gdshader` (`shader_type spatial`) and `mat_fog_of_war.tres` (`ShaderMaterial`) exist on disk and declare uniforms for the 2D fog texture (`sampler2D`), world-XZ map bounds, and unexplored vs explored-unseen dimming parameters.
- **AC-3** — Given `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs` and `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`, when inspected by automated tests, then `FogOfWarRenderer.cs` maintains a 2D `Image` / `ImageTexture` encoding live visibility and persistent explored memory from `SimulationSnapshotDto` (`Soldiers`, `EffectiveSightRange`, and airborne `Drone` `ReconRadius`) with Jolt obstacle LOS checks, binds `mat_fog_of_war.tres` to the farmstead terrain/environment visuals without introducing any `BoxMesh` sub-resources or altering `NavigationMesh_farmstead`, and preserves patrol `IsSpotted` visibility and `SelectionBody` collider toggling.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the squad starts in the southern sunken lane, moves or flies the quadcopter (`Q`) north to scout the farmstead, and then withdraws or grounds the drone (`G`), then unexplored terrain starts darkened, active observer/drone vision lights up terrain in real time (blocked behind building walls), and previously seen terrain remains at the intermediate explored-shroud brightness.

## Tests

- `ShadersAtmosphereTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_07` — verifies SHA-256 digests of all 9 files in `src/StayBehind.Core/` and zero `GodotSharp` assembly references (`AC-1`).
- `ShadersAtmosphereTests.FogOfWarRenderer_and_FarmsteadSlice1_wire_spatial_2D_fog_of_war_shader_without_BoxMesh` — verifies `fog_of_war.gdshader` (`shader_type spatial` + `sampler2D` + world-XZ uniforms), `mat_fog_of_war.tres`, `FogOfWarRenderer.cs` `ImageTexture` / explored-memory / `EffectiveSightRange` / `ReconRadius` / patrol-spotting logic, and `FarmsteadSlice1.tscn` binding with zero `BoxMesh` regressions and intact `NavigationMesh_farmstead` (`AC-2`, `AC-3`).
- `Manual: DC-2 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies unexplored darkening, live squad/drone vision reveal with building wall LOS occlusion, and persistent explored-shroud dimming (`AC-4`).

## Files

- `src/StayBehind/Shaders/fog_of_war.gdshader`
- `src/StayBehind/Shaders/mat_fog_of_war.tres`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`

## Out of scope

`WorldEnvironment` and `GPUParticles3D` rain/fog/snow weather visuals (`Epic 02`), drone camera `SubViewport` feed and signal-degradation static shader (`Epic 03`), and any changes to `src/StayBehind.Core/`.

## Notes

- **Architecture seam ([ADR 0001](../../adr/0001-fsharp-core-sensor-snapshot.md)):** Do not modify any file under `src/StayBehind.Core/`. Read observer positions, stances, `EffectiveSightRange`, and `Drone` (`FlightMode`, `Battery`, `Position`, `ReconRadius`) strictly from `SimulationSnapshotDto` inside `FogOfWarRenderer.Apply(...)`.
- **Orthographic + perspective compatible spatial shader:** Compute world `XZ` directly in `vertex()` (`varying vec2 v_world_xz; void vertex() { v_world_xz = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz; }`) and apply `mat_fog_of_war.tres` (`render_mode blend_mix, unshaded, cull_back, depth_draw_never;`) via `GeometryInstance3D.MaterialOverlay` across terrain/environment surfaces under `NavigationRegion3D` (excluding cutaway hidden roofs when hidden, actors, and UI gizmos) so the shroud conforms cleanly to the `-0.78m` sunken lane and works identically in both the orthogonal main camera and `Epic 03`'s perspective drone `SubViewport`.
- **Preserving `RuralEnvironmentTests` invariants (`ISS-4`):** Never add a `BoxMesh` to `FarmsteadSlice1.tscn` (`RuralEnvironmentTests` asserts `DoesNotContain("BoxMesh")`), and do not re-bake `NavigationMesh_farmstead`. Expose lightweight read-only inspection helpers on `FogOfWarRenderer` (such as querying visibility/explored values at `(worldX, worldZ)`) so desktop/runtime verification scripts can assert exact fog cell transitions alongside screenshot checks.

## Build note — 2026-11-14

### Tasks done
- Created `src/StayBehind/Shaders/fog_of_war.gdshader` (`shader_type spatial`, `render_mode blend_mix, unshaded, cull_back, depth_draw_never`) computing world-XZ UVs via `(MODEL_MATRIX * vec4(VERTEX, 1.0)).xz` against `map_min` (`-30, -30`) and `map_size` (`60, 60`), blending `unexplored_darkness` (`0.80`), `explored_darkness` (`0.44`), and live visibility from `sampler2D fog_texture` (`filter_linear, repeat_disable`).
- Created `src/StayBehind/Shaders/mat_fog_of_war.tres` (`ShaderMaterial`, `render_priority = 10`) binding `fog_of_war.gdshader` with default map bounds and shroud parameters.
- Updated `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs` to maintain a `120x120` (`0.5m` cell) `Image` / `ImageTexture` (`Image.Format.Rgba8`) tracking live visibility (`R`) and persistent explored memory (`G`) from `SimulationSnapshotDto` (`Soldiers` living `EffectiveSightRange` with `Standing` vs `Kneeling` height and Jolt `Terrain`/`Obstacle`/`Cover` LOS occlusion, plus airborne `Drone` `ReconRadius` with Jolt `Terrain`/`Obstacle` LOS occlusion and `1.75m` smoothstep edge feathering), bind `mat_fog_of_war.tres` across `NavigationRegion3D` `MeshInstance3D.MaterialOverlay` and `CoverGridMap` runtime surface `NextPass`, preserve patrol `IsSpotted` visibility and `SelectionBody/CollisionShape3D` toggling, and expose `GetVisibilityAt`, `GetExploredAt`, `IsVisibleAt`, and `IsExploredAt`.
- Wired `mat_fog_of_war.tres` onto `FogOfWarRenderer` in `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` with zero `BoxMesh` additions and `NavigationMesh_farmstead` left untouched.
- Added `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs` and registered it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

### Tests added
- `ShadersAtmosphereTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_07`
- `ShadersAtmosphereTests.FogOfWarRenderer_and_FarmsteadSlice1_wire_spatial_2D_fog_of_war_shader_without_BoxMesh`

### Suite & desktop verification
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln -p:EnableSourceControlManagerQueries=false && DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false`
  - Build: `Build succeeded. 0 Warning(s) 0 Error(s)`
  - Tests: `Passed! - Failed: 0, Passed: 68, Skipped: 0, Total: 68, Duration: 71 ms - StayBehind.Core.Tests.dll (net10.0)`
- Rendered `1280x720` Godot 4.7.2 desktop walkthrough:
  - Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/c5bc5864-6d66-4451-bf61-58d3b99b2f68/scratch/verify_fog_walkthrough.gd`
  - Output:
    - `START_CHECK lane_vis=1.0 lane_exp=1.0 north_vis=0.0 north_exp=0.0`, `START_PATROL1_VISIBLE=false`
    - `SELECTED_AFTER_CLICK=soldier-1`, `DRONE_MODE_AFTER_Q=1 ctrl_drone_mode=true`
    - `DRONE_SCOUT pos=(0.25075, 0.0, -4.749252) mode=1 north_scout_vis=1.0 north_scout_exp=1.0`
    - `AFTER_GROUND mode=0 north_scout_vis=0.0 north_scout_exp=1.0 far_vis=0.0 far_exp=0.0`
    - `SOLDIER_SHED_LOS s1_pos=(2.85973, 0.37845, 0.606831) front_vis=1.0 behind_shed_vis=0.0`
  - Visual PNG inspection (`01_start_sunken_lane.png` through `05_soldier_obstacle_los_occlusion.png`): confirmed clear sunken lane & `28m` squad vision arc, deeply darkened unexplored northern farmstead, live `12m` drone `ReconRadius` illumination on flight north, persistent intermediate explored shroud after `G` grounding, and real-time LOS occlusion shadow cones behind `FarmShed` and `BarnOutbuilding`.

### Deviations from the plan
- None (also wired `NextPass` at runtime on `CoverGridMap` `MeshLibrary` surface materials in addition to `MeshInstance3D.MaterialOverlay` under `NavigationRegion3D` so hedgerows and dry-stone walls darken consistently with terrain).

### Follow-ups
- None.

---

## Review — 2026-11-14

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ShadersAtmosphereTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_07` |
| AC-2 | yes | `ShadersAtmosphereTests.FogOfWarRenderer_and_FarmsteadSlice1_wire_spatial_2D_fog_of_war_shader_without_BoxMesh` |
| AC-3 | yes | `ShadersAtmosphereTests.FogOfWarRenderer_and_FarmsteadSlice1_wire_spatial_2D_fog_of_war_shader_without_BoxMesh` |
| AC-4 | yes | Rendered desktop Godot 4.7.2 (`1280x720`) walkthrough (`verify_fog_walkthrough.gd`) and 5 PNG inspections recorded in build note |

### Drift

None.

### Findings

None.

### Follow-ups

None.
