# Test plan — Phase 05 Multi-Sortie Nights, Full-Moon Lighting & Dawn Clock

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `NightClockTests.Parish_sortie_fold_keeps_same_day_advances_night_clock_and_allows_second_sortie_while_scrub_and_legacy_unchanged` | automated |
| DC-2 | `NightClockTests.Hideout_lay_low_and_relocate_advance_day_and_reset_night_clock_to_2200` | automated |
| DC-3 | `NightClockTests.Simulation_step_advances_night_clock_and_ramps_dawn_light_between_0530_and_0630` | automated |
| DC-4 | `NightClockTests.Rising_dawn_scales_EffectiveSightRange_and_patrol_detection_range_while_night_preserves_baseline` | automated |
| DC-5 | `NightClockTests.WeatherAtmosphereController_resolves_full_moon_night_at_zero_light_and_brightens_through_dawn` | automated |
| DC-6 | `NightClockTests.TacticalHud_and_HideoutScreenController_format_live_24h_clock_and_dawn_tags` | automated |

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

## Test data

- Deterministic pure-F# `Operation.createNewParishWithSeed 42u` and `Operation.createNewWithSeed 42u` states plus `Simulation.step` with synthetic `StepInput` deltas.
- Collectible `StayBehindAssemblyContext` reflection loading `src/StayBehind/.godot/mono/temp/bin/Debug/StayBehind.dll` for `WeatherAtmosphereController.ResolveAtmosphereForLight`, `TacticalHud.FormatWeatherAndClockStatus`, and `HideoutScreenController.FormatParishStatusText` / clock formatting helpers.
