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

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Added `QrfDispatchOrigin: Vec3 option` to `SimulationState` (`src/StayBehind.Core/Domain.fs`) and initialized `QrfDispatchOrigin = None` in `SimulationPresets.createScenario` (`src/StayBehind.Core/SimulationPresets.fs`).
- Updated `SimulationRadioAlarm.stepAlarmPhases` (`src/StayBehind.Core/SimulationRadioAlarm.fs`, `385L`) to return the completed radio transmission origin (`Vec3 option`) instead of a bare `bool`.
- Updated `QrfWave.fs` (`421L`): captured `QrfDispatchOrigin` on `Dormant -> Countdown` from the loud shot/blast origin or completed radio origin (overridden by live cone-visible contact if present), added `QrfWave.withLiveDispatchOrigin` to refresh `QrfDispatchOrigin` on active visual contact, prioritized `QrfDispatchOrigin` in `resolveContactHint`, and removed the `BaseEntrance.Center` fallback from `spawnWave` (routing `spawnWave` to `QrfDispatchOrigin`, with `state.CampfirePosition` fallback only when `contactHintOpt = None`).
- Updated `QrfPursuer.fs` (`246L`): added `QrfDispatchOrigin` to `QrfStepResult` / `scatterSquad`, added `tryFindLiveSpotterThreatPos`, replaced the pinned-branch `soldiers` fallback with `memberState.KnownThreatPosition |> Option.orElse state.QrfDispatchOrigin`, and replaced both the `BaseEntrance.Center` fallback and unspotted `Soldiers` fallback in `stepQrfPursuer` with holding at `QrfDispatchOrigin` (`MoveTarget = None`, `KnownThreatPosition = None`) while retaining `clampTargetOutsideStandoff` when a target is inside the woodland hatch standoff ring.
- Wired `QrfWave.withLiveDispatchOrigin`, `radioOriginOpt`, `liveSpotterAfterStep`, and `QrfDispatchOrigin = qrfStep.QrfDispatchOrigin` in `Simulation.fs` (`591L`).
- Replaced the legacy `BaseEntrance.Center` fallback pursuit check in `tests/StayBehind.Core.Tests/QrfWaveSpawningTests.fs`, added `Qrf_records_QrfDispatchOrigin_from_radio_or_loud_shot_and_routes_spawned_wave_there` and `Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted`, added incident-holding verification in `tests/StayBehind.Core.Tests/LocalAlertsAndParishQrfTests.fs`, and updated `tests/StayBehind.Core.Tests/CorridorQrfVerificationTests.fs` so seam-crossing verification uses a live corridor QRF spotter sighting a soldier near `WoodlandBase`.

### Tests added

- `tests/StayBehind.Core.Tests/QrfWaveSpawningTests.fs`:
  - `Qrf_records_QrfDispatchOrigin_from_radio_or_loud_shot_and_routes_spawned_wave_there`
  - `Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   379, Skipped:     0, Total:   379, Duration: 12 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Also updated `src/StayBehind.Core/SimulationRadioAlarm.fs` (`stepAlarmPhases` returning `Vec3 option`) so `QrfWave.stepQrf` receives the exact `TransmittingRadio` `callOrigin`, and updated `tests/StayBehind.Core.Tests/CorridorQrfVerificationTests.fs` (`HedgerowLane_and_stitched_routes_provide_navmesh_valid_POI_and_corridor_QrfEntryAnchors_and_steer_spawned_waves_across_seams`) because its seam-crossing loop previously relied on empty-sightline QRF telepathically walking from `Z = -128` to `BaseEntrance.Center` (`Z = +24`).
- In `QrfWave.spawnWave`, when `contactHintOpt` is `None` (only reachable in synthetic tests that jump straight to `Countdown` without `QrfTriggered`), `MoveTarget` falls back to `state.CampfirePosition` (and `None` if absent) rather than `BaseEntrance.Center` or `PatrolRetreatExit`, keeping `ThreatAudioAndQrfHudTests` green without leaking `BaseEntrance` or unspotted `Soldiers`.

### Follow-ups

- Epic 03 (`SpatialSensorService.Cover.cs` cover probing for `SeekingRadioCover` sentries and `"sfx_radio_call"` synthesis in `CombatAudioPresenter`).

### Tooling / Invariant candidates

- In `Simulation.fs`, `stepPatrolMember` can rotate an unalerted sentry (`stepCampfireWarmer` / `stepWaypointPatrol`) away from a soldier it saw earlier in the same tick; compute and propagate `QrfWave.withLiveDispatchOrigin` into both `stepPatrolMember` and `QrfWave.stepQrf` so live visual contacts detected pre-move are not lost before `stepQrf` runs.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `QrfWaveSpawningTests.Qrf_records_QrfDispatchOrigin_from_radio_or_loud_shot_and_routes_spawned_wave_there` |
| AC-2 | yes | `QrfWaveSpawningTests.Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted`, `LocalAlertsAndParishQrfTests.Parish_QRF_musters_in_25s_spawns_8_armoured_troops_up_to_20_cap_at_GarrisonQrfAnchor_and_marches_longer_to_distant_contact` |
| AC-3 | yes | `QrfWaveSpawningTests.Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted` |
| AC-4 | yes | `QrfWaveSpawningTests.Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted` |

### Drift

- `docs/sdlc/concept.md:24` lists QRF post-alarm behaviour under `## Out of scope`, whereas `docs/sdlc/architecture.md` and Phase 02 `DC-5` deliberately brought `QrfDispatchOrigin` incident-site routing into scope (`doc out of date`).

### Findings

None.

### Follow-ups

None.
