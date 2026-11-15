# Epic 04 — Hideout Armoury Calibre Swap and Stockpile UI

**Phase:** 02 Scavenging, Bergens, and Calibre Scarcity
**Goal:** Upgrade `HideoutScreen` and `OperationSession` with persistent `SupplyStock` displays and per-soldier `5.56mm` ↔ captured `5.45mm` rifle swap controls.
**Done criteria covered:** DC-6, DC-7

## Behaviour

After this epic, returning from a raid to `HideoutScreen` shows the squad's persistent `SupplyStock` (`RATIONS`, `FUEL`, `MEDS`, `BATTERIES`, `5.56MM`, `5.45MM`, and captured `5.45 RIFLES` free/total) alongside each squadmate's equipped rifle calibre (`5.56MM` or `5.45MM`). As starting British `5.56mm` ammunition dwindles, the player can click a living soldier's rifle button on `HideoutScreen` to swap them onto a captured Russian `5.45mm` rifle (whenever an unassigned `5.45mm` rifle is in stock) or swap back to their standard-issue `5.56mm` rifle, and launching the next raid equips each soldier with their chosen calibre and matching ammunition from the hideout stockpile.

## Acceptance criteria

- **AC-1** — Given `Operation.fs` and `Interop.fs`, `Operation.toggleSoldierCalibre actorId opState` (exposed via `Interop.ToggleSoldierCalibre`) switches a living (`IsDead = false`) soldier from `Nato556` to `Ru545` when `unassignedRifles545 > 0` (`Supplies.Rifles545` minus living soldiers already on `Ru545`), switches a `Ru545` soldier back to `Nato556` unconditionally, and leaves `OperationState` unchanged when no spare `5.45mm` rifle is available or when the soldier is `KIA` (`IsDead = true`).
- **AC-2** — Given `OperationSnapshotDto`, `PersistentSoldierSnapshotDto`, and `OperationSession.cs`, snapshots expose `Rations`, `Fuel`, `Meds`, `DroneBatteries`, `Ammo556`, `Ammo545`, `Rifles545`, `AvailableRifles545`, and per-soldier `EquippedCalibre` (preserving existing constructor overloads / properties used by Phase 01 tests), and `OperationSession.ToggleSoldierCalibre(int actorId)` updates the active operation state in place.
- **AC-3** — Given `HideoutScreen.tscn` and `HideoutScreenController.cs`, the hideout UI renders the `SupplyStock` summary (`RATIONS`, `FUEL`, `MEDS`, `BATTERIES`, `5.56MM`, `5.45MM`, `5.45 RIFLES`) and a per-soldier calibre button (`5.56MM` / `5.45MM`) for each roster slot—enabled when the living soldier can swap (`EquippedCalibre == Ru545 || AvailableRifles545 > 0`) and disabled when `KIA` or when `AvailableRifles545 == 0` on `5.56MM`.
- **AC-4** — Given a two-raid campaign flow through `OperationSession`, scavenging a `Rifle545` + `Ammo545` + yard supplies in Raid 1, extracting at cached bergens, swapping a living soldier onto `Ru545` on `HideoutScreen`, and launching Raid 2 spawns that soldier with `EquippedCalibre = Ru545` and `Ammo545` rounds while `Nato556` teammates draw from remaining `Ammo556`.

## Tests

- `HideoutArmouryTests.ToggleSoldierCalibre_enforces_available_Rifles545_pool_and_ignores_dead_soldiers` — proves `AC-1`.
- `HideoutArmouryTests.HideoutScreen_renders_SupplyStock_and_toggles_living_soldiers_between_556_and_captured_545_rifles_into_next_raid` — proves `AC-2` and `AC-3`.
- `HideoutArmouryTests.Multi_raid_scavenge_retreat_and_545_swap_roundtrip_end_to_end` — proves `AC-4` and backs manual verification of `DC-7`.

## Files

- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/HideoutArmouryTests.fs`

## Out of scope

Hideout stove cooking, kit drying, drone battery charging, multi-day medical rest, radio forecasts, voluntary relocation, and `100%`-compromise bug-outs (`Phase 04`).

## Notes

- Preserve `HideoutScreenController.FormatRosterLine` / existing Phase 01 node names (`DayLabel`, `FirstAidLabel`, `TargetSiteLabel`, `SoldierRow1`..`SoldierRow4`, `RestColdButton`, `LaunchRaidButton`, `NewOperationButton`) so `HideoutScreenTests` continues passing without regressions.
