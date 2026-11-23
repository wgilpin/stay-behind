# Phase 02 — Physical Discovery-to-Radio Chain, Audio Cue & QRF Routing

**Goal:** Add `PatrolAlarmPhase` and `SimulationRadioAlarm.fs` (*walk to corpse → kneel/inspect → move to aligned cover or crouch → transmit radio*), supply cover candidates via `SpatialSensorService.Cover.cs`, play `"sfx_radio_call"` in `CombatAudioPresenter`, cancel incomplete calls on death, retire instant `Awareness >= 1.0` QRF triggers, and route QRF to `QrfDispatchOrigin` unless the squad is actively spotted.

## Scope

- Pure F# physical alarm state machine & instant-QRF retirement (`src/StayBehind.Core/Domain.fs`, `SimulationRadioAlarm.fs`, `SimulationCorpseAlert.fs`, `SabotageFixtures.fs`, `SimulationPatrol.fs`, `Simulation.fs`, `QrfWave.fs`, `StayBehind.Core.fsproj`).
- Pure F# QRF dispatch origin & incident-site holding (`src/StayBehind.Core/Domain.fs`, `QrfWave.fs`, `QrfPursuer.fs`, `Simulation.fs`, `SimulationPresets.fs`).
- Interop DTO additions, C# cover-probing sensor wiring, and procedural radio audio cue (`src/StayBehind.Core/InteropEventDtos.fs`, `InteropStepMapping.fs`, `InteropSimulationDtos.fs`, `InteropActorSnapshotMapping.fs`, `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`, `SpatialSensorService.Cover.cs`, `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs`, `CombatAudioPresenter.CovertCues.cs`, `CombatAudioPresenter.CueResolvers.cs`).
- Automated xUnit verification and intentional updates to superseded Slice 2A–2D tests (`tests/StayBehind.Core.Tests/`).

## Done criteria

1. **DC-1** — When an unalerted sentry spots an undiscovered corpse within `0.25x` cone sight range, the sentry enters `ApproachingCorpse` and walks to the corpse without immediately setting `IsCorpseDiscovered = true` or triggering QRF; upon arriving within `~2.2m`, it halts in `InspectingCorpse` for `~1.8s`, and only upon completing inspection does it mark `IsCorpseDiscovered = true`, emit `CorpseDiscovered`, alert mates within `Ai.MateAlertRadius`, and transition to `SeekingRadioCover`.
2. **DC-2** — Any living sentry in `SeekingRadioCover` (from completed corpse inspection, burning-fixture sighting, or non-loud `Awareness >= 1.0` contact while QRF is `Dormant`) moves to an aligned `NearbyCover` slot when one is provided or falls back to crouching in place within the seek timeout when no cover exists, then enters `TransmittingRadio` (`~3.5s`) and emits `SimEvent.RadioCallStarted(callerId, pos)` exactly once.
3. **DC-3** — Killing a sentry during `ApproachingCorpse`, `InspectingCorpse`, `SeekingRadioCover`, or before `TransmittingRadio` reaches `0.0s` clears its `AlarmPhase` to `NoAlarm` and leaves QRF `Dormant` with zero `QrfTriggered` events; allowing `TransmittingRadio` to finish (`<= 0.0s`) transitions QRF from `Dormant` to `Countdown` and emits `QrfTriggered`.
4. **DC-4** — `QrfWave.stepQrf` no longer fires `QrfTriggered` solely because a living patrol member has `Awareness >= 1.0` or `Posture = Engaging`, and global `SiteRadioConfirmRemainingSeconds` countdown triggering is retired; QRF leaves `Dormant` only on a completed `TransmittingRadio` call or a loud acoustic event (`LoudUnsuppressed` soldier shot, patrol gunfire, grenade/claymore detonation, or loud `FixtureDestroyed`).
5. **DC-5** — `SimulationState.QrfDispatchOrigin` records the completed radio caller's position or loud shot/blast origin on `QrfTriggered` and updates whenever any living enemy has cone-visible LOS to a living squadmate; spawned QRF waves and `QrfPursuer` march to `QrfDispatchOrigin` and hold there on arrival when no living enemy spots the squad—never marching to `BaseEntrance.Center` or unspotted `Soldiers` coordinates—while retaining `BaseEntrance` standoff clamping whenever a squadmate is actively spotted near the woodland hatch.
6. **DC-6** — `SpatialSensorService.Cover.cs` supplies aligned `NearbyCover` candidates for sentries in `SeekingRadioCover` (resolving `KnownThreatPosition` as the threat vector when no squadmate is visible), and `CombatAudioPresenter` synthesises a non-empty managed PCM16 `"sfx_radio_call"` cue routed as a 3D positional sound on `SimEventKind.RadioCallStarted` (`= 29`, trailing after `FixtureDestroyed = 28` while preserving `SimEventKind.CheckInMissed` and `PlayerCommandKind = 16`).
7. **DC-7** — New module `SimulationRadioAlarm.fs` stays under `400` lines, existing capped files (`SimulationPatrolAlert.fs < 400L`, `SimulationCorpseAlert.fs < 400L`, `QrfWave.fs < 450L`, `QrfPursuer.fs < 450L`, `Simulation.fs < 600L`, `CombatAudioPresenter.cs < 600L`, `SpatialSensorService*.cs < 600L`) remain within limits, partial-file counts (`ThreatAudioPresenter*.cs = 2`, `AmbienceAndUiAudioPresenter*.cs = 3`) hold, and `StayBehind.Core` retains zero `GodotSharp` references.

