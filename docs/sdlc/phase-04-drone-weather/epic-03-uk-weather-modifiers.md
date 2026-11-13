# Epic 03 — UK Weather Sightline, Track, and Drone Modifiers

**Phase:** 04 Recon Drone, Weather, and Farmstead Polish
**Goal:** Add `Weather.fs` (`Clear | Rain | Fog | Snow`) to scale sightlines, snow track detection, and quadcopter flight/range/battery rules, with live weather cycling (`V`) and `WEATHER` HUD readouts.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, `Weather.fs` governs tactical visibility and aerial recon across all four UK weather conditions (`Clear`, `Rain`, `Fog`, `Snow`). `Rain` (`0.75x`), `Fog` (`0.50x`), and `Snow` (`0.80x`) shorten `EffectiveSightRange` for squad spotting, weapon engagement ceiling, and patrol spotting; `Snow` applies a `1.20x` patrol detection multiplier on squadmates (`snow exposes tracks`); `Rain` and `Fog` ground quadcopter drones completely (rejecting `PilotDrone` launches and forcing any airborne `Piloted` or `HoverLocked` drone to `Grounded`); and `Snow` restricts quadcopter max link range (`0.65x`), recon radius (`0.70x`), and battery endurance (`1.5x` cold drain). Pressing `V` in `FarmsteadSlice1` cycles weather via `PlayerCommandDto.SetWeather` and updates `TacticalHud`.

## Acceptance criteria

- **AC-1** — Given identical actor positions and unobstructed sightlines, when `SimulationState.Weather` is `Clear`, `Rain`, `Fog`, or `Snow`, then `EffectiveSightRange` scales `MaxSightRange` by `1.0f`, `0.75f`, `0.50f`, and `0.80f` respectively for squad spotting, weapon range ceiling, and patrol sightlines, while `Snow` multiplies patrol detection range against squadmates by `1.20f`.
- **AC-2** — Given `Weather = Rain` or `Weather = Fog`, when `PlayerCommandDto.PilotDrone` is stepped (or when `PlayerCommandDto.SetWeather` shifts weather to `Rain` or `Fog` while a drone is `Piloted` or `HoverLocked`), then drone launch is rejected, any airborne drone immediately transitions to `FlightMode = Grounded`, and any operator in `ActiveOrder = PilotDrone` returns to `Hold` and `Standing`.
- **AC-3** — Given `Weather = Snow` and a living drone operator, when `PilotDrone` is stepped over time, then drone flight succeeds with `MaxRange` scaled by `0.65f`, `ReconRadius` scaled by `0.70f`, and airborne battery drain multiplied by `1.50f` compared to `Clear` weather.
- **AC-4** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when the player presses `V` to cycle weather (`CLEAR -> RAIN -> FOG -> SNOW`), then `TacticalHud` updates the `WEATHER` status line, `RAIN` and `FOG` visibly shorten ground spotting and ground any airborne `DroneActor`, and `SNOW` permits limited-range, higher-drain drone recon.

## Tests

- `WeatherModifierTests.Weather_scales_effective_sight_range_and_expands_snow_patrol_detection` — verifies `Clear`/`Rain`/`Fog`/`Snow` sightline multipliers on squad/patrol spotting and the `1.20x` `Snow` patrol detection multiplier (`AC-1`).
- `WeatherModifierTests.Rain_and_Fog_reject_PilotDrone_and_force_airborne_drones_to_Grounded` — verifies launch rejection in `Rain`/`Fog` and immediate mid-flight grounding when `SetWeather` transitions from `Clear` to `Rain` or `Fog` (`AC-2`).
- `WeatherModifierTests.Snow_limits_drone_range_and_recon_radius_and_accelerates_battery_drain` — verifies `0.65x` max range, `0.70x` recon radius, and `1.50x` cold battery drain under `Snow` (`AC-3`).
- `Manual: DC-6 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind`, cycles weather with `V`, and verifies HUD updates, shortened sightlines, `Rain`/`Fog` drone grounding, and `Snow` limits (`AC-4`).

## Files

- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Weather.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/WeatherModifierTests.fs`

## Out of scope

`WorldEnvironment` fog/sky changes and `GPUParticles3D` rain/snow particle rendering (Phase 07, which reads `SimulationSnapshotDto.Weather` and `EffectiveSightRange` without modifying `StayBehind.Core` or `Interop.fs`).

## Notes

- Depends on `Epic 01`; independent of `Epic 02`.
- Compile `Weather.fs` right after `Readiness.fs` in `StayBehind.Core.fsproj` (`Primitives.fs` -> `Domain.fs` -> `Readiness.fs` -> `Weather.fs` -> `Combat.fs` -> `Ai.fs` -> `Simulation.fs` -> `Interop.fs`) matching `docs/sdlc/architecture.md`.
- Expose `Weather: WeatherCondition` and `EffectiveSightRange: float32` on `SimulationSnapshotDto` (defaulting to `WeatherCondition.Clear` and `Simulation.DefaultMaxSightRange` in legacy secondary constructors) so Phase 07 shaders have full read access with zero later `Interop.fs` edits.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Converted `WeatherCondition` in `Domain.fs` to a C#-interop enum (`Clear = 0 | Rain = 1 | Fog = 2 | Snow = 3`) and added `PlayerCommand.SetWeather`.
- Created `Weather.fs` (compiled after `Readiness.fs` in `StayBehind.Core.fsproj`) implementing sightline scaling (`1.0f` / `0.75f` / `0.50f` / `0.80f`), `1.20x` `Snow` patrol track detection multiplier, `Rain`/`Fog` drone grounding/launch rules, and `Snow` drone limits (`0.65x` max range, `0.70x` recon radius, `1.50x` airborne battery drain).
- Updated `Ai.fs`, `Simulation.fs`, and `Interop.fs` to apply `EffectiveSightRange`, `Snow` track detection, weather-driven drone launch/grounding/range/recon/battery rules, `PlayerCommandDto.SetWeather`, and `SimulationSnapshotDto.Weather` / `EffectiveSightRange`.
- Added `cycle_weather` (`V`) in `project.godot`, `WeatherStatusLabel` in `TacticalHud.tscn`, and weather cycling/HUD updates in `CommandController.cs`, `SimulationHost.cs`, and `TacticalHud.cs`.
- Verified `AC-1`, `AC-2`, `AC-3` via xUnit in `WeatherModifierTests.fs` and `AC-4` / `DC-6` via headless Godot on `FarmsteadSlice1.tscn`.

### Tests added

- `tests/StayBehind.Core.Tests/WeatherModifierTests.fs`:
  - `Weather_scales_effective_sight_range_and_expands_snow_patrol_detection` (`AC-1`)
  - `Rain_and_Fog_reject_PilotDrone_and_force_airborne_drones_to_Grounded` (`AC-2`)
  - `Snow_limits_drone_range_and_recon_radius_and_accelerates_battery_drain` (`AC-3`)

### Suite result

- `/usr/local/share/dotnet/dotnet build --no-restore /Users/will/projects/stay-behind/StayBehind.sln`: `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-build /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 49, Skipped: 0, Total: 49, Duration: 67 ms - StayBehind.Core.Tests.dll (net10.0)`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic03_weather.gd`: `EPIC03_HEADLESS_VERIFY_PASSED` (exit code 0; verified `V` cycling `CLEAR -> RAIN -> FOG -> SNOW -> CLEAR`, `TacticalHud` `WEATHER` readout, `EffectiveSightRange` `28.0 -> 21.0 -> 14.0 -> 22.4`, `Rain`/`Fog` drone grounding and `Q` launch block, and `Snow` `18.2` max range / `9.8` recon radius / `1.5x` battery drain).

### Deviations from the plan

- Converted `WeatherCondition` in `Domain.fs` from an F# discriminated union (`| Clear | Rain | Fog | Snow`) to a C#-interop enum (`| Clear = 0 | Rain = 1 | Fog = 2 | Snow = 3`), matching `DroneFlightMode`, `CoverGrade`, and `SoldierStance` so `SimulationSnapshotDto.Weather`, `PlayerCommandDto.SetWeather`, and C# callers (`CommandController.cs`, `SimulationHost.cs`, `TacticalHud.cs`) can consume it cleanly without wrapper conversions. All existing F# tests compile and pass unchanged.

### Follow-ups

- None (Phase 07 will consume `SimulationSnapshotDto.Weather` and `EffectiveSightRange` for `WorldEnvironment` fog/sky and rain/snow particles).

## Review — 2026-11-13

**Verdict:** pass

| Criterion | Covered by test | Status |
|---|---|---|
| AC-1 | `WeatherModifierTests.Weather_scales_effective_sight_range_and_expands_snow_patrol_detection` | yes |
| AC-2 | `WeatherModifierTests.Rain_and_Fog_reject_PilotDrone_and_force_airborne_drones_to_Grounded` | yes |
| AC-3 | `WeatherModifierTests.Snow_limits_drone_range_and_recon_radius_and_accelerates_battery_drain` | yes |
| AC-4 | Manual: `DC-6` walkthrough (`test-plan.md`); verified headlessly via `verify_epic03_weather.gd` | yes |

**Drift:** None.

**Findings:** None.
