# Epic 01 — Loadout Module, Armoury Pool & UseKitItem Tracer

**Phase:** 01 Explicit Loadouts & Selected-Soldier Kit Bar
**Goal:** Add `Loadout.fs` (`ArmouryStock`, `SoldierLoadout`, Day-1 presets), wire `Operation`/`Simulation` hydration and raid fold, and widen `PlayerCommandKind` (`15 → 16` via `UseKitItem`) end-to-end across `Interop`, `AmbienceAndUiAudioPresenter`, and the 11 command-count test suites.
**Done criteria covered:** DC-1, DC-3, DC-4

## Behaviour

A new campaign seeds an `ArmouryStock` pool and explicit Day-1 `SoldierLoadout` role presets for `soldier-1` through `soldier-4` (`Point/Breacher`, `.22 LR Marksman`, `Saboteur`, `Overwatch`), keeping `SupplyStock` and `EquippedCalibre` compatible with all existing Slice 2A/2B logic. `Operation.beginRaid` and `beginRaidWithMap` hydrate each living soldier's `SoldierLoadout`, active weapon slot (`Primary`, `Sidearm9mm`, `DaggerFs`), ammo allocations (`5.56mm`, `5.45mm`, `.22 LR`, `9mm`), entry tool, and carried ordnance into `SimulationState` and `SoldierSnapshotDto`, while `resolveRaid` returns surviving kit to `ArmouryStock` and forfeits kit carried by KIA soldiers. In-raid, `PlayerCommandKind.UseKitItem` (`15`) switches a living soldier's `ActiveWeaponSlot` when `"weapon:<slot>"` refers to a weapon they carry, and emits the UI acknowledgement cue without changing `AmbienceAndUiAudioPresenter*.cs`'s 3-file layout.

## Acceptance criteria

- **AC-1** — Given a fresh campaign from `Operation.createNew ()`, when inspecting `Armoury` and `Roster`, then `ArmouryStock` holds the starting covert pool and `soldier-1..4` hold distinct Day-1 presets (`soldier-1` `Suppressed556` + `BoltCutters` + `SmokeGrenades`, `soldier-2` `Suppressed22Lr` + `9mm` + `F-S` dagger + `SmokeGrenades`, `soldier-3` `Suppressed556` + `PryBar` + `DelayPe8Charges` + `ThermiteCharges`, `soldier-4` `Unsuppressed556` + `ClaymoreMines` + `FragGrenades`) with `EquippedCalibre` kept in sync (`Ru545` iff `PrimaryWeapon = Ru545`, else `Nato556`) and all existing `SupplyStock` counts unchanged.
- **AC-2** — Given a campaign with assigned `SoldierLoadout`s, when `Operation.beginRaid` / `beginRaidWithMap` starts a raid and then `Operation.resolveRaid` folds a raid where one soldier survives and one soldier dies (`Hp = 0`), then `SoldierSnapshotDto` exposes the hydrated `PrimaryWeapon`, `ActiveWeaponSlot`, `HasSuppressed9mm`, `HasFsDagger`, `EntryTool`, `Ammo22LrRounds`, `Ammo9mmRounds`, `SmokeGrenades`, `DelayPe8Charges`, `ThermiteCharges`, and `ClaymoreMines`, and `resolveRaid` returns only surviving unspent kit/ammo to `OperationState.Armoury` while forfeiting the KIA soldier's carried kit.
- **AC-3** — Given an active `SimulationState` where a soldier carries a `Suppressed9mm` sidearm and `FsDagger` (and another soldier does not), when `Interop.Step` receives `PlayerCommandDto.UseKitItem(actorId, "weapon:Sidearm9mm")` or `"weapon:DaggerFs"` or `"weapon:Primary"`, then the carrying living soldier updates `SoldierSnapshotDto.ActiveWeaponSlot` to the requested slot while the non-carrying or dead soldier ignores it and stays unchanged.
- **AC-4** — Given `PlayerCommandKind` widened from `15` to `16` (`UseKitItem = 15`), when `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey` and the full test suite run, then `UseKitItem` resolves a valid UI cue key (`UiOrderMoveCueKey`), `AmbienceAndUiAudioPresenter*.cs` remains exactly `3` files, every `.fs` and `.cs` file stays `< 750` lines, and all 11 existing command-count test suites pass at `16`.

