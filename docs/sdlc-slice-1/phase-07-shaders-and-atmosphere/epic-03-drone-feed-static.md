# Epic 03 — Drone Camera Feed and Signal-Degradation Static Shader

**Phase:** 07 Shaders and Atmosphere
**Goal:** Add `drone_static.gdshader`, `mat_drone_static.tres`, `DroneFeedPresenter.cs`, and a non-overlapping `SubViewport` aerial `DroneFeedPanel` in `TacticalHud.tscn` displaying presentation-only range-, battery-, and weather-driven static, then verify the complete Phase 07 Slice 1 tactical run.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, launching the quadcopter (`Q`) into `Piloted` or `HoverLocked` flight opens a compact tactical Picture-in-Picture `DroneFeedPanel` in the open right-middle slot of `TacticalHud` (`1280x720`) showing a live overhead aerial `SubViewport` `Camera3D` view of `FarmsteadSlice1` positioned at `DronePosition` (`Y = SpatialSensorService.DroneAltitude`). A `ColorRect` overlay running `src/StayBehind/Shaders/drone_static.gdshader` (`shader_type canvas_item`) applies tactical drone-feed grading (monochrome/desaturated recon feed, scanlines, and rolling noise grain) whose interference intensity scales presentation-only from three `SimulationSnapshotDto` inputs without touching `StayBehind.Core`: horizontal operator-to-drone distance relative to `Drone.MaxRange`, remaining `Drone.Battery`, and active `Weather` (`Clear` crisp close-range link, `Snow` elevated baseline interference and shorter `MaxRange`, and `Rain`/`Fog` or `0%` battery / `G` grounding cleanly closing the airborne feed). Every `Control` in `DroneFeedPanel` sets `mouse_filter = 2` so world clicks pass straight through unimpeded.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Shaders/`, when inspected by automated tests, then `drone_static.gdshader` (`shader_type canvas_item`) and `mat_drone_static.tres` (`ShaderMaterial`) exist on disk and declare uniforms driving static intensity, scanline/noise interference, range ratio, battery level, and weather degradation.
- **AC-2** — Given `src/StayBehind/Scenes/Ui/TacticalHud.tscn` and `src/StayBehind/Scripts/Presentation/DroneFeedPresenter.cs`, when inspected by automated tests, then `TacticalHud.tscn` defines `DroneFeedPanel` anchored in the right-middle HUD band (`offset_top >= 196` and `offset_bottom <= 656` at `1280x720`, zero overlap with `TopLeft`, `TopCenter`, `TopRight`, `BottomLeft`, and `BottomRight`) with `mouse_filter = 2` on every `Control` node, contains a `SubViewportContainer` -> `SubViewport` -> `Camera3D` plus a `ColorRect` bound to `mat_drone_static.tres`, and `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-3** — Given `DroneFeedPresenter.cs` connected to `SimulationHost`, when `DroneSnapshotDto.FlightMode` is `Piloted` or `HoverLocked` with `Battery > 0`, then `DroneFeedPanel` is visible, `SubViewport.World3D` shares the active scene `World3D` while `IsometricCameraRig/Camera3D` remains the root viewport's `Current` camera, the aerial `Camera3D` tracks `Drone.Position` at `DroneAltitude`, and computed static intensity increases monotonically as horizontal operator-to-drone range approaches `MaxRange`, as `Battery` drops toward `0`, or when `Weather` is `Snow`, while `Grounded` hides `DroneFeedPanel` and sets `SubViewport` update mode to disabled.
- **AC-4** — Given the completed Phase 07 build running in `godot --path src/StayBehind` (`1280x720`), when the player executes a full Slice 1 mission — caching bergens (`B`) in the sunken lane, piloting (`Q`) and hover-locking the drone across near/far ranges and weather states (`V`), fighting and routing >50% of the Russian patrol under the 2D fog-of-war shader and `GPUParticles3D` weather, and extracting (`E`) at the bergen stash — then all three Phase 07 presentation systems (`fog_of_war.gdshader`, `WeatherAtmosphereController`, and `DroneFeedPanel` static) render cleanly with zero HUD overlap, zero blocked clicks, and `MISSION COMPLETE — EXTRACTED`.

