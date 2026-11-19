# Phase 04 — Garrison Reserve Attrition, Sabotage Multipliers & OB Destruction

**Goal:** Wire the shared `28`-troop `GarrisonReserve`, Comms (`+35s` delay) / Fuel (`8 → 4`, slower) / Garrison HQ (`-10` reserve) sabotage modifiers, `0`-troop sector victory, overnight vs. hot-extraction `100%` OB bunker blow-up, and `HideoutScreen` parish intel and lethal compromise warnings.

## Scope

- **Pure F# (`src/StayBehind.Core/`):** Split `OperationHideout.fs` (`572L` → `< 420L` + `OperationHideoutLoadout.fs`) and add `ParishGarrison.fs`; draw deployed parish sentries and QRF waves from one shared `28`-troop `GarrisonReserve` (returning living map enemies on fold, permanently deducting casualties); apply Comms (`+35s` QRF muster delay), Fuel/Vehicle (`8 → 4` QRF wave size + `0.7f` march speed), and Garrison HQ (`-10` one-time reserve collapse in-raid or via off-map PE8) sabotage modifiers; award `OperationVictory` when remaining parish troops hit `0` with a living survivor; and resolve `100%` parish `HideoutCompromise` as OB destruction (`IsObDestroyed = true`, stockpile/armoury wiped, overnight all-KIA vs. hot-extraction surviving `Roster` + carried `SoldierLoadout` preserved).
- **Interop & C# Hideout/HUD (`src/StayBehind.Core/Interop*.fs`, `src/StayBehind/Scripts/Presentation/`):** Project `ParishStatusSnapshotDto` on `OperationSnapshotDto` and `RemainingGarrisonReserve` on `SimulationSnapshotDto` (preserving older constructor overloads); add `HideoutScreenController.Parish.cs` and update `TacticalHud` to format parish `GarrisonReserve` / Comms-Fuel-HQ sabotage tags, disable parish `RelocateHideout`, warn `OB DESTROYED — ALL KIA!` when planned tasks project `>= 100%` compromise, prompt extraction when `0` parish troops remain in-raid, and surface `SECTOR LIBERATED` vs. `OB DESTROYED` banners.
- **Godot UI/Scene End-to-End Verification (`HideoutScreen.tscn`, `TacticalHud.tscn`, `RaidHost.tscn`):** Wire any label/banner updates on `HideoutScreen` and `TacticalHud` (`mouse_filter = 2` preserved, zero `BoxMesh`) and verify the full Slice 2D campaign loop headlessly in Godot `4.7.2`.

## Done criteria

1. **DC-1:** Parish operations (`Operation.createNewParishWithSeed`) draw both daily deployed sentries (`min spawnCount GarrisonReserve`) and spawned QRF waves (`min desiredCount (min capacity RemainingGarrisonReserve)`) from one shared `28`-troop `GarrisonReserve` with zero replenishment; on raid fold, killed sentries and QRF troopers stay permanently deducted while living map enemies return to `GarrisonReserve`, and `QrfWave.spawnWave` spawns `0` troopers once `RemainingGarrisonReserve = 0`.
2. **DC-2:** Wrecking or rigging parish Comms (`relay-mast-pe8`, `relay-rack-thermite`, or `relay-comms`) sets `IsRelaySabotaged = true` and adds `+35.0f`s to parish QRF muster duration (`25s → 60s` before generator scaling); wrecking Fuel/Vehicles (`garrison-fuel-depot` or `farm-vehicle`) sets `IsFuelSabotaged = true`, halves parish QRF wave size (`8 → 4`), and multiplies QRF pursuer march speed by `0.7f`; wrecking Garrison HQ (`garrison-hq-dump`, in-raid or via off-map `DelayArmed` PE8 on extraction) sets `IsGarrisonHqSabotaged = true` and applies a one-time `-10` deduction to remaining garrison strength (`>= 0`).
3. **DC-3:** Resolving a parish extraction with at least one living survivor when total remaining parish enemies (`RemainingGarrisonReserve` + living map enemies after any off-map Garrison HQ `-10` collapse) equals `0` sets `OperationState.Outcome = OperationOutcome.OperationVictory`, whereas `> 0` remaining enemies keeps `OperationActive` (until `Day > 14`).
4. **DC-4:** `OperationHideout.fs` splits below `450` lines, and reaching `HideoutCompromise >= 100` on a parish operation sets `IsObDestroyed = true`, wipes `Supplies`, `Armoury`, and `Grenades` to zero, and sets `Outcome = OperationOutcome.OperationDefeat`: overnight `stepHideoutDay` marks all squadmates KIA, whereas post-raid `resolveRaid` keeps surviving extracted/retreated squadmates alive in `Roster` with their carried `SoldierLoadout` and `PocketItem`—while legacy `Parish = None` operations retain midnight bug-out (`Outcome = OperationActive`).
5. **DC-5:** `Interop` exposes `ParishStatusSnapshotDto` and `RemainingGarrisonReserve` (preserving all existing `[<Struct>]` constructor overloads), `HideoutScreenController` (`HideoutScreenController.Parish.cs`) displays parish `GarrisonReserve` and Comms/Fuel/HQ sabotage tags (replacing `DEMO PARTS / RELAY CODES`), disables `CanRelocate` in parish mode, warns `OB DESTROYED — ALL KIA!` when `ProjectedCompromise >= 100`, and renders distinct `SECTOR LIBERATED`, `OB DESTROYED — ALL HANDS LOST`, and `SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)` banners alongside an in-raid `TacticalHud` `"GARRISON ELIMINATED — EXTRACT AT HATCH"` prompt.
6. **DC-6:** Headless Godot `4.7.2` verification across `HideoutScreen.tscn` and `RaidHost.tscn` proves the multi-day parish arc—from `DAY 1 / 14` (`28` reserve) through Comms/Fuel/HQ sabotage and attrition to `0`-troop `SECTOR LIBERATED` victory, plus overnight-KIA and hot-extraction squad-escaped `100%` OB destruction banners—with all touched `.fs` and `.cs` files strictly below `600` lines.