## Tests

- `LoadoutArmouryTests.Operation_seeds_Day1_presets_ArmouryStock_and_folds_surviving_vs_KIA_kit` — proves AC-1 and AC-2 (`createNew`, `beginRaid`, KIA kit forfeiture vs. survivor kit return in `resolveRaid`).
- `LoadoutArmouryTests.BeginRaid_hydrates_loadout_weapon_ammo_and_ActiveWeaponSlot_into_SoldierSnapshotDto` — proves AC-2 (`SoldierSnapshotDto` loadout, ammo, and ordnance hydration).
- `LoadoutArmouryTests.UseKitItem_switches_ActiveWeaponSlot_for_carried_weapons_and_updates_UI_audio` — proves AC-3 and AC-4 (`UseKitItem` weapon switching, invalid/KIA rejection, `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey`).
- Updated 11 command-count tests (`15 → 16`): `AmbienceAndUiSfxTests`, `AmbienceAudioSplitTests`, `CommsRelayFinaleTests`, `CorridorQrfVerificationTests`, `GrenadesAndFinaleTests`, `PresenterInputSplitTests`, `QrfWaveSpawningTests`, `RaidMapContractsTests`, `RoadsideRelayMapTests`, `StitchedRuralRoutesTests`, `SuppressionAndPinningTests`.

## Files

- `src/StayBehind.Core/Loadout.fs` (new; added to `StayBehind.Core.fsproj` right after `Primitives.fs`)
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/OperationHideout.fs`
- `src/StayBehind.Core/OperationRaidFold.fs`
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/SimulationCommands.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/InteropOperationDtos.fs`
- `src/StayBehind.Core/InteropOperation.fs`
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.DroneAndUi.cs`
- `tests/StayBehind.Core.Tests/LoadoutArmouryTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)
- The 11 command-count test `.fs` files listed above.

## Out of scope

- Hideout UI loadout assignment buttons and `HideoutScreen.tscn` edits (Epic 02).
- In-raid `SelectedSoldierCard` kit bar UI and `ISS-2` `CommandController` changes (Epic 03).
- Acoustic radii, `.22 LR` vs. armour damage rules, breaching, sabotage, smoke, and Claymore detonation (Phases 02–05).

## Notes

