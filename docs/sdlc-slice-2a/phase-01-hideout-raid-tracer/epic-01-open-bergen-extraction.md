# Epic 01 — Always-Open Bergen Extraction

**Phase:** 01 Campaign Loop and Open Extraction Tracer
**Goal:** Add `AllowOpenExtraction` across F# `Simulation`, `Interop`, `SimulationHost`, `CommandController`, and `TacticalHud` while preserving Slice 1's default rout gate.
**Done criteria covered:** DC-1, DC-7

## Behaviour

After this epic, any raid initialized with `AllowOpenExtraction = true` allows the player to cache bergens (`B`) and immediately order individual or squad extraction (`E` or right-clicking the cached bergen stash) without firing a shot or wiping the Russian patrol, completing the raid as soon as all living mobile soldiers (`Hp > 0`) reach extraction radius. Standalone Slice 1 scenarios (`DefaultSlice1Config`, `CreateSurvivalScenario`) default to `AllowOpenExtraction = false`, keeping every existing Slice 1 test and behaviour intact.

## Acceptance criteria

- **AC-1** — Given a `SimulationState` with `AllowOpenExtraction = true`, `BergenCache = CachedAt pos`, and `IsPatrolRouted = false`, when `OrderExtract(actorId)` or `OrderExtractSquad` is stepped, then living soldiers transition to `ActiveOrder = Extract`, `Standing` stance, and `IsSprinting = true` (clamped by stamina), and `SimulationSnapshotDto.CanExtract` reports `true`.
- **AC-2** — Given a `SimulationState` with `AllowOpenExtraction = true`, `BergenCache = CachedAt pos`, `IsPatrolRouted = false`, and at least one living soldier in `ActiveOrder = Extract`, when all living soldiers (`Hp > 0`) enter `DefaultExtractionRadius` of `pos`, then `Outcome` resolves to `Victory(extracted, lost)` and emits `SquadExtracted(extracted, lost)` with zero patrol casualties required.
- **AC-3** — Given a `SimulationState` with `AllowOpenExtraction = true` and `BergenCache = Uncached`, when `OrderExtract` or `OrderExtractSquad` is issued, then the command is rejected and `SimulationSnapshotDto.CanExtract` reports `false`.
- **AC-4** — Given a Slice 1 scenario created via `Interop.CreateSurvivalScenario` or `Interop.CreateSlice1Scenario` (`AllowOpenExtraction = false`), when bergens are cached while `IsPatrolRouted = false`, then `CanExtract` remains `false` and `OrderExtract` / `OrderExtractSquad` continue to be rejected until `IsPatrolRouted = true`.
- **AC-5** — Given `CommandController.cs`, `SimulationHost.cs`, and `TacticalHud.cs`, when `CanExtract` is `true` while `IsPatrolRouted` is `false`, then `HandleExtractSquad()` (`E`) and right-clicking a `bergen_cache` collider enqueue extraction commands, and `TacticalHud` displays `BERGEN: CACHED [EXTRACT READY]`.

## Tests

