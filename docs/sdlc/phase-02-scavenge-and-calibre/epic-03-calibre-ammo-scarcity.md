# Epic 03 — Finite 5.56mm / 5.45mm Calibre Scarcity and Supply Stock

**Phase:** 02 Scavenging, Bergens, and Calibre Scarcity
**Goal:** Add per-soldier `5.56mm` / `5.45mm` ammo pools, shot consumption (`TrackAmmo = true`), `DRY` fire gating, matching-calibre field resupply, and persistent `OperationState` `SupplyStock` allocation/fold across bergen extraction vs. map-edge retreat.
**Done criteria covered:** DC-5, DC-8

## Behaviour

After this epic, `OperationState` tracks a persistent `SupplyStock` (`Rations`, `Fuel`, `Meds`, `DroneBatteries`, `Ammo556`, `Ammo545`, `Rifles545`, `DemolitionParts`, `RelayCodes`) starting with a scarce finite pool of British `5.56mm` rounds (`120` rounds across the 4-soldier section — `30` rounds / 1 mag per rifle) and `0` captured `5.45mm` rounds or rifles. When `Operation.beginRaid` builds a raid (`TrackAmmo = true`), each living soldier draws up to a standard combat load (`60` rounds max, distributed evenly from available `Ammo556` or `Ammo545` matching their `EquippedCalibre`). Every shot fired in `Simulation.step` deducts `1` round from the shooter's personal ammo; at `0` rounds the soldier cannot fire and `TacticalHud` flags `DRY`. Looting `Ammo556` or `Ammo545` in the field immediately tops up the looter's personal rounds if calibres match (packing any remainder or mismatched-calibre ammo into pocket/bergen), looting `Meds` adds to usable `FirstAidKits` when carried or extracted, and `Operation.resolveRaid` folds unspent survivor rounds plus recovered bergen/pocket bundles back into `OperationState.Supplies` on `Victory`—or only survivor unspent rounds plus `1` light `PocketItem` each on `RetreatedMapEdge` (and loses any equipped `5.45mm` rifle carried by a `KIA` casualty).

## Acceptance criteria

- **AC-1** — Given `Domain.fs`, `Logistics.fs`, `Combat.fs`, and `Simulation.fs`, each `SoldierState` carries `EquippedCalibre` (`Nato556` | `Ru545`) and `AmmoRounds: int`; when `TrackAmmo = true`, each soldier shot deducts `1` from `AmmoRounds`, soldiers with `AmmoRounds <= 0` cannot fire (`ShotFired` is suppressed while `TrackAmmo = false` scenarios continue firing without ammo depletion), and `TacticalHud` displays each/selected soldier's calibre and round count (`DRY` at `0`).
- **AC-2** — Given `TrackAmmo = true` during a timed container or corpse pickup (`OrderInteract`), picking up `Ammo556` or `Ammo545` matching the soldier's `EquippedCalibre` immediately tops up `AmmoRounds` up to personal carry cap (`90` rounds) before packing any surplus into bergen/pocket, while mismatched-calibre ammo (`Ammo545` picked up by a `Nato556` soldier) packs into bergen or `PocketItem` (`1` light item) for hideout recovery; picking up `Meds` increments raid `FirstAidKits` alongside supply recovery.
- **AC-3** — Given `Operation.createNewOperation` and `Operation.beginRaid`, a fresh operation initializes `SupplyStock` with scarce finite `Ammo556` (`120` rounds), `Ammo545 = 0`, `Rifles545 = 0`, `Meds = DefaultStartingFirstAidKits` (`2`), and `Rations = 0` / `Fuel = 0` / `DroneBatteries = 0`, deducts allocated `Ammo556` / `Ammo545` and `Meds` into the raid `SimulationState`, and seeds each living soldier with their `PersistentSoldier.EquippedCalibre` and allocated `AmmoRounds`.
- **AC-4** — Given `Operation.resolveRaid`, resolving `Victory(extracted, lost)` adds all `CachedBergenLoot`, extracted survivors' `CarriedBergenLoot` and `PocketItem`s, unspent survivor `AmmoRounds` (by calibre), and unspent `FirstAidKits` (`Meds`) into `OperationState.Supplies`; resolving `RetreatedMapEdge(retreated, lost)` adds only `retreated` survivors' `PocketItem`s and unspent `AmmoRounds` while forfeiting `CachedBergenLoot`, `CarriedBergenLoot`, and shared bergen `FirstAidKits`; and any `lost` (`KIA`) soldier who entered the raid with `EquippedCalibre = Ru545` decrements `Supplies.Rifles545` by `1`.

