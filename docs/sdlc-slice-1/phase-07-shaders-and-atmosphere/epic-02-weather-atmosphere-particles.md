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

## Build note — 2026-11-14

### Tasks done
- Created `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.cs` subscribing to `SimulationHost.SnapshotChanged`, tracking `IsometricCameraRig.GlobalPosition` in `XZ` every `_Process` frame, duplicating `Environment_uk` (plus `Sky_uk` and `ProceduralSkyMaterial_uk`) at runtime in `_Ready()`, and switching `DirectionalLight3D`, `WorldEnvironment.Environment`, sky tint, and `GPUParticles3D.Emitting` across `Clear`, `Rain`, `Fog`, and `Snow`.
- Updated `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` to attach `WeatherAtmosphere` (`Node3D`) directly under root (outside `NavigationRegion3D`, zero collision shapes, untouched `NavigationMesh_farmstead`) with child `GPUParticles3D` emitters `RainParticles`, `FogParticles`, and `SnowParticles` using `ParticleProcessMaterial` and `QuadMesh` draw passes (`BoxMesh` count = 0).
- Added `ShadersAtmosphereTests.FarmsteadSlice1_and_WeatherAtmosphereController_wire_Clear_Rain_Fog_and_Snow_environment_and_GPUParticles3D` in `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`.

### Chosen presets & particle parameters
- **Clear:** all emitters off; `fog_enabled = false`, `fog_density = 0.0`, `ambient_light_energy = 1.05`, `light_color = (0.92, 0.94, 0.98)`, `light_energy = 1.15`, overcast UK sky `(0.46, 0.52, 0.58)` / `(0.68, 0.72, 0.75)`.
- **Rain:** `RainParticles` (`amount = 650`, `lifetime = 0.9`, `preprocess = 0.5`, `emission_box_extents = (28, 8, 28)`, `visibility_aabb = AABB(-35, -14, -35, 70, 28, 70)`, `particle_flag_align_y = true`, wind `direction = (-0.42, -1, 0.2)`, `gravity = (-7.5, -20, 3.5)`, `QuadMesh` `0.05 x 1.35` with `cull_mode = 2` so wind-slanted streaks align to velocity); `fog_enabled = true`, `fog_density = 0.0065`, `ambient_light_energy = 0.70`, `light_color = (0.58, 0.67, 0.79)`, `light_energy = 0.54`.
- **Fog:** `FogParticles` (`amount = 140`, `lifetime = 4.5`, `preprocess = 2.0`, `emission_box_extents = (26, 1.6, 26)`, `visibility_aabb = AABB(-35, -8, -35, 70, 20, 70)`, `QuadMesh` `10.5 x 5.2` with radial `GradientTexture2D` + lifetime fade `GradientTexture1D` and `billboard_mode = 3`); `fog_enabled = true`, `fog_density = 0.0135`, `fog_sky_affect = 0.85`, `ambient_light_energy = 0.88`, `light_color = (0.76, 0.80, 0.82)`, `light_energy = 0.48`.
- **Snow:** `SnowParticles` (`amount = 420`, `lifetime = 3.2`, `preprocess = 1.5`, `emission_box_extents = (28, 8, 28)`, `visibility_aabb = AABB(-35, -14, -35, 70, 28, 70)`, `turbulence_enabled = true`, `QuadMesh` `0.24 x 0.24` with radial `GradientTexture2D` + lifetime fade `GradientTexture1D` and `billboard_mode = 3`); `fog_enabled = true`, `fog_density = 0.0040`, `ambient_light_energy = 1.12`, `light_color = (0.89, 0.94, 1.00)`, `light_energy = 0.92`.

