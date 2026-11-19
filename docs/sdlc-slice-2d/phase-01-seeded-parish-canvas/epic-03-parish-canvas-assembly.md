# Epic 03 — Parish Canvas Scene Assembly & Unified Navmesh Verification

**Phase:** 01 Seeded Parish Canvas & Multi-POI Village Tracer
**Goal:** Assemble the seeded `180m × 240m` parish ground, road ribbons, closed BUA house shells/hedges, and placed `WoodlandBase` + `Farmstead` + `RoadsideRelay` chunks under `RaidHost/NavigationRegion3D` with unified runtime navmesh baking and headless Godot verification.
**Done criteria covered:** DC-5, DC-6

## Behaviour

When `RaidHost.tscn` boots with an active Parish operation on `OperationSession` (or an explicit parish seed), `ParishSceneAssembler` builds one `180m × 240m` `GroundBody` (`Terrain` layer), stamps raised/flush road surface ribbons (`Y = +0.02m`), closed UK house shells (`Obstacles` layer), and garden hedges (`Cover` layer) from `ParishGeometryBuilder` (zero `BoxMesh`), instantiates `WoodlandBaseChunk`, `FarmsteadPoiChunk`, and `RoadsideRelayPoiChunk` at their blueprint transforms with child `GroundBody` nodes disabled and breach metadata namespaced (`<instanceId>:<breachId>`), bakes one unified `NavigationRegion3D` mesh, and configures `180m × 240m` bounds on `IsometricCameraRig` and `FogOfWarRenderer`. Squadmates climb out of the woodland hatch, navigate around BUA shells along roads/lanes to both POIs, breach namespaced fences/doors, and extract back down the hatch across multi-day sorties while legacy `MapRecipe` routes continue using `RaidSceneAssembler` unchanged.

## Acceptance criteria

- **AC-1** — Given `ParishSceneAssembler.cs`, `ParishGeometryBuilder.cs`, and `RaidHost.tscn`, when source and scene text are scanned, then zero `"BoxMesh"` strings appear, `RaidSceneAssembler.cs` remains bound and functional for legacy `MapRecipe` routes, and every modified/added `.cs` file stays below `600` lines.
- **AC-2** — Given a seeded `ParishBlueprintDto` assembled inside `RaidHost.tscn`, when child POI chunks (`WoodlandBaseChunk`, `FarmsteadPoiChunk`, `RoadsideRelayPoiChunk`) are instantiated under `NavigationRegion3D`, then each child chunk's local `GroundBody` mesh and `CollisionShape3D` are disabled in favour of the unified `180m × 240m` parish `GroundBody`, and child `metadata/breach_node_id` tags are prefixed with `<instanceId>:` so `TryOpenBreachObstacle("<instanceId>:<breachId>")` opens only the targeted POI's obstacle and re-bakes navigation.
- **AC-3** — Given `RaidHost.tscn` booted headlessly in Godot `4.7.2-stable` .NET on a seeded parish operation, when `NavigationServer3D.map_get_iteration_id` advances past its pre-load value, then `IsometricCameraRig` and `FogOfWarRenderer` hold `[-90..90] × [-120..120]` bounds (`360 × 480` fog cells), `NavigationServer3D.map_get_path` returns non-empty continuous paths from the woodland OB spawn to both `Farmstead` and `RoadsideRelay` approach points, and path segments route around (never inside) closed BUA house shell `StaticBody3D` footprints.
- **AC-4** — Given an active `14`-day Parish operation on `OperationSession`, when `RaidHost` boots on Day 1, resolves an extraction back to `HideoutScreen`, advances to Day 2, and boots `RaidHost` again, then both sorties assemble the identical `ParishBlueprint` coordinates and preserve Day-1 looted container state across the roundtrip.

## Tests

