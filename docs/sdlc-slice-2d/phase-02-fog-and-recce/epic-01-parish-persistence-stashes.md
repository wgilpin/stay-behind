# Epic 01 — Parish Fixture Persistence, Field Stashes & Cottage Blueprint Core

**Phase:** 02 Pre-War Town Fog, Occupation Recce & Field Stashes
**Goal:** Extract `ParishFold.fs` from `OperationRaidFold.fs` (`ISS-16`), persist parish breaches/wreckage, Fighting-Order `FieldStashes`, and `DiscoveredOccupationIds`, and place `2–3` `20m × 20m` scavenge cottages in `ParishGenerator`.
**Done criteria covered:** DC-1, DC-2, DC-3

## Behaviour

`OperationRaidFold.fs` delegates all parish-specific hydration and post-raid folding to `ParishFold.fs` (`ISS-16`, keeping both `< 500` lines). Across parish sorties, `Open` wire/door breaches and `DestroyedSilent` / `DestroyedBlast` fixtures persist in `ParishSectorState.FixtureStates` (with active `DelayArmed` PE8 timers resolving to `DestroyedBlast` + post-blast alert on extraction), unrecovered `CachedAt` bergen loads outside `BaseEntranceZone` convert into persistent `FieldStashes` at their world coordinates instead of vanishing (re-arming empty bergens for the next day), and discovered occupation IDs persist in `DiscoveredOccupationIds`. Every generated `ParishBlueprint` also includes `2–3` non-overlapping `20m × 20m` `scavenge_cottage_poi` placements beside parish roads with seeded scavenge containers.

## Acceptance criteria

- **AC-1** — Given `OperationRaidFold.fs` and `ParishFold.fs`, when line counts are checked and a parish sortie opens a wire/door breach, burns an interior target (`DestroyedSilent`), and arms an exterior PE8 fixture (`DelayArmed`) before extracting at `BaseEntranceZone`, then both files stay under `500` lines (`ISS-16`), `resolveRaid` stores `Open`, `DestroyedSilent`, and `DestroyedBlast` in `ParishSectorState.FixtureStates` (adding `Sabotage.PostBlastAlertBonus` for the off-map PE8), and the next day's `beginRaidWithMap` re-hydrates those exact fixture states (`IsOpen = true`, `IsDestroyed = true`).
- **AC-2** — Given a parish sortie where squadmates drop bergens at `CachedAt pos` outside `BaseEntranceZone` with `CachedBergenLoot` and extract in Fighting Order, when `resolveRaid` and the next day's `beginRaidWithMap` run, then `CachedBergenLoot` is not added to Hideout `Supplies` nor forfeited—instead a `LootNodeKind.Container` (`field-stash-d<day>-<n>`) at `pos` is persisted in `ParishSectorState.FieldStashes`, appears in Day `N+1` `SimulationState.LootNodes`, is removed from `FieldStashes` once looted empty, and squadmates start Day `N+1` carrying empty bergens (`CarryingBergen = true`).
- **AC-3** — Given any `uint32` seed in `1u..25u`, when `Operation.createNewParishWithSeed` runs, then `Blueprint.Pois` contains `Farmstead`, `RoadsideRelay`, plus `2–3` `scavenge_cottage_poi` (`scavenge_cottage_01..03`) placements with `20m × 20m` footprints (`±10m`) wholly inside bounds, disjoint from all roads, `60m` POIs, and BUA shells, and `PersistentContainers` seeds namespaced cottage loot (`scavenge_cottage_0N:loot-*`).
- **AC-4** — Given `SimulationState` and `OperationState` for a parish operation, when `Interop.RecordDiscoveredOccupationIds` (or step sync) records newly spotted IDs and `resolveRaid` folds the sortie, then `ParishSectorState.DiscoveredOccupationIds` retains the union of discovered IDs across days and `Interop` exposes `OpenBreachIds`, `DestroyedFixtureIds`, and `DiscoveredOccupationIds` on snapshot/parish DTOs while preserving existing constructor overloads.

## Tests

