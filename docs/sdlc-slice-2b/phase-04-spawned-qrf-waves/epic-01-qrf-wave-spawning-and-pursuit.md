# Epic 01 — Pure-F# `QrfWave` Module, Escalation Waves & Corridor Pursuit

**Phase:** 04 Spawned QRF Combat Waves
**Goal:** Extract `QrfWave.fs` (`Simulation.fs < 750` lines), implement `QrfWaveState` arrival/escalation waves, non-routing corridor pursuit AI, `OperationRaidFold` wave alert scaling, and `Interop` DTOs.
**Done criteria covered:** DC-1, DC-2, DC-3, DC-7

## Behaviour

After this epic, QRF countdown and wave logic lives in `src/StayBehind.Core/QrfWave.fs`, shrinking `Simulation.fs` well below `750` lines. On woodland-base raids with `QrfEntryAnchors` (`BaseEntrance.IsSome && not (List.isEmpty QrfEntryAnchors)`), loud contact (`ShotFired`), confirmed visual awareness (`Awareness >= 1.0f` / `Engaging`), or `RelayRigged` starts `QrfWaveState.Countdown(duration)`. When the countdown hits `0.0f`, the raid stays `InProgress` instead of triggering `ScatteredByQrf`: `QrfWaveState` transitions to `WaveActive(1, nextWaveSeconds)` (`45..60s` scaled by `ParishAlert`), spawns a 3–4 soldier Russian QRF squad (`"patrol-qrf-w1-*"` with `IsQrfMember = true`, `Awareness = 1.0f`) at `QrfEntryAnchors`, and emits `QrfWaveSpawned(1, count, entryPos)`. Subsequent expiries spawn escalating follow-up waves (`Wave 2+` up to `<= 14` living active enemies). QRF pursuers sweep last-known threat positions and the withdrawal corridor toward `BaseEntranceZone` without routing or skewing garrison patrol runner math, and `OperationRaidFold` adds `+5` `ParishAlert` per spawned wave. Legacy `BaseEntrance = None` scenarios retain `ScatteredByQrf`.

## Acceptance criteria

- **AC-1** — Given all `.fs` files in `src/StayBehind.Core/` (including `QrfWave.fs`, `Simulation.fs`, and `InteropSimulationSnapshotDto.fs`), when line counts and purity checks run, then every `.fs` file is strictly `< 750` lines with zero `"Godot"` substrings (case-insensitive) and `PlayerCommandKind` remains at `14` cases.
- **AC-2** — Given a woodland-base `SimulationState` (`BaseEntrance = Some zone`, non-empty `QrfEntryAnchors`, `EnableQrfTimer = true`), when `QrfWaveState.Countdown` reaches `<= 0.0f`, then `Outcome` remains `InProgress` (zero `SquadScatteredByQrf` events), `QrfWaveState` transitions to `WaveActive(1, nextWaveSeconds)` (`45..60s`), `3..4` `"patrol-qrf-w1-*"` members (`IsQrfMember = true`, `Awareness = 1.0f`) are added to `Patrol` at staggered offsets around `QrfEntryAnchors`, `SimEvent.QrfWaveSpawned(1, count, entryPos)` (`SimEventKind.QrfWaveSpawned`) is emitted, and ticking `nextWaveSeconds` to `<= 0.0f` spawns `Wave 2` while respecting the `<= 14` living active enemy cap.
- **AC-3** — Given spawned QRF members (`IsQrfMember = true`) alongside initial POI garrison patrol members (`IsQrfMember = false`), when garrison casualties cross the `>= 70%` / `<= 1` survivor threshold or QRF casualties mount, then surviving garrison members still break into `RunningOffMap` without counting QRF members in `InitialPatrolCount` / `activePatrolCount`, while `IsQrfMember = true` units never enter `Routing` or `RunningOffMap` and continuously advance `MoveTarget` along last-known threat / living squad corridor toward `zone.Center` (holding outside `zone.Radius + 6.0m` until a squadmate is spotted).
- **AC-4** — Given a finished woodland-base raid where `N >= 1` QRF waves spawned, when `Operation.resolveRaid` folds the outcome, then `ParishAlert` adds `+5 * N` on top of combat/runner/exposure deltas (clamped `0..100`), while legacy `BaseEntrance = None` scenarios (`Operation.beginRaid` without map definition) continue to resolve `ScatteredByQrf` at `0:00`.

