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

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Added `public static bool ShouldProbeNearbyCoverForPatrol(PatrolGoalKind patrolGoal, PatrolMemberSnapshotDto patrol)` in `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` (`500L`), wired `SampleNearbyCover` to use it (allowing `WaypointPatrol` maps to probe cover when any patrol has `IsSeekingRadioCover = true`), and exposed `public static bool TryGetPatrolThreatPosition` in `src/StayBehind/Scripts/Sensors/SpatialSensorService.Cover.cs` (`398L`) with null-safe `snapshot?.Soldiers` handling so `SeekingRadioCover` sentries fall back to `KnownThreatPosition` when no soldiers are visible.
- Added `"sfx_radio_call"` to `CombatAudioPresenter.CovertProceduralCueKeys` and synthesised a non-empty, non-silent managed `byte[]` PCM16 squelch + voice-band modulation buffer in `CombatAudioPresenter.BuildCovertProceduralPcm16Data` (`src/StayBehind/Scripts/Presentation/CombatAudioPresenter.CovertCues.cs`, `208L`).
- Routed `SimEventKind.RadioCallStarted` (`= 29`) to `"sfx_radio_call"` (`is2DSting = false`) in `CombatAudioPresenter.TryResolveActionOrStingCue` and `OnStepEventsDispatched` -> `HandleActionOrStingEvent`, and switched `CombatAudioPresenter.Rng` to lazy initialization (`src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs`, `571L`) so reflection reads of `CovertProceduralCueKeys` do not construct native `Godot.RandomNumberGenerator` objects in headless xUnit.
- Added `tests/StayBehind.Core.Tests/RadioAudioAndCoverSensorTests.fs` (`198L`, registered in `StayBehind.Core.Tests.fsproj`) covering AC-1 through AC-4.

### Tests added

- `tests/StayBehind.Core.Tests/RadioAudioAndCoverSensorTests.fs`:
  - `SpatialSensorService_probes_cover_for_SeekingRadioCover_and_CombatAudioPresenter_routes_sfx_radio_call_3D`
  - `Phase02_core_sensor_and_audio_files_respect_line_caps_partial_counts_and_zero_Godot_refs`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   381, Skipped:     0, Total:   381, Duration: 9 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Placed `ShouldProbeNearbyCoverForPatrol` on `partial class SpatialSensorService` in `SpatialSensorService.cs` (`500L`) rather than `SpatialSensorService.Cover.cs` (`398L`) so `PatrolAwarenessShockTests.fs`'s source scan for `"patrol.Awareness"` in `SpatialSensorService.cs` continues passing untouched and `SpatialSensorService.Cover.cs` stays below the 400-line soft cap.
- Changed `CombatAudioPresenter.CovertProceduralCueKeys` to `public static readonly` and initialized `CombatAudioPresenter.Rng` lazily (`_rng ??= new RandomNumberGenerator()`) rather than eagerly in the static initializer, preventing native Godot crashes during `StayBehindAssemblyContext` field reflection.
- Did not need to edit `CombatAudioPresenter.CueResolvers.cs`; routing `SimEventKind.RadioCallStarted` directly in `CombatAudioPresenter.cs` kept it at `571L` (`< 600L`).

### Follow-ups

- None.

### Tooling / Invariant candidates

- **Lazy Godot RNG in audio presenters:** Avoid eager static field initializers such as `new Godot.RandomNumberGenerator()` on `CombatAudioPresenter` so reflection reads of static metadata fields (`CovertProceduralCueKeys`) via `StayBehindAssemblyContext` do not crash the xUnit test host outside Godot.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RadioAudioAndCoverSensorTests.SpatialSensorService_probes_cover_for_SeekingRadioCover_and_CombatAudioPresenter_routes_sfx_radio_call_3D` |
| AC-2 | yes | `RadioAudioAndCoverSensorTests.SpatialSensorService_probes_cover_for_SeekingRadioCover_and_CombatAudioPresenter_routes_sfx_radio_call_3D` |
| AC-3 | yes | `RadioAudioAndCoverSensorTests.SpatialSensorService_probes_cover_for_SeekingRadioCover_and_CombatAudioPresenter_routes_sfx_radio_call_3D` |
| AC-4 | yes | `RadioAudioAndCoverSensorTests.Phase02_core_sensor_and_audio_files_respect_line_caps_partial_counts_and_zero_Godot_refs` |

### Drift

- `docs/sdlc/architecture.md:39` references routing in `CombatAudioPresenter.CueResolvers.cs`, whereas `TryResolveActionOrStingCue` and `OnStepEventsDispatched` live in `CombatAudioPresenter.cs` (`571L < 600L`, `doc out of date`).
- `docs/sdlc/architecture.md:98` mentions `SimEventKind.RadioCallStarted = 25`, whereas `RadioAudioAndCoverSensorTests.fs:117` asserts the actual trailing value `29` (`doc out of date`).

### Findings

None.

### Follow-ups

None.
