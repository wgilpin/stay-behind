# Epic 01 — Night Clock, Dawn LOS & Full-Moon Lighting

**Phase:** 05 Multi-Sortie Nights, Full-Moon Lighting & Dawn Clock
**Goal:** Allow multiple Parish sorties per night from `22:00` onward with a live 24-hour clock in the HUD and Hideout, full-moon night atmosphere that smoothly brightens into dawn (`05:30–06:30`), and rising LOS/detection ranges as light increases.
**Done criteria covered:** DC-1, DC-2, DC-3, DC-4, DC-5, DC-6

## Behaviour

In Parish campaigns, returning to the OB from a sortie drops the squad back into the hideout on the **same night** with the clock advanced by raid duration plus a 30-minute turnaround, so players can unload loot, re-kit, and head back out before dawn instead of burning a full day per trip. All raids start visually under cool silver-blue full-moon lighting, and if a sortie runs late or a second/third sortie pushes past `05:30`, the sky and moonlight smoothly brighten toward UK morning while both squad fog-of-war sight range and Russian patrol detection ranges stretch out up to `1.65×`. Both the tactical HUD and the hideout screen display the live 24-hour time (`HH:MM`, plus `DAWN` / `DAYLIGHT` once light rises), and bedding down at the OB advances `Day + 1` and resets the clock to `22:00`.

## Acceptance criteria

- **AC-1** — Given an active Parish operation on Day `1` at `22:00` (`NightMinutes = 0.0f`), when the squad completes a `100`-second raid (`30` in-game minutes) and extracts, then `OperationState.Day` remains `1`, `Parish.NightMinutes` advances to `60.0f` (`23:00`, including `30` min OB turnaround), a second sortie can launch immediately starting at `23:00`, scrubbed untouched sorties leave `NightMinutes` unchanged, and legacy non-Parish operations (`Parish = None`) still increment `Day` to `2`.
- **AC-2** — Given a Parish operation on Day `1` at `03:30` (`NightMinutes = 330.0f`), when `OperationHideout.stepHideoutDay` or `OperationHideout.relocateHideout` runs, then `Day` advances to `2` and `Parish.NightMinutes` resets to `0.0f` (`22:00`).
- **AC-3** — Given a raid starting at `05:00` (`NightMinutes = 420.0f`), when `Simulation.step` runs across `100` real seconds (`+30` in-game mins → `05:30`), `200` real seconds (`06:00`), and `300` real seconds (`06:30`), then `DawnLightLevel` is `0.0f` at `05:30`, `0.5f` at `06:00`, and `1.0f` at `06:30` (clamped at `1.0f` thereafter), and `NightClock.formatClock24h` returns `"05:30"`, `"06:00"`, and `"06:30"`.
- **AC-4** — Given `Clear` weather and standard `DefaultMaxSightRange`, when `DawnLightLevel` is `0.0f` (full-moon night), `0.5f` (mid-dawn), and `1.0f` (daylight), then `SimulationSnapshotDto.EffectiveSightRange` and `Ai.effectiveSoldierDetectionRange` scale by `1.0×`, `1.325×`, and `1.65×` respectively—preserving existing night detection baselines while stretching both player fog-of-war and patrol detection as dawn rises.
- **AC-5** — Given `WeatherAtmosphereController.ResolveAtmosphereForLight(weather, dawnLightLevel)` for each `WeatherCondition` (`Clear`, `Rain`, `Fog`, `Snow`), when `dawnLightLevel = 0.0f`, then directional light and ambient energies are distinctly nocturnal full-moon values (`< 0.65` directional energy, cool blue-dominant tint where `B > R`), and when `dawnLightLevel` increases to `0.5f` and `1.0f`, directional and ambient energies rise monotonically to the overcast UK morning palette.
- **AC-6** — Given a `SimulationSnapshotDto` and `OperationSnapshotDto` at `22:15` (`DawnLightLevel = 0.0f`), `05:50` (`DawnLightLevel = 0.33f`), and `06:40` (`DawnLightLevel = 1.0f`), then `TacticalHud`'s weather/clock formatter outputs `"22:15"`, `"05:50 DAWN"`, and `"06:40 DAYLIGHT"` alongside weather and live `LOS: <N>m`, and `HideoutScreenController` includes the formatted clock (and dawn/daylight tag when lit) in the parish status header.

## Tests