- `ParishCanvasAssemblyTests.Parish_assembler_and_scenes_contain_zero_BoxMesh_and_suppress_duplicate_child_GroundBody` — verifies zero `BoxMesh`, `< 600L` file limits, legacy `RaidSceneAssembler` preservation in `RaidHost.tscn`, child `GroundBody` suppression helper, and namespaced `breach_node_id` rewriting (`AC-1`, `AC-2`).
- `ParishCanvasAssemblyTests.Headless_RaidHost_assembles_seeded_parish_bakes_unified_navmesh_and_routes_around_BUA_shells_to_both_POIs` — runs a single batched headless Godot `4.7.2` `--script` (`HOME=/tmp/godot_home`, outside sandbox) verifying `180m × 240m` camera/fog bounds, `map_get_iteration_id` sync, valid `map_get_path` routes from the woodland hatch to both POIs, BUA shell obstacle avoidance, namespaced breach re-bake, and Day 1 → Day 2 roundtrip coordinate/container persistence (`AC-2`, `AC-3`, `AC-4`).

## Files

- `src/StayBehind/Scripts/World/ParishSceneAssembler.cs` (new, `< 380L`)
- `src/StayBehind/Scripts/World/RaidSceneAssembler.cs` (delegate or expose shared `EnsureUnifiedNavigationMesh` / `TryOpenBreachObstacle` helper while keeping `< 400L`)
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (route parish operations through `ParishSceneAssembler` while preserving legacy `RaidSceneAssembler` fallback)
- `src/StayBehind/Scenes/Maps/RaidHost.tscn` (attach `ParishSceneAssembler` sibling node outside `NavigationRegion3D`)
- `tests/StayBehind.Core.Tests/ParishCanvasAssemblyTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Pre-filled Day-1 `_exploredGrid = 1.0f` town fog or `occupation_only` visibility gating (Phase 02).
- `ScavengeCottageChunk.tscn`, `RussianGarrisonPoiChunk.tscn`, `FieldStashes`, `8`-man QRF waves, or `28`-troop `GarrisonReserve` (Phases 02–04).

## Notes

- **Zero `BoxMesh` (`CONTEXT.md`):** Build closed BUA house walls and roofs from `ArrayMesh` (6-quad closed shell + gabled roof) or `PrismMesh` / `QuadMesh`, road ribbons from `ArrayMesh` / `QuadMesh` at `Y = +0.02m`, and hedges from `ArrayMesh` / `PrismMesh` (`BoxShape3D` Jolt colliders on `Obstacles` = layer `4u` and `Cover` = layer `16u` are allowed; only `BoxMesh` is forbidden). Register BUA house shells with `BuildingOcclusionController`-compatible structure or mark closed exterior shells appropriately so soldiers behind tall roofs remain readable!
- **Headless Godot .NET rules (`AGENTS.md` & `CONTEXT.md`):**
  - Run `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <script.gd>` with `BypassSandbox: true` and `HOME=/tmp/godot_home`.
  - Use explicit static GDScript type annotations on every `var`, parameter, and return type.
  - Wait until `NavigationServer3D.map_get_iteration_id` strictly increases above its pre-load value before asserting `NavigationServer3D.map_get_path`.
  - Keep `RaidSceneAssembler.cs` attached on `RaidHost.tscn` (`NavStitchSpikeTests` asserts `"RaidSceneAssembler.cs"` in `RaidHost.tscn`!).

## Build note — 2026-11-19

- **Tasks completed:**
  - Implemented `src/StayBehind/Scripts/World/ParishSceneAssembler.cs` (328 lines, zero `BoxMesh`) to assemble seeded `180m × 240m` `ParishBlueprintDto` geometry (`GroundBody` on layer `1`, road ribbons at `Y = +0.02m`, `ArrayMesh` + `PrismMesh` closed BUA house shells on layer `4` under a `BuildingOcclusionController`-compatible `ParishBuaShells` group, and `ArrayMesh` hedges on layer `16`), instantiate `WoodlandBaseChunk`, `FarmsteadPoiChunk`, and `RoadsideRelayPoiChunk` with suppressed child `Ground`/`GroundBody` nodes and `<instanceId>:`-prefixed `breach_node_id` metadata, bake unified `NavigationRegion3D`, and configure `IsometricCameraRig` + `FogOfWarRenderer` bounds.
  - Refactored `src/StayBehind/Scripts/World/RaidSceneAssembler.cs` (308 lines) to expose `EnsureUnifiedNavigationMesh` and `TryOpenBreachObstacleInRegion` and skip legacy `RecipePath` assembly when `ParishSceneAssembler.ShouldAssembleParishForSession` is active.
  - Updated `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (421 lines), `SimulationHost.Queries.cs` (318 lines), `OperationSession.cs` (377 lines), and `src/StayBehind/Scenes/Maps/RaidHost.tscn` to route parish sessions through `ParishSceneAssembler`, dispatch namespaced `BreachOpened` obstacles to `ParishSceneAssembler.TryOpenBreachObstacle`, and expose Variant-safe headless test helpers.
  - Fixed `tests/StayBehind.Core.Tests/ParishCanvasAssemblyTests.fs` to read headless Godot stdout/stderr asynchronously before `WaitForExit(45_000)` with process-tree kill on timeout, and stage `"soldier-1"` (the `BoltCutters` operator) for the wire-fence breach assertion.
