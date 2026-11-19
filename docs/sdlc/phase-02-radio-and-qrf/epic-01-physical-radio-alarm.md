# Epic 01 — Per-Sentry Physical Discovery-to-Radio Chain & Instant-QRF Retirement

**Phase:** 02 Physical Discovery-to-Radio Chain, Audio Cue & QRF Routing
**Goal:** Replace global corpse radio countdowns and instant `Awareness >= 1.0` QRF triggers with a per-sentry physical *walk → inspect → cover/crouch → radio* state machine in `SimulationRadioAlarm.fs` that cancels cleanly on caller death.
**Done criteria covered:** DC-1, DC-2, DC-3, DC-4

## Behaviour

When a sentry spots an undiscovered corpse inside `0.25x` cone sight range, it walks over to inspect the body, kneels for `~1.8s`, and only then marks the corpse discovered, alerts nearby mates, and moves to aligned cover (or crouches in place if no cover exists) to transmit a `~3.5s` radio call. Non-loud `Awareness >= 1.0` visual contacts and burning-fixture sightings enter the same cover-then-radio sequence whenever QRF is still `Dormant`, emitting `SimEvent.RadioCallStarted` once transmission starts. Silencing the caller before transmission finishes leaves QRF completely `Dormant`, while completing transmission—or any loud gunshot/explosion—triggers QRF.

## Acceptance criteria

- **AC-1** — Given an unalerted sentry spotting an undiscovered corpse `5m` ahead inside its forward cone, when `Simulation.step` runs until the sentry is still `3m` away, then `AlarmPhase` is `ApproachingCorpse`, `IsCorpseDiscovered` remains `false`, and QRF stays `Dormant`; when the sentry reaches `<= 2.2m` and steps `1.8s`, then `IsCorpseDiscovered` becomes `true`, `CorpseDiscovered` is emitted, nearby mates within `Ai.MateAlertRadius` alert, and the discoverer enters `SeekingRadioCover` with `KnownThreatPosition = Some corpsePos`.
- **AC-2** — Given a living sentry in `SeekingRadioCover` with an aligned `NearbyCover` sensor entry, when `Simulation.step` advances until arrival, then it transitions to `TransmittingRadio`, halts (`MoveTarget = None`), and emits `SimEvent.RadioCallStarted(callerId, pos)` exactly once; given a sentry in `SeekingRadioCover` with no `NearbyCover` entry, when the short open-ground crouch fallback elapses, then it likewise enters `TransmittingRadio` and emits `RadioCallStarted` without deadlocking.
- **AC-3** — Given a sentry in `ApproachingCorpse`, `InspectingCorpse`, `SeekingRadioCover`, or midway through `TransmittingRadio` (`remainingSeconds > 0`), when the sentry is killed (`Hp = 0`) and `Simulation.step` continues for `10s`, then its `AlarmPhase` resets to `NoAlarm`, zero `QrfTriggered` events are emitted, and `QrfWaveState` remains `Dormant`.
- **AC-4** — Given a living sentry in `TransmittingRadio` while QRF is `Dormant`, when `Simulation.step` advances until `remainingSeconds <= 0.0f`, then `AlarmPhase` resets to `NoAlarm`, `QrfWaveState` enters `Countdown`, and `QrfTriggered` is emitted; conversely, given a living sentry with `Awareness = 1.0f` and `Posture = Engaging` with zero loud shots and no completed `TransmittingRadio`, when `Simulation.step` advances `0.25s`, then QRF remains `Dormant` (whereas a `LoudUnsuppressed` shot, patrol gunfire, grenade/claymore blast, or loud `FixtureDestroyed` still triggers `QrfTriggered` immediately).
- **AC-5** — Given `SimEvent.RadioCallStarted(actorId, pos)` and a patrol member in `SeekingRadioCover` or `TransmittingRadio`, when mapped via `InteropStepMapping.toSimEventDto` and `InteropActorSnapshotMapping`, then `SimEventDto.Kind` equals `SimEventKind.RadioCallStarted` (`29`, preserving `0..28` including `CheckInMissed`), and `PatrolMemberSnapshotDto` exposes `IsSeekingRadioCover` and `IsRadioCalling` accurately.

## Tests

- `RadioAlarmChainTests.Corpse_sighting_walks_to_body_inspects_then_discovers_and_seeks_radio_cover` — proves AC-1 (DC-1).
- `RadioAlarmChainTests.SeekingRadioCover_uses_nearby_cover_or_crouch_fallback_then_emits_RadioCallStarted_once` — proves AC-2 (DC-2).
- `RadioAlarmChainTests.Killing_caller_in_any_alarm_phase_cancels_radio_while_completed_transmission_triggers_QRF` — proves AC-3 and radio completion half of AC-4 (DC-3).
- `RadioAlarmChainTests.Awareness_one_without_loud_shot_or_completed_radio_keeps_QRF_dormant_while_loud_acoustics_trigger_immediately` — proves AC-4 (DC-4).
- `RadioAlarmChainTests.Interop_maps_RadioCallStarted_trailing_enum_and_patrol_radio_flags` — proves AC-5 (DC-2, DC-6 prep).
- Updated legacy assertions in `CorpseDiscoveryTests`, `SabotageThermiteTests`, `QrfWaveSpawningTests`, `LocalAlertsAndParishQrfTests`, `GarrisonPlannerAndBridgeTests`, and `QrfScatterTests` — realigns pre-2E instant-alert / 6s global `SiteRadioConfirmRemainingSeconds` tests with the physical radio chain.

