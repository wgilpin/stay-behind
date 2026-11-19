# Test plan — Phase 04 Garrison Reserve Attrition, Sabotage Multipliers & OB Destruction

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `GarrisonAttritionAndObCoreTests.Shared_28_troop_GarrisonReserve_caps_daily_sentries_and_QRF_waves_deducts_casualties_and_returns_survivors` | automated |
| DC-2 | `GarrisonAttritionAndObCoreTests.Comms_Fuel_and_GarrisonHQ_sabotage_apply_35s_delay_4_man_slow_waves_and_single_10_troop_collapse` | automated |
| DC-3 | `GarrisonAttritionAndObCoreTests.Zero_remaining_parish_troops_awards_OperationVictory_on_extraction_including_offmap_HQ_PE8_collapse` | automated |
| DC-4 | `GarrisonAttritionAndObCoreTests.Parish_100_percent_compromise_destroys_OB_killing_squad_overnight_or_preserving_escaped_roster_after_raid_under_450_lines` + `HideoutRelocationBugOutTests` | automated |
| DC-5 | `ParishHideoutAndHudBridgeTests.Interop_HideoutViewModel_and_TacticalHud_surface_GarrisonReserve_sabotage_tags_lethal_OB_warning_and_outcome_banners` | automated |
| DC-6 | `ParishFinaleEndToEndTests.Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines` (headless Godot `--script` + reflection) | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Headless Godot end-to-end Slice 2D campaign verification across `HideoutScreen.tscn` and `RaidHost.tscn` (Epic 03):

```sh
HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <verification_script.gd>
```

## Test data

- Pure-F# `Operation.createNewParishWithSeed` multi-day sequences exercising `28`-troop `GarrisonReserve` sentry/QRF draws, `relay-mast-pe8` / `garrison-fuel-depot` / `garrison-hq-dump` sabotage transitions, `0`-troop victory, and `100%` overnight vs. hot-extraction OB destruction.
- `StayBehindAssemblyContext` reflection snapshots testing `HideoutScreenController.BuildDayPlanViewModel` and `TacticalHud` parish vs. legacy formatting.
- Live `HideoutScreen.tscn` + `RaidHost.tscn` transitions inside headless Godot `4.7.2-stable` .NET (`HOME=/tmp/godot_home`).