- `ParishPersistenceAndStashesTests.ParishFold_persists_open_breaches_and_destroyed_or_offmap_PE8_fixtures_across_days_under_line_cap` — verifies `< 500L` split (`ISS-16`), `Open` / `DestroyedSilent` / off-map `DelayArmed → DestroyedBlast` persistence, and Day `N+1` fixture re-hydration (`AC-1`).
- `ParishPersistenceAndStashesTests.FightingOrder_extraction_converts_cached_bergens_into_persistent_FieldStashes_and_rearms_empty_bergens` — verifies Fighting-Order `CachedAt` → `FieldStashes` creation, Day `N+1` `LootNodes` injection, empty-stash cleanup, and legacy non-parish forfeiture preservation (`AC-2`).
- `ParishPersistenceAndStashesTests.ParishGenerator_places_two_to_three_non_overlapping_20x20_scavenge_cottages_with_seeded_containers` — sweeps seeds `1u..25u` verifying `2–3` `20m × 20m` cottages, road/POI/shell clearance, and seeded cottage containers (`AC-3`).
- `ParishPersistenceAndStashesTests.DiscoveredOccupationIds_and_parish_persistence_DTOs_roundtrip_across_days_preserving_overloads` — verifies `DiscoveredOccupationIds` union persistence across days and `Interop` DTO projection (`AC-4`).

## Files

- `src/StayBehind.Core/ParishTypes.fs`, `src/StayBehind.Core/Domain.fs` (`DiscoveredOccupationIds` on `SimulationState`, `ScavengeCottagePoiChunkId = "scavenge_cottage_poi"`)
- `src/StayBehind.Core/ParishGenerator.fs` (`20m × 20m` cottage placement + cottage container seeding)
- `src/StayBehind.Core/ParishFold.fs` (new, `< 350L`, extracted from `OperationRaidFold.fs` for `ISS-16`)
- `src/StayBehind.Core/OperationRaidFold.fs` (`< 450L`), `src/StayBehind.Core/OperationRaidResolution.fs` (skip Fighting-Order forfeiture when `op.Parish.IsSome`, routing unrecovered `CachedAt` to `ParishFold`)
- `src/StayBehind.Core/InteropParishDtos.fs`, `src/StayBehind.Core/InteropOperationDtos.fs`, `src/StayBehind.Core/InteropOperation.fs`, `src/StayBehind.Core/InteropSimulationSnapshotDto.fs`, `src/StayBehind.Core/InteropSnapshotMapping.fs`, `src/StayBehind.Core/Interop.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `docs/sdlc/issues.md` (mark `ISS-16` fixed)
- `tests/StayBehind.Core.Tests/ParishPersistenceAndStashesTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Splitting C# `FogOfWarRenderer*.cs` or wiring `OccupationVisibilityController` (Epic 02).
- Authoring `ScavengeCottageChunk.tscn` or running headless Godot verification (Epic 03).

## Notes

- Preserve legacy non-parish (`op.Parish.IsNone`) Fighting-Order forfeiture in `OperationRaidResolution.fs` so `RaidHostBaseRoundtripTests` continues passing unchanged!
- Keep `FieldStashes` world positions directly on each `LootNode.Position` (since field stashes have no chunk `LootAnchor` in `RaidMapDefinition.LootAnchors`), merging `boundContainers` + `parish.FieldStashes` during `beginRaidWithMap`.
- Never write `open Godot` or `GodotSharp` in `src/StayBehind.Core/*.fs`, even in comments.

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Extracted `src/StayBehind.Core/ParishFold.fs` (`153` lines) from `src/StayBehind.Core/OperationRaidFold.fs` (`449` lines) to resolve `ISS-16` and updated `docs/sdlc/issues.md` to `fixed 2026-11-19`.
- Implemented persistent `ParishSectorState.FixtureStates` (`Open`, `DestroyedSilent`, `DestroyedBlast`, off-map `DelayArmed -> DestroyedBlast` + `Sabotage.PostBlastAlertBonus`, and `BurningThermite -> DestroyedSilent`) plus Day `N+1` fixture re-hydration and `TacticalFixtureSnapshotDto.IsDestroyed`.
- Implemented Fighting-Order `FieldStashes` persistence (`field-stash-d<day>-<n>`) in `ParishFold.fs`, `OperationRaidResolution.fs` (`tryExtractUnrecoveredFieldCache`), and `Simulation.fs` (`AbandonedFieldCache` capture on `BaseEntranceZone` extraction), preserving legacy non-parish forfeiture.
- Extended `ParishTypes.fs` (`ParishIds.ScavengeCottagePoiChunkId`) and `ParishGenerator.fs` to place `2–3` non-overlapping `20m × 20m` `scavenge_cottage_poi` lots beside parish roads with seeded containers (`scavenge_cottage_0N:loot-pantry` / `loot-study`), and added optional-chunk guards for unregistered `ScavengeCottagePoiChunkId` in `ParishLayoutPlanner.cs` and `ParishSceneAssembler.cs` until Epic 03.
- Added `DiscoveredOccupationIds` on `SimulationState`, `Interop.RecordDiscoveredOccupationIds`, `ParishStateDto` + `Interop.TryGetParishState`, and `OpenBreachIds` / `DestroyedFixtureIds` / `DiscoveredOccupationIds` projections on `SimulationSnapshotDto` and `OperationSnapshotDto` while preserving all existing constructor overloads.

