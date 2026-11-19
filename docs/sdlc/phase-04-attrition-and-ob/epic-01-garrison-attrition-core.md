# Epic 01 — Shared Garrison Reserve, Sabotage Multipliers & OB Destruction Core

**Phase:** 04 Garrison Reserve Attrition, Sabotage Multipliers & OB Destruction
**Goal:** Split `OperationHideout.fs` below `450` lines, add `ParishGarrison.fs` wiring the shared `28`-troop `GarrisonReserve`, Comms/Fuel/HQ sabotage modifiers, and `0`-troop sector victory, and resolve overnight vs. hot-extraction `100%` OB destruction.
**Done criteria covered:** DC-1, DC-2, DC-3, DC-4

## Behaviour

`OperationHideout.fs` (`572L`) extracts loadout assignment helpers into `OperationHideoutLoadout.fs` (`< 450` lines each), and `ParishGarrison.fs` governs the `28`-troop parish pool. At sortie start (`beginRaidWithMap`), deployed parish sentries (`min spawnCount GarrisonReserve`) draw from `GarrisonReserve`, leaving `RemainingGarrisonReserve` in reserve; during the sortie, `QrfWave.spawnWave` caps spawned troopers by `RemainingGarrisonReserve` and decrements it (`0` spawned once depleted). Sabotaging Comms (`relay-mast-pe8`, `relay-rack-thermite`, or `relay-comms`) adds `+35.0f`s to parish QRF muster duration (`25s → 60s`); sabotaging Fuel/Vehicles (`garrison-fuel-depot` or `farm-vehicle`) halves parish QRF wave size (`8 → 4`) and multiplies `QrfPursuer` march speed by `0.7f`; sabotaging Garrison HQ (`garrison-hq-dump`, in-raid or via off-map `DelayArmed` PE8 on extraction) inflicts a single `-10` troop collapse (`>= 0`). On raid fold, dead enemies stay deducted while living map enemies return to `GarrisonReserve`, and `0` remaining parish troops with a living survivor awards `OperationVictory`. Hitting `100%` `HideoutCompromise` on a parish operation blows the OB (`IsObDestroyed = true`, wiping `Supplies`, `Armoury`, and `Grenades` to zero, `Outcome = OperationDefeat`): overnight `stepHideoutDay` kills all squadmates inside, whereas post-raid `resolveRaid` preserves surviving extracted/retreated squadmates and their carried `SoldierLoadout` / `PocketItem`.

## Acceptance criteria

- **AC-1** — Given a parish operation (`GarrisonReserve = 28`), when `beginRaidWithMap` deploys `10` sentries, `Simulation.step` kills `4` sentries, spawns an `8`-man Wave-1 QRF (`RemainingGarrisonReserve`: `18 → 10`), kills `5` QRF troopers, and extracts, then `resolveRaid` sets `GarrisonReserve = 10 + (6 + 3) = 19`; when `GarrisonReserve` drops to `3`, the next sortie deploys only `3` sentries (`RemainingGarrisonReserve = 0`) and `QrfWave.spawnWave` spawns `0` troopers.
- **AC-2** — Given parish sabotage fixtures, when Comms (`roadside_relay_poi:relay-mast-pe8`, `roadside_relay_poi:relay-rack-thermite`, or `relay-comms`) is wrecked/rigged, parish QRF muster duration increases by `+35.0f`s (`25s → 60s` before `qrfDurationScale`); when Fuel/Vehicles (`russian_garrison_poi:garrison-fuel-depot` or `farmstead_poi:farm-vehicle`) is wrecked, parish QRF wave desired count drops `8 → 4` and `QrfPursuer` step distance scales by `0.7f`; when `russian_garrison_poi:garrison-hq-dump` is destroyed (in-raid or via off-map `DelayArmed` PE8 on extraction), `IsGarrisonHqSabotaged` becomes `true` and remaining garrison strength drops by `10` (`>= 0`) exactly once across subsequent sorties.
- **AC-3** — Given a parish sortie with at least one living extracted squadmate, when post-fold `GarrisonReserve` reaches `0` (either by eliminating all remaining enemies or via off-map `garrison-hq-dump` `-10` collapse reducing a `<= 10` remnant to `0`), then `resolveRaid` sets `Outcome = OperationOutcome.OperationVictory`; when `GarrisonReserve > 0`, `Outcome` remains `OperationActive` (unless `Day > 14`).
- **AC-4** — Given `OperationHideout.fs` and `OperationHideoutLoadout.fs` (`< 450` lines each) on a parish operation, when `stepHideoutDay` pushes `HideoutCompromise >= 100`, then `Parish.IsObDestroyed = true`, `Supplies` / `Armoury` / `Grenades` reset to empty/`0`, all `Roster` soldiers become `IsDead = true` (`Hp = 0`), and `Outcome = OperationDefeat`; when `resolveRaid` pushes `HideoutCompromise >= 100` on an extraction/retreat with living survivors, `Parish.IsObDestroyed = true`, `Supplies` / `Armoury` / `Grenades` reset to empty/`0`, `Outcome = OperationDefeat`, and surviving `Roster` soldiers remain alive (`IsDead = false`, `Hp > 0`) retaining their carried `SoldierLoadout` and `PocketItem`, while `Parish = None` legacy operations keep Slice 2A/2B `resolveForcedBugOutIfNeeded` (`Outcome = OperationActive`).

