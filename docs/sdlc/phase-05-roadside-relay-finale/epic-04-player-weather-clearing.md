# Epic 04 — Player-Radius Weather Visual Clearing

**Phase:** 05 Roadside Pharmacy and Comms Relay Finale
**Goal:** Clear rain, fog, and snow weather visuals within a small radius around each living player soldier so the squad and immediate surroundings stay legible in harsh weather (`ISS-31`).
**Done criteria covered:** DC-7 (regression contracts) + `ISS-31`

## Behaviour

After this epic, `Rain`, `Fog`, and `Snow` weather visuals remain atmospheric across the wider battlefield while clearing smoothly within a small radius around each living player soldier on both `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn`. Soldiers and nearby walls, cover, loot props, and immediate ground remain crisp and readable under the player's local clearing pockets. This is strictly a weather-visual clarity change: it does **not** alter `FogOfWarRenderer` shroud/sightline occlusion or enemy detection/visibility (`Weather.fs` / `SpatialSensorService.cs`)—clearing weather around a soldier lets the player see nearby walls and terrain without revealing occluded units or making the soldier easier to spot.

## Acceptance criteria

- **AC-1** — Given `WeatherAtmosphereController.cs`, when `SimulationHost.CurrentSnapshot.Soldiers` contains living player soldiers (`Hp > 0`), the controller extracts their world positions (up to squad capacity, ignoring `Hp <= 0` casualties) via a pure testable helper and passes them alongside clearing inner/outer radii into the weather clearing shader uniforms on every frame/snapshot while preserving `Clear`, `Rain`, `Fog`, and `Snow` lighting/environment presets and `SyncCameraPositionXZ`.
- **AC-2** — Given `RainParticles`, `FogParticles`, and `SnowParticles` in `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn` (and softened `WorldEnvironment` distance fog / local fog-sheet clearing), when a fragment/particle lies within the inner clearing radius of any living player soldier, its weather opacity is strongly attenuated (nearly clear), smoothly blending back to full weather intensity across the outer falloff radius—with `Fog` and `Rain` billboards cleared most noticeably and `Snow` flakes also cleared around each soldier.
- **AC-3** — Given `FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`, `FogOfWarRenderer.cs`, `SpatialSensorService.cs`, and `StayBehind.Core`, clearing weather visuals around a soldier leaves `FogOfWarRenderer` sightline/explored shrouding, enemy detection/visibility rules, and all existing `ShadersAtmosphereTests`, `RoadsideRelayMapTests`, and `StayBehind.Core` purity contracts unchanged: zero `BoxMesh` anywhere in map scenes or weather shaders, zero `CollisionShape3D` under `WeatherAtmosphere`, `QuadMesh` or `RibbonTrailMesh` draw passes on all three `GPUParticles3D` emitters, intact `Environment_uk` / `DirectionalLight3D` / `NavigationMesh`, and zero `Godot` references in `src/StayBehind.Core/*.fs`.

## Tests

- `ShadersAtmosphereTests.WeatherAtmosphereController_computes_living_soldier_clearing_radii_and_updates_weather_shader_uniforms` — proves `AC-1`.
- `ShadersAtmosphereTests.Weather_particle_shader_and_both_map_scenes_wire_player_radius_clearing_for_Rain_Fog_and_Snow` — proves `AC-2` and `AC-3`.
- Manual / rendered Godot 4.7.2 verification (`godot --path src/StayBehind`) across `Rain`, `Fog`, and `Snow` confirming clear pockets around moving soldiers while preserving outer-map weather density.

## Files

