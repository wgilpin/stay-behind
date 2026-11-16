# Test plan — Phase 04 Covert Hideout Signature and Relocation

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `HideoutStoveChargerTests.Raid_weather_soaking_and_drone_charge_persist_while_ColdAndDark_emits_zero_compromise_and_keeps_wet_kit_and_flat_battery` | automated |
| DC-2 | `HideoutStoveChargerTests.CookHotMeal_DryKit_and_ChargeDrone_spend_fuel_and_rations_restore_stamina_accuracy_and_drone_and_raise_compromise` and `HideoutStoveChargerTests.HideoutScreen_stove_charger_toggles_preview_costs_and_commit_StepHideoutDay` | automated |
| DC-3 | `HideoutMedicalRadioTests.Medical_rest_spends_meds_with_zero_signature_and_heals_25pct_revived_soldier_to_full_over_two_days` | automated |
| DC-4 | `HideoutMedicalRadioTests.RadioListen_previews_next_day_weather_for_free_while_RadioTransmit_adds_RF_compromise_for_full_patrol_intel` and `HideoutMedicalRadioTests.HideoutScreen_wires_per_soldier_Treat_and_RadioMode_controls` | automated |
| DC-5 | `HideoutRelocationBugOutTests.RelocateHideout_spends_one_day_resets_compromise_to_zero_and_trims_supplies_to_squad_bergen_carry_limit` | automated |
| DC-6 | `HideoutRelocationBugOutTests.Reaching_100pct_HideoutCompromise_forces_midnight_bugout_losing_bulk_stores_draining_drone_and_leaving_squad_cold_and_exhausted` and `HideoutRelocationBugOutTests.HideoutScreen_renders_Relocate_carry_cap_and_MidnightBugOut_banner` | automated |
| DC-7 | Manual step (backed by `HideoutRelocationBugOutTests.Multi_day_survival_vs_signature_relocation_and_bugout_roundtrip` plus `HideoutScreenTests` regression suite): 1. Run `dotnet build StayBehind.sln`, then launch `godot --path src/StayBehind` on `DAY 1 / 7`. 2. Raid `FarmsteadSlice1` (flying the drone to drain battery, scavenging `Fuel`, `Rations`, and `Meds`, and letting one soldier get downed and revived to `25/25` HP), extract at cached bergens, and return to `HideoutScreen`. 3. Verify soaked/tired readiness, reduced `DRONE CHARGE`, and the `25/25` revived soldier; click `REST DAY (COLD & DARK)` once and confirm `HIDEOUT COMPROMISE` gained `+0%` while wet kit and flat drone charge stayed unrecovered. 4. Toggle `STOVE: HOT RATIONS`, `STOVE: DRY KIT`, `CHARGER`, `TREAT` on the `25/25` soldier, and `RADIO: TRANSMIT`; verify the live fuel/meds/signature preview, click `EXECUTE DAY PLAN`, and confirm `Fuel`/`Rations`/`Meds` decreased, `DRONE CHARGE` hit `100%`, the treated soldier rose to `65/65` HP, next-day weather/patrol intel unlocked, and `HIDEOUT COMPROMISE` climbed. 5. Test `RELOCATE HIDEOUT` to verify `HIDEOUT COMPROMISE` resets to `0%` within carry limits, then push `HIDEOUT COMPROMISE` to `100%` and confirm the `MIDNIGHT BUG-OUT` banner triggers with lost bulk stores and cold/exhausted squad readiness on the next raid. | manual |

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

Pure in-memory F# `OperationState`, `HideoutDayPlan`, `SimulationState`, and `OperationSnapshotDto` fixtures constructed inline per xUnit test, alongside `.tscn` and compiled `StayBehind.dll` controller/coordinator assertions in `StayBehind.Core.Tests`. No database, external files, or network access required.
