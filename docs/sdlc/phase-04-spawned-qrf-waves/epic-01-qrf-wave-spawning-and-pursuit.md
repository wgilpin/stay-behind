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