### Tests & desktop verification
- `dotnet build --no-restore StayBehind.sln`: succeeded (`0 Warning(s), 0 Error(s)`).
- `dotnet test --no-restore tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 69, Skipped: 0, Total: 69` (including `StayBehind_Core_and_Interop_remain_unmodified_in_Phase_07` and `FarmsteadSlice1_and_WeatherAtmosphereController_wire_Clear_Rain_Fog_and_Snow_environment_and_GPUParticles3D`).
- Godot 4.7.2 `1280x720` Metal walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --script .../scratch/verify_weather.gd`): `WALKTHROUGH PASSED ALL CHECKS`:
  - `[CLEAR] weather=0 hud='WEATHER: CLEAR | LOS: 28m' emitters=(R:false,F:false,S:false) fog=(enabled:false,density:0.0000) lightEnergy=1.15 cam=(0.00,12.00) weatherPos=(0.00,12.00)`
  - `[RAIN] weather=1 hud='WEATHER: RAIN | LOS: 21m' emitters=(R:true,F:false,S:false) fog=(enabled:true,density:0.0065) lightEnergy=0.54 cam=(-6.31,5.69) weatherPos=(-6.31,5.69)`
  - `[FOG] weather=2 hud='WEATHER: FOG | LOS: 14m' emitters=(R:false,F:true,S:false) fog=(enabled:true,density:0.0135) lightEnergy=0.48 cam=(-2.25,1.58) weatherPos=(-2.25,1.58)`
  - `[SNOW] weather=3 hud='WEATHER: SNOW | LOS: 22.4m' emitters=(R:false,F:false,S:true) fog=(enabled:true,density:0.0040) lightEnergy=0.92 cam=(1.87,5.69) weatherPos=(1.87,5.69)`
  - `[CLEAR_RETURN] weather=0 hud='WEATHER: CLEAR | LOS: 28m' emitters=(R:false,F:false,S:false) fog=(enabled:false,density:0.0000) lightEnergy=1.15 cam=(1.87,5.69) weatherPos=(1.87,5.69)`
- Visual PNG inspection (`weather_01_clear.png` .. `weather_05_clear_return.png`):
  - Initial `FogDensity = 0.025` washed out orthogonal-camera contrast and `billboard_mode = 2` forced rain streaks vertical; tuned `FogDensity` to `0.0135` (Fog), `0.0065` (Rain), `0.0040` (Snow) and switched rain `QuadMesh` material to `cull_mode = 2` with `billboard_mode = 0`. Re-captured PNGs confirmed crisp wind-slanted rain streaks, thick drifting UK mist clouds, pale wintry snowflakes, legible rigged soldiers, cover indicators, fog-of-war perimeter (`28m / 21m / 14m / 22.4m`), and unobstructed `TacticalHud` panels.

### Deviations & follow-ups
- None. `src/StayBehind.Core/` remains untouched.

## Review — 2026-11-14

**Verdict:** pass

### Acceptance Criteria

| Criterion | Proof | Runs? |
|---|---|---|
| AC-1 | `WeatherAtmosphere` (`WeatherAtmosphereController.cs`) outside `NavigationRegion3D` in `FarmsteadSlice1.tscn` with `RainParticles`/`FogParticles`/`SnowParticles` (`GPUParticles3D`, `ParticleProcessMaterial`, `QuadMesh` draw passes, zero `BoxMesh`, zero collision shapes, untouched `NavigationMesh_farmstead`), proved by `ShadersAtmosphereTests.FarmsteadSlice1_and_WeatherAtmosphereController_wire_Clear_Rain_Fog_and_Snow_environment_and_GPUParticles3D`. | yes |
| AC-2 | `Environment_uk` (`tonemap_mode`, `ssao_enabled = true`) and `DirectionalLight3D` (`shadow_enabled = true`, `light_color`, `light_energy`) retained; `WeatherAtmosphereController.cs` subscribes to `SimulationHost.SnapshotChanged`, switches all 4 `WeatherCondition` states, and tracks `IsometricCameraRig` XZ position; `StayBehind.Core` untouched (`69/69` tests pass). | yes |
| AC-3 | `ApplyWeather` / `SetEmitterActive` / `DuplicateRuntimeEnvironment` toggle particle emitters exclusively per state and apply per-weather `WorldEnvironment` fog/ambient/sky and `DirectionalLight3D.LightEnergy`, proved by test assertions plus Godot 4.7.2 walkthrough & PNGs. | yes |
| AC-4 | Godot 4.7.2 `1280x720` Metal walkthrough across `Clear -> Rain -> Fog -> Snow -> Clear` with WASD camera panning + screenshot inspection (`weather_01_clear.png`..`weather_04_snow.png`) confirm distinct UK lighting/fog, wind-slanted rain, drifting mist, snow flakes, contracted fog-of-war perimeter, and legible units/HUD. | yes |

### Drift & Security Findings
- **Drift:** None.
- **Correctness & Security:** None (`GetNodeOrNull` null guards, `_ExitTree` signal unsubscribe, runtime `Environment`/`Sky`/`ProceduralSkyMaterial` duplication, exhaustive `WeatherCondition` fallback).
- **Test Suite:** `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` — Passed: 69, Failed: 0, Skipped: 0 (Total: 69).