- **Tests added (2):**
  - `ParishCanvasAssemblyTests.Parish_assembler_and_scenes_contain_zero_BoxMesh_and_suppress_duplicate_child_GroundBody`
  - `ParishCanvasAssemblyTests.Headless_RaidHost_assembles_seeded_parish_bakes_unified_navmesh_and_routes_around_BUA_shells_to_both_POIs`
- **Suite result:** `/usr/local/share/dotnet/dotnet build StayBehind.sln` (0 warnings, 0 errors) and `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` — `Passed! - Failed: 0, Passed: 333, Skipped: 0, Total: 333`.
- **Deviations from plan:**
  - Added Variant-safe headless verification helpers on `OperationSession.cs` (`StartParishSeededRaidForTest`, `GetOperationDayForTest`, `QueueParishRaidForTest`) and `SimulationHost.Queries.cs` (`FinishHatchAndStepForTest`, `GetTacticalFixturePosition`, `GetLootNodePosition`, `GetLootNodeItemCount`, `EnqueueExtractAllForTest`) alongside `ParishSceneAssembler.GetAssembledSummaryForTest()` so the batched headless Godot script can drive and verify multi-day roundtrip, breach re-bake, and pathing end-to-end.
  - Switched the wire-fence breach test operator in `ParishCanvasAssemblyTests.fs` from `"soldier-2"` (`EntryToolKind.None`) to `"soldier-1"` (`EntryToolKind.BoltCutters`), matching `Loadout.presetForSoldier`.

### Tooling / Invariant candidates

- **Async stdout/stderr on headless Godot `Process` tests:** Always call `StandardOutput.ReadToEndAsync()` / `StandardError.ReadToEndAsync()`, then `WaitForExit(timeoutMs)` with `Kill(true)` on timeout before reading task results so a non-exiting Godot process fails cleanly instead of deadlocking the pipe.
- **Parish `BuildingOcclusionController` shell grouping:** Procedural BUA house shells (`StaticBody3D` on layer `4`) placed under a parent container carrying `metadata/chunk_id` are discovered automatically by `BuildingOcclusionController.DiscoverBuildings()` without modifying occlusion discovery code.


---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishCanvasAssemblyTests.Parish_assembler_and_scenes_contain_zero_BoxMesh_and_suppress_duplicate_child_GroundBody` |
| AC-2 | yes | `ParishCanvasAssemblyTests.Parish_assembler_and_scenes_contain_zero_BoxMesh_and_suppress_duplicate_child_GroundBody`, `ParishCanvasAssemblyTests.Headless_RaidHost_assembles_seeded_parish_bakes_unified_navmesh_and_routes_around_BUA_shells_to_both_POIs` |
| AC-3 | yes | `ParishCanvasAssemblyTests.Headless_RaidHost_assembles_seeded_parish_bakes_unified_navmesh_and_routes_around_BUA_shells_to_both_POIs` |
| AC-4 | yes | `ParishCanvasAssemblyTests.Headless_RaidHost_assembles_seeded_parish_bakes_unified_navmesh_and_routes_around_BUA_shells_to_both_POIs` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