- `OpenExtractionTests.Campaign_raid_allows_OrderExtract_and_OrderExtractSquad_once_bergens_cached_while_patrol_unrouted` — proves `AC-1` and `AC-3`.
- `OpenExtractionTests.Campaign_raid_completes_extraction_victory_with_zero_patrol_casualties_and_records_downed_losses` — proves `AC-2`.
- `OpenExtractionTests.CommandController_and_TacticalHud_honor_CanExtract_while_Slice1_preserves_rout_gate` — proves `AC-4` and `AC-5` alongside the existing `ExtractionVictoryTests` suite.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/OpenExtractionTests.fs`

## Out of scope

`OperationState` multi-day persistence (`Epic 02`), 2D `HideoutScreen` (`Epic 02`), scene transitions (`Epic 03`), map-edge Fighting-Order retreats (`Phase 02`), patrol runners (`Phase 03`), and QRF timers (`Phase 03`).

## Notes

- Keep existing constructor overloads on `SimulationSnapshotDto` in `Interop.fs` intact (chaining to the newest constructor) so zero existing Slice 1 test files break on signature changes.
- `CanExtract` is `hasBergenCache && (allowOpenExtraction || isPatrolRouted) && outcome = MissionOutcomeKind.InProgress`.
- Never write the strings `"GodotSharp"` or `"open Godot"` anywhere in `src/StayBehind.Core/*.fs` (even inside comments), as `RuralEnvironmentTests` asserts their absence across raw `.fs` source text.

---

## Build note — 2026-11-15

**Result:** green

### Tasks done

- Added `AllowOpenExtraction: bool` to `SimulationState` and `ScenarioConfig` in `src/StayBehind.Core/Domain.fs`.
- Updated `Simulation.createScenario`, `applyCommand`, and `stepInProgress` in `src/StayBehind.Core/Simulation.fs` so `AllowOpenExtraction = true` unlocks `OrderExtract`, `OrderExtractSquad`, and `Victory(extracted, lost)` + `SquadExtracted` once `BergenCache = CachedAt _` without requiring `IsPatrolRouted`, while `AllowOpenExtraction = false` preserves Slice 1's rout gate.
- Extended `Slice1ScenarioConfigDto` (`AllowOpenExtraction`, defaulting `false` in `CreateSlice1ConfigForGoal`) and `SimulationSnapshotDto` (`CanExtract`, preserving all existing constructor overloads) in `src/StayBehind.Core/Interop.fs`, keeping `AllowOpenExtraction = false` on all legacy `Create*Scenario` helpers.
- Added `AllowOpenExtraction` and `CanExtract` properties on `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`, updated `HandleExtractSquad()` and `bergen_cache` right-click handling in `src/StayBehind/Scripts/Input/CommandController.cs` to gate on `_simulationHost.CanExtract`, and added `FormatBergenStatusText` / updated `UpdateBergenStatus` in `src/StayBehind/Scripts/Presentation/TacticalHud.cs` to display `BERGEN: CACHED [EXTRACT READY]` when `CanExtract` is true.
- Built `src/StayBehind/StayBehind.csproj` cleanly (0 warnings, 0 errors) and verified the full `StayBehind.Core.Tests` suite.

### Tests added

- `tests/StayBehind.Core.Tests/OpenExtractionTests.fs`: `Campaign_raid_allows_OrderExtract_and_OrderExtractSquad_once_bergens_cached_while_patrol_unrouted` (AC-1, AC-3)
- `tests/StayBehind.Core.Tests/OpenExtractionTests.fs`: `Campaign_raid_completes_extraction_victory_with_zero_patrol_casualties_and_records_downed_losses` (AC-2)
- `tests/StayBehind.Core.Tests/OpenExtractionTests.fs`: `CommandController_and_TacticalHud_honor_CanExtract_while_Slice1_preserves_rout_gate` (AC-4, AC-5)

### Suite result

`/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests`:
`Passed!  - Failed:     0, Passed:   119, Skipped:     0, Total:   119, Duration: 126 ms - StayBehind.Core.Tests.dll (net10.0)`
(`/usr/local/share/dotnet/dotnet build src/StayBehind/StayBehind.csproj`: `Build succeeded. 0 Warning(s) 0 Error(s)`)

### Deviations from the plan

- Retired the Slice 1 Phase 09/10 SHA-256 source-hash freeze (`expectedDigests`) in `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs` (`StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09`) and `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs` (`StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10`), replacing only those digest assertions with the ADR 0001 Godot-free `StayBehind.Core` boundary check (matching Phases 06–08) because Slice 2A explicitly extends `Domain.fs`, `Simulation.fs`, and `Interop.fs`.

### Follow-ups

- `ActorPresenter.PresentBergenStash` (`src/StayBehind/Scripts/Presentation/ActorPresenter.cs` line 701) still checks `snapshot.IsPatrolRouted` rather than `snapshot.CanExtract` for the 3D stash label (`EXTRACT [E / RMB]`); update when touching `ActorPresenter.cs` in a later epic if 3D world-space extract prompt parity is desired during open extraction.

---

## Review — 2026-11-15

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `OpenExtractionTests.Campaign_raid_allows_OrderExtract_and_OrderExtractSquad_once_bergens_cached_while_patrol_unrouted` |
| AC-2 | yes | `OpenExtractionTests.Campaign_raid_completes_extraction_victory_with_zero_patrol_casualties_and_records_downed_losses` |
| AC-3 | yes | `OpenExtractionTests.Campaign_raid_allows_OrderExtract_and_OrderExtractSquad_once_bergens_cached_while_patrol_unrouted` |
| AC-4 | yes | `OpenExtractionTests.CommandController_and_TacticalHud_honor_CanExtract_while_Slice1_preserves_rout_gate` |
| AC-5 | yes | `OpenExtractionTests.CommandController_and_TacticalHud_honor_CanExtract_while_Slice1_preserves_rout_gate` |

### Drift

None.

### Findings

- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs#L701` (low): `PresentBergenStash` checks `snapshot.IsPatrolRouted` instead of `snapshot.CanExtract`, so the 3D floating world label on the cached bergen stash displays `BERGENS [CACHED]` rather than `EXTRACT [E / RMB]` during open extraction while `TacticalHud` displays `BERGEN: CACHED [EXTRACT READY]`.

### Follow-ups

- Update `ActorPresenter.PresentBergenStash` (`src/StayBehind/Scripts/Presentation/ActorPresenter.cs#L701`) to check `snapshot.CanExtract` so the 3D stash prompt matches `TacticalHud`.
