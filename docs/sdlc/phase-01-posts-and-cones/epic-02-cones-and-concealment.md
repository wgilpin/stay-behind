# Epic 02 — Narrow Vision Cones, Slower Spotting, Corpse Concealment & Check-In Removal

**Phase:** 01 Stationary Bivouac Posts, Narrow Cones & Ground Concealment
**Goal:** Extract `AiVision.fs` from `Ai.fs`, tighten vision cones and slow awareness gain, apply `0.25x` ground concealment to undiscovered corpses in F# and C#, and remove passive 40s corpse check-in timers.
**Done criteria covered:** DC-2, DC-3, DC-4, DC-5, DC-6

## Behaviour

Sentries perceive only within realistic human night vision limits: a `~90°` primary forward cone (`cos >= 0.70`), a `~150°` peripheral cone (`0.25 <= cos < 0.70` at `0.55x` range), and a `1.5m` close-proximity rear radius (`cos < 0.25` beyond `1.5m` is `Blind`). Spotting a target builds awareness progressively without sub-`0.1s` instant snaps, giving a prone operator inside a forward cone multi-second crawl time (`>= 3.5s` at mid-range) while `NightClock` dawn light scales sight range only. Downed corpses on the ground use the same `0.25x` ground-concealment range multiplier as prone operators in both `SimulationCorpseAlert` and `SpatialSensorService.SelectUndiscoveredCorpseSightlinePairs`, and silent kills no longer attach 40-second `CheckInRemainingSeconds` timers—eliminating invisible `CheckInMissed` auto-alarms on hidden bodies.

## Acceptance criteria