## Not in this phase

- Per-target local unseen lethality overrides for `Investigating` and `IsArmoured` guards or retirement of map-wide `isAmbushVolleyEligible` (Phase 03).
- `~5.5m` / cone-LOS close-huddle witness instant escalation to `Awareness = 1.0` (Phase 03).
- POI map layouts, navmesh authoring, or `.tscn` scene edits.

## Epics

1. `epic-01-physical-radio-alarm.md` — Add `PatrolAlarmPhase`, `SimulationRadioAlarm.fs`, and trailing `SimEventKind.RadioCallStarted` / `PatrolMemberSnapshotDto` radio flags; wire *walk → inspect → cover/crouch → radio* with death cancellation, retire `SiteRadioConfirmRemainingSeconds`, and remove `patrolConfirmedThisStep` instant QRF triggers.
2. `epic-02-qrf-incident-routing.md` — Add `SimulationState.QrfDispatchOrigin`, refresh it on live visual contact, and update `QrfWave.spawnWave` and `QrfPursuer.stepQrfPursuer` to march to and hold at the incident site instead of telepathically falling back to `BaseEntrance.Center` or unspotted soldiers. *(Independent of Epic 03 after Epic 01.)*
3. `epic-03-cover-sensor-and-radio-audio.md` — Wire `SpatialSensorService.Cover.cs` cover probing for `SeekingRadioCover` sentries, synthesise and route `"sfx_radio_call"` in `CombatAudioPresenter`, and lock down Phase 02 reflection, line-cap, and Godot-free invariants. *(Independent of Epic 02 after Epic 01.)*

## Risks

- `Simulation.fs` (`589L`) is 11 lines below the 600-line cap, `SimulationPatrolAlert.fs` (`392L`) is 8 lines below its 400-line test cap, and `CombatAudioPresenter.cs` (`564L`) is 36 lines below 600L; new state-machine logic must live in `SimulationRadioAlarm.fs` and procedural cue synthesis in `CombatAudioPresenter.CovertCues.cs` / `CueResolvers.cs`.
- Legacy Slice 2A–2D tests (`CorpseDiscoveryTests`, `SabotageThermiteTests`, `QrfWaveSpawningTests`, `LocalAlertsAndParishQrfTests`, `GarrisonPlannerAndBridgeTests`, `QrfScatterTests`) explicitly assert instant `Awareness >= 1.0` QRF triggers, 6-second `SiteRadioConfirmRemainingSeconds`, and QRF `BaseEntrance.Center` fallback; Epics 01 and 02 update those exact tests intentionally.