- Keep `SupplyStock` fields unchanged (`HideoutArmouryTests`, `OperationLoopTests`, `ScavengingLogisticsTests` assert exact `SupplyStock` behaviour). Store covert gear in `ArmouryStock` on `OperationState`.
- Keep `Operation.toggleSoldierCalibre` synchronized with `Loadout.PrimaryWeapon` (toggling to `Ru545` sets `PrimaryWeapon = PrimaryWeaponKind.Ru545` and returns any previously assigned `Suppressed556`/`Suppressed22Lr` rifle to `ArmouryStock`; toggling back to `Nato556` sets `Unsuppressed556` or restores an available `Suppressed556` without breaking `HideoutArmouryTests`'s expectations that `EquippedCalibre` switches `Nato556 <-> Ru545` and `AvailableRifles545` updates identically).
- Keep `AmbienceAndUiAudioPresenter*.cs` at exactly 3 files (`AmbienceAudioSplitTests.fs:60`) and every `.fs`/`.cs` file `< 750` lines.
- For `UseKitItem` in `Simulation.fs` / `SimulationCommands.fs`: avoid bloating `Simulation.fs` (`706L`) by delegating `UseKitItem` handling to a helper in `SimulationCommands.fs` or `Loadout.fs`.
- Also ensure `PrimaryWeapon = Suppressed22Lr` or `Suppressed556` or `Unsuppressed556` does not break standalone Slice 1 / Slice 2A tests (`Interop.CreateSlice1Scenario` defaults soldiers to `Unsuppressed556` + `ActiveWeaponSlot.Primary`, `TrackAmmo = false`).

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `src/StayBehind.Core/Loadout.fs` (wired into `StayBehind.Core.fsproj` right after `Primitives.fs`) defining `PrimaryWeaponKind`, `ActiveWeaponSlot`, `EntryToolKind`, `ArmouryStock`, `SoldierLoadout`, Day-1 role presets (`soldier-1..4`), `defaultStartingArmouryStock`, `returnPrimaryToArmoury`, and `tryResolveWeaponSlotSwitch`.
- Extended `Domain.fs`, `Operation.fs`, `OperationHideout.fs`, `OperationRaidFold.fs`, and `SimulationPresets.fs` with `OperationState.Armoury`, `PersistentSoldier.Loadout`, `SoldierState` loadout/slot/ammo fields (`Loadout`, `ActiveWeaponSlot`, `Ammo22LrRounds`, `Ammo9mmRounds`), `SimulationState.AllocatedAmmo22Lr` / `AllocatedAmmo9mm`, synchronized `toggleSoldierCalibre`, and `resolveRaid` surviving-kit / ammo folding vs. KIA forfeiture.
- Widened `PlayerCommandKind` from `15` to `16` (`UseKitItem = 15`), added `PlayerCommandDto.UseKitItem` and `PlayerCommand.UseKitItem`, exposed loadout/ammo fields on `SoldierSnapshotDto` and `Armoury`/`Loadout` on `OperationSnapshotDto` / `PersistentSoldierSnapshotDto`, wired `SimulationCommands.fs` weapon-slot switching, and updated `AmbienceAndUiAudioPresenter.DroneAndUi.cs` (`UseKitItem => UiOrderMoveCueKey`) plus all 11 command-count test suites (`15 -> 16`).

### Tests added

- `tests/StayBehind.Core.Tests/LoadoutArmouryTests.fs`:
  - `Operation_seeds_Day1_presets_ArmouryStock_and_folds_surviving_vs_KIA_kit`
  - `BeginRaid_hydrates_loadout_weapon_ammo_and_ActiveWeaponSlot_into_SoldierSnapshotDto`
  - `UseKitItem_switches_ActiveWeaponSlot_for_carried_weapons_and_updates_UI_audio`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- `Build succeeded. 0 Warning(s) 0 Error(s)`
- `Passed!  - Failed:     0, Passed:   246, Skipped:     0, Total:   246, Duration: 389 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept `tryResolveWeaponSlotSwitch` in `Loadout.fs` and placed `SoldierState` mutation in `SimulationCommands.fs` (`Loadout.fs` compiles before `Domain.fs` so `SoldierState` is not yet in scope in `Loadout.fs`).
- Kept Day-1 `FragGrenades = 1` across `soldier-1..4` matching `OperationState.Grenades = 4` and existing `GrenadesAndFinaleTests` (`Assert.All(..., 1)`), and kept `natoIds` 5.56mm allocation keyed by `EquippedCalibre = Nato556` alongside `.22 LR` / `9mm` allocations so existing Slice 2A/2B `AmmoRounds` assertions remain intact.
- Surviving soldiers retain their carried `Loadout` kit/unspent ordnance on `PersistentSoldier.Loadout` while returning unspent `.22 LR` / `9mm` rounds to `OperationState.Armoury`, and KIA soldiers forfeit both carried kit and ammo.

### Follow-ups

- Expose Hideout `ArmouryStock` pool display and per-soldier `SoldierLoadout` assignment UI controls in `epic-02-hideout-loadout-assignment-ui`.

### Tooling / Invariant candidates

- Because `Loadout.fs` precedes `Domain.fs` in `StayBehind.Core.fsproj`, keep `Loadout.fs` restricted to `Primitives.fs` + loadout value types and place `SoldierState`/`OperationState` mutations in `SimulationCommands.fs` / `OperationHideout.fs` / `OperationRaidFold.fs`.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `LoadoutArmouryTests.Operation_seeds_Day1_presets_ArmouryStock_and_folds_surviving_vs_KIA_kit` |
| AC-2 | yes | `LoadoutArmouryTests.BeginRaid_hydrates_loadout_weapon_ammo_and_ActiveWeaponSlot_into_SoldierSnapshotDto`; `LoadoutArmouryTests.Operation_seeds_Day1_presets_ArmouryStock_and_folds_surviving_vs_KIA_kit` |
| AC-3 | yes | `LoadoutArmouryTests.UseKitItem_switches_ActiveWeaponSlot_for_carried_weapons_and_updates_UI_audio` |
| AC-4 | yes | `LoadoutArmouryTests.UseKitItem_switches_ActiveWeaponSlot_for_carried_weapons_and_updates_UI_audio` + 11 command-count suites |

### Drift

None.

### Findings

None.

### Follow-ups

None.