## Not in this phase

- Godot `EditorPlugin` visual map-authoring UI (`ISS-7`).
- Walkable interiors for procedural BUA filler houses.
- Slice 5 day/night cycles, daylight street exposure, NVGs, and thermal optics.
- Slice 3–4 multi-district 1:50,000 OS travel UI, cell seeding, and grey-man civilian crowds/recruitment.

## Epics

Epics run sequentially (`01 → 02 → 03`); Epic 02 bridges Epic 01's `ParishGarrison` and OB-destruction state to `HideoutScreenController` and `TacticalHud`, and Epic 03 verifies the complete UI + 3D parish finale headlessly in Godot.

1. `epic-01-garrison-attrition-core.md` — Split `OperationHideout.fs`, add `ParishGarrison.fs` (`28`-troop shared `GarrisonReserve`, Comms/Fuel/HQ sabotage modifiers, `0`-troop sector victory), and implement overnight vs. hot-extraction `100%` OB destruction (`DC-1`, `DC-2`, `DC-3`, `DC-4`).
2. `epic-02-parish-hideout-hud.md` — Project `ParishStatusSnapshotDto` and `RemainingGarrisonReserve` via `Interop`, add `HideoutScreenController.Parish.cs` intel/compromise/banner formatting, and surface in-raid `0`-troop clear prompts on `TacticalHud` (`DC-4`, `DC-5`).
3. `epic-03-parish-finale-e2e.md` — Bind parish Hideout/HUD status and outcome banners in Godot scenes and run batched headless end-to-end Slice 2D campaign verification across `HideoutScreen.tscn` and `RaidHost.tscn` (`DC-5`, `DC-6`).

## Risks

- **Double-counting sentries or HQ `-10` collapse across multi-day folds:** If `garrison-hq-dump` is destroyed on Day 4, Day 5 must not deduct `-10` a second time when re-hydrating `DestroyedBlast` in `FixtureStates`. Epic 01 gates the `-10` deduction strictly on the `not wasPreviouslyHqSabotaged -> isNowHqSabotaged` transition and tracks `RemainingGarrisonReserve` separately from deployed `SimulationState.Patrol` so unkilled sentries + `RemainingGarrisonReserve` sum cleanly back to `28 - totalKilled - (if hqCollapsed then 10 else 0)`.
- **Legacy `HideoutRelocationBugOutTests` and `CommsRelayFinaleTests` compatibility:** Existing suites assert `MIDNIGHT BUG-OUT — STORES LOST`, `CanRelocate = true`, `DEMO PARTS / RELAY CODES`, and instant victory on `RoadsideRelay` when `IsParishOperation = false`. Epic 01 and Epic 02 gate all OB-destruction, `CanRelocate = false`, and parish status formatting strictly on `Parish.IsSome` / `snapshot.IsParishOperation`.
