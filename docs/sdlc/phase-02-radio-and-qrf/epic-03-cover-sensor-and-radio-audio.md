# Epic 03 — Radio-Cover Sensor Wiring & Procedural `"sfx_radio_call"` Cue

**Phase:** 02 Physical Discovery-to-Radio Chain, Audio Cue & QRF Routing
**Goal:** Supply aligned `NearbyCover` candidates from `SpatialSensorService.Cover.cs` for sentries in `SeekingRadioCover`, synthesise and route the 3D `"sfx_radio_call"` cue in `CombatAudioPresenter`, and verify all Phase 02 reflection, line-cap, and Godot-free invariants.
**Done criteria covered:** DC-6, DC-7

## Behaviour

When a sentry enters `SeekingRadioCover`—even in a `WaypointPatrol` scenario or after a corpse/fixture discovery where no squadmate is visible—`SpatialSensorService` probes aligned nearby cover using the sentry's `KnownThreatPosition` (corpse or incident anchor) so the sentry physically ducks behind walls or hedges before keying its radio. When `SimEventKind.RadioCallStarted` fires, `CombatAudioPresenter` plays a distinct procedural 3D `"sfx_radio_call"` squelch-and-voice cue at the caller's world position so the player can hear and intercept the call in the dark.

## Acceptance criteria

- **AC-1** — Given a living `PatrolMemberSnapshotDto` with `IsSeekingRadioCover = true` and `HasKnownThreat = true` (`KnownThreatPosition = corpsePos`) and zero visible soldiers in `SightlineEntryDto[]`, when `SpatialSensorService` evaluates cover-probe eligibility and `TryGetPatrolThreatPosition`, then the sentry is eligible for `NearbyCover` probing (including when `PatrolGoal == PatrolGoalKind.WaypointPatrol`) and resolves `threatPos = corpsePos`.
- **AC-2** — Given `CombatAudioPresenter.CovertProceduralCueKeys` and `CombatAudioPresenter.BuildCovertProceduralPcm16Data("sfx_radio_call")`, when invoked via `StayBehindAssemblyContext` reflection, then `"sfx_radio_call"` is present in `CovertProceduralCueKeys` and synthesises a non-empty, non-silent managed `byte[]` PCM16 buffer without touching native Godot objects.
- **AC-3** — Given a `SimEventDto` with `Kind = SimEventKind.RadioCallStarted` (`= 29`) and a world `Position`, when passed to `CombatAudioPresenter.TryResolveActionOrStingCue`, then it returns `true` with `cueKey = "sfx_radio_call"` and `is2DSting = false`, and `CombatAudioPresenter.OnStepEventsDispatched` routes `SimEventKind.RadioCallStarted` to `HandleActionOrStingEvent`.
- **AC-4** — Given the Phase 02 codebase, when inspected by automated source/reflection tests, then `SimEventKind.CheckInMissed` remains present, `PlayerCommandKind` has exactly `16` cases, `ThreatAudioPresenter*.cs` count is `2`, `AmbienceAndUiAudioPresenter*.cs` count is `3`, `SimulationRadioAlarm.fs < 400L`, `SimulationPatrolAlert.fs < 400L`, `SimulationCorpseAlert.fs < 400L`, `QrfWave.fs < 450L`, `QrfPursuer.fs < 450L`, `Simulation.fs < 600L`, `CombatAudioPresenter.cs < 600L`, `SpatialSensorService*.cs < 600L`, and `src/StayBehind.Core/*.fs` contains zero `GodotSharp` or `open Godot` references.

## Tests

- `RadioAudioAndCoverSensorTests.SpatialSensorService_probes_cover_for_SeekingRadioCover_and_CombatAudioPresenter_routes_sfx_radio_call_3D` — proves AC-1, AC-2, and AC-3 (DC-6).
- `RadioAudioAndCoverSensorTests.Phase02_core_sensor_and_audio_files_respect_line_caps_partial_counts_and_zero_Godot_refs` — proves AC-4 (DC-7).

## Files

- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` (use `ShouldProbeNearbyCoverForPatrol` and allow `SampleNearbyCover` when any patrol has `IsSeekingRadioCover`)
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Cover.cs` (add reflection-testable `ShouldProbeNearbyCoverForPatrol` helper and keep `TryGetPatrolThreatPosition` accessible for `StayBehindAssemblyContext` tests)
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.CovertCues.cs` (add `"sfx_radio_call"` to `CovertProceduralCueKeys` and managed PCM16 squelch + voice-band synthesis in `BuildCovertProceduralPcm16Data`)
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs` & `CombatAudioPresenter.CueResolvers.cs` (route `SimEventKind.RadioCallStarted` to `"sfx_radio_call"` 3D positional cue; keep `CombatAudioPresenter.cs < 600L`)
- `tests/StayBehind.Core.Tests/RadioAudioAndCoverSensorTests.fs` (new reflection + source-scan suite)

## Out of scope

- Pure F# `PatrolAlarmPhase` state transitions (Epic 01).
- `QrfDispatchOrigin` and `QrfPursuer` incident-site holding (Epic 02).
- `.wav` asset files or `.tscn` audio node additions.

## Notes

- Independent of Epic 02 once Epic 01 is merged.
- Follow `AGENTS.md`: never overload public/internal C# methods tested via `Type.GetMethod(name, flags)` without parameter types (`TryResolveActionOrStingCue`, `BuildCovertProceduralPcm16Data`, `ShouldProbeNearbyCoverForPatrol`).
- Keep `CombatAudioPresenter.cs` under `600` lines (`564L` currently): put cue-resolution helper details in `CombatAudioPresenter.CueResolvers.cs` and PCM synthesis in `CombatAudioPresenter.CovertCues.cs`.
- Do not add or remove files matching `ThreatAudioPresenter*.cs` (`2`) or `AmbienceAndUiAudioPresenter*.cs` (`3`).
