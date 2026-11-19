# Phase 05 — Multi-Sortie Nights, Full-Moon Lighting & Dawn Clock

**Goal:** Decouple Parish sorties from forced `Day + 1` advancement so the squad can launch multiple sorties in one night (`22:00` onward), scale all LOS and detection ranges upward as dawn rises (`05:30–06:30`), render full-moon night lighting that brightens smoothly into dawn, and display the live clock in both `TacticalHud` and `HideoutScreen`.

## Scope

- **Pure F# core (`StayBehind.Core`):**
  - Add `NightClock.fs` defining the night clock (`22:00` start = `0.0f` mins, `05:30` dawn start = `450.0f` mins, `06:30` full daylight = `510.0f` mins, `07:00` cap = `540.0f` mins), raid time compression (`0.30` in-game minutes per real second, `18` mins/real min), OB turnaround cost (`30.0f` mins on non-scrubbed parish raid fold), `dawnLightLevel` (`0.0f → 1.0f`), `sightMultiplierForLight` (`1.0f` at full-moon night → `1.65f` at full daylight), and `formatClock24h` / phase-tag formatting.
  - Extend `ParishSectorState` and `SimulationState` with `NightMinutes: float32`, advance `NightMinutes` during `Simulation.step`, and fold ending `NightMinutes + 30.0f` back into `ParishSectorState` without incrementing `Day` on non-terminal Parish raids (while keeping `Parish = None` legacy `Day + 1` behaviour unchanged).
  - Reset `NightMinutes = 0.0f` (`22:00`) when advancing the day via `OperationHideout.stepHideoutDay` or `relocateHideout`.
  - Apply `NightClock.sightMultiplierForLight` through `Weather.effectiveSightRangeWithLight` so `Simulation.step`, `Ai.effectiveSoldierDetectionRange`, `SimulationPatrolAlert`, and `SimulationSnapshotDto.EffectiveSightRange` (feeding `FogOfWarRenderer`) all stretch smoothly as dawn rises.
  - Expose `NightMinutes`, `DawnLightLevel`, and `ClockText` on `SimulationSnapshotDto` and `ParishStatusDto` (preserving trailing constructor overloads for existing tests).
- **Godot C# presentation (`StayBehind`):**
  - Split lighting presets into `WeatherAtmosphereController.Lighting.cs` (keeping `WeatherAtmosphereController.cs` under the 400–600 line cap and preserving all `ShadersAtmosphereTests` source assertions).
  - Replace bright daylight defaults with full-moon night presets (`dawnLightLevel = 0.0f`) that smoothly interpolate through pre-dawn twilight (`0.5f`) into overcast UK morning (`1.0f`) as `DawnLightLevel` rises, updating `DirectionalLight3D`, `ProceduralSkyMaterial`, `WorldEnvironment`, and weather fog overlay tint.
  - Display the live 24-hour clock (and `DAWN` / `DAYLIGHT` indicator when light rises) in `TacticalHud` (`_weatherStatusLabel`) and `HideoutScreenController` (parish header/status).

## Done criteria

- **DC-1** — Completing a non-terminal Parish sortie (extraction, map-edge retreat, or QRF scatter) returns the squad to the OB on the **same `Day`** with `NightMinutes` advanced by elapsed raid time plus `30` minutes OB turnaround, allowing a second sortie on the same night without advancing `Day`; scrubbed untouched sorties leave `NightMinutes` unchanged, and legacy non-Parish operations (`Parish = None`) still advance `Day + 1`.
- **DC-2** — Choosing **End Day / Lay Low** (`stepHideoutDay`) or **Relocate** (`relocateHideout`) in Parish mode advances `Day + 1` and resets `NightMinutes` to `0.0f` (`22:00`).
- **DC-3** — While a raid runs, `SimulationState.NightMinutes` advances continuously at `0.30` in-game minutes per real second (`18` in-game minutes per real minute), computing `DawnLightLevel = 0.0f` from `22:00–05:30`, ramping linearly `0.0f → 1.0f` from `05:30–06:30`, and clamping at `1.0f` from `06:30` onward.
- **DC-4** — As `DawnLightLevel` rises from `0.0f` to `1.0f`, `EffectiveSightRange` (player fog-of-war sight radius) and enemy patrol detection range (`Ai.effectiveSoldierDetectionRange`) both scale smoothly from `1.0×` at full-moon night up to `1.65×` at full daylight, while remaining at `1.0×` during full-moon night so existing Slice 1–2D stealth tests stay green.
- **DC-5** — `WeatherAtmosphereController` renders cool full-moon night lighting at `DawnLightLevel = 0.0f` (distinctly darker, silver-blue moonlight across `Clear`, `Rain`, `Fog`, and `Snow`) and smoothly brightens/warms `DirectionalLight3D`, `AmbientLight`, sky, and fog colors through pre-dawn into overcast UK morning as `DawnLightLevel` approaches `1.0f`.
- **DC-6** — Both `TacticalHud` (in-raid status bar alongside weather and LOS) and `HideoutScreenController` (parish night status) display the formatted 24-hour clock (`HH:MM`) and indicate `DAWN` / `DAYLIGHT` once `DawnLightLevel > 0`.

## Not in this phase

- Night-vision goggles (NVGs), thermal optics, or dynamic searchlights/headlights.
- Daytime civilian traffic or grey-man street crowds.
- Hard mission-fail cutoff timers at dawn (rising LOS is the natural deterrent).
- `.tscn` map geometry or `NavigationRegion3D` changes.

## Epics

- [epic-01-night-clock-dawn-and-moonlight.md](epic-01-night-clock-dawn-and-moonlight.md) — Multi-sortie night clock, dawn LOS scaling, full-moon-to-dawn atmosphere, and HUD/Hideout time display.

## Risks

- **`ShadersAtmosphereTests.fs` source-text scan on `WeatherAtmosphereController.cs`:** Extracting lighting presets into `WeatherAtmosphereController.Lighting.cs` must keep required tokens (`SimulationHost`, `SnapshotChanged`, `CurrentSnapshot.Weather`, `WorldEnvironment`, `DirectionalLight3D`, all four `WeatherCondition` cases, etc.) in `WeatherAtmosphereController.cs`.
- **Trailing constructor overloads on `SimulationSnapshotDto` / `ParishStatusDto`:** Keep all existing constructor arities as forwarding overloads so every existing test compiles unchanged.
- **Existing Parish tests expecting `Day + 1` after a Parish raid:** Check `ParishFoldTests` / `ParishFinaleE2ETests` and update any assertions that explicitly expected a single Parish sortie to increment `Day` (while preserving `Parish = None` tests unchanged).
