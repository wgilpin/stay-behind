# Epic 02 — Hideout Loadout Assignment UI & Armoury Pool

**Phase:** 01 Explicit Loadouts & Selected-Soldier Kit Bar
**Goal:** Wire per-soldier `SoldierLoadout` assignment operations from `OperationHideout.fs` / `Interop` through `OperationSession` into `HideoutScreenController.Loadouts.cs` and `HideoutScreen.tscn`, displaying `ArmouryStock` pool counts and editing each living operator's kit.
**Done criteria covered:** DC-2

## Behaviour

On `HideoutScreen`, the Stockpile panel displays the squad's remaining covert `ArmouryStock` pool (suppressed `5.56mm`, `.22 LR` rifles & ammo, `9mm` pistols & ammo, F-S daggers, bolt cutters, pry bars, PE8 delay charges, thermite, smoke grenades, and Claymores) alongside existing survival/calibre lines. Each living roster slot (`RosterSlot0..3`) exposes compact kit-assignment controls (`Primary`, `Sidearm`, `Dagger`, `Tool`, and ordnance cycling/toggling) managed by `HideoutScreenController.Loadouts.cs` so the player can reassign weapons, entry tools, and ordnance across living operators before clicking `LAUNCH RAID`. Assignments respect `ArmouryStock` availability (returning the displaced item to the pool before checking out the replacement), disable controls for KIA operators and depleted pool items, and stay consistent with the existing `CalibreButton0..3` `5.56MM` / `5.45MM` toggle.

## Acceptance criteria

- **AC-1** — Given an active `OperationState` with `ArmouryStock` items and living vs. dead operators, when assigning `PrimaryWeapon` (`Unsuppressed556`, `Suppressed556`, `Suppressed22Lr`, `Ru545`), `HasSuppressed9mm`, `HasFsDagger`, `EntryTool` (`None`, `BoltCutters`, `PryBar`), or ordnance counts via `OperationSessionCoordinator` / `Interop`, then available pool items decrement/increment atomically on `OperationState.Armoury`, depleted items cannot be equipped onto a second operator, and KIA operators ignore loadout edits.
- **AC-2** — Given `OperationSnapshotDto` passed into `HideoutScreenController.BuildViewModel` (and `HideoutScreenController.Loadouts.cs`), when inspecting `StockpileSummaryText` and per-slot loadout view-model state, then `StockpileSummaryText` preserves all existing `SupplyStock` tokens (`RATIONS`, `FUEL`, `MEDS`, `BATTERIES`, `5.56MM`, `5.45MM`, `5.45 RIFLES`) while reporting `ArmouryStock` counts, and each roster slot reports formatted loadout labels/button states (disabled when KIA or when no spare pool item exists).
- **AC-3** — Given `HideoutScreen.tscn` loaded and driven via `HideoutScreenController`, when clicking a living soldier's loadout controls (primary weapon, sidearm, dagger, entry tool, or ordnance step), then `OperationSessionCoordinator` updates `OperationState.Roster[actorId].Loadout`, `QueueRaid()` hydrates those exact choices into the launched `SimulationState`, and `HideoutScreen.tscn` maintains valid `mouse_filter` (`0` on buttons, `2` on containers/labels) and dark-mode styling.

## Tests

- `LoadoutArmouryTests.OperationSession_assigns_and_cycles_per_soldier_loadouts_within_ArmouryStock_pool` — proves AC-1 (`OperationSessionCoordinator` loadout assignment, pool exhaustion guard, return-on-swap, KIA guard).
- `LoadoutArmouryTests.HideoutViewModel_displays_ArmouryStock_and_per_slot_loadout_controls_into_QueueRaid` — proves AC-2 and AC-3 (`BuildViewModel` armoury summary + slot loadout state, `HideoutScreen.tscn` node/mouse_filter checks, `QueueRaid()` hydration).
- Existing `HideoutScreenTests`, `HideoutArmouryTests`, `HideoutMedicalRadioTests`, `HideoutStoveChargerTests`, `HideoutRelocationBugOutTests`, and `PresenterInputSplitTests` continue to pass unchanged.

## Files

- `src/StayBehind.Core/OperationHideout.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/InteropOperationDtos.fs`
- `src/StayBehind.Core/InteropOperation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenViewModel.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Bindings.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Loadouts.cs` (new)
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `tests/StayBehind.Core.Tests/LoadoutArmouryTests.fs`

## Out of scope

- In-raid `SelectedSoldierCard` kit strip UI (Epic 03).
- Grenade / drone `G`-key fix `ISS-2` (Epic 03).
- Spatial grid inventory or weapon attachments/modding.

## Notes

- Remember `AGENTS.md`: do NOT overload public C# methods tested via `Type.GetMethod(name, flags)` without parameter types (avoid `AmbiguousMatchException`), and check `HideoutArmouryTests` for existing `ToggleSoldierCalibre` and `BuildViewModel` contracts.
- Keep `HideoutScreenController.cs`, `.Bindings.cs`, `.Formatting.cs`, and `.Loadouts.cs` each well below `750` lines.
- Preserve existing `HideoutScreen.tscn` node names (`RosterSlot0..3`, `RosterRow0..3`, `ReadinessLabel0..3`, `CalibreButton0..3`, `TreatSoldierButton0..3`, `StockpileSummaryLabel`, etc.) and ensure every non-button Control added to `HideoutScreen.tscn` sets `mouse_filter = 2` and every Button sets `mouse_filter = 0`.
