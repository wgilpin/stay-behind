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

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `src/StayBehind.Core/Domain.fs` with `PlayerCommand.OrderExtract`, `PlayerCommand.OrderExtractSquad`, and `SimEvent.SquadExtracted`.
- Extended `src/StayBehind.Core/Simulation.fs` with `DefaultExtractionRadius = 1.75f`, post-rout/cached-bergen gating in `applyCommand`, `Extract` movement along `NavSteer` (with no-overshoot rally arrival inside `DefaultExtractionRadius` and cover detachment) in `stepSoldier`, `Victory(extracted, lost)` transition and single `SquadExtracted(extracted, lost)` emission in `stepInProgress`, and early-return state hold in `step` once `Outcome <> InProgress`.
- Extended `src/StayBehind.Core/Interop.fs` with `PlayerCommandKind.Extract`, `PlayerCommandDto.Extract` / `PlayerCommandDto.ExtractSquad`, `SimEventKind.SquadExtracted`, `ExtractedSoldierIds` / `LostSoldierIds` on `SimulationSnapshotDto`, and `ToSnapshot` / `toCommandList` / event DTO mappings.
- Extended `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` (`SampleNavSteers`) to emit `NavSteerEntryDto` toward `snapshot.BergenCachePosition` for living soldiers with `OrderKind.Extract`.
- Extended `src/StayBehind/project.godot` (`extract_squad` bound to `E`), `src/StayBehind/Scripts/Input/CommandController.cs` (`InteractablesCollisionLayer = 32u` right-click raycast on `BergenStashActor` with `bergen_cache` meta -> `Extract(selectedId)`, `E` key -> `ExtractSquad()`, and `MissionOutcome == InProgress` command guards), `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (`SquadExtracted` signal, `ExtractedCount`/`LostCount`, and `_PhysicsProcess` stop after mission end), `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` (dynamic `BergenStashActor/Label3D` prompt `"EXTRACT [E / RMB]"` on rout and `"BERGENS [EXTRACTED]"` on victory), and `src/StayBehind/Scenes/Ui/TacticalHud.tscn` + `src/StayBehind/Scripts/Presentation/TacticalHud.cs` (`MissionCompleteBanner` displaying `MISSION COMPLETE — EXTRACTED` and `EXTRACTED: X | LOST: Y`).

### Tests added

- `tests/StayBehind.Core.Tests/ExtractionVictoryTests.fs`: `Extract_order_is_rejected_until_bergens_are_cached_and_patrol_is_routed`
- `tests/StayBehind.Core.Tests/ExtractionVictoryTests.fs`: `Extract_steers_living_soldiers_toward_cached_bergens_once_patrol_is_routed`
- `tests/StayBehind.Core.Tests/ExtractionVictoryTests.fs`: `All_living_soldiers_reaching_cached_bergens_after_rout_triggers_Victory_and_records_unrevived_lost`

### Suite result

- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet build --no-restore /Users/will/projects/stay-behind/StayBehind.sln`: `Build succeeded. 0 Warning(s), 0 Error(s)`
- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet test --no-build /Users/will/projects/stay-behind/StayBehind.sln`: `Passed!  - Failed:     0, Passed:    40, Skipped:     0, Total:    40, Duration: 41 ms - StayBehind.Core.Tests.dll (net10.0)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/943eb327-81f7-442c-9fe0-13dd70a9b10f/scratch/verify_dc8.gd`: `DC8 CHECK: Patrol routed! Living=["soldier-1", "soldier-2", "soldier-3"] Lost=["soldier-4"]`, `VERIFY_DC8 PASSED: outcome=Victory extracted=3 lost=1 banner='MISSION COMPLETE — EXTRACTED' summary='EXTRACTED: 3 | LOST: 1'`

### Deviations from the plan

- `src/StayBehind/Scenes/Actors/BergenStashActor.tscn` did not require editing because `InteractionBody` (layer 32, `metadata/bergen_cache = true`) and `Label3D` were already authored in Epic 01; `ActorPresenter.cs` updates the `Label3D` text dynamically on patrol rout and victory.
- Added `OrderExtractSquad` / `PlayerCommandDto.ExtractSquad()` alongside `OrderExtract` / `PlayerCommandDto.Extract(actorId)` so pressing `E` rallies all living squadmates cleanly in one command while right-clicking `BergenStashActor` orders the selected soldier.

### Follow-ups

- None.

---

## Review — 2026-11-13

**Verdict:** `pass`

### Conformance

| Criterion | Met | Test |
|---|---|---|
| AC-1 | yes | `ExtractionVictoryTests.Extract_order_is_rejected_until_bergens_are_cached_and_patrol_is_routed` |
| AC-2 | yes | `ExtractionVictoryTests.Extract_steers_living_soldiers_toward_cached_bergens_once_patrol_is_routed` |
| AC-3 | yes | `ExtractionVictoryTests.All_living_soldiers_reaching_cached_bergens_after_rout_triggers_Victory_and_records_unrevived_lost` |
| AC-4 | yes | `verify_dc8.gd` headless Godot run on `FarmsteadSlice1.tscn` (`MISSION COMPLETE — EXTRACTED`, `EXTRACTED: 3 \| LOST: 1`) |

- Test suite: `dotnet test --no-build /Users/will/projects/stay-behind/StayBehind.sln` -> 40/40 passed (33 ms, 0 skipped, 0 failed); `dotnet build --no-restore` -> 0 errors, 0 warnings.

### Drift

None — `StayBehind.Core` has zero `GodotSharp` references, `SensorSnapshot` (`SampleNavSteers`) and `Interop` DTO boundaries stay intact, and out-of-scope features (campaign persistence, drone, weather) remain untouched. Build note deviations (`BergenStashActor.tscn` left unchanged; `OrderExtractSquad` / `ExtractSquad()` added alongside single-soldier `Extract`) are accurate.

### Correctness and security

None — `Simulation.step` early-returns on `Outcome <> InProgress` (guarding `PreviewCommands` too), `Vec3.normalize` in `Extract` executes only when `dist > DefaultExtractionRadius`, `CommandController` guards order entry on `MissionOutcome == InProgress`, and `SimulationSnapshotDto` array accessors guard nulls.

### Follow-ups

- Optional manual desktop GUI sanity playtest (`godot --path src/StayBehind`) for `DC-8`, since automated headless `verify_dc8.gd` verified the scene end-to-end.
