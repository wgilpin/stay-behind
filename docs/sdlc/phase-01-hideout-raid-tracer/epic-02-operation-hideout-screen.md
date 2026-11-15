# Epic 02 — Operation State and 2D Hideout Screen

**Phase:** 01 Campaign Loop and Open Extraction Tracer
**Goal:** Build pure `Operation.fs` (`Day 1..7`, raid seeding, post-raid HP/cap/`KIA` fold), `OperationSession` autoload, and the 2D `HideoutScreen` main scene with cold-and-dark rest and defeat reset.
**Done criteria covered:** DC-2, DC-3, DC-4, DC-5

## Behaviour

After this epic, launching the game opens the 2D `HideoutScreen` on `DAY 1 / 7`, backed by an `[autoload]` `OperationSession` holding a pure F# `OperationState`. Players inspect their four-soldier squad roster (`HP/Cap` or `KIA`), shared first-aid kits, and forecasted Farmstead weather, advance days via `REST DAY (COLD & DARK)` through `DAY 7 / 7` into `OPERATION FAILED`, and reset via `NEW OPERATION`, while pure F# tests prove `Operation.beginRaid` and `Operation.resolveRaid` carryover rules.

## Acceptance criteria

- **AC-1** — Given a newly created `OperationState` (`Day = 1`, `MaxDays = 7`, `FirstAidKits = 2`, four soldiers at `100/100` HP and `IsDead = false`), when `Operation.beginRaid` builds a `FarmsteadSlice1` `SimulationState`, then `AllowOpenExtraction` is `true`, only `IsDead = false` squadmates spawn at their sunken-lane slots with their persistent `Hp`, `RevivedCap`, and `Readiness`, and `FirstAidKits` and daily `Weather` match the operation state.
- **AC-2** — Given an active `OperationState` and a completed raid `SimulationState` (`Victory(extracted, lost)`), when `Operation.resolveRaid` runs, then `Day` increments by `1`, extracted soldiers retain their end-of-raid `Hp`, `RevivedCap` (`25` if revived from `0` HP), and `Readiness`, `FirstAidKits` updates to remaining raid kits, and any `lost` (`0`-HP unrevived) soldier is marked `IsDead = true` (`Hp = 0`) and excluded from subsequent `Operation.beginRaid` spawns.
- **AC-3** — Given an `OperationState`, when `Operation.resolveRaid` processes a `Defeat` (`SquadWiped`) raid, when all four roster soldiers become `IsDead = true`, or when `Operation.stepHideoutColdRest` / `Operation.resolveRaid` advances past `MaxDays` (`Day > 7`), then `OperationState.Outcome` transitions to `OperationDefeat`.
- **AC-4** — Given `src/StayBehind/project.godot` and `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`, when inspected and loaded, then `OperationSession` is registered under `[autoload]`, `run/main_scene` points to `"res://Scenes/Ui/HideoutScreen.tscn"`, and `HideoutScreen` renders the day header (`DAY 1 / 7`), 4 squad roster rows, `FIRST AID` readout, target site (`Farmstead`), `REST DAY (COLD & DARK)` button, `LAUNCH RAID` button, and a hidden-until-defeat `OPERATION FAILED` banner with `NEW OPERATION`.
- **AC-5** — Given `OperationSession` / `HideoutScreenController`, when `RestDayColdAndDark()` is invoked repeatedly from `Day = 1`, then each call advances `Day` by `1` while keeping living soldiers' `Hp` and `RevivedCap` unchanged until `Day = 7` transitions into `OperationDefeat`, after which `StartNewOperation()` resets `OperationState` back to `DAY 1 / 7` with four `100/100` HP soldiers.

## Tests

