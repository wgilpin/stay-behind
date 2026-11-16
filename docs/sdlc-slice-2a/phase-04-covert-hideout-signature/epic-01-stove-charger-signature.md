# Epic 01 — Stove, Charger, and Cold-and-Dark Readiness Loop

**Phase:** 04 Covert Hideout Signature and Relocation
**Goal:** Add raid weather kit-soaking & persistent `DroneCharge`, Cold-and-Dark vs. fuel-burning `CookHotMeal` / `DryKit` / `ChargeDrone` day plans, and `HideoutScreen` stove/charger toggles + signature preview.
**Done criteria covered:** DC-1, DC-2, DC-7

## Behaviour

After this epic, weather and battery drain follow the squad home from every raid: fighting in `Rain`, `Snow`, or `Fog` leaves kit wet and chilled (lowering next-raid `Readiness.accuracyMultiplier`), sprinting/time on target drains `Food`/`Hydration` (lowering next-raid `maxStamina`), and flying the quadcopter drains persistent `DroneCharge`. On `HideoutScreen`, staying **Cold & Dark** spends zero `Fuel` and adds `+0%` `HideoutCompromise`, but wet kit stays wet, hunger erodes overnight, and a drained drone stays drained (unless a scavenged `DroneBatteries` pack is expended on raid launch). Toggling **Cook Hot Rations**, **Dry Kit**, or **Charge Drone** previews exact `Fuel` / `Rations` cost and `HideoutCompromise` gain (`+15%`, `+12%`, `+18%`), and clicking **Execute Day Plan** burns those supplies to send the squad into the next day warm, dry, full-stamina, and `100%` drone-charged.

## Acceptance criteria

- **AC-1** — Given `Operation.resolveRaid` and `Operation.beginRaid`, surviving soldiers' end-of-raid `Readiness` is adjusted for raid `Weather` (`Rain`: `-0.45` `Dryness`, `-0.20` `Warmth`; `Snow`: `-0.25` `Dryness`, `-0.35` `Warmth`; `Fog`: `-0.15` `Dryness`, clamped to `0.0..1.0`), end-of-raid `Drone.Battery` persists on `OperationState.DroneCharge` (`0.0..1.0`, initialized `1.0` on Day 1; `0.0` on `ScatteredByQrf` or `RetreatedMapEdge`), and `Operation.beginRaid` seeds `SimulationState.Drone` with `DroneCharge` (automatically consuming `1` `Supplies.DroneBatteries` to set `Battery = 1.0` only when `DroneCharge <= 0.05` and `DroneBatteries > 0`).
- **AC-2** — Given `Operation.stepHideoutDay` with an empty `HideoutDayPlan` (and `Operation.stepHideoutColdRest`), advancing a day spends `0` `Fuel`/`Rations`, adds `+0` `HideoutCompromise`, decays `ParishAlert` by `5` (floor `0`), leaves living soldiers' `Hp`, `RevivedCap`, `Dryness`, and `DroneCharge` unchanged, and applies mild overnight chill/hunger (`Food` `-0.20` floor `0.25`, `Warmth` `-0.15` floor `0.25`).
- **AC-3** — Given `Operation.stepHideoutDay` with `CookHotMeal`, `DryKit`, and/or `ChargeDrone` enabled, each task executes only when sufficient supplies exist (ignoring unaffordable toggles cleanly): `CookHotMeal` spends `1` `Fuel` + `1` `Rations`, sets living soldiers' `Food = 1.0`, `Hydration = 1.0`, `Warmth = min 1.0 (Warmth + 0.35)`, and adds `+15` `HideoutCompromise`; `DryKit` spends `1` `Fuel`, sets living soldiers' `Dryness = 1.0` and `Warmth = 1.0`, and adds `+12` `HideoutCompromise`; `ChargeDrone` spends `1` `Fuel`, sets `DroneCharge = 1.0`, and adds `+18` `HideoutCompromise`.
- **AC-4** — Given `Interop.fs`, `OperationSession.cs`, `HideoutScreen.tscn`, and `HideoutScreenController.cs`, `HideoutScreen` preserves `RestDayButton` (`REST DAY (COLD & DARK)`) while adding `CookHotMealToggle`, `DryKitToggle`, `ChargeDroneToggle`, `SignaturePreviewLabel` (showing total `Fuel`/`Rations` cost and `+X%` `HideoutCompromise` preview), `DroneChargeLabel`, per-soldier stamina/accuracy readiness indicators, and `CommitDayButton` (`EXECUTE DAY PLAN`), disabling unaffordable task toggles when `Fuel` or `Rations` are `0`.

## Tests

