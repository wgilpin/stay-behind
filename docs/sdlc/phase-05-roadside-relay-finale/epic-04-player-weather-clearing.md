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
