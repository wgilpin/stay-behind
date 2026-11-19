# Epic 03 — Russian Garrison POI Chunk & Headless 8-Man QRF Verification

**Phase:** 03 Russian Garrison Compound, Localised Alerts & 8-Man QRF
**Goal:** Author `RussianGarrisonPoiChunk.tscn` (`60m × 60m`), register it as required in `ParishSceneAssembler`, and verify Garrison navmesh continuity, Day-1 occupation hiding, localised alerts, and physical `8`-man QRF road march headlessly in `RaidHost.tscn`.
**Done criteria covered:** DC-4, DC-5, DC-6

## Behaviour

`RussianGarrisonPoiChunk.tscn` provides the fortified `60m × 60m` Russian company/platoon garrison on the opposite fringe of the parish (`>= 150m` from `WoodlandBase`): a road-facing main gate (`>= 6m` clear width) carrying the Garrison `QrfEntryAnchor`, sandbagged guard posts, a side `WireFenceBreach` flanking entry, an enterable HQ/armoury building (`>= 2.35m × >= 1.4m` front doorway + `LockedDoorBreach` side door + `metadata/chunk_id`), a `garrison-fuel-depot` `InteriorThermiteTarget` (fuel bowser/drums + parked truck), a `garrison-hq-dump` `ExteriorPe8Target` (comms/ammo bunker stack), armoured sentry spawns, `>= 2` `LootAnchor`s, `metadata/occupation_id` tags on Russian fortifications/vehicles/wire, and zero `BoxMesh`. `ParishSceneAssembler` mounts `RussianGarrisonPoiChunk` as `required: true`, baking a continuous navmesh from the Garrison gate down the parish road so triggered `8`-man armoured QRF waves march physically out of the gate toward contact while distant unengaged POIs stay on post.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scenes/Chunks/RussianGarrisonPoiChunk.tscn` and `ParishSceneAssembler.cs`, when scene and source text are inspected, then `RussianGarrisonPoiChunk.tscn` defines a `60m × 60m` chunk with `1` gate `QrfEntryAnchor`, `1` `WireFenceBreach` + matching `metadata/breach_node_id`, `1` `LockedDoorBreach` + matching `metadata/breach_node_id`, HQ doorway clearances `>= 2.35m × >= 1.4m` (`metadata/chunk_id` set), `garrison-fuel-depot` (`InteriorThermiteTarget`) and `garrison-hq-dump` (`ExteriorPe8Target`) `ChunkAnchorNode`s, `>= 4` armoured sentry spawns (`patrol-*` / `sweep-*` distinct per `AGENTS.md`), `>= 2` `LootAnchor`s, `metadata/occupation_id` on Russian props, and zero `BoxMesh`, while `ParishSceneAssembler` registers `russian_garrison_poi` with `required: true`.
- **AC-2** — Given `RaidHost.tscn` booted headlessly in Godot `4.7.2-stable` .NET on Day 1 of a seeded Parish operation, when `NavigationServer3D.map_get_iteration_id` advances, then `russian_garrison_poi` is instantiated `>= 150m` XZ from `woodland_base`, its `metadata/occupation_id` barriers/vehicles/wire start `Visible == false` in dimmed Day-1 fog (while pre-war HQ masonry shell stays `Visible == true`), and `NavigationServer3D.map_get_path` returns continuous non-empty paths from `GarrisonQrfAnchor` to `Farmstead`, `RoadsideRelay`, the woodland OB standoff ring, and inside the Garrison HQ room (plus through the perimeter wire breach after `TryOpenBreachObstacle`).
- **AC-3** — Given that live headless `RaidHost.tscn` parish raid, when a loud contact fires near `Farmstead` (`> 85m` from `RoadsideRelay` and `RussianGarrison`) and the `25s` QRF countdown completes, then `RoadsideRelay` sentries remain `Patrolling`, `8` armoured `patrol-qrf-w1-1..8` units spawn on walkable navmesh at `GarrisonQrfAnchor` without clipping obstacles, and stepping physics advances the `8`-man QRF column southward along the parish road toward `Farmstead`.

## Tests

- `RussianGarrisonSceneTests.RussianGarrisonPoiChunk_authors_gate_breaches_HQ_lintel_sabotage_fixtures_occupation_tags_and_zero_BoxMesh` — verifies `RussianGarrisonPoiChunk.tscn` anchors (`QrfEntryAnchor`, `WireFenceBreach`, `LockedDoorBreach`, `garrison-fuel-depot`, `garrison-hq-dump`, `LootAnchor`s, distinct `patrol-*`/`sweep-*` IDs), `>= 2.35m × >= 1.4m` lintel clearances, `occupation_id` tags, `ParishSceneAssembler` `required: true` registration, and zero `BoxMesh` (`AC-1`).
- `RussianGarrisonSceneTests.Headless_RaidHost_mounts_RussianGarrison_routes_8_man_QRF_down_parish_road_and_keeps_distant_POIs_unalerted` — runs one batched headless Godot `4.7.2` `--script` (`HOME=/tmp/godot_home`, outside sandbox) verifying `>= 150m` OB-to-Garrison separation, Day-1 `occupation_id` fog hiding, `map_get_path` continuity from Garrison gate to all POIs/HQ/wire-breach, unalerted distant `RoadsideRelay` sentries on `Farmstead` contact, and `8`-man QRF spawning and marching down the parish road (`AC-2`, `AC-3`).

## Files

- `src/StayBehind/Scenes/Chunks/RussianGarrisonPoiChunk.tscn` (new)
- `src/StayBehind/Scripts/World/ParishSceneAssembler.cs` (register `russian_garrison_poi` in `BuildParishChunkSceneCatalog()`, set `required: true`, expose garrison gate/origin in `GetAssembledSummaryForTest()`, keep `< 450L`)
- `tests/StayBehind.Core.Tests/RussianGarrisonSceneTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Shared `28`-troop `GarrisonReserve` depletion across days, Comms/Fuel/HQ sabotage multipliers, `0`-troop sector victory, or `100%` OB bunker destruction (Phase 04).

