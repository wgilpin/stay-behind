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
