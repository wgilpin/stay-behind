# Epic 02 — `QrfDispatchOrigin` Incident-Site Routing & Holding

**Phase:** 02 Physical Discovery-to-Radio Chain, Audio Cue & QRF Routing
**Goal:** Store `QrfDispatchOrigin` on `SimulationState`, refresh it only on live visual contact, and update `QrfWave.spawnWave` and `QrfPursuer.stepQrfPursuer` so QRF marches to and holds at the incident site instead of telepathically homing on `BaseEntrance.Center` or unspotted squad coordinates.
**Done criteria covered:** DC-5, DC-7

## Behaviour

When QRF is triggered by a completed radio call or a loud gunshot/explosion, `SimulationState.QrfDispatchOrigin` captures the caller's or acoustic origin's coordinates. Spawned QRF waves march directly to `QrfDispatchOrigin` and hold position there once arrived if no living enemy sees the squad—never marching toward the player's hidden woodland OB hatch (`BaseEntrance.Center`) or reading unspotted soldier positions. Whenever any living enemy does have cone-visible LOS to a living squadmate, `QrfDispatchOrigin` and QRF pursuit targets update to that live contact, preserving `BaseEntrance` standoff clamping if the squad is spotted near the hatch.

## Acceptance criteria

- **AC-1** — Given a `Dormant` QRF triggered by a completed `TransmittingRadio` call at `callPos` (or a `LoudUnsuppressed` shot / blast at `shotPos`), when `Simulation.step` transitions QRF to `Countdown`, then `state.QrfDispatchOrigin` is set to `Some callPos` (or `Some shotPos`), and when `QrfWave.spawnWave` spawns the wave, every spawned QRF member receives `KnownThreatPosition = Some origin` and `MoveTarget = Some origin`.
- **AC-2** — Given a spawned QRF pursuer whose `KnownThreatPosition` / `QrfDispatchOrigin` is an incident site away from `BaseEntrance` and zero living enemies have cone-visible LOS to any squadmate, when `Simulation.step` advances past arrival at `QrfDispatchOrigin`, then the QRF pursuer stops and holds at `QrfDispatchOrigin` (`MoveTarget = None`) rather than redirecting to `BaseEntrance.Center` or to unspotted `Soldiers` coordinates.
- **AC-3** — Given a holding QRF wave at `QrfDispatchOrigin` and a living enemy (patrol or QRF) gaining cone-visible LOS to a squadmate at `spottedPos`, when `Simulation.step` runs, then `state.QrfDispatchOrigin` updates to `Some spottedPos` and QRF pursuers advance toward `spottedPos`.
- **AC-4** — Given a squadmate actively spotted inside or immediately adjacent to `BaseEntrance`, when `QrfPursuer.stepQrfPursuer` computes the QRF pursuer's move target, then `clampTargetOutsideStandoff` still clamps the approach outside `BaseEntrance.Radius + QrfStandoffExtraMeters` so QRF never enters the woodland hatch standoff ring.

## Tests

- `QrfWaveSpawningTests.Qrf_records_QrfDispatchOrigin_from_radio_or_loud_shot_and_routes_spawned_wave_there` — proves AC-1 (DC-5).
- `QrfWaveSpawningTests.Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted` — proves AC-2, AC-3, and AC-4 (DC-5).
- `LocalAlertsAndParishQrfTests` (existing Parish QRF transit test) — verifies Parish QRF marches from `GarrisonQrfAnchor` to `QrfDispatchOrigin` and holds on arrival without regressing transit timing (DC-5).

## Files

- `src/StayBehind.Core/Domain.fs` (add `QrfDispatchOrigin: Vec3 option` to `SimulationState`)
- `src/StayBehind.Core/SimulationPresets.fs` (initialise `QrfDispatchOrigin = None`)
- `src/StayBehind.Core/QrfWave.fs` (capture `QrfDispatchOrigin` from completed radio origin or loud acoustic event, refresh on live cone-visible enemy contact, route `spawnWave` to `QrfDispatchOrigin`; keep `< 450L`)
- `src/StayBehind.Core/QrfPursuer.fs` (hold at `QrfDispatchOrigin` on arrival when unspotted instead of falling back to `BaseEntrance.Center` or unspotted `Soldiers`; retain `clampTargetOutsideStandoff` for spotted targets; keep `< 450L`)
- `src/StayBehind.Core/Simulation.fs` (pass completed radio origin and live-spotter contact into `QrfWave.stepQrf`, store `QrfDispatchOrigin`; keep `< 600L`)
- `tests/StayBehind.Core.Tests/QrfWaveSpawningTests.fs` (replace legacy `BaseEntrance.Center` fallback assertion with incident-holding + live-spotter refresh + spotted-standoff tests)
- `tests/StayBehind.Core.Tests/LocalAlertsAndParishQrfTests.fs` (verify Parish QRF incident holding)

## Out of scope

- Per-sentry radio state machine changes (Epic 01).
- `SpatialSensorService.Cover.cs` cover-probing and `"sfx_radio_call"` audio cue (Epic 03).
- Parish garrison reserve math or wave sizing.

## Notes

- Independent of Epic 03 once Epic 01 is merged.
- `LocalAlertsAndParishQrfTests.fs:28` enforces `QrfWave.fs < 450L` and `QrfPursuer.fs < 450L`; keep both well under `450` lines.
- Check `QrfPursuer.fs` lines 204–267 carefully: both the `woodlandZoneOpt` (`BaseEntrance.Center`) fallback and the `None` branch that walked toward the nearest unspotted living soldier must be replaced with holding at `QrfDispatchOrigin` when no living enemy has LOS.