- `NightClockTests.Parish_sortie_fold_keeps_same_day_advances_night_clock_and_allows_second_sortie_while_scrub_and_legacy_unchanged` — proves multi-sortie same-night Parish fold, turnaround cost, scrub no-op, and legacy `Parish = None` `Day + 1` compatibility (AC-1).
- `NightClockTests.Hideout_lay_low_and_relocate_advance_day_and_reset_night_clock_to_2200` — proves `stepHideoutDay` and `relocateHideout` increment `Day` and reset `NightMinutes` to `0.0f` (AC-2).
- `NightClockTests.Simulation_step_advances_night_clock_and_ramps_dawn_light_between_0530_and_0630` — proves raid time compression (`0.30` min/s), `DawnLightLevel` ramp, clamping, and `HH:MM` formatting (AC-3).
- `NightClockTests.Rising_dawn_scales_EffectiveSightRange_and_patrol_detection_range_while_night_preserves_baseline` — proves `EffectiveSightRange` and `Ai.effectiveSoldierDetectionRange` scale `1.0× → 1.325× → 1.65×` across dawn while keeping `1.0×` at night (AC-4).
- `NightClockTests.WeatherAtmosphereController_resolves_full_moon_night_at_zero_light_and_brightens_through_dawn` — reflection test proving cool full-moon night presets at `0.0f` and monotonic brightening through `0.5f` to `1.0f` across all four weather states (AC-5).
- `NightClockTests.TacticalHud_and_HideoutScreenController_format_live_24h_clock_and_dawn_tags` — reflection test proving HUD weather/clock formatting and Hideout parish clock display at night, dawn, and daylight (AC-6).

## Files

- `src/StayBehind.Core/NightClock.fs` (new — pure F# clock, dawn curve, LOS multiplier, and 24h formatting; register in `StayBehind.Core.fsproj` before `Weather.fs` / `Domain.fs`)
- `src/StayBehind.Core/Weather.fs` (add `effectiveSightRangeWithLight`)
- `src/StayBehind.Core/Domain.fs` & `src/StayBehind.Core/ParishTypes.fs` (add `NightMinutes: float32` to `SimulationState` and `ParishSectorState`)
- `src/StayBehind.Core/Simulation.fs` (advance `NightMinutes` in `Simulation.step` and pass light-scaled `effectiveSightRange` to AI/alert)
- `src/StayBehind.Core/OperationRaidResolution.fs`, `src/StayBehind.Core/OperationRaidFold.fs`, `src/StayBehind.Core/OperationHideout.fs` (same-day Parish raid fold + turnaround clock advance; reset clock on `stepHideoutDay`/`relocateHideout`; pass `parish.NightMinutes` into `buildRaidSimulation`)
- `src/StayBehind.Core/InteropSimulationSnapshotDto.fs`, `src/StayBehind.Core/InteropSnapshotMapping.fs`, `src/StayBehind.Core/InteropOperationDtos.fs` (expose `NightMinutes`, `DawnLightLevel`, `ClockText` with backwards-compatible constructor overloads)
- `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.cs` & `src/StayBehind/Scripts/Presentation/WeatherAtmosphereController.Lighting.cs` (new partial — full-moon night to dawn/morning preset interpolation + live `DawnLightLevel` updates)
- `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs` & `src/StayBehind/Scripts/Presentation/TacticalHud.cs` (display `HH:MM` + `DAWN`/`DAYLIGHT` alongside weather and LOS)
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Parish.cs` & `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs` (display current night clock in parish header/status)
- `tests/StayBehind.Core.Tests/NightClockTests.fs` (new xUnit + reflection suite)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj` (register `NightClockTests.fs`)

## Out of scope

- NVGs, thermals, flashlights, or vehicle headlights.
- Daytime civilian spawns or artificial dawn game-over timers.
- `.tscn` scene or navmesh edits.

## Notes

- **Godot-free core (ADR 0001):** Keep `NightClock.fs` 100% pure F# with zero Godot references.
- **File size cap (`AGENTS.md`):** `WeatherAtmosphereController.cs` is currently `507` lines. Move `AtmospherePreset` and the full-moon / twilight / morning preset tables + `ResolveAtmosphereForLight` into `WeatherAtmosphereController.Lighting.cs` so `WeatherAtmosphereController.cs` drops well under `400` lines while keeping all tokens checked by `ShadersAtmosphereTests.fs` (`SimulationHost`, `SnapshotChanged`, `CurrentSnapshot.Weather`, `WorldEnvironment`, `DirectionalLight3D`, `GPUParticles3D`, all four `WeatherCondition.*` references, `Duplicate(`, `FogEnabled`).
- **DTO backwards compatibility:** Append new fields (`nightMinutes`, `dawnLightLevel`, `clockText`) as trailing parameters on `SimulationSnapshotDto` / `ParishStatusDto` and keep all prior constructor arities as forwarding overloads.
- **Check existing Parish day-advance tests:** Audit `ParishFoldTests.fs` and `ParishFinaleE2ETests.fs` for any test asserting `folded.Day = 2` after a single Parish sortie; update those to reflect same-night multi-sortie semantics (and verify `stepHideoutDay` advances `Day` to `2`).
- **No ambiguous reflection overloads:** Give any newly exposed C# static helpers (`ResolveAtmosphereForLight`, `FormatWeatherAndClockStatus`, `FormatParishClockText`) unique names so `Type.GetMethod(name, flags)` never throws `AmbiguousMatchException`.