## Tests

- `QrfWaveSpawningTests.Core_files_stay_under_750_lines_and_QrfWave_module_exposes_Dormant_Countdown_and_WaveActive_transitions` — proves `AC-1`.
- `QrfWaveSpawningTests.Woodland_raid_at_zero_spawns_Qrf_wave_instead_of_ScatteredByQrf_and_escalates_follow_up_waves_up_to_enemy_cap` — proves `AC-2`.
- `QrfWaveSpawningTests.Qrf_pursuers_sweep_withdrawal_corridor_never_rout_or_skew_garrison_runners_and_fold_ParishAlert_and_exposure` — proves `AC-3` and `AC-4`.
- `QrfWaveSpawningTests.Legacy_BaseEntrance_None_scenarios_preserve_ScatteredByQrf_and_PlayerCommandKind_stays_at_14` — proves `AC-4` fallback and `DC-7`.

## Files

- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/QrfWave.fs`
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/SimulationPatrol.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/OperationRaidFold.fs`
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSimulationSnapshotDto.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/QrfWaveSpawningTests.fs`

## Out of scope

Splitting `ThreatAudioPresenter.cs` and updating `TacticalHud` / `SimulationHost` C# signals (`Epic 02`), and editing `HedgerowLaneChunk.tscn` (`Epic 03`).

## Notes

- **Watch `.fs` file line counts (`< 750` enforced by `OperationSiteManifestTests`):** `Simulation.fs` is currently `749` lines and `InteropSimulationSnapshotDto.fs` is `718` lines. Extracting QRF step logic into `QrfWave.fs` reduces `Simulation.fs` by `~70+` lines; in `InteropSimulationSnapshotDto.fs`, keep new enum/struct definitions (`QrfPhaseKind`) in `InteropSimulationDtos.fs` (and move legacy chained constructor overloads into an internal helper or trim verbose repetition) so `InteropSimulationSnapshotDto.fs` stays comfortably `< 720` lines.
- **Prefix QRF actor IDs with `"patrol-qrf-"`:** `ThreatAudioPresenter.ResolveDistantPatrolShotCueKeys` checks `actorId.StartsWith("patrol-")`. Using `"patrol-qrf-w1-1"`, `"patrol-qrf-w1-2"`, etc. ensures distant gunfire, footsteps, `ActorPresenter`, and `FogOfWarRenderer` recognize QRF units automatically.
- Keep `QrfRemainingSeconds: float32 option` synchronized on `SimulationState` / `SimulationSnapshotDto` (`Some remaining` during `Countdown`, `Some nextWaveSeconds` during `WaveActive`, alongside `QrfWaveCount: int` and `IsQrfWaveActive: bool` / `QrfPhase: QrfPhaseKind`) so existing callers inspecting `HasQrfTimer` / `QrfRemainingSeconds` stay coherent.

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `QrfWaveState` (`Dormant | Countdown | WaveActive`), `PatrolMemberState.IsQrfMember`, `SimulationState` QRF wave tracking fields (`QrfWaveState`, `QrfWaveCount`, `ParishAlert`), and `SimEvent.QrfWaveSpawned(waveIndex, spawnedCount, entryPosition)` in `src/StayBehind.Core/Domain.fs` and `src/StayBehind.Core/SimulationPresets.fs`.
- Created `src/StayBehind.Core/QrfWave.fs` before `SimulationPatrol.fs` in `src/StayBehind.Core/StayBehind.Core.fsproj`, extracting QRF countdown, woodland wave arrival/escalation (`Wave 1` + follow-up `45..60s` timers scaled by `ParishAlert`, `<= 14` living active enemy cap, staggered offsets around `QrfEntryAnchors`), and non-routing corridor pursuit (`stepQrfPursuer` holding outside `zone.Radius + 6.0m` until a squadmate is spotted) out of `src/StayBehind.Core/Simulation.fs` and `SimulationPatrol.fs`.
- Separated garrison runner-break, fallback, and rout logic in `src/StayBehind.Core/Simulation.fs` and `src/StayBehind.Core/SimulationPatrol.fs` using `not m.IsQrfMember` so QRF members never rout or skew initial garrison counts.
- Updated `src/StayBehind.Core/OperationRaidFold.fs` to hydrate `SimulationState.ParishAlert` and fold `+5 * N` `ParishAlert` per spawned QRF wave while preserving legacy `BaseEntrance = None` `ScatteredByQrf` behavior.
- Added `QrfPhaseKind`, `PatrolMemberSnapshotDto.IsQrfMember`, and `SimEventKind.QrfWaveSpawned` in `src/StayBehind.Core/InteropSimulationDtos.fs`, condensed legacy constructors in `src/StayBehind.Core/InteropSimulationSnapshotDto.fs` (reducing it from 718 to 339 lines) while adding `QrfPhase`, `QrfWaveCount`, and `IsQrfWaveActive`, and wired mappings in `src/StayBehind.Core/InteropSnapshotMapping.fs`.
- Added 4 xUnit tests in `tests/StayBehind.Core.Tests/QrfWaveSpawningTests.fs` registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

### Tests added

- `tests/StayBehind.Core.Tests/QrfWaveSpawningTests.fs`:
  - `QrfWaveSpawningTests.Core_files_stay_under_750_lines_and_QrfWave_module_exposes_Dormant_Countdown_and_WaveActive_transitions`
  - `QrfWaveSpawningTests.Woodland_raid_at_zero_spawns_Qrf_wave_instead_of_ScatteredByQrf_and_escalates_follow_up_waves_up_to_enemy_cap`
  - `QrfWaveSpawningTests.Qrf_pursuers_sweep_withdrawal_corridor_never_rout_or_skew_garrison_runners_and_fold_ParishAlert_and_exposure`
  - `QrfWaveSpawningTests.Legacy_BaseEntrance_None_scenarios_preserve_ScatteredByQrf_and_PlayerCommandKind_stays_at_14`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Summary: `Passed!  - Failed:     0, Passed:   232, Skipped:     0, Total:   232, Duration: 259 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Placed `QrfWave.fs` ahead of `SimulationPatrol.fs` in `StayBehind.Core.fsproj` and hosted `QrfWave.stepQrfPursuer` in `QrfWave.fs` so `SimulationPatrol.fs` stayed below the 750-line limit (`710` lines).