## Tests

- `CalibreScarcityTests.Campaign_raid_tracks_556_and_545_rounds_blocks_fire_when_dry_and_tops_up_matching_calibre_from_field_ammo` — proves `AC-1` and `AC-2`.
- `CalibreScarcityTests.Operation_beginRaid_and_resolveRaid_allocate_finite_ammo_and_fold_bergen_vs_retreat_loot_into_SupplyStock` — proves `AC-3` and `AC-4`.
- `CalibreScarcityTests.Legacy_Slice1_constructors_default_to_TrackAmmo_false_preserving_sustained_firefights` — proves `DC-8` alongside `CoverCombatTests` and `Slice1ScenarioTests`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Logistics.fs`
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/CalibreScarcityTests.fs`

## Out of scope

2D `HideoutScreen` stockpile rendering and interactive `5.56mm` ↔ `5.45mm` rifle swap buttons (`Epic 04`), hideout fuel/ration/battery consumption tasks (`Phase 04`), and site-specific depleted loot pools across two maps (`Phase 05`).

## Notes

- Keep `DefaultSlice1Config` and all legacy `Interop.Create*Scenario` helpers defaulting to `TrackAmmo = false` so existing 120-tick firefight tests in `CoverCombatTests` and `Slice1ScenarioTests` behave identically.
- Unify `OperationState.FirstAidKits` with `OperationState.Supplies.Meds` (keeping the existing `FirstAidKits` property on `OperationSnapshotDto` mapped to `Supplies.Meds` so Phase 01 `HideoutScreenTests` and `RaidRoundtripTests` keep passing).

## Build note — 2026-11-15

**Tasks done:**
- Added `RifleCalibre` (`Nato556` | `Ru545`), `[<Struct>] SupplyStock`, `SoldierState.EquippedCalibre`/`AmmoRounds`, `ScenarioConfig.TrackAmmo`, `PersistentSoldier.EquippedCalibre`, and `OperationState.Supplies` (unifying `OperationState.FirstAidKits` as `this.Supplies.Meds`) in `Domain.fs`.
- Added `SupplyStock` helpers (`StandardCombatLoadRounds = 60`, `PersonalCarryAmmoCap = 90`, `DefaultStartingAmmo556 = 120`, `DefaultStartingFirstAidKits = 2`, `matchesCalibre`, `allocateAmmoEvenly`, `addBundleToStock`, `transferLootToSoldierWithAmmo`) in `Logistics.fs`.
- Added `canSoldierFire` and `consumeShotAmmo` in `Combat.fs` and integrated ammo gating, per-shot deduction, and `TrackAmmo`-aware `resolveLootInteractions` (calibre top-up, surplus/mismatch packing, `Meds` incrementing `FirstAidKits`) in `Simulation.fs`.
- Updated `Operation.createNewWithSeed`, `Operation.beginRaid` (even ammo allocation up to 60 rounds/soldier by calibre, `TrackAmmo = true`), and `Operation.resolveRaid` (`Victory` vs `RetreatedMapEdge` supply fold and KIA `Ru545` rifle loss) in `Operation.fs`.
- Extended `Interop.fs` (`Slice1ScenarioConfigDto`, `SoldierSnapshotDto`, `SimulationSnapshotDto`, `PersistentSoldierSnapshotDto`, `OperationSnapshotDto`, `ToSnapshot`, `ToOperationSnapshot`) while preserving legacy constructors and keeping `DefaultSlice1Config` and all legacy `Interop.Create*Scenario` helpers at `TrackAmmo = false`.
- Wired calibre, round count, and `DRY` HUD readouts (`SelectedAmmoLabel`, `FormatCalibreLabel`, `FormatAmmoReadout`, `FormatSelectedAmmoText`) in `TacticalHud.tscn` / `TacticalHud.cs` (with `mouse_filter = 2` on all non-button controls) and added `GetSoldierAmmoRounds` / `GetSoldierEquippedCalibre` in `SimulationHost.cs`.