## Notes

- **Gate & `parishWaveStaggerOffsets` alignment:** Author `RussianGarrisonPoiChunk.tscn` (`rotation = 180` in `ParishGenerator` on the north fringe `Z ≈ -86`, so local `+Z` or `-Z` after `180°` rotation faces south `+Z` toward town!) with a `>= 6.5m`-wide unobstructed gate apron around `QrfEntryAnchor` so all `8` staggered QRF spawn offsets land on clear road navmesh!
- **POI Patrol Anchor IDs (`AGENTS.md`):** Give `BivouacPatrolSpawn` anchors `patrol-1..4` and `SweepPatrolSpawn` anchors `sweep-1..4` so `CountPatrolIds` never renames campfire warmers.
- **Breached occupation obstacles (`AGENTS.md`):** On nodes carrying both `metadata/breach_node_id` and `metadata/occupation_id`, `TryOpenBreachObstacle` sets `metadata/breach_opened = true` so `OccupationVisibilityController` never re-shows opened wire/doors.

## Build note — 2026-11-19

### Tasks done
- Authored `src/StayBehind/Scenes/Chunks/RussianGarrisonPoiChunk.tscn` (`60m × 60m`, `[-30..30]`, `metadata/chunk_id = "russian_garrison_poi"`, zero `BoxMesh`) with an unobstructed `9m` road-facing main gate + `qrf-garrison-gate` `QrfEntryAnchor`, sandbagged guard posts (`metadata/occupation_id`), east flank `WireFenceBreach` (`breach-garrison-wire` + `occ-garrison-wire`), enterable `GarrisonHqBuilding` (`RoofCutawayController`, front & side doorway clearances `2.0m` wide × `2.5m` high, `LockedDoorBreach` side door `breach-garrison-door`), `garrison-fuel-depot` (`InteriorThermiteTarget`), `garrison-hq-dump` (`ExteriorPe8Target`), `loot-garrison-armoury` & `loot-garrison-stores` `LootAnchor`s, and `4` distinct armoured sentry spawns (`patrol-1..2`, `sweep-1..2`).
- Registered `ParishIds.RussianGarrisonPoiChunkId` in `ParishSceneAssembler.BuildParishChunkSceneCatalog()`, switched `PlaceChunk(..., blueprint.RussianGarrison, ..., required: true)`, and exposed `garrison_origin`, `garrison_qrf_anchor`, and `has_garrison_qrf_anchor` in `GetAssembledSummaryForTest()` (`src/StayBehind/Scripts/World/ParishSceneAssembler.cs`, `371` lines).
- Added `Interop.StageOperatorKeepPatrol` (`src/StayBehind.Core/Interop.fs`) and `SimulationHost.StageOperatorForCombatTest`, `GetPatrolPosition`, and `IsPatrolArmoured` (`src/StayBehind/Scripts/CoreBridge/SimulationHost.Queries.cs`, `373` lines) to support live headless QRF & patrol-posture checks without clearing `Patrol`.