- `HideoutStoveChargerTests.Raid_weather_soaking_and_drone_charge_persist_while_ColdAndDark_emits_zero_compromise_and_keeps_wet_kit_and_flat_battery` — proves `AC-1` and `AC-2` (and verifies `RestDayColdAndDark` preserves `Hp = 100, RevivedCap = 100` for `DC-7`).
- `HideoutStoveChargerTests.CookHotMeal_DryKit_and_ChargeDrone_spend_fuel_and_rations_restore_stamina_accuracy_and_drone_and_raise_compromise` — proves `AC-3`.
- `HideoutStoveChargerTests.HideoutScreen_stove_charger_toggles_preview_costs_and_commit_StepHideoutDay` — proves `AC-4`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/HideoutStoveChargerTests.fs`

## Out of scope

1–2 day medical healing and radio recon modes (`Epic 02`), and voluntary relocation + `100%` forced midnight bug-out (`Epic 03`).

## Notes

- Keep all Phase 01 `HideoutScreen.tscn` node names (`DayHeaderLabel`, `RosterRow0`..`3`, `FirstAidLabel`, `TargetSiteLabel`, `WeatherLabel`, `RestDayButton`, `LaunchRaidButton`, `OperationFailedBanner`, `NewOperationButton`) and `RestDayColdAndDark()` behaviour intact so `HideoutScreenTests` passes untouched.
- Never write `"GodotSharp"` or `"open Godot"` anywhere in `src/StayBehind.Core/*.fs` (even in comments).

---

## Build note — 2026-11-15

**Result:** green

### Tasks done

- Added `OperationState.DroneCharge`, `SimulationState.AllocatedDroneBatteries`, `HideoutDayPlan` (`Domain.fs`), `Readiness.applyWeatherExposure` / `Readiness.applyColdAndDarkOvernight` (`Readiness.fs`), and raid weather soaking + persistent `DroneCharge` carryover with `<= 0.05` `DroneBatteries` auto-consume in `Operation.beginRaid` / `Operation.resolveRaid` (`Operation.fs`).
- Implemented `Operation.evaluatePlanSupplies` / `Operation.evaluateHideoutPlan` / `Operation.stepHideoutDay` and delegated `Operation.stepHideoutColdRest` to `stepHideoutDay HideoutDayPlan.Empty`, handling Cold & Dark (`+0%` compromise, `ParishAlert -5`, overnight `Food -0.20` / `Warmth -0.15` floor `0.25`) and fuel/rations-checked `CookHotMeal` (`+15%`), `DryKit` (`+12%`), and `ChargeDrone` (`+18%`).
- Extended `Interop.fs` (`PersistentSoldierSnapshotDto.MaxStamina` / `AccuracyMultiplier`, `HideoutDayPlanPreviewDto`, `OperationSnapshotDto.DroneCharge` with legacy constructor overloads intact, `CreateHideoutDayPlan`, `StepHideoutDay`, `PreviewHideoutDayPlan`, `PreviewHideoutDayPlanFromSnapshot`) and `OperationSession.cs` (`StepHideoutDay`, `PreviewHideoutDayPlan`, `DroneCharge`).
- Updated `HideoutScreen.tscn` and `HideoutScreenController.cs` with `CookHotMealToggle`, `DryKitToggle`, `ChargeDroneToggle`, `SignaturePreviewLabel`, `DroneChargeLabel`, per-soldier `ReadinessLabel0`..`3` (`RosterReadinessRows`), and `CommitDayButton` (`EXECUTE DAY PLAN`) while preserving all Phase 01–03 node names and `RestDayColdAndDark()`.

### Tests added

- `tests/StayBehind.Core.Tests/HideoutStoveChargerTests.fs`: `Raid_weather_soaking_and_drone_charge_persist_while_ColdAndDark_emits_zero_compromise_and_keeps_wet_kit_and_flat_battery`
- `tests/StayBehind.Core.Tests/HideoutStoveChargerTests.fs`: `CookHotMeal_DryKit_and_ChargeDrone_spend_fuel_and_rations_restore_stamina_accuracy_and_drone_and_raise_compromise`
- `tests/StayBehind.Core.Tests/HideoutStoveChargerTests.fs`: `HideoutScreen_stove_charger_toggles_preview_costs_and_commit_StepHideoutDay`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:   156, Skipped:     0, Total:   156, Duration: 166 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept `HideoutScreenController.BuildViewModel(OperationSnapshotDto)` as a single overload (delegating to `BuildDayPlanViewModel(OperationSnapshotDto, HideoutDayPlan)`) instead of overloading `BuildViewModel`, and placed per-soldier stamina/accuracy text on `ReadinessLabel0`..`3` (`RosterReadinessRows`) rather than inside `RosterRow0`..`3`, so existing `HideoutScreenTests` reflection (`GetMethod("BuildViewModel", ...)`) and `HideoutArmouryTests` exact `RosterRows` assertions continue passing unmodified.
- Also modified `src/StayBehind.Core/Readiness.fs` and `src/StayBehind.Core/Simulation.fs` (not listed in the epic's `## Files` summary) to house pure readiness weather/overnight helpers and `AllocatedDroneBatteries` initialization cleanly.

### Follow-ups

- None.

---

## Review — 2026-11-15

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `HideoutStoveChargerTests.Raid_weather_soaking_and_drone_charge_persist_while_ColdAndDark_emits_zero_compromise_and_keeps_wet_kit_and_flat_battery` |
| AC-2 | yes | `HideoutStoveChargerTests.Raid_weather_soaking_and_drone_charge_persist_while_ColdAndDark_emits_zero_compromise_and_keeps_wet_kit_and_flat_battery` |
| AC-3 | yes | `HideoutStoveChargerTests.CookHotMeal_DryKit_and_ChargeDrone_spend_fuel_and_rations_restore_stamina_accuracy_and_drone_and_raise_compromise` |
| AC-4 | yes | `HideoutStoveChargerTests.HideoutScreen_stove_charger_toggles_preview_costs_and_commit_StepHideoutDay` |

### Drift

None.

### Findings

None.

### Follow-ups

- None.