## Tests

- `ShadersAtmosphereTests.TacticalHud_and_DroneFeedPresenter_wire_SubViewport_feed_and_range_battery_weather_static_shader` — verifies `drone_static.gdshader` (`shader_type canvas_item` + static/range/battery/weather uniforms), `mat_drone_static.tres`, `TacticalHud.tscn` `DroneFeedPanel` non-overlapping `1280x720` offsets, `SubViewport`/`Camera3D`/`ColorRect` hierarchy, `mouse_filter = 2` on every `Control` in `TacticalHud.tscn`, `DroneFeedPresenter.cs` range/battery/weather static calculation and `World3D` binding, and untouched `StayBehind.Core` (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-6 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` at `1280x720`, verifies live `DroneFeedPanel` feed, range/battery/weather static progression, click-through transparency, zero HUD panel overlap, and a complete Slice 1 mission run to `MISSION COMPLETE — EXTRACTED` with fog-of-war, weather particles, and drone static active (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Shaders/drone_static.gdshader`
- `src/StayBehind/Shaders/mat_drone_static.tres`
- `src/StayBehind/Scripts/Presentation/DroneFeedPresenter.cs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`

## Out of scope

Electronic warfare (EW) jammer gameplay mechanics (`concept.md` out of scope for Slice 1), modifying `DroneSnapshotDto.SignalQuality` or any file in `src/StayBehind.Core/`, and replacing `DroneActor.tscn` 3D meshes.

## Notes

- Depends on `Epic 01` and `Epic 02`.
- **Sharing `World3D` safely in Godot 4.7:** In `DroneFeedPresenter._Ready()`, assign `_subViewport.World3D = GetViewport()?.FindWorld3D()` and keep `DroneCamera3D.Current = true` inside `_subViewport` (a camera inside a `SubViewport` only becomes current for that `SubViewport` and never steals `IsometricCameraRig/Camera3D.Current` on the root `Window` viewport). Toggle `_subViewport.RenderTargetUpdateMode` between `SubViewport.UpdateMode.WhenVisible` when airborne and `SubViewport.UpdateMode.Disabled` when `Grounded` so stowed drones cost zero render time.
- **`TacticalHud.tscn` layout & `mouse_filter = 2` (`ISS-1`):** Anchor `DroneFeedPanel` to the right edge (`anchor_left = 1.0`, `anchor_right = 1.0`, `offset_left = -280.0`, `offset_right = -20.0`, `offset_top = 204.0`, `offset_bottom = 414.0`) so it sits cleanly between `TopRight` (`offset_bottom = 190.0`) and `BottomRight` (`720 - 56 = 664.0`) at `1280x720`, and set `mouse_filter = 2` on `DroneFeedPanel` and every child `Control` (`SubViewportContainer`, `ColorRect`, `PanelContainer`, `MarginContainer`, `VBoxContainer`, `Label`).
- **Expose testable static calculation:** Expose a pure static helper or read-only property on `DroneFeedPresenter` (e.g. `CurrentStaticIntensity`, `RangeRatio`, `BatteryLevel`, `WeatherFactor`) so runtime desktop verification scripts can assert exact static escalation alongside visual `1280x720` PNG inspection.

## Build note — 2026-11-14

### Tasks done
- Added `src/StayBehind/Shaders/drone_static.gdshader` (`shader_type canvas_item`) and `src/StayBehind/Shaders/mat_drone_static.tres` (`ShaderMaterial`) driving recon monochrome/desaturated grading, CRT scanlines, animated grain noise, horizontal sync tear jitter, and edge vignette from `static_intensity`, `scanline_strength`, `noise_strength`, `range_ratio`, `battery_level`, `weather_degradation`, and `recon_tint`.
- Added `src/StayBehind/Scripts/Presentation/DroneFeedPresenter.cs` (`PanelContainer` script on `DroneFeedPanel`), subscribing to `SimulationHost.SnapshotChanged`, binding `SubViewport.World3D = GetViewport()?.FindWorld3D()`, keeping `DroneCamera3D.Current = true` inside `DroneSubViewport` without disturbing `IsometricCameraRig/Camera3D` on the root viewport, toggling `SubViewport.UpdateMode.WhenVisible` vs `UpdateMode.Disabled`, duplicating `ShaderMaterial` at runtime (`Duplicate()`), tracking `Drone.Position` at `SpatialSensorService.DroneAltitude`, and exposing `CurrentStaticIntensity`, `RangeRatio`, `BatteryLevel`, `WeatherFactor`, `IsFeedActive`, and pure static helpers (`ComputeRangeRatio`, `ComputeWeatherFactor`, `ComputeStaticIntensity`, `IsDroneFeedAirborne`).
- Wired `DroneFeedPanel` in `src/StayBehind/Scenes/Ui/TacticalHud.tscn` in the right-middle `1280x720` band (`anchor_left = 1.0`, `anchor_right = 1.0`, `offset_left = -280.0`, `offset_right = -20.0`, `offset_top = 204.0`, `offset_bottom = 414.0`) with `FeedFrame` -> `DroneSubViewportContainer` (`stretch = true`) -> `DroneSubViewport` -> `DroneCamera3D` + `StaticOverlay` (`ColorRect` bound to `mat_drone_static.tres`), and `mouse_filter = 2` on every `Control` node.
- Added `ShadersAtmosphereTests.TacticalHud_and_DroneFeedPresenter_wire_SubViewport_feed_and_range_battery_weather_static_shader` in `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`.

### Chosen static formula & uniforms
- **Range ratio:** `clamp(horizontal_distance(Drone.Position, Drone.OperatorPosition) / Drone.MaxRange, 0, 1)`.
- **Weather factor:** `Clear = 0.0`, `Snow = 0.35`, `Rain = 0.55`, `Fog = 0.65`.
- **Static intensity:** `clamp(0.05 + 0.48 * (0.65 * r^2 + 0.35 * r) + 0.36 * (0.70 * (1 - b)^2 + 0.30 * (1 - b)) + 0.40 * w, 0, 1)`.
- **Uniforms:** `screen_texture` (`hint_screen_texture`), `static_intensity`, `scanline_strength` (`0.28`), `noise_strength` (`0.85`), `range_ratio`, `battery_level`, `weather_degradation`, `recon_tint` (`(0.76, 0.90, 0.80)`).

### Tests & desktop verification
- `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln`: succeeded (`0 Warning(s), 0 Error(s)`).
- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 70, Skipped: 0, Total: 70` (including `StayBehind_Core_and_Interop_remain_unmodified_in_Phase_07` and `TacticalHud_and_DroneFeedPresenter_wire_SubViewport_feed_and_range_battery_weather_static_shader`).
- Godot 4.7.2 `1280x720` Metal walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --resolution 1280x720 --path src/StayBehind --script .../scratch/verify_drone_feed.gd`): `WALKTHROUGH PASSED ALL CHECKS`:
  - `Grounded` initial: `DroneFeedPanel.visible=false`, `SubViewport.UpdateMode=Disabled`, all `TacticalHud` `Control` nodes `mouse_filter=2`, root camera `IsometricCameraRig/Camera3D`, `SubViewport.World3D` shared.
  - `Q` launch (`[NEAR CLEAR]`): `static=0.0503 range=0.0000 bat=0.9977`, zero HUD rect overlap against `TopLeft`, `TopRight`, `BottomLeft`, `BottomRight`, and centered `TopCenter` banners.
  - Click-through (`[CLICK-THROUGH]`): right-click at `DroneFeedPanel` center `(1130, 309)` passed straight through to pilot drone from `(-4.8, 0.0, 19.5)` to `(2.56, 0.0, 9.03)`.
  - Far range (`[FAR CLEAR]`): `static=0.4626 range=0.9026 bat=0.9443`.
  - Hover-locked + battery drain (`[HOVER MODE]` / `[HOVER DRAIN]`): `flight_mode=2`, `start_bat=0.9367 start_stat=0.4774 -> later_bat=0.8560 later_stat=0.4903`.
  - Weather progression (`V`): closed cleanly in `Rain` and `Fog`; relaunched in `Snow` (`[SNOW]`): `static=0.2154 weather_factor=0.3500 range=0.0000 bat=0.8310`; `G` grounded and disabled `SubViewport`.
  - Full Slice 1 mission run: bergens cached (`B`), 4 soldiers advanced into farmstead yard under `FogOfWarRenderer`, `[COMBAT] patrol_routed=true elapsed=21.07`, extracted (`E`) -> `[EXTRACT] extracted=true outcome=1 banner_visible=true text='MISSION COMPLETE — EXTRACTED' summary='EXTRACTED: 4 | LOST: 0'`.
