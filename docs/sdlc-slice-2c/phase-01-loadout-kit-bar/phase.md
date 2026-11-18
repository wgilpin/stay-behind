# Phase 01 — Explicit Loadouts & Selected-Soldier Kit Bar

**Goal:** Wire `ArmouryStock` and explicit per-soldier `SoldierLoadout` (with 4 Day-1 role presets) from `HideoutScreen` through `UseKitItem` (`PlayerCommandKind` `15 → 16`) to an interactive kit strip on `SelectedSoldierCard` for weapon switching, while fixing `ISS-2`.

## Scope

- Pure F# `Loadout.fs` (`PrimaryWeaponKind`, `ActiveWeaponSlot`, `EntryToolKind`, `ArmouryStock`, `SoldierLoadout`, Day-1 presets, pool-checked assignment), plus `Domain.fs`, `Operation.fs`, `OperationHideout.fs`, `OperationRaidFold.fs`, `SimulationCommands.fs`, `SimulationSoldiers.fs`, and `Simulation.fs` wiring.
- `InteropOperationDtos.fs`, `InteropOperation.fs`, `InteropSimulationDtos.fs`, `InteropSnapshotMapping.fs`, and `Interop.fs` widening `PlayerCommandKind` (`15 → 16`, adding `UseKitItem = 15`), updating `AmbienceAndUiAudioPresenter.DroneAndUi.cs` and all 11 command-count test suites.
- `OperationSession.cs`, `HideoutScreenController.Loadouts.cs`, `HideoutScreenViewModel.cs`, and `HideoutScreen.tscn` per-soldier loadout controls and armoury pool display.
- `TacticalHud.tscn`, `TacticalHud.KitBar.cs`, `CommandController.KitActions.cs`, and `CommandController.cs` (`ISS-2` `G`-key fix) for in-raid kit inspection and weapon switching.

## Done criteria

- **DC-1** — `Operation.createNew` seeds `ArmouryStock` and four Day-1 role-preset `SoldierLoadout` records (`soldier-1` Point/Breacher, `soldier-2` `.22 LR` Marksman, `soldier-3` Saboteur, `soldier-4` Overwatch), preserves `SupplyStock` and `EquippedCalibre` compatibility, carries active loadouts and ammo pools into `beginRaid` / `beginRaidWithMap`, and folds surviving kit back via `resolveRaid` while forfeiting kit carried by KIA soldiers.
- **DC-2** — `HideoutScreen` displays `ArmouryStock` pool counts in `StockpileSummaryLabel` and lets the player assign each living operator's primary weapon (`Unsuppressed556`, `Suppressed556`, `Suppressed22Lr`, `Ru545`), `9mm` sidearm, F-S dagger, entry tool (`None`, `BoltCutters`, `PryBar`), and carried ordnance (`SmokeGrenades`, `DelayPe8Charges`, `ThermiteCharges`, `ClaymoreMines`, `FragGrenades`) within finite pool limits while blocking edits for KIA operators.
- **DC-3** — `PlayerCommandKind` has `16` cases (`UseKitItem = 15`), `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey` resolves a UI cue for `UseKitItem` while keeping `AmbienceAndUiAudioPresenter*.cs` at `3` files, all 11 command-count test suites pass at `16`, and `Simulation.step` processes `UseKitItem(actorId, "weapon:<slot>")` to switch a living soldier's `ActiveWeaponSlot` (`Primary`, `Sidearm9mm`, `DaggerFs`) when carried and ignores unowned/invalid requests.
- **DC-4** — Hydrated raids expose each soldier's `SoldierLoadout`, `ActiveWeaponSlot`, and weapon-specific ammo counts through `SoldierSnapshotDto` (including `.22 LR` and `9mm` allocations alongside `5.56mm` / `5.45mm`), and switching `ActiveWeaponSlot` updates `SoldierSnapshotDto` deterministically.
- **DC-5** — Selecting a living squadmate in-raid populates `SelectedSoldierCard`'s interactive kit strip (`TacticalHud.tscn` + `TacticalHud.KitBar.cs`, with `mouse_filter = 0` and `focus_mode = 0` on kit buttons and `mouse_filter = 2` on non-button controls) showing carried weapons, entry tool, and ordnance, and clicking a weapon button dispatches `UseKitItem(actorId, "weapon:<slot>")` through `CommandController.KitActions.cs` to `SimulationHost`.
- **DC-6** — Pressing `G` while a `HoverLocked` (or `Piloted`) drone is airborne grounds the drone even when the selected soldier holds frag grenades (`ISS-2` resolved), while grenade targeting still toggles on `G` when no airborne drone takes priority (and `docs/sdlc/issues.md` marks `ISS-2` `fixed`).

## Not in this phase

- Three-tier gunshot acoustics (`LoudUnsuppressed` vs. `SuppressedSupersonic` vs. `SubsonicSilent` / `MeleeSilent`), body armour (`IsArmoured`), and corpse-discovery / missed-check-in windows (Phase 02).
- Splitting `SimulationPatrol.fs`, `SimulationSoldiers.fs`, and `Simulation.fs` beyond minimal Phase 01 hooks (scheduled for Phase 02).
- Quiet entry breaches (`BoltCutters` / `PryBar` fixture interactions and runtime navmesh re-bake) and POI chunk upgrades (Phase 03).
- Delay-fuzed PE8 timers and silent thermite sabotage (Phase 04).
- Visual smoke grenades and emplaced Claymore mines (Phase 05).

## Epics

- `epic-01-loadout-armoury-and-use-kit-item.md` — Add `Loadout.fs` (`ArmouryStock`, `SoldierLoadout`, Day-1 presets), wire `Operation`/`Simulation` hydration & fold, widen `PlayerCommandKind` (`15 → 16` via `UseKitItem`) + `AmbienceAndUiAudioPresenter` + 11 test suites.
- `epic-02-hideout-loadout-assignment-ui.md` — Expose Hideout armoury & per-soldier loadout assignment controls in `OperationSession`, `HideoutScreenController.Loadouts.cs`, and `HideoutScreen.tscn`.
- `epic-03-tactical-kit-bar-and-iss2-fix.md` — Add `SelectedSoldierCard` kit strip (`TacticalHud.KitBar.cs` + `TacticalHud.tscn`), `CommandController.KitActions.cs`, and fix `ISS-2` `G`-key drone-grounding priority.

## Risks

- **File-size ceiling (`< 750` lines):** `SimulationSoldiers.fs` (`702L`), `Simulation.fs` (`706L`), `CommandController.cs` (`686L`), `TacticalHud.cs` (`588L`), and `InteropSnapshotMapping.fs` (`635L`) are close to `750` lines. Mitigated by placing new logic in `Loadout.fs`, `HideoutScreenController.Loadouts.cs`, `TacticalHud.KitBar.cs`, and `CommandController.KitActions.cs`, and keeping `Domain.fs` / `SimulationCommands.fs` / `Simulation.fs` edits minimal.
- **Existing Slice 2A/2B UI & audio tests:** `HideoutArmouryTests`, `AmbienceAudioSplitTests` (`3` files), and `ShadersAtmosphereTests` (`mouse_filter` / `focus_mode`) assert exact UI strings, file counts, and node properties. Mitigated by preserving `CalibreButton0..3` and existing `StockpileSummaryText` tokens while keeping `AmbienceAndUiAudioPresenter*.cs` at 3 files.
