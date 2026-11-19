# Epic 03 — Scavenge Cottage Chunk, Occupation Tags & Headless Parish Recce

**Phase:** 02 Pre-War Town Fog, Occupation Recce & Field Stashes
**Goal:** Author `ScavengeCottageChunk.tscn` (`20m × 20m`), tag post-invasion props on `FarmsteadPoiChunk` and `RoadsideRelayPoiChunk` with `metadata/occupation_id`, wire pre-opened breaches and fog/occupation visibility in `ParishSceneAssembler` / `RaidHost.tscn`, and verify headlessly in Godot.
**Done criteria covered:** DC-3, DC-5, DC-6

## Behaviour

`ScavengeCottageChunk.tscn` provides an enterable `20m × 20m` UK village cottage lot (`>= 2.35m` high × `>= 1.4m` wide front doorway, locked pried back-door breach obstacle, cutaway-compatible roof/walls, two scavenge `LootAnchor`s, garden wall cover, and zero `BoxMesh`). Post-invasion Russian props (razor wire, sandbags, patrol vehicles, generators) in `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` carry `metadata/occupation_id` (namespaced `<instanceId>:<occId>` by `ParishSceneAssembler`) so on Day 1 of a parish sortie, pre-war cottages, farms, roads, and hedges appear immediately in dimmed fog while Russian fortifications and containers stay hidden until squad/drone LOS reveals them—persisting discovered installations, open breaches, wrecked fixtures, and Fighting-Order `FieldStashes` across multi-day sorties.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scenes/Chunks/ScavengeCottageChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn`, when scene files are inspected, then `ScavengeCottageChunk.tscn` defines a `20m × 20m` (`[-10..10]`) chunk with `>= 2.35m × >= 1.4m` doorway clearances, `1` `LockedDoorBreach` `ChunkAnchorNode` + matching `metadata/breach_node_id` door obstacle, `>= 2` `LootAnchor` nodes, `metadata/chunk_id` for `BuildingOcclusionController`, and zero `BoxMesh`, while `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` tag Russian wire/sandbag/vehicle/generator nodes with `metadata/occupation_id`.
- **AC-2** — Given `ParishSceneAssembler` and `RaidHost.tscn`, when a parish operation boots on Day `N` with non-empty `OpenBreachIds` and `DestroyedFixtureIds` on `OperationSessionCoordinator`, then `ParishSceneAssembler` registers `scavenge_cottage_poi`, namespaces child `metadata/occupation_id` tags (`<instanceId>:<occId>`), pre-opens every breach in `OpenBreachIds` before calling `BakeNavigationMesh(false)`, configures `FogOfWarRenderer` pre-explored parish mode, and attaches `OccupationVisibilityController` outside `NavigationRegion3D`.
- **AC-3** — Given `RaidHost.tscn` booted headlessly in Godot `4.7.2-stable` .NET on Day 1 of a Parish operation, when `NavigationServer3D.map_get_iteration_id` advances, then `2–3` `scavenge_cottage_0N` instances exist, `FogOfWarRenderer.GetExploredAt` is `1.0` across distant cells on frame `0`, `NavigationServer3D.map_get_path` finds a valid walkable path from outside a scavenge cottage into its interior room, and distant `metadata/occupation_id` nodes start `Visible == false` while pre-war cottage/farm walls stay `Visible == true`.
- **AC-4** — Given that headless parish session, when an observer moves within live LOS of a tagged occupation prop (discovering it), opens a cottage/POI breach, drops bergens in the field, extracts, and re-assembles `RaidHost.tscn` on Day 2, then the previously spotted occupation prop starts `Visible == true` in dimmed fog on Day 2, the breached obstacle starts open without re-breaching, and the dropped `FieldStash` node is present at its Day-1 world coordinates.

## Tests

- `ScavengeCottageSceneTests.ScavengeCottageChunk_and_POI_occupation_metadata_enforce_doorway_clearances_and_zero_BoxMesh` — verifies `ScavengeCottageChunk.tscn` bounds, doorway lintel clearances (`>= 2.35m × >= 1.4m`), breach/loot anchors, `BuildingOcclusionController` `chunk_id` metadata, `occupation_id` metadata on `Farmstead`/`RoadsideRelay`, `RaidHost.tscn` `OccupationVisibilityController` wiring, and zero `BoxMesh` (`AC-1`, `AC-2`).
- `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches` — runs one batched headless Godot `4.7.2` `--script` (`HOME=/tmp/godot_home`, outside sandbox) verifying cottage instantiation, interior `map_get_path` navigation, Day-1 `GetExploredAt == 1.0`, distant `occupation_id` hiding vs. pre-war wall visibility, live-LOS discovery persistence onto Day 2, pre-opened Day-2 breaches, and Day-2 `FieldStash` presence (`AC-2`, `AC-3`, `AC-4`).

## Files

- `src/StayBehind/Scenes/Chunks/ScavengeCottageChunk.tscn` (new)
- `src/StayBehind/Scenes/Chunks/FarmsteadPoiChunk.tscn`, `src/StayBehind/Scenes/Chunks/RoadsideRelayPoiChunk.tscn` (add `metadata/occupation_id` on Russian wire, sandbags, patrol vehicles, and generators)
- `src/StayBehind/Scenes/Maps/RaidHost.tscn` (wire `OccupationVisibilityController` outside `NavigationRegion3D`)
- `src/StayBehind/Scripts/World/ParishSceneAssembler.cs` (register `scavenge_cottage_poi`, namespace `occupation_id`, pre-open `OpenBreachIds` before navmesh bake, enable parish pre-explored fog, keep `< 450L` or split `.Helpers.cs`)
- `tests/StayBehind.Core.Tests/ScavengeCottageSceneTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- `RussianGarrisonPoiChunk.tscn`, localised POI alert scoping, or `8`-man armoured QRF waves (Phase 03).
- `28`-troop `GarrisonReserve` depletion or `100%` OB bunker destruction (Phase 04).