**Tests added:**
- `CalibreScarcityTests.Campaign_raid_tracks_556_and_545_rounds_blocks_fire_when_dry_and_tops_up_matching_calibre_from_field_ammo`
- `CalibreScarcityTests.Operation_beginRaid_and_resolveRaid_allocate_finite_ammo_and_fold_bergen_vs_retreat_loot_into_SupplyStock`
- `CalibreScarcityTests.Legacy_Slice1_constructors_default_to_TrackAmmo_false_preserving_sustained_firefights`

**Suite result:**
- `StayBehind.csproj` build: 0 Warning(s), 0 Error(s).
- `StayBehind.Core.Tests.fsproj` full suite: `Passed! - Failed: 0, Passed: 138, Skipped: 0, Total: 138, Duration: 149 ms`.

**Deviations from plan:**
- Replaced `OperationState.FirstAidKits` stored record field with `Supplies: SupplyStock` plus read-only `member this.FirstAidKits = this.Supplies.Meds`, updating two Phase 01 test record-with expressions in `tests/StayBehind.Core.Tests/OperationLoopTests.fs` and `tests/StayBehind.Core.Tests/RaidRoundtripTests.fs` to `{ ... with Supplies = { ... with Meds = ... } }`.
- Added internal `SimulationState` tracking fields (`AllocatedAmmo556`, `AllocatedAmmo545`, `AllocatedMeds`, `LootedMedsIntoKits`, `CarriedInPocketSupplies`, `StartingCalibres`) to avoid double-counting persistent pocket items and field-looted `Meds` across `beginRaid`/`resolveRaid`, plus backward-compatible secondary constructors on `SimulationSnapshotDto` and `OperationSnapshotDto`.

## Review — 2026-11-15

**Verdict:** pass with follow-ups

| Criterion | Met | Proved by | Reason |
|---|---|---|---|
| AC-1 | yes | `CalibreScarcityTests.Campaign_raid_tracks_556_and_545_rounds_blocks_fire_when_dry_and_tops_up_matching_calibre_from_field_ammo`, `CalibreScarcityTests.Legacy_Slice1_constructors_default_to_TrackAmmo_false_preserving_sustained_firefights` | — |
| AC-2 | yes | `CalibreScarcityTests.Campaign_raid_tracks_556_and_545_rounds_blocks_fire_when_dry_and_tops_up_matching_calibre_from_field_ammo` | — |
| AC-3 | yes | `CalibreScarcityTests.Operation_beginRaid_and_resolveRaid_allocate_finite_ammo_and_fold_bergen_vs_retreat_loot_into_SupplyStock` | — |
| AC-4 | yes | `CalibreScarcityTests.Operation_beginRaid_and_resolveRaid_allocate_finite_ammo_and_fold_bergen_vs_retreat_loot_into_SupplyStock` | — |

**Drift:**
- `docs/sdlc/architecture.md` (line 78: `SoldierState` specifies `LoadedRounds` / `SpareMags`) — `src/StayBehind.Core/Domain.fs` (lines 107–108: single `AmmoRounds: int` per AC-1) — doc out of date.

**Findings:**
None — correctness and security checks clean across F# domain/combat/logistics/operation/interop and C#/`.tscn` presentation (`SelectedAmmoLabel` `mouse_filter = 2`).