## Files

- `src/StayBehind.Core/Domain.fs` (add `PatrolAlarmPhase` DU, `PatrolMemberState.AlarmPhase`, `SimEvent.RadioCallStarted`)
- `src/StayBehind.Core/SimulationRadioAlarm.fs` (new module, `< 400L`, per-sentry walk → inspect → cover/crouch → radio state machine)
- `src/StayBehind.Core/StayBehind.Core.fsproj` (register `SimulationRadioAlarm.fs` right after `SimulationCorpseAlert.fs`)
- `src/StayBehind.Core/SimulationCorpseAlert.fs` (slim down / delegate corpse discovery & remove `SiteRadioConfirmRemainingSeconds` countdown)
- `src/StayBehind.Core/SabotageFixtures.fs` (route burning-fixture witnesses into `SeekingRadioCover` instead of `SiteRadioConfirmRemainingSeconds`)
- `src/StayBehind.Core/SimulationPatrol.fs` (respect `PatrolAlarmPhase` movement/halt rules during patrol stepping)
- `src/StayBehind.Core/QrfWave.fs` (remove `patrolConfirmedThisStep` instant QRF trigger from `Dormant` branch)
- `src/StayBehind.Core/Simulation.fs` (wire `SimulationRadioAlarm` output into `QrfWave.stepQrf`, staying `< 600L`)
- `src/StayBehind.Core/SimulationPresets.fs` (initialise `AlarmPhase = NoAlarm` on patrol members)
- `src/StayBehind.Core/InteropEventDtos.fs`, `InteropStepMapping.fs`, `InteropSimulationDtos.fs`, `InteropActorSnapshotMapping.fs` (trailing `SimEventKind.RadioCallStarted = 29`, `IsSeekingRadioCover`, `IsRadioCalling`)
- `tests/StayBehind.Core.Tests/RadioAlarmChainTests.fs` (new)
- `tests/StayBehind.Core.Tests/CorpseDiscoveryTests.fs`, `SabotageThermiteTests.fs`, `QrfWaveSpawningTests.fs`, `LocalAlertsAndParishQrfTests.fs`, `GarrisonPlannerAndBridgeTests.fs`, `QrfScatterTests.fs` (update superseded assertions)

## Out of scope

- `QrfDispatchOrigin` storage and `QrfPursuer` incident-site holding (Epic 02).
- `SpatialSensorService.Cover.cs` cover-probe updates and `"sfx_radio_call"` synthesis in `CombatAudioPresenter` (Epic 03).
- Local unseen one-shot lethality for `Investigating` / `IsArmoured` targets and close-huddle instant escalation (Phase 03).

## Notes

