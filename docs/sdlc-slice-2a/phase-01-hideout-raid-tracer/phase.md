# Phase 01 — Campaign Loop and Open Extraction Tracer

**Goal:** Prove the `OperationState` ↔ `OperationSession` ↔ `HideoutScreen` ↔ `FarmsteadSlice1` seam end-to-end with always-open bergen extraction and persistent day/HP/permadeath carryover.

## Scope

Adds always-open bergen extraction (`AllowOpenExtraction`) across `Domain.fs`, `Simulation.fs`, `Interop.fs`, `SimulationHost.cs`, `CommandController.cs`, and `TacticalHud.cs`; introduces the pure F# 7-day campaign module (`Operation.fs`) and C#-facing `Interop` DTOs; stands up the Godot `[autoload]` coordinator (`OperationSession.cs`) and 2D `HideoutScreen.tscn` (`HideoutScreenController.cs`) as `run/main_scene`; and wires raid launch, post-raid `RETURN TO HIDEOUT` banner transitions, persistent soldier HP/`25%` revived-cap/`KIA` roster carryover, and standalone `FarmsteadSlice1.tscn` fallback.

## Done criteria

1. **DC-1** — Stepping a raid created with `AllowOpenExtraction = true` accepts `OrderExtract` and `OrderExtractSquad` (`E` or right-clicking the cached bergen stash) and resolves extraction as soon as bergens are cached (`BergenCache = CachedAt _`) even while `IsPatrolRouted = false`, while Slice 1 scenarios (`AllowOpenExtraction = false`) continue to reject extraction until `IsPatrolRouted = true`. *(Epic 01)*
2. **DC-2** — Initializing a new `OperationState` (`Day = 1`, `MaxDays = 7`) and calling `Operation.beginRaid` creates a `FarmsteadSlice1` `SimulationState` (`AllowOpenExtraction = true`) spawning only living squadmates (`IsDead = false`) with each soldier's persistent `Hp`, `RevivedCap`, and `Readiness` plus shared `FirstAidKits` and forecasted `Weather`. *(Epic 02)*
3. **DC-3** — Resolving a finished raid via `Operation.resolveRaid` advances `Day` by `1`, preserves surviving extracted soldiers' end-of-raid `Hp`, `RevivedCap` (`25` after battlefield revival), `Readiness`, and remaining `FirstAidKits`, marks unrevived `0`-HP `lost` soldiers as `IsDead = true` (omitting them from later raids), and sets `OperationDefeat` on a full squad wipe or when `Day > MaxDays`. *(Epic 02)*
4. **DC-4** — `project.godot` registers `OperationSession` as an `[autoload]` singleton and sets `run/main_scene="res://Scenes/Ui/HideoutScreen.tscn"`, rendering `DAY 1 / 7`, the four-soldier roster (`HP/Cap` or `KIA`), `FIRST AID` count, target site (`Farmstead`), `REST DAY (COLD & DARK)`, and `LAUNCH RAID`. *(Epic 02)*
5. **DC-5** — Invoking `REST DAY (COLD & DARK)` on `HideoutScreen` advances `Day` (`DAY 1 / 7` → `DAY 2 / 7`) without changing living soldiers' `Hp` or `RevivedCap`, and resting past `DAY 7 / 7` transitions to `OPERATION FAILED` with a working `NEW OPERATION` reset action. *(Epic 02)*
6. **DC-6** — Launching `godot --path src/StayBehind`, clicking `LAUNCH RAID`, caching bergens (`B`), and pressing `E` (or right-clicking the cached bergen stash) extracts the squad with `0` patrol casualties, shows a `RETURN TO HIDEOUT` button on the raid outcome banner, and returns to `HideoutScreen` on `DAY 2 / 7` reflecting post-raid `Hp`, `25%` revived caps, and `KIA` exclusions (or `OPERATION FAILED` on squad wipe). *(Epic 03)*
7. **DC-7** — Instantiating `FarmsteadSlice1.tscn` directly without a queued `OperationSession` raid boots `DefaultSlice1Config()` (`AllowOpenExtraction = false`), keeping all existing Slice 1 automated tests green. *(Epic 01, Epic 03)*

## Not in this phase

Container/corpse looting, calibre ammo tracking, map-edge retreats, patrol runners, QRF timers, hideout signature tasks, or `RoadsideRelay.tscn`.

## Epics

1. `epic-01-open-bergen-extraction.md` — Add `AllowOpenExtraction` across F# `Simulation`, `Interop`, `SimulationHost`, `CommandController`, and `TacticalHud` while preserving Slice 1's default rout gate (`DC-1`, `DC-7`).
2. `epic-02-operation-hideout-screen.md` — Build pure `Operation.fs` (`Day 1..7`, raid seeding, post-raid HP/cap/`KIA` fold), `OperationSession` autoload, and the 2D `HideoutScreen` main scene with cold-and-dark rest and defeat reset (`DC-2`, `DC-3`, `DC-4`, `DC-5`).
3. `epic-03-raid-roundtrip-flow.md` — Connect `HideoutScreen` `LAUNCH RAID` ↔ `FarmsteadSlice1` ↔ `TacticalHud` `RETURN TO HIDEOUT` with persistent roster carryover and standalone `FarmsteadSlice1` fallback (`DC-6`, `DC-7`).

Independence: Epics run sequentially (`epic-01` → `epic-02` → `epic-03`) because `Operation.beginRaid` in `epic-02` seeds `AllowOpenExtraction = true` from `epic-01`, and `epic-03` connects both into the live scene-transition loop.

## Risks

- **Purity test substring check in `RuralEnvironmentTests.fs`:** Existing `RuralEnvironmentTests` scans all `src/StayBehind.Core/*.fs` files as raw text and asserts they never contain `"GodotSharp"` or `"open Godot"` (even inside comments). Keep engine names out of F# comments.
- **UI pointer consumption on `TacticalHud`:** Slice 1 tests verify non-interactive `TacticalHud` controls keep `mouse_filter = 2` (`Ignore`) except explicit clickable buttons (`RoeHoldButton`, `RoeTightButton`, `RoeFreeButton`). Ensure any new `ReturnToHideoutButton` is scoped cleanly inside the outcome banners (hidden during `InProgress`) without blocking world clicks during active play.
