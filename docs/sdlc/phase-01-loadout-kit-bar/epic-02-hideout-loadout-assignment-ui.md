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

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `LoadoutOrdnanceKind` plus pure `ArmouryStock` checkout/return and covert-ordnance pool helpers to `src/StayBehind.Core/Loadout.fs`.
- Implemented atomic pool-guarded loadout assignment and cycling in `src/StayBehind.Core/OperationHideout.fs`, `Operation.fs`, `InteropOperation.fs`, and `Interop.fs` (`AssignSoldierPrimaryWeapon`, `CycleSoldierPrimaryWeapon`, `AssignSoldierSidearm`, `ToggleSoldierSidearm`, `AssignSoldierDagger`, `ToggleSoldierDagger`, `AssignSoldierEntryTool`, `CycleSoldierEntryTool`, `AdjustSoldierOrdnance`, `CycleSoldierOrdnance`, `AvailableFragGrenades`), keeping `EquippedCalibre` synced with `PrimaryWeapon` and blocking edits on KIA soldiers or non-active operations.
- Exposed non-overloaded actor-ID and slot-index loadout assignment/cycling methods on `OperationSessionCoordinator` and `OperationSession` in `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`.
- Extended `HideoutViewModel` (`HideoutScreenViewModel.cs`), `HideoutScreenController.Formatting.cs`, `HideoutScreenController.Bindings.cs`, and new partial `src/StayBehind/Scripts/Presentation/HideoutScreenController.Loadouts.cs` to format `ArmouryStock` inside `StockpileSummaryText`/`ArmourySummaryText`, bind `PrimaryWeaponButton0..3`, `SidearmButton0..3`, `DaggerButton0..3`, `EntryToolButton0..3`, and `OrdnanceButton0..3`, and disable buttons for KIA soldiers or exhausted pools.
- Updated `src/StayBehind/Scenes/Ui/HideoutScreen.tscn` with compact per-slot loadout buttons (`mouse_filter = 0`), widened `HideoutPanel` (`1060px`), and tightened vertical panel margins/separation so the full screen stays within `1280x720` (`1060x692` verified in headless Godot).

### Tests added

- `tests/StayBehind.Core.Tests/LoadoutArmouryTests.fs`:
  - `OperationSession_assigns_and_cycles_per_soldier_loadouts_within_ArmouryStock_pool`
  - `HideoutViewModel_displays_ArmouryStock_and_per_slot_loadout_controls_into_QueueRaid`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- `Build succeeded. 0 Warning(s) 0 Error(s)`
- `Passed!  - Failed:     0, Passed:   248, Skipped:     0, Total:   248, Duration: 324 ms - StayBehind.Core.Tests.dll (net10.0)`
- Headless Godot check (`HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script .../verify_hideout_loadouts.gd`): `HIDEOUT_LOADOUT_UI_OK min_size=(1060.0, 692.0) stockpile_lines=4`

### Deviations from the plan

- Kept `InteropOperationDtos.fs` unchanged because `OperationSnapshotDto.Armoury` and `PersistentSoldierSnapshotDto.Loadout` were already exposed in Epic 01.
- Placed all new Hideout UI loadout button controls inline inside `RosterSlot0..3` and exposed `CycleRoster*` / `ToggleRoster*` slot actions alongside `AdjustSoldierOrdnance` on `OperationSessionCoordinator`/`OperationSession` rather than adding separate per-ordnance +/- buttons to the 720p row.

### Follow-ups

- Wire in-raid `SelectedSoldierCard` kit strip UI and resolve `ISS-2` (`G` key priority) in `epic-03-tactical-kit-bar-and-iss2-fix`.

### Tooling / Invariant candidates

- In headless GDScript `SceneTree` verification scripts (`--script`), instantiate and attach UI scenes in `_initialize()` and defer assertions via `call_deferred` rather than asserting in `_init()`, because C# `_Ready()` executes after the node enters the live `SceneTree`.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `LoadoutArmouryTests.OperationSession_assigns_and_cycles_per_soldier_loadouts_within_ArmouryStock_pool` |
| AC-2 | yes | `LoadoutArmouryTests.HideoutViewModel_displays_ArmouryStock_and_per_slot_loadout_controls_into_QueueRaid` |
| AC-3 | yes | `LoadoutArmouryTests.HideoutViewModel_displays_ArmouryStock_and_per_slot_loadout_controls_into_QueueRaid` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
