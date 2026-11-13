# Epic 04 — Post-Rout Bergen Extraction and Casualty Accounting

**Phase:** 03 Readiness, Wounds, and Bergen Extraction
**Goal:** Enable post-rout `Extract` orders to the cached bergens, resolve `MissionOutcome.Victory(extracted, lost)` leaving unrevived `0` HP casualties behind, and display the extraction completion banner on `TacticalHud`.
**Done criteria covered:** DC-7, DC-8

## Behaviour

After this epic, once the squad has cached its bergens (`BergenCache = CachedAt(pos)`) and broken the Russian patrol (`IsPatrolRouted = true`), the extraction objective unlocks at `BergenStashActor`. Right-clicking `BergenStashActor` with a selected soldier or pressing `E` to rally all living squadmates issues `Extract`, navigating living soldiers along `NavSteer` back to the cached packs. As soon as every living (`Hp > 0`) squad soldier is within extraction radius of `CachedAt`, `SimulationState.Outcome` transitions to `Victory(extracted, lost)` — listing all living squadmates in `extracted` and any unrevived `0` HP casualties left on the field in `lost` — emits `SquadExtracted(extracted, lost)` once, halts further mission ticks cleanly, and displays `MISSION COMPLETE — EXTRACTED` with squad tallies on `TacticalHud`.

## Acceptance criteria

- **AC-1** — Given `BergenCache = Uncached` or `IsPatrolRouted = false`, when `PlayerCommandDto.Extract(actorId)` (or squad-wide extract) is stepped via `Interop.Step`, then the command is ignored and soldiers retain their prior orders with `Outcome = InProgress`.
- **AC-2** — Given `BergenCache = CachedAt(cachePos)` and `IsPatrolRouted = true`, when `Extract` is issued to living soldiers outside extraction radius, then those soldiers enter `ActiveOrder = Extract` and advance along `NavSteer` toward `cachePos` (detaching from cover while moving).
- **AC-3** — Given `BergenCache = CachedAt(cachePos)`, `IsPatrolRouted = true`, three living squadmates (including a revived `25` HP soldier), and one unrevived `0` HP squadmate left behind, when the last living soldier enters extraction radius of `cachePos`, then `SimulationState.Outcome` transitions once from `InProgress` to `Victory(extracted, lost)` with the three living IDs in `extracted` and the one `0` HP ID in `lost`, and `SquadExtracted` is emitted once.
- **AC-4** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when the player caches bergens (`B`), routs the Russian patrol (>50% casualties), and right-clicks `BergenStashActor` or presses `E`, then surviving squadmates navigate to the stash and `TacticalHud` displays `MISSION COMPLETE — EXTRACTED` with the exact extracted and lost counts.

## Tests

- `ExtractionVictoryTests.Extract_order_is_rejected_until_bergens_are_cached_and_patrol_is_routed` — verifies `Extract` does nothing when `Uncached` or when `IsPatrolRouted = false` (`AC-1`).
- `ExtractionVictoryTests.Extract_steers_living_soldiers_toward_cached_bergens_once_patrol_is_routed` — verifies `ActiveOrder = Extract` movement along `NavSteer` toward `cachePos` (`AC-2`).
- `ExtractionVictoryTests.All_living_soldiers_reaching_cached_bergens_after_rout_triggers_Victory_and_records_unrevived_lost` — verifies `Victory(extracted, lost)` transition, `25` HP revived teammate counted as `extracted`, `0` HP unrevived teammate counted as `lost`, and single `SquadExtracted` emission (`AC-3`).
- `Manual: DC-8 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and plays a complete entry → cache bergens → firefight/revival → patrol rout → bergen rally extraction run (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Actors/BergenStashActor.tscn`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/ExtractionVictoryTests.fs`

## Out of scope

Post-mission regional campaign persistence (`Victory(extracted, lost)` already provides the clean boundary for future slices), quadcopter recon drone, and weather effects (Phase 04).

## Notes

- Depends on `Epic 01` (`BergenCache = CachedAt` and `BergenStashActor`) and `Epic 02` (`0` HP vs `25` HP revived casualty states).
- Use a slightly wider rally radius around `CachedAt` (e.g. `1.75f` m rather than single-point `0.25f` `ArrivalRadius`) so all four squadmates can gather comfortably around `BergenStashActor` without needing to overlap on the exact same coordinate.
- `SpatialSensorService.SampleNavSteers` must emit `NavSteerEntryDto` toward `snapshot.BergenCachePosition` for any living soldier whose `OrderKind == OrderKind.Extract`.
- Once `Outcome` reaches `Victory` or `Defeat`, `Simulation.step` should hold final actor states steady without emitting duplicate `SquadExtracted` or `SquadDefeated` events.
