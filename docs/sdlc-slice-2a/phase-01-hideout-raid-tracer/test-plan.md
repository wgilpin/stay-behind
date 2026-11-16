# Test plan — Phase 01 Campaign Loop and Open Extraction Tracer

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `OpenExtractionTests.Campaign_raid_allows_OrderExtract_and_OrderExtractSquad_once_bergens_cached_while_patrol_unrouted`, `OpenExtractionTests.Campaign_raid_completes_extraction_victory_with_zero_patrol_casualties_and_records_downed_losses`, and `OpenExtractionTests.CommandController_and_TacticalHud_honor_CanExtract_while_Slice1_preserves_rout_gate` | automated |
| DC-2 | `OperationLoopTests.CreateNewOperation_and_beginRaid_spawn_only_living_roster_with_persistent_hp_revivedCap_readiness_and_kits` | automated |
| DC-3 | `OperationLoopTests.ResolveRaid_advances_day_carries_over_wounds_and_25pct_revived_cap_and_marks_lost_soldiers_dead` and `OperationLoopTests.ResolveRaid_triggers_OperationDefeat_on_squad_wipe_or_exceeding_max_days` | automated |
| DC-4 | `HideoutScreenTests.Project_godot_and_HideoutScreen_tscn_configure_OperationSession_autoload_main_scene_and_roster_controls` | automated |
| DC-5 | `HideoutScreenTests.StepHideoutColdRest_advances_day_preserving_roster_until_day_limit_defeat_and_NewOperation_resets` | automated |
| DC-6 | Manual step (backed by `RaidRoundtripTests.OperationSession_roundtrip_folds_open_extraction_and_wipe_outcomes_into_next_hideout_day`): 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind` and confirm `HideoutScreen` opens on `DAY 1 / 7` with 4 soldiers at `100/100` HP. 2. Click `LAUNCH RAID` to load `FarmsteadSlice1`, select a soldier, press `B` to cache bergens (`BERGEN: CACHED [EXTRACT READY]`), then press `E` (or right-click the cached bergen mesh) without engaging the patrol; confirm all 4 soldiers sprint to the cache, `MISSION COMPLETE` displays a `RETURN TO HIDEOUT` button, and clicking it opens `HideoutScreen` on `DAY 2 / 7`. 3. Launch a second raid, let one soldier get downed (`0` HP) and revive another (or extract leaving one `0`-HP soldier unrevived), click `RETURN TO HIDEOUT`, and confirm `DAY 3 / 7` shows the unrevived casualty as `KIA` and omits them on the next raid launch. | manual |
| DC-7 | `RaidRoundtripTests.Standalone_FarmsteadSlice1_without_queued_session_falls_back_to_DefaultSlice1Config` plus existing `ExtractionVictoryTests` and `Slice1ScenarioTests` suites | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
dotnet test tests/StayBehind.Core.Tests
```

For manual desktop verification of the Godot 4.7.2 shell:

```sh
godot --path src/StayBehind
```

## Test data

Pure in-memory F# `OperationState`, `SimulationState`, and `Interop` DTO fixtures (`Slice1ScenarioConfigDto`, `OperationSnapshotDto`, `SensorSnapshotDto`, `PlayerCommandDto`) constructed inline per xUnit test, alongside direct `.tscn`, `.cs`, and `project.godot` file/wiring assertions in `StayBehind.Core.Tests`. No database, external files, or network access required.