- Visual PNG inspection (`01_grounded_initial.png` .. `07_mission_complete.png`): confirmed crisp overhead recon geometry inside `DroneFeedPanel`, clear progressive scanline/grain static across near range, far range, hover-locked battery drain, and `Snow` flakes, and unobstructed legible HUD panels through extraction victory.

### Deviations & follow-ups
- None. `src/StayBehind.Core/` and `NavigationMesh_farmstead` remain untouched.

## Review — 2026-11-14

**Verdict:** pass

### Acceptance Criteria

| Criterion | Proof | Runs? |
|---|---|---|
| AC-1 | `drone_static.gdshader` (`shader_type canvas_item` with `screen_texture`, `static_intensity`, `scanline_strength`, `noise_strength`, `range_ratio`, `battery_level`, `weather_degradation`, `recon_tint`) and `mat_drone_static.tres` verified by `ShadersAtmosphereTests.TacticalHud_and_DroneFeedPresenter_wire_SubViewport_feed_and_range_battery_weather_static_shader`. | yes |
| AC-2 | `DroneFeedPanel` in `TacticalHud.tscn` (`offset_left = -280.0`, `offset_right = -20.0`, `offset_top = 204.0`, `offset_bottom = 414.0`, zero overlap at `1280x720`, `mouse_filter = 2` on all `Control` nodes), `DroneSubViewportContainer` -> `DroneSubViewport` -> `DroneCamera3D` + `StaticOverlay` (`mat_drone_static.tres`), and untouched `src/StayBehind.Core/` (`70/70` tests pass). | yes |
| AC-3 | `DroneFeedPresenter.cs` binds `SimulationHost.SnapshotChanged`, shares `FindWorld3D()`, keeps `DroneCamera3D.Current = true` inside `DroneSubViewport`, tracks `Drone.Position` at `DroneAltitude`, hides and sets `UpdateMode.Disabled` when `Grounded`, and increases `ComputeStaticIntensity` monotonically with range, battery drain, and `Snow`; proved by `ShadersAtmosphereTests` + Godot 4.7.2 walkthrough & PNGs (`01_grounded_initial.png`..`05_drone_snow.png`). | yes |
| AC-4 | Godot 4.7.2 `1280x720` Metal walkthrough and visual inspection of all 7 PNGs (`01_grounded_initial.png`..`07_mission_complete.png`) confirm live PiP overhead feed, monotonic range/battery/`Snow` static escalation, click-through at `(1130, 309)`, zero HUD overlap, and full Slice 1 mission completion (`MISSION COMPLETE — EXTRACTED`, `EXTRACTED: 4 | LOST: 0`) alongside `fog_of_war.gdshader` and `WeatherAtmosphereController`. | yes |

### Drift & Security Findings
- **Drift:** None.
- **Correctness & Security:** None (`GetNodeOrNull` null guards, `_ExitTree` signal unsubscribe, runtime `ShaderMaterial.Duplicate()`, `MaxRange` division guard, clamped `SCREEN_UV` sync jitter inside edge guard, read-only `SimulationSnapshotDto` consumption).
- **Test Suite:** `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` — Passed: 70, Failed: 0, Skipped: 0 (Total: 70).