## Tests

- `GarrisonAttritionAndObCoreTests.Shared_28_troop_GarrisonReserve_caps_daily_sentries_and_QRF_waves_deducts_casualties_and_returns_survivors` — verifies `28`-troop sentry/QRF draws, casualty deduction, survivor return, low-reserve sentry cap (`<= 3`), and `0`-spawn QRF exhaustion (`AC-1`).
- `GarrisonAttritionAndObCoreTests.Comms_Fuel_and_GarrisonHQ_sabotage_apply_35s_delay_4_man_slow_waves_and_single_10_troop_collapse` — verifies `+35s` Comms QRF delay, `8 → 4` + `0.7f` speed Fuel modifier, and idempotent `-10` Garrison HQ collapse both in-raid and via off-map `DelayArmed` PE8 (`AC-2`).
- `GarrisonAttritionAndObCoreTests.Zero_remaining_parish_troops_awards_OperationVictory_on_extraction_including_offmap_HQ_PE8_collapse` — verifies `0`-troop `OperationVictory` vs. `> 0` `OperationActive` (`AC-3`).
- `GarrisonAttritionAndObCoreTests.Parish_100_percent_compromise_destroys_OB_killing_squad_overnight_or_preserving_escaped_roster_after_raid_under_450_lines` — verifies `< 450L` split, overnight all-KIA OB blow-up, hot-extraction squad-escaped OB blow-up, and legacy `Parish = None` bug-out preservation (`AC-4`).

## Files

- `src/StayBehind.Core/ParishGarrison.fs` (new, `< 320L`)
- `src/StayBehind.Core/OperationHideoutLoadout.fs` (new, `< 240L`), `src/StayBehind.Core/OperationHideout.fs` (`< 420L`)
- `src/StayBehind.Core/Domain.fs` (add `RemainingGarrisonReserve: int`, `IsRelaySabotaged: bool`, `IsFuelSabotaged: bool`, `IsGarrisonHqSabotaged: bool` on `SimulationState`)
- `src/StayBehind.Core/QrfWave.fs`, `src/StayBehind.Core/QrfPursuer.fs`, `src/StayBehind.Core/SabotageFixtures.fs`, `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/ParishFold.fs`, `src/StayBehind.Core/OperationRaidFold.fs`, `src/StayBehind.Core/OperationRaidResolution.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/GarrisonAttritionAndObCoreTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Exposing `ParishStatusSnapshotDto` / `RemainingGarrisonReserve` to C# `HideoutScreenController` and `TacticalHud` (Epic 02).
- Headless Godot `HideoutScreen.tscn` + `RaidHost.tscn` end-to-end verification (Epic 03).

## Notes

- Match sabotage fixture IDs by suffix or `ParishIds.trySplitNamespacedNodeId` (`relay-mast-pe8`, `relay-rack-thermite`, `relay-comms`; `garrison-fuel-depot`, `farm-vehicle`; `garrison-hq-dump`) so both namespaced (`russian_garrison_poi:garrison-hq-dump`) and unprefixed test IDs work seamlessly.
- Default `RemainingGarrisonReserve = System.Int32.MaxValue` on non-parish `SimulationState` creation so legacy non-parish QRF wave tests never run out of reserve!