### Tests added

- `tests/StayBehind.Core.Tests/ParishPersistenceAndStashesTests.fs`:
  - `ParishFold_persists_open_breaches_and_destroyed_or_offmap_PE8_fixtures_across_days_under_line_cap`
  - `FightingOrder_extraction_converts_cached_bergens_into_persistent_FieldStashes_and_rearms_empty_bergens`
  - `ParishGenerator_places_two_to_three_non_overlapping_20x20_scavenge_cottages_with_seeded_containers`
  - `DiscoveredOccupationIds_and_parish_persistence_DTOs_roundtrip_across_days_preserving_overloads`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   338, Skipped:     0, Total:   338, Duration: 4 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Added `AbandonedFieldCache` on `SimulationState` (`Simulation.fs`) so live `Interop.Step` extractions at `BaseEntranceZone` preserve unrecovered `CachedAt` loot for `ParishFold` while still clearing `SimulationState.BergenCache = Uncached` for `WoodlandBaseExtractionTests`.
- Added 2-line unregistered-chunk skip guards for `ScavengeCottagePoiChunkId` in `ParishLayoutPlanner.cs` and `ParishSceneAssembler.cs` (matching `RussianGarrisonPoiChunkId`) so `ParishSessionAndPlannerTests` and `ParishCanvasAssemblyTests` stay green until Epic 03 registers `ScavengeCottageChunk.tscn`.
- Added `IsDestroyed` as a computed member on `TacticalFixtureSnapshotDto` (instead of a stored record field) so existing literal record constructions in `BreachSensorsAndHudTests.fs` remain unbroken.

### Follow-ups

- Epic 03 will register `ScavengeCottageChunk.tscn` in `ParishSceneAssembler.BuildParishChunkSceneCatalog()` and consume `OpenBreachIds` / `DestroyedFixtureIds` / `DiscoveredOccupationIds`.

### Tooling / Invariant candidates

- `SimulationState.AbandonedFieldCache` bridges live `BaseEntranceZone` Fighting-Order extraction (which clears `BergenCache` to `Uncached`) and post-raid `ParishFold` stash creation without breaking standalone Slice 2A/2B `Uncached` assertions.

---

## Review — 2026-11-19

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishPersistenceAndStashesTests.ParishFold_persists_open_breaches_and_destroyed_or_offmap_PE8_fixtures_across_days_under_line_cap` |
| AC-2 | yes | `ParishPersistenceAndStashesTests.FightingOrder_extraction_converts_cached_bergens_into_persistent_FieldStashes_and_rearms_empty_bergens` |
| AC-3 | yes | `ParishPersistenceAndStashesTests.ParishGenerator_places_two_to_three_non_overlapping_20x20_scavenge_cottages_with_seeded_containers` |
| AC-4 | yes | `ParishPersistenceAndStashesTests.DiscoveredOccupationIds_and_parish_persistence_DTOs_roundtrip_across_days_preserving_overloads` |

### Drift

- `docs/sdlc/architecture.md` (lines 12 & 52, `<400L` new parish modules soft cap): `src/StayBehind.Core/ParishGenerator.fs` grew from `336` to `459` lines (above the `400`-line soft target, still below the `600`-line hard cap). Logged as a follow-up to split cottage/container seeding out of `ParishGenerator.fs` on next touch.

### Findings

None blocking. All four acceptance criteria are proved by passing tests (`338/338`), `OperationRaidFold.fs` (`449L`) and `ParishFold.fs` (`153L`) are below `500` lines (`ISS-16`), and no Godot dependencies or constructor overload regressions were introduced.

### Follow-ups

- Split scavenge-cottage placement and container seeding out of `src/StayBehind.Core/ParishGenerator.fs` (`459L`) to bring it back under the `400`-line soft cap.