### Tests added
- `tests/StayBehind.Core.Tests/RussianGarrisonSceneTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
  - `RussianGarrisonPoiChunk_authors_gate_breaches_HQ_lintel_sabotage_fixtures_occupation_tags_and_zero_BoxMesh` (`AC-1`)
  - `Headless_RaidHost_mounts_RussianGarrison_routes_8_man_QRF_down_parish_road_and_keeps_distant_POIs_unalerted` (`AC-2`, `AC-3`)

### Suite
- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Output: `Passed!  - Failed:     0, Passed:   349, Skipped:     0, Total:   349, Duration: 4 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan
- Added `Interop.StageOperatorKeepPatrol` (`src/StayBehind.Core/Interop.fs`) and `SimulationHost.StageOperatorForCombatTest` / `GetPatrolPosition` / `IsPatrolArmoured` (`src/StayBehind/Scripts/CoreBridge/SimulationHost.Queries.cs`) because existing `Interop.StageBreachOperator` sets `Patrol = Map.empty` and cannot be used when testing live distant POI patrol postures and `8`-man QRF spawning/movement in `RaidHost.tscn`.
- Authored `2` `BivouacPatrolSpawn` (`patrol-1..2`) and `2` `SweepPatrolSpawn` (`sweep-1..2`) anchors (`4` total, satisfying `>= 4`) in `RussianGarrisonPoiChunk.tscn` so Day-1 parish raids start with `12` living sentries (`6` Farmstead + `4` RoadsideRelay + `2` Garrison), leaving `8` capacity under `ParishMaxLivingActiveEnemies = 20` for all `8` Wave-1 QRF troopers to spawn.

### Follow-ups
- None.

### Tooling / Invariant candidates
- `Interop.StageBreachOperator` / `SimulationHost.StageOperatorForBreachTest` resets `Patrol = Map.empty`; headless tests inspecting live patrol postures or QRF waves must use `StageOperatorForCombatTest` (`StageOperatorKeepPatrol`).
- Keep total Day-1 `BivouacPatrolSpawn` count across mounted Parish POI chunks at `<= 12` (`6` Farmstead + `4` RoadsideRelay + `2` Garrison) so `ParishMaxLivingActiveEnemies` (`20`) always preserves capacity for an `8`-man Wave-1 QRF column.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RussianGarrisonSceneTests.RussianGarrisonPoiChunk_authors_gate_breaches_HQ_lintel_sabotage_fixtures_occupation_tags_and_zero_BoxMesh` |
| AC-2 | yes | `RussianGarrisonSceneTests.Headless_RaidHost_mounts_RussianGarrison_routes_8_man_QRF_down_parish_road_and_keeps_distant_POIs_unalerted` |
| AC-3 | yes | `RussianGarrisonSceneTests.Headless_RaidHost_mounts_RussianGarrison_routes_8_man_QRF_down_parish_road_and_keeps_distant_POIs_unalerted` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