- `src/StayBehind/Shaders/weather_particle.gdshader` (new)
- `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.cs`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scenes/Maps/RoadsideRelay.tscn`
- `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`

## Out of scope

Simulation sight-range, patrol-detection weather multipliers, or enemy spotting in `src/StayBehind.Core/Weather.fs` and `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`; `FogOfWarRenderer` line-of-sight shroud calculations (`fog_of_war.gdshader`); or new `WeatherCondition` presets. Only visual weather particle/atmosphere rendering changes.

## Notes

- Keep `ParticleProcessMaterial` and `QuadMesh` (`draw_pass_1`) on `RainParticles`, `FogParticles`, and `SnowParticles` in `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn` so existing regex assertions in `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs` (`lines 136–155`) stay green; assign the custom `ShaderMaterial` via `QuadMesh.material` (or `material_override`) and avoid `BoxMesh`.
- Preserve `StandardMaterial3D` visual features in the `.gdshader`: billboard alignment for `FogParticles` and `SnowParticles` (`MODELVIEW_MATRIX` camera-facing billboard), particle velocity Y-alignment for `RainParticles`, `vertex_color_use_as_albedo` / `color_ramp` fade, and radial soft-particle texture falloff for fog/snow.
- Note that `WorldEnvironment` `FogDensity` affects screen-space depth uniformly across the whole camera frustum; tune `FogDensity` (especially `Fog = 0.0135f` and `Rain = 0.0065f`) alongside the per-soldier particle clearing shader so close-in fog haze does not wash out the cleared radius around each soldier.

## Build note — 2026-11-15

**Result:** green

### Tasks done
- Created `src/StayBehind/Shaders/weather_particle.gdshader` preserving `QuadMesh` particle billboarding (`Fog`, `Snow`) and velocity alignment (`Rain`), vertex `COLOR` / `color_ramp` tinting, and soft-particle radial falloff while attenuating particle alpha to `cleared_min_alpha` (`0.18` Fog, `0.22` Rain, `0.25` Snow) inside `clear_inner_radius` (`2.2m`) and ramping smoothly to `clear_outer_radius` (`5.8m`) along both the camera sightline (`INV_VIEW_MATRIX[2].xyz`) and 3D proximity around up to 4 living soldier positions.
- Created `src/StayBehind/Shaders/weather_fog_overlay.gdshader` (`hint_depth_texture`, `INV_PROJECTION_MATRIX`, `INV_VIEW_MATRIX`, `render_priority = -5` before `mat_fog_of_war.tres` `render_priority = 10`) to reconstruct 3D world positions and render localized atmospheric fog/mist outside each living soldier's clearing cone/radius (`cleared_min_alpha = 0.22`, `2.2m`–`5.8m`) while keeping the immediate area around each soldier and nearby walls legible without affecting `FogOfWarRenderer` shrouds or `SpatialSensorService`.
- Extended `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.cs` with `ExtractLivingSoldierClearingPositions` (`Hp > 0`, capped to `MaxClearedSoldiers = 4`), `ResolveClearingRadii`, `ResolveAtmosphereFogOverlayAlpha` (`Rain = 0.14f`, `Fog = 0.34f`, `Snow = 0.10f`, `Clear = 0.0f`), runtime `WeatherFogOverlay` (`QuadMesh` `2x2`, `ExtraCullMargin = 16384`), disabled uniform `WorldEnvironment` `FogEnabled` (`false`, `FogDensity = 0.0f`) so global exponential fog no longer washes out the cleared player pocket, and per-snapshot/per-frame `SyncPlayerClearingUniforms`.
- Wired `ShaderMaterial_rain`, `ShaderMaterial_fog`, and `ShaderMaterial_snow` (`clear_inner_radius = 2.2`, `clear_outer_radius = 5.8`, `cleared_min_alpha = 0.22 / 0.18 / 0.25`) with balanced outer particle counts (`Rain = 1200`, `Fog = 200`, `Snow = 720`) in `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` and `src/StayBehind/Scenes/Maps/RoadsideRelay.tscn`.

### Tests added
- `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`:
  - `WeatherAtmosphereController_computes_living_soldier_clearing_radii_and_updates_weather_shader_uniforms`
  - `Weather_particle_shader_and_both_map_scenes_wire_player_radius_clearing_for_Rain_Fog_and_Snow`

### Suite result
- `GIT_CONFIG_GLOBAL=/dev/null /usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false`: `Build succeeded. 0 Warning(s), 0 Error(s)`.
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`: `Passed! - Failed: 0, Passed: 200, Skipped: 0, Total: 200, Duration: 316 ms - StayBehind.Core.Tests.dll (net10.0)`.
- Headless Godot 4.7.2 verification (`FarmsteadSlice1.tscn` and `RoadsideRelay.tscn`): exited `0` (`HEADLESS_WEATHER_TUNED_OK`), verifying `WeatherFogOverlay` (`QuadMesh`, `render_priority = -5`), disabled uniform `WorldEnvironment` fog, `max_fog_alpha` transitions (`0.14`/`0.34`/`0.10`/`0.0`), and `player_count=4`, `clear_inner_radius=2.2`, `clear_outer_radius=5.8` across `WeatherFogOverlay`, `RainParticles`, `FogParticles`, and `SnowParticles`.

### Deviations from the plan
- Added `src/StayBehind/Shaders/weather_fog_overlay.gdshader` and runtime `WeatherFogOverlay` (`QuadMesh`, `render_priority = -5`) while disabling uniform `WorldEnvironment` `FogEnabled` (`0.0f`), and upgraded clearing from ground-XZ distance to camera-sightline + 3D sphere clearing, because global exponential `WorldEnvironment` fog and elevated diagonal particles still obscured soldiers and nearby walls uniformly under the initial XZ-only particle pass.

### Follow-ups
- Visual desktop check (`godot --path src/StayBehind`) across `Rain`, `Fog`, and `Snow` to verify clearing pockets around soldiers near walls in live Metal rendering.

### Tooling / Invariant candidates
- None.

---

## Review — 2026-11-16

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ShadersAtmosphereTests.WeatherAtmosphereController_computes_living_soldier_clearing_radii_and_updates_weather_shader_uniforms` |
| AC-2 | yes | `ShadersAtmosphereTests.Weather_particle_shader_and_both_map_scenes_wire_player_radius_clearing_for_Rain_Fog_and_Snow` |
| AC-3 | yes | `ShadersAtmosphereTests.Weather_particle_shader_and_both_map_scenes_wire_player_radius_clearing_for_Rain_Fog_and_Snow` (with `RoadsideRelayMapTests`) |

### Drift

None.

### Findings

1. **Non-blocking (manual Metal shader check pending):** `epic-04-player-weather-clearing.md` `## Tests` calls for a rendered Godot 4.7.2 check (`godot --path src/StayBehind`) across `Rain`, `Fog`, and `Snow`; only headless Godot (`Dummy` renderer, `HEADLESS_WEATHER_CLEARING_OK`) and `StayBehind.Core.Tests` (`200 passed, 0 failed, 0 skipped`) executed, so live Metal Forward+ `hint_depth_texture` / `INV_PROJECTION_MATRIX` rendering of `src/StayBehind/Shaders/weather_fog_overlay.gdshader` and `src/StayBehind/Shaders/weather_particle.gdshader` has not yet been visually verified in a GUI run.

### Follow-ups

1. Run `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind` and cycle `Rain`, `Fog`, and `Snow` near walls on `FarmsteadSlice1` and `RoadsideRelay` to confirm Metal shader compilation and clearing pocket legibility.