- Added `ParishAlert: int` on `SimulationState` (hydrated by `OperationRaidFold.buildHydratedRaidState`) so `QrfWave.nextWaveDelaySeconds` scales follow-up wave timers (`45..60s`) deterministically inside `Simulation.step`.
- Reconciled `QrfWave.effectiveState` with `QrfRemainingSeconds` (`Some remaining` overrides the countdown/wave remaining timer when legacy tests mutate `QrfRemainingSeconds` directly on `SimulationState`).

### Follow-ups

- Wire `SimEventKind.QrfWaveSpawned` and `WaveActive` HUD/3D audio cues (`Epic 02`) and add `HedgerowLaneChunk.tscn` corridor `QrfEntryAnchor`s (`Epic 03`).

### Tooling / Invariant candidates

- When `SimulationState` mirrors a timer in both a discriminated union (`QrfWaveState`) and a legacy scalar field (`QrfRemainingSeconds`), `QrfWave.effectiveState` must let `Some remaining` take precedence so legacy tests mutating `{ state with QrfRemainingSeconds = Some ... }` after `Countdown` has started continue to step from the overridden value.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `QrfWaveSpawningTests.Core_files_stay_under_750_lines_and_QrfWave_module_exposes_Dormant_Countdown_and_WaveActive_transitions` |
| AC-2 | yes | `QrfWaveSpawningTests.Woodland_raid_at_zero_spawns_Qrf_wave_instead_of_ScatteredByQrf_and_escalates_follow_up_waves_up_to_enemy_cap` |
| AC-3 | yes | `QrfWaveSpawningTests.Qrf_pursuers_sweep_withdrawal_corridor_never_rout_or_skew_garrison_runners_and_fold_ParishAlert_and_exposure` |
| AC-4 | yes | `QrfWaveSpawningTests.Qrf_pursuers_sweep_withdrawal_corridor_never_rout_or_skew_garrison_runners_and_fold_ParishAlert_and_exposure` and `QrfWaveSpawningTests.Legacy_BaseEntrance_None_scenarios_preserve_ScatteredByQrf_and_PlayerCommandKind_stays_at_14` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