## Notes

- **Zero `BoxMesh` & doorway clearances (`CONTEXT.md`):** Build `ScavengeCottageChunk.tscn` walls, lintels, gabled roof, and garden walls from `.glb` assets, `PrismMesh`, `QuadMesh`, `CylinderMesh`, or `ArrayMesh` — **never `BoxMesh`**. Keep the open front doorway `>= 2.35m` high (`lintel bottom Y >= 2.35m`) and `>= 1.4m` wide so `agent_height = 2.0` (`cell_height = 0.25`) bakes a continuous interior navmesh bridge on the first pass.
- **Headless Godot `Process` pipe safety (`AGENTS.md`):** In `ScavengeCottageSceneTests.fs`, always start `StandardOutput.ReadToEndAsync()` and `StandardError.ReadToEndAsync()` before `WaitForExit(timeoutMs)` (killing the process tree on timeout), use explicit static GDScript types, and wait for `NavigationServer3D.map_get_iteration_id` to strictly exceed its pre-load value.

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Authored `src/StayBehind/Scenes/Chunks/ScavengeCottageChunk.tscn` (`20m × 20m` `[-10..10]`, zero `BoxMesh`, `QuadMesh`/`PlaneMesh`/`PrismMesh`/`CylinderMesh` geometry, `1.8m × 2.5m` open front doorway and `1.6m × 2.5m` back doorway, `RoofCutawayController` + `RoofVisual` + `WallsBody` for `BuildingOcclusionController`, `1` `LockedDoorBreach` `ChunkAnchorNode` paired with `BackDoorLockedObstacle` `metadata/breach_node_id = "breach-cottage-back-door"`, and `2` `LootAnchor` nodes `loot-pantry` and `loot-study`).
- Tagged Russian occupation props with `metadata/occupation_id` in `src/StayBehind/Scenes/Chunks/FarmsteadPoiChunk.tscn` (`FarmWireFenceObstacle` -> `occ-farm-wire`, grouped `PatrolVehicle` -> `occ-farm-vehicle`) and `src/StayBehind/Scenes/Chunks/RoadsideRelayPoiChunk.tscn` (`RelayEastWireObstacle` -> `occ-relay-wire`, grouped `SiteGenerator` -> `occ-relay-generator`, `RelayRackProp` -> `occ-relay-rack`).
- Wired `OccupationVisibilityController` outside `NavigationRegion3D` in `src/StayBehind/Scenes/Maps/RaidHost.tscn`, and updated `OccupationVisibilityController.cs` + `RaidSceneAssembler.cs` so breached obstacles that hide via `Visible = false` carry `metadata/breach_opened = true` and stay hidden even when discovered.
- Updated `src/StayBehind/Scripts/World/ParishSceneAssembler.cs` (`367` lines, `< 400`) to register `scavenge_cottage_poi`, require cottage chunks in `PlaceChunk`, namespace `metadata/occupation_id` (`PrefixOccupationId`), pre-open `OpenBreachIds` / `DestroyedFixtureIds` via `AssembleFromBlueprintWithPersistence` before `BakeNavigationMesh(false)`, and call `RefreshOccupationPropRegistry()`, while exposing `OpenBreachIds` / `DestroyedFixtureIds` on `OperationSessionCoordinator` and `EnqueueCacheBergensForTest` on `SimulationHost.Queries.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/ScavengeCottageSceneTests.fs`:
  - `ScavengeCottageSceneTests.ScavengeCottageChunk_and_POI_occupation_metadata_enforce_doorway_clearances_and_zero_BoxMesh`
  - `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` → `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → `Passed! - Failed: 0, Passed: 342, Skipped: 0, Total: 342, Duration: 3 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept `ParishLayoutPlanner.cs` skipping `scavenge_cottage_poi` only when `!catalog.ContainsKey(poi.ChunkId)` so `ParishSessionAndPlannerTests` (which supplies synthetic descriptors for `woodland_base`, `farmstead_poi`, and `roadside_relay_poi`) continues to pass, while enforcing `required: true` in `ParishSceneAssembler.cs` at runtime.