- Keep `Simulation.fs` under `600` lines (currently `589L`), `SimulationPatrolAlert.fs` under `400` lines (`392L`), `SimulationCorpseAlert.fs` under `400` lines (`128L`), and `SimulationRadioAlarm.fs` under `400` lines.
- Retain `SimEventKind.CheckInMissed` untouched in `InteropEventDtos.fs` so existing audio reflection and source-scan tests stay green; append `RadioCallStarted = 29` after `FixtureDestroyed = 28`.
- When QRF is already non-`Dormant` (e.g., triggered by a loud shot or another sentry's completed radio call), clear active `SeekingRadioCover` / `TransmittingRadio` phases back to `NoAlarm` so sentries do not emit redundant radio calls.
- A sentry in `SeekingRadioCover` or `TransmittingRadio` who sees an operator in weapon sights can still return fire; firing a loud patrol rifle immediately triggers acoustic QRF anyway.

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Added `PatrolAlarmPhase` DU (`NoAlarm`, `ApproachingCorpse`, `InspectingCorpse`, `SeekingRadioCover`, `TransmittingRadio`), `PatrolMemberState.AlarmPhase`, and `SimEvent.RadioCallStarted` in `Domain.fs`, plus `AlarmPhase = NoAlarm` defaults in `SimulationPresets.fs`, `QrfWave.fs`, and test fixtures (`GrenadesAndFinaleTests.fs`, `SuppressionAndPinningTests.fs`).
- Added `SimulationRadioAlarm.fs` (`385L`, registered after `SimulationCorpseAlert.fs` in `StayBehind.Core.fsproj`) implementing per-sentry physical walk-to-corpse (`<= 2.2m`), `1.8s` inspection, post-inspection `CorpseDiscovered` + mate alert, aligned `NearbyCover` / `0.4s` crouch fallback `SeekingRadioCover`, `3.5s` `TransmittingRadio` emitting `RadioCallStarted` once, death/non-combat cancellation, and clearing active radio phases when QRF leaves `Dormant`.
- Slimmed `SimulationCorpseAlert.fs` (`90L`) to pure corpse-sighting and mate-alert helpers, retiring `SiteRadioConfirmRemainingSeconds` countdowns.
- Routed burning-fixture witnesses in `SabotageFixtures.spotBurning` into `SeekingRadioCover` (clearing `SiteRadioConfirmRemainingSeconds`), respected `AlarmPhase <> NoAlarm` in `SimulationPatrol.stepPatrolMember`, removed `patrolConfirmedThisStep` instant QRF triggering from `QrfWave.fs` (`379L`), and wired `SimulationRadioAlarm` into `Simulation.fs` (`592L`).
- Exposed trailing `SimEventKind.RadioCallStarted = 29` (preserving `0..28` including `CheckInMissed = 20`) in `InteropEventDtos.fs` / `InteropStepMapping.fs`, added `IsSeekingRadioCover` and `IsRadioCalling` to `PatrolMemberSnapshotDto` / `InteropActorSnapshotMapping.fs`, and handled `RadioCallStarted` in `SortieResolution.fs`.
- Realigned superseded pre-2E assertions in `CorpseDiscoveryTests.fs`, `SabotageThermiteTests.fs`, `QrfWaveSpawningTests.fs`, `LocalAlertsAndParishQrfTests.fs`, `GarrisonPlannerAndBridgeTests.fs`, and `GarrisonAttritionAndObCoreTests.fs`.

### Tests added

- `tests/StayBehind.Core.Tests/RadioAlarmChainTests.fs`:
  - `Corpse_sighting_walks_to_body_inspects_then_discovers_and_seeks_radio_cover`
  - `Interop_maps_RadioCallStarted_trailing_enum_and_patrol_radio_flags`
  - `SeekingRadioCover_uses_nearby_cover_or_crouch_fallback_then_emits_RadioCallStarted_once`
  - `Killing_caller_in_any_alarm_phase_cancels_radio_while_completed_transmission_triggers_QRF`
  - `Awareness_one_without_loud_shot_or_completed_radio_keeps_QRF_dormant_while_loud_acoustics_trigger_immediately`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   377, Skipped:     0, Total:   377, Duration: 9 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept `PatrolMemberSnapshotDto` as an F# `[<Struct>]` record (with trailing `IsSeekingRadioCover` and `IsRadioCalling` fields) instead of converting it to a class/struct with constructor overloads, because existing F# tests use `{ p with ... }` record-update syntax and zero callers invoke a constructor directly.
- Updated `GarrisonAttritionAndObCoreTests.fs` in addition to the listed legacy test files because its sabotage muster test also relied on `Awareness = 1.0f; Posture = Engaging` to trigger QRF in one tick; `QrfScatterTests.fs` already passed without edits.
- Added `RadioCallStarted` to `SortieResolution.isMaterialSortieEvent` to keep the `SimEvent` match exhaustive.

### Follow-ups

- Epic 02 (`QrfDispatchOrigin` incident-site routing) and Epic 03 (`SpatialSensorService.Cover.cs` cover probing for `SeekingRadioCover` + `"sfx_radio_call"` synthesis in `CombatAudioPresenter`).

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RadioAlarmChainTests.Corpse_sighting_walks_to_body_inspects_then_discovers_and_seeks_radio_cover` |
| AC-2 | yes | `RadioAlarmChainTests.SeekingRadioCover_uses_nearby_cover_or_crouch_fallback_then_emits_RadioCallStarted_once` |
| AC-3 | yes | `RadioAlarmChainTests.Killing_caller_in_any_alarm_phase_cancels_radio_while_completed_transmission_triggers_QRF` |
| AC-4 | yes | `RadioAlarmChainTests.Killing_caller_in_any_alarm_phase_cancels_radio_while_completed_transmission_triggers_QRF`, `RadioAlarmChainTests.Awareness_one_without_loud_shot_or_completed_radio_keeps_QRF_dormant_while_loud_acoustics_trigger_immediately` |
| AC-5 | yes | `RadioAlarmChainTests.Interop_maps_RadioCallStarted_trailing_enum_and_patrol_radio_flags`, `RadioAlarmChainTests.SeekingRadioCover_uses_nearby_cover_or_crouch_fallback_then_emits_RadioCallStarted_once` |

### Drift

- `docs/sdlc/architecture.md:98` mentions `SimEventKind.RadioCallStarted = 25` (`0..24`), whereas `src/StayBehind.Core/InteropEventDtos.fs:35` appends `RadioCallStarted = 29` after existing `0..28` (`FixtureDestroyed = 28`), matching `phase.md` and `epic-01` (`doc out of date`).

### Findings

None.

### Follow-ups

None.