- **AC-1** — Given a sentry facing North `(0, 0, -1)` with `28m` clear sight range, when classifying targets, then `0°–45°` off-axis (`cos >= 0.70`) is `VisionConeBand.Forward`, `46°–75°` (`0.25 <= cos < 0.70`) within `0.55x` range is `VisionConeBand.Peripheral`, any angle within `<= 1.5m` is `Forward`/`Peripheral`/`RearClose`, and `>= 76°` (`cos < 0.25`) at `> 1.5m` (including `90°` abeam at `12m` and directly behind at `2.0m`) is `VisionConeBand.Blind` with `0.0` awareness gain.
- **AC-2** — Given a soldier in cone LOS of an unalerted sentry, when stepping awareness gain, then standing close-range contact takes `>= 0.35s` (no `0.03s` snap), a prone soldier in `Forward` cone at `5.0m` (`<= 7.0m` prone range) takes `>= 3.5s` of continuous LOS to reach `Awareness = 1.0`, and changing `NightMinutes` from `22:00` (`dawnLight = 0.0`) to `06:30` (`dawnLight = 1.0`) scales detection distance via `effectiveSightRangeWithLight` while leaving `classifyVisionCone` thresholds and `awarenessGainRatePerSecond` identical at equal distance.
- **AC-3** — Given an undiscovered `LootNodeKind.Corpse` in clear night weather (`effectiveSightRange = 28.0m`), when a living sentry has unobstructed forward LOS at `10.0m` (`> 7.0m`), then `SelectUndiscoveredCorpseSightlinePairs` excludes the pair and `stepCorpseDiscoveryAndCheckIns` leaves `IsCorpseDiscovered = false`; when the sentry has forward-cone LOS at `6.0m` (`<= 7.0m`), then the pair is sampled and the corpse is spotted (`<= 3.85m` in `Peripheral`).
- **AC-4** — Given a silent kill (`SubsonicSilent`, `MeleeSilent`, or unalerted `SuppressedSupersonic`) that creates a corpse node, when inspecting the corpse and stepping `60.0s` (`120 × 0.5s`) with no sentry within `0.25x` cone LOS of the body, then `CheckInRemainingSeconds = None`, zero `SimEventKind.CheckInMissed` events fire, all other sentries stay unalerted at their posts, and QRF stays `Dormant` (while `SimEventKind.CheckInMissed` remains defined on `SimEventKind` for C# audio/reflection compatibility).
- **AC-5** — Given the extracted `AiVision.fs` module and updated `Ai.fs` and `SpatialSensorService.Sightlines.cs`, when scanning file lengths and assembly references, then `AiVision.fs` is `< 400` lines, `Ai.fs` is `< 400` lines, `SpatialSensorService.Sightlines.cs` is `< 600` lines, and `StayBehind.Core` has zero `GodotSharp` references.

## Tests

- `PatrolAwarenessShockTests.Directional_vision_cones_detect_in_narrow_forward_arc_reduced_peripheral_and_1_5m_rear_proximity` — proves AC-1 (updates legacy `90°` peripheral and `2.0m` rear-close assertions in `PatrolAwarenessShockTests.fs`).
- `PatrolAwarenessShockTests.Slower_awareness_buildup_gives_prone_multi_second_concealment_and_dawn_scales_range_only` — proves AC-2.
- `CorpseDiscoveryTests.Undiscovered_corpses_use_0_25x_ground_concealment_range_in_core_and_SpatialSensorService` — proves AC-3 across `StayBehind.Core` and `StayBehind.dll` reflection on `SpatialSensorService.SelectUndiscoveredCorpseSightlinePairs`.
- `CorpseDiscoveryTests.Silent_kill_corpses_have_no_checkin_timer_and_never_emit_CheckInMissed` + updated `LocalAlertsAndParishQrfTests` — proves AC-4 (replaces legacy `40.0s` `CheckInMissed` expiry tests while keeping `StealthSensorsAndAudioTests` / `BreachSensorsAndHudTests` enum checks green).
- `PatrolAwarenessShockTests.Phase01_core_and_sensor_files_respect_line_caps_and_zero_Godot_dependency` — proves AC-5.

## Files

- `src/StayBehind.Core/AiVision.fs` (new, placed before `Ai.fs` in `StayBehind.Core.fsproj`)
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Logistics.fs`
- `src/StayBehind.Core/SimulationCorpseAlert.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs`
- `tests/StayBehind.Core.Tests/PatrolAwarenessShockTests.fs`
- `tests/StayBehind.Core.Tests/CorpseDiscoveryTests.fs`
- `tests/StayBehind.Core.Tests/LocalAlertsAndParishQrfTests.fs`
- `tests/StayBehind.Core.Tests/StealthSensorsAndAudioTests.fs`

## Out of scope

- Replacing `SimulationCorpseAlert`'s instant corpse `IsCorpseDiscovered` / `SiteRadioConfirmSeconds` with the per-sentry *walk → inspect → cover → radio* state machine (Phase 02).
- Local unseen lethality on `Investigating` / `IsArmoured` targets and close-huddle instant escalation (Phase 03).

## Notes

- Re-export constants and functions (`ForwardConeCosThreshold`, `PeripheralConeCosThreshold`, `RearCloseProximityRadius`, `CorpseDetectionRangeMultiplier`, `classifyVisionCone`, `awarenessGainRatePerSecond`, `effectiveSoldierDetectionRange`, `canPatrolMemberSeeSoldier`, `selectNearestConeVisibleSoldierTarget`) on `Ai` delegating to `AiVision` so C# (`SpatialSensorService`) and existing F# callers need zero namespace/module rewrites.
- Check `StealthSensorsAndAudioTests.fs` and `CorpseDiscoveryTests.fs` for any existing corpse setup distances (e.g., if a corpse discovery test placed the observer at `10m` expecting instant corpse sight at `28m`, move that observer inside `<= 6.5m` forward cone or assert non-discovery at `10m` and discovery at `<= 6.5m`).
- Keep `SimEvent.CheckInMissed` / `SimEventKind.CheckInMissed` and `"sfx_checkin_missed"` in `InteropEventDtos.fs` and `CombatAudioPresenter` so `BreachSensorsAndHudTests` and `StealthSensorsAndAudioTests` source-text/reflection checks remain 100% green.