- Added `AssembleFromBlueprintWithPersistence` on `ParishSceneAssembler` (keeping single-parameter `AssembleFromBlueprint(ParishBlueprintDto)` un-overloaded) and `OpenBreachObstaclesInRegionWithoutBake` on `RaidSceneAssembler` to preserve `Type.GetMethod(name, flags)` reflection compatibility and avoid redundant navmesh bakes when pre-opening multiple persisted breaches.

### Follow-ups

- None.

### Tooling / Invariant candidates

- When a breach obstacle (such as razor wire) is both `metadata/breach_node_id` and `metadata/occupation_id`, mark `metadata/breach_opened = true` when opened so `OccupationVisibilityController` does not un-hide already-breached obstacles on discovery or Day-N re-assembly.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ScavengeCottageSceneTests.ScavengeCottageChunk_and_POI_occupation_metadata_enforce_doorway_clearances_and_zero_BoxMesh` |
| AC-2 | yes | `ScavengeCottageSceneTests.ScavengeCottageChunk_and_POI_occupation_metadata_enforce_doorway_clearances_and_zero_BoxMesh` + `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches` |
| AC-3 | yes | `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches` |
| AC-4 | yes | `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches` |

### Drift

None.

### Findings

None. `ScavengeCottageChunk.tscn` meets `20m × 20m` bounds, doorway clearances (`>= 2.35m × >= 1.4m`), breach/loot anchors, and zero `BoxMesh`; `ParishSceneAssembler.cs` stays at `367` lines (`< 400`); and headless Godot `4.7.2` verified Day-1 pre-explored fog, interior cottage navmesh pathing, occupation LOS discovery, and Day-2 persisted breaches, spotted props, and `FieldStash` coordinates (`342/342` passing).

### Follow-ups

None.