- `OperationLoopTests.CreateNewOperation_and_beginRaid_spawn_only_living_roster_with_persistent_hp_revivedCap_readiness_and_kits` — proves `AC-1`.
- `OperationLoopTests.ResolveRaid_advances_day_carries_over_wounds_and_25pct_revived_cap_and_marks_lost_soldiers_dead` — proves `AC-2`.
- `OperationLoopTests.ResolveRaid_triggers_OperationDefeat_on_squad_wipe_or_exceeding_max_days` — proves `AC-3`.
- `HideoutScreenTests.Project_godot_and_HideoutScreen_tscn_configure_OperationSession_autoload_main_scene_and_roster_controls` — proves `AC-4`.
- `HideoutScreenTests.StepHideoutColdRest_advances_day_preserving_roster_until_day_limit_defeat_and_NewOperation_resets` — proves `AC-5`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/OperationLoopTests.fs`
- `tests/StayBehind.Core.Tests/HideoutScreenTests.fs`

## Out of scope

Live scene-tree transition into `FarmsteadSlice1.tscn` and post-raid `RETURN TO HIDEOUT` banner button (`Epic 03`), scavenging/ammo (`Phase 02`), runners/QRF (`Phase 03`), stove/charger/medical/radio hideout signature tasks (`Phase 04`), and `RoadsideRelay.tscn` (`Phase 05`).

## Notes

- Keep `Operation.fs` 100% pure F# (`StayBehind.Core.fsproj` order: `Simulation.fs` → `Operation.fs` → `Interop.fs`), and expose C#-friendly blittable/class snapshot DTOs (`OperationSnapshotDto`, `PersistentSoldierSnapshotDto`) in `Interop.fs`.
- Never include `"GodotSharp"` or `"open Godot"` anywhere in `src/StayBehind.Core/*.fs` (including comments).
- Keep pure formatting/controller helpers on `HideoutScreenController` callable from `StayBehind.Core.Tests` (or test via `Interop` + `.tscn` inspection, matching `TacticalHud` conventions).

---

## Build note — 2026-11-15

**Result:** green

### Tasks done

- Added persistent campaign domain types (`RaidSiteId`, `PersistentSoldier`, `OperationOutcome`, `OperationState`) to `src/StayBehind.Core/Domain.fs`.
- Extracted shared Farmstead sunken-lane soldier slots, bivouac patrol spawns, and patrol tuning (`FarmsteadSoldierSlots`, `FarmsteadBivouacPatrolSpawns`, `tunePatrolForGoal`) into `src/StayBehind.Core/Simulation.fs` and reused them in `src/StayBehind.Core/Interop.fs`.
- Implemented pure campaign module `src/StayBehind.Core/Operation.fs` (`forecastWeather`, `createNew`, `createNewWithSeed`, `beginRaid`, `resolveRaid`, `stepHideoutColdRest`) and wired it in `src/StayBehind.Core/StayBehind.Core.fsproj` before `Interop.fs`.
- Added C#-friendly campaign DTOs (`OperationOutcomeKind`, `PersistentSoldierSnapshotDto`, `OperationSnapshotDto`) and `Interop` façade methods (`CreateNewOperation`, `BeginRaid`, `ResolveRaid`, `StepHideoutColdRest`, `ToOperationSnapshot`) in `src/StayBehind.Core/Interop.fs`.
- Added `[autoload]` `OperationSession` (`OperationSessionCoordinator` + `OperationSession : Node`) in `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`, 2D `HideoutScreen.tscn` + `HideoutScreenController.cs`, and updated `src/StayBehind/project.godot` (`[autoload]` `OperationSession` and `run/main_scene="res://Scenes/Ui/HideoutScreen.tscn"`).

### Tests added

- `tests/StayBehind.Core.Tests/OperationLoopTests.fs`:
  - `CreateNewOperation_and_beginRaid_spawn_only_living_roster_with_persistent_hp_revivedCap_readiness_and_kits`
  - `ResolveRaid_advances_day_carries_over_wounds_and_25pct_revived_cap_and_marks_lost_soldiers_dead`
  - `ResolveRaid_triggers_OperationDefeat_on_squad_wipe_or_exceeding_max_days`
- `tests/StayBehind.Core.Tests/HideoutScreenTests.fs`:
  - `Project_godot_and_HideoutScreen_tscn_configure_OperationSession_autoload_main_scene_and_roster_controls`
  - `StepHideoutColdRest_advances_day_preserving_roster_until_day_limit_defeat_and_NewOperation_resets`

### Suite result

- `/usr/local/share/dotnet/dotnet build src/StayBehind/StayBehind.csproj` → `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` → `Passed!  - Failed:     0, Passed:   124, Skipped:     0, Total:   124, Duration: 142 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Extracted `Simulation.FarmsteadSoldierSlots`, `Simulation.FarmsteadBivouacPatrolSpawns`, and `Simulation.tunePatrolForGoal` into `Simulation.fs` so `Operation.beginRaid` and `Interop.CreateSlice1ConfigForGoal` share a single source of truth without duplicating coordinates or patrol tuning.
- Placed the pure C# campaign state machine in `OperationSessionCoordinator` (`OperationSession.cs`) and view-model/formatting helpers in `HideoutViewModel` / `HideoutScreenController` (`HideoutScreenController.cs`) so `StayBehind.Core.Tests` can execute `RestDayColdAndDark()` and `StartNewOperation()` directly against compiled `StayBehind.dll` without requiring the Godot native runtime.

### Follow-ups

- Connect `HideoutScreen` `LAUNCH RAID` ↔ `SimulationHost._Ready()` ↔ `TacticalHud` `RETURN TO HIDEOUT` and standalone `FarmsteadSlice1` fallback in `epic-03-raid-roundtrip-flow`.

---

## Review — 2026-11-15

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `OperationLoopTests.CreateNewOperation_and_beginRaid_spawn_only_living_roster_with_persistent_hp_revivedCap_readiness_and_kits` |
| AC-2 | yes | `OperationLoopTests.ResolveRaid_advances_day_carries_over_wounds_and_25pct_revived_cap_and_marks_lost_soldiers_dead` |
| AC-3 | yes | `OperationLoopTests.ResolveRaid_triggers_OperationDefeat_on_squad_wipe_or_exceeding_max_days` |
| AC-4 | yes | `HideoutScreenTests.Project_godot_and_HideoutScreen_tscn_configure_OperationSession_autoload_main_scene_and_roster_controls` |
| AC-5 | yes | `HideoutScreenTests.StepHideoutColdRest_advances_day_preserving_roster_until_day_limit_defeat_and_NewOperation_resets` |

### Drift

- `docs/sdlc/architecture.md` (lines 17, 70): `Operation.beginRaid` builds a `SimulationState` directly rather than a `ScenarioConfig` payload (matches Epic 02 AC-1; `architecture.md` prose is out of date for the Phase 01 tracer).
- `docs/sdlc/architecture.md` (line 75): `OperationState` holds flat Phase 01 tracer fields (`FirstAidKits`, `Weather`, `TargetSite`) rather than `SupplyStock` and `Map<RaidSiteId, SiteIntelState>` (deferred by `phases.md` to Phases 02–05).
- `docs/sdlc/architecture.md` (lines 17, 70): `HideoutScreenController.LaunchRaid` (`src/StayBehind/Scripts/Presentation/HideoutScreenController.cs#L210-L222`) calls `GetTree().ChangeSceneToFile(FarmsteadScenePath)` directly instead of delegating scene transitions to `OperationSession`.
- `docs/adr/0001-fsharp-core-sensor-snapshot.md` (line 22): `OperationSessionCoordinator.QueueRaid` (`src/StayBehind/Scripts/CoreBridge/OperationSession.cs#L36`) compares raw F# DU `_operationState.Outcome != OperationOutcome.OperationActive` instead of using `CurrentSnapshot.Outcome != OperationOutcomeKind.Active`.

### Findings

- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs#L36` (low): Direct C# `!=` comparison against F# discriminated union `OperationOutcome.OperationActive` bypasses the `Interop.fs` enum façade (`OperationOutcomeKind`).
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs#L210-L222` (low): Scene transition path and `ChangeSceneToFile` live in `HideoutScreenController` instead of `OperationSession`, splitting scene-flow ownership.

### Follow-ups

- Compare `CurrentSnapshot.Outcome != OperationOutcomeKind.Active` in `OperationSessionCoordinator.QueueRaid` (`src/StayBehind/Scripts/CoreBridge/OperationSession.cs#L36`) instead of the raw F# DU.
- Route `HideoutScreen` ↔ raid scene transitions through `OperationSession` (`src/StayBehind/Scripts/CoreBridge/OperationSession.cs`) rather than hardcoding `ChangeSceneToFile` inside `HideoutScreenController`.
