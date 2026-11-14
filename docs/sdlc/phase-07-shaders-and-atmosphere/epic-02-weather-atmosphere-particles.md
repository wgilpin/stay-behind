# Epic 02 — UK Weather Atmosphere and `GPUParticles3D` Precipitation

**Phase:** 07 Shaders and Atmosphere
**Goal:** Add `WeatherAtmosphereController.cs` and camera-tracking `RainParticles`, `FogParticles`, and `SnowParticles` (`GPUParticles3D`) coordinated with `WorldEnvironment` and `DirectionalLight3D` across `Clear`, `Rain`, `Fog`, and `Snow` without touching `StayBehind.Core`.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, cycling weather with `V` (`SetWeather`: `Clear -> Rain -> Fog -> Snow -> Clear`) transforms the look and atmosphere of `FarmsteadSlice1` to match Phase 04's tactical weather rules. `WeatherAtmosphereController.cs` listens to `SimulationHost.SnapshotChanged`, follows `IsometricCameraRig` in horizontal `XZ` so precipitation always fills the active camera frustum, and updates `WorldEnvironment` (`Environment_uk`), `DirectionalLight3D`, and three `GPUParticles3D` emitters: `Clear` renders crisp overcast UK daylight with all precipitation off; `Rain` shifts to dark slate cloud lighting, light damp haze, and wind-slanted rain streaks (`RainParticles`); `Fog` raises dense UK mist in `WorldEnvironment` (`fog_enabled = true`) paired with low-drifting mist billboards (`FogParticles`) while the `Epic 01` fog-of-war shader contracts to the `14m` `EffectiveSightRange`; and `Snow` shifts to pale wintry sky/directional light with softly tumbling snowflakes (`SnowParticles`).

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` and `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.cs`, when inspected by automated tests, then a `WeatherAtmosphere` node wired to `WeatherAtmosphereController.cs` exists outside `NavigationRegion3D` with child `GPUParticles3D` nodes `RainParticles`, `FogParticles`, and `SnowParticles` configured with `ParticleProcessMaterial` and non-`BoxMesh` (`QuadMesh` / `RibbonTrailMesh`) draw passes, zero collision shapes, and untouched `NavigationMesh_farmstead`.
- **AC-2** — Given `WeatherAtmosphereController.cs` and `FarmsteadSlice1.tscn`, when inspected by automated tests, then `Environment_uk` retains `tonemap_mode` and `ssao_enabled = true`, `DirectionalLight3D` retains `shadow_enabled = true`, `light_color`, and `light_energy`, `WeatherAtmosphereController.cs` handles all four `WeatherCondition` states (`Clear`, `Rain`, `Fog`, `Snow`) from `SimulationHost` (`SnapshotChanged` / `CurrentSnapshot.Weather`) and tracks `IsometricCameraRig` XZ position, and `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-3** — Given `FarmsteadSlice1` running in Godot, when `SimulationSnapshotDto.Weather` transitions through `Clear`, `Rain`, `Fog`, and `Snow`, then `WeatherAtmosphereController` toggles `Emitting` so zero particle emitters run in `Clear` and only the matching weather emitter (`RainParticles`, `FogParticles`, or `SnowParticles`) emits while updating `WorldEnvironment.Environment` (`fog_enabled` / `fog_density` / ambient sky tint) and `DirectionalLight3D.LightEnergy` to distinct per-weather presets.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player pans the isometric camera across the sunken lane and northern farmstead while pressing `V` through `Clear -> Rain -> Fog -> Snow -> Clear`, then each weather state renders clearly distinguishable UK sky/fog lighting and camera-following precipitation while keeping rigged actors, cover indicators, fog-of-war boundaries, and `TacticalHud` panels legible.

## Tests

- `ShadersAtmosphereTests.FarmsteadSlice1_and_WeatherAtmosphereController_wire_Clear_Rain_Fog_and_Snow_environment_and_GPUParticles3D` — verifies `WeatherAtmosphere` + `RainParticles`/`FogParticles`/`SnowParticles` (`GPUParticles3D`, `ParticleProcessMaterial`, non-`BoxMesh` draw passes) in `FarmsteadSlice1.tscn`, preservation of `Environment_uk` (`ssao_enabled = true`, `tonemap_mode`), `DirectionalLight3D`, and `NavigationMesh_farmstead`, `WeatherAtmosphereController.cs` bindings to `SimulationHost` and `IsometricCameraRig` across `Clear`/`Rain`/`Fog`/`Snow`, and untouched `StayBehind.Core` (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind`, cycles `V` across `Clear`, `Rain`, `Fog`, and `Snow` while panning the camera, and verifies distinct lighting, `WorldEnvironment` fog, `GPUParticles3D` precipitation, and `EffectiveSightRange` fog-of-war contraction (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.cs`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`

## Out of scope

Modifying `Weather.fs` or any file in `src/StayBehind.Core/`, gameplay sightline/drone multipliers (already implemented in Phase 04), and the drone camera `SubViewport` feed / static shader (`Epic 03`).

## Notes

- Depends on `Epic 01`.
- **No `BoxMesh` in `FarmsteadSlice1.tscn`:** `RuralEnvironmentTests` asserts `Assert.DoesNotContain("""type="BoxMesh" """, tscnText)` and `Assert.DoesNotContain("""BoxMesh(""", tscnText)`. Use `QuadMesh` (with billboard `StandardMaterial3D` or `ShaderMaterial` for rain streaks, mist puffs, and snowflakes) or `RibbonTrailMesh` for every `GPUParticles3D` `draw_pass_1`.
- **Preserving `Environment_uk` & `DirectionalLight3D` `.tscn` baseline:** Keep `Environment_uk` (`tonemap_mode = 2`, `ssao_enabled = true`) and `DirectionalLight3D` (`shadow_enabled = true`, `light_color = ...`, `light_energy = ...`) intact in `FarmsteadSlice1.tscn` (`Clear` default), and duplicate `Environment_uk` at runtime in `WeatherAtmosphereController._Ready()` before mutating `FogEnabled`, `FogDensity`, `FogLightColor`, `AmbientLightEnergy`, and sky colours per weather state.
- **Generous `VisibilityAabb` for orthogonal camera:** Because `IsometricCameraRig/Camera3D` uses orthogonal projection pitched along `(18, 18, 18)`, configure each `GPUParticles3D` with a wide `visibility_aabb` (e.g. `AABB(-35, -8, -35, 70, 28, 70)`) and large emission box extents (`~28 x 14 x 28`) centered on `IsometricCameraRig.GlobalPosition` so particles never frustum-cull when zooming out to `MaxOrthoSize = 40`.
