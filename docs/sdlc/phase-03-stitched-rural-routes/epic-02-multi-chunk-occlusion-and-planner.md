# Epic 02 — Multi-Chunk Building Occlusion, Heightmap Fog (`ISS-1`) & 3-Chunk Planner

**Phase:** 03 Stitched Rural Routes
**Goal:** Fix `ISS-1` multi-heightmap fog baking, enable recursive child-chunk building discovery in `BuildingOcclusionController`, and harden `RaidLayoutPlanner` 3-chunk anchor merging.
**Done criteria covered:** DC-2, DC-3, DC-7

## Behaviour

After this epic, `FogOfWarRenderer.StaticBake.cs` collects every `HeightMapShape3D` collider across stitched chunks and samples each strictly inside its world/local XZ bounds instead of clamping a single heightmap across the entire multi-chunk fog grid (resolving `ISS-1`). `BuildingOcclusionController.DiscoverBuildings` recursively locates individual cutaway building roots (parents of `RoofCutawayController`) and standalone obstacle `StaticBody3D` buildings inside instanced child chunks under `NavigationRegion3D`—never mistaking a `Node3D` chunk root or `TerrainLayer` body for a building—preserving `ISS-26` transparency and `ISS-32` opaque split floors. Meanwhile, `RaidLayoutPlanner` cleanly merges 3+ chunk recipes without duplicate patrol ID collisions or intermediate connector chunks overriding the destination POI's `Campfire` and northernmost `RetreatExit`.

## Acceptance criteria

- **AC-1** — Given a stitched `FogGridLayout` (`[-30..30] × [-150..30]`) containing a flat `Y = 0.0m` chunk at `Z = [-30..30]` and one or two `HeightMapShape3D` chunks at `Z = [-90..-30]` (`Y = +1.2m`) and `Z = [-150..-90]` (`Y = +2.4m`), when `FogOfWarRenderer` bakes static terrain heights, then each heightmap writes only cells inside its own XZ footprint (leaving `Z = [-30..30]` free for flat-collider sampling at `Y = 0.0m`), and `ISS-1` is marked `fixed` in `docs/sdlc/issues.md`.
- **AC-2** — Given a `NavigationRegion3D` hierarchy containing instanced chunk `Node3D`s (`woodland_base`, `hedgerow_lane`, `farmstead_poi`) where `farmstead_poi` holds `Ground` (`TerrainLayer`), `BarnOutbuilding` (`RoofCutawayController` + `WallsBody`), and `FarmShed` (`ObstacleLayer` `StaticBody3D`), when `BuildingOcclusionController.DiscoverBuildings` runs, then `TrackedBuildingCount` tracks `BarnOutbuilding` and `FarmShed` individually (not `farmstead_poi` or `Ground` or tree trunks if excluded/scoped to buildings, or keeping standalone `FarmsteadSlice1` / `RoadsideRelay` direct-child discovery identical) while keeping `BarnOutbuilding`'s split floor opaque (`ISS-32`).
- **AC-3** — Given a 3-chunk `MapRecipe` (`woodland_base` → `connector` → `poi` at `Z = 0, -60, -120`) where both `connector` and `poi` declare `PatrolSpawn`, `Campfire`, and `RetreatExit` anchors, when `RaidLayoutPlanner.Plan` builds `RaidMapDefinitionDto`, then all patrol spawn IDs in `RaidMapDefinitionDto` are unique (disambiguating any colliding IDs by chunk `instanceId`), `CampfirePosition` resolves to the northern/destination POI chunk's campfire (or explicit `isPrimaryPoi` chunk), and `RetreatExits[0]` prioritizes the northernmost/destination POI exit (`Z = -146`) so broken POI patrols flee off the far edge rather than stopping mid-map.
- **AC-4** — Given `FogOfWarRenderer*.cs`, `BuildingOcclusionController*.cs`, and `RaidLayoutPlanner.cs`, when line counts and the full `StayBehind.Core.Tests` suite run, then every modified `.cs` file stays `< 750` lines and all existing fog, building-occlusion, and Phase 01–02 layout planner tests remain green.

## Tests

- `MultiChunkOcclusionAndPlannerTests.FogOfWarRenderer_StaticBake_samples_multiple_HeightMapShapes_within_local_footprints_fixing_ISS_1` — proves `AC-1`.
- `MultiChunkOcclusionAndPlannerTests.BuildingOcclusionController_discovers_cutaway_and_obstacle_buildings_inside_instanced_chunks_without_fading_chunk_roots_or_floors` — proves `AC-2`.
- `MultiChunkOcclusionAndPlannerTests.RaidLayoutPlanner_merges_three_chunk_routes_preserving_POI_campfire_northernmost_retreat_exit_and_unique_patrol_ids` — proves `AC-3` and `AC-4`.

## Files

- `docs/sdlc/issues.md`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs`
- `src/StayBehind/Scripts/Presentation/BuildingOcclusionController.cs`
- `src/StayBehind/Scripts/World/MapRecipeLoader.cs`
- `src/StayBehind/Scripts/World/RaidLayoutPlanner.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/MultiChunkOcclusionAndPlannerTests.fs`

## Out of scope

Authoring `HedgerowLaneChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` or changing `SiteManifest` routes (`Epic 03`), and splitting `ActorPresenter` / `CommandController` / `TacticalHud` / `HideoutScreenController` (`Epic 01`).

## Notes

- Keep `"HeightMapShape3D"`, `"EnsureStaticOcclusionBaked"`, `"HasGridLos("`, `"PhysicsRayQueryParameters3D"`, `"TerrainLayer"`, and `"ObstacleLayer"` present in `FogOfWarRenderer.cs` (`ShadersAtmosphereTests` scans raw `FogOfWarRenderer.cs` text).
- In `BuildingOcclusionController.DiscoverBuildings()`, note that `WoodlandBaseChunk.tscn` places `StaticBody3D` conifer trees (`TreeSouthFlankW`, etc. under `WoodlandTrees`) on `ObstacleCollisionLayer = 4`! Ensure recursive discovery inside chunks either skips nodes under `*Trees*` / `no_building_occlusion` metadata or walks `NavigationRegion3D` children + direct children of `chunk_id`-tagged chunk roots (matching legacy direct-child behaviour on `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn`!). Walking direct children of any node carrying `chunk_id` metadata (plus direct children of `NavigationRegion3D` when no `chunk_id` is present) is super clean because inside `FarmsteadPoiChunk` / `RoadsideRelayPoiChunk`, `BarnOutbuilding`, `FarmShed`, and `RoadsidePharmacy` are direct children of the chunk root while `WoodlandTrees` is a `Node3D` container without `RoofCutawayController` or `StaticBody3D`!

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- **Slice 1 (AC-1, `ISS-1`):** Updated `FogOfWarRenderer.cs` (`EnsureStaticOcclusionBaked`) and `FogOfWarRenderer.StaticBake.cs` (`CollectStaticCollidersRecursive`, `SampleHeightMapGrid`, `SampleHeightMapCore`, `BakeHeightMapsIntoGrid`, `HeightMapSliceInput`) to collect all `HeightMapShape3D` terrain colliders across stitched chunks and sample each strictly within its own local XZ footprint (`FootprintEpsilon = 1e-3f`), leaving flat-collider regions free for `BakeTerrainHeightsFromPhysics`. Marked `ISS-1` as `fixed` in `docs/sdlc/issues.md` while keeping all `ShadersAtmosphereTests` source-scan tokens in `FogOfWarRenderer.cs`.
- **Slice 2 (AC-2):** Updated `BuildingOcclusionController.cs` (`public void DiscoverBuildings()`) and added `BuildingOcclusionController.Discovery.cs` (`BuildingHierarchyNode`, `ShouldExcludeFromBuildingOcclusion`, `DiscoverBuildingNames`, shared `CollectBuildingCandidates<TNode>`) so chunk roots tagged with `chunk_id` metadata expose their direct building children individually while skipping `*Trees*` / `Tree*` / `no_building_occlusion` nodes and preserving legacy direct-child discovery and `ISS-32` opaque floor splitting.
- **Slice 3 (AC-3, AC-4):** Added `IsPrimaryPoi` to `MapRecipeChunkPlacement` and JSON parsing in `MapRecipeLoader.cs`; updated `RaidLayoutPlanner.cs` to validate at most one `isPrimaryPoi` chunk, disambiguate colliding patrol IDs across chunks using `instanceId`, resolve `CampfirePosition` / `CommsRelayPosition` from the explicit `isPrimaryPoi` or northernmost/destination POI chunk, and sort `RetreatExits` so `RetreatExits[0]` prioritizes the primary POI / northernmost far-edge exit.

### Tests added

- `tests/StayBehind.Core.Tests/MultiChunkOcclusionAndPlannerTests.fs`:
  - `MultiChunkOcclusionAndPlannerTests.FogOfWarRenderer_StaticBake_samples_multiple_HeightMapShapes_within_local_footprints_fixing_ISS_1`
  - `MultiChunkOcclusionAndPlannerTests.BuildingOcclusionController_discovers_cutaway_and_obstacle_buildings_inside_instanced_chunks_without_fading_chunk_roots_or_floors`
  - `MultiChunkOcclusionAndPlannerTests.RaidLayoutPlanner_merges_three_chunk_routes_preserving_POI_campfire_northernmost_retreat_exit_and_unique_patrol_ids`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   225, Skipped:     0, Total:   225, Duration: 270 ms - StayBehind.Core.Tests.dll (net10.0)`
- Headless Godot 4.7 check (`HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script .../verify_epic02.gd`) -> `HEADLESS_DISCOVER_BUILDINGS_OK count=2 opaque_floor=ShellVisual_OpaqueFloor` (exit 0)

### Deviations from the plan

- Added `src/StayBehind/Scripts/Presentation/BuildingOcclusionController.Discovery.cs` as a `partial` class file (within the `BuildingOcclusionController*.cs` scope of AC-4) so `BuildingOcclusionController.cs` stays at 709 lines (`< 750`).
- Exposed pure-C# static entry points (`FogOfWarRenderer.BakeHeightMapsIntoGrid` + `HeightMapSliceInput`, `BuildingOcclusionController.DiscoverBuildingNames` + `BuildingHierarchyNode`) so xUnit reflection tests exercise the production footprint-filtering and chunk-discovery logic directly without requiring a live Godot native host, complemented by a headless Godot 4.7 `--script` run verifying `DiscoverBuildings()` and `ShellVisual_OpaqueFloor` creation on an instanced 3-chunk `NavigationRegion3D` tree.

### Follow-ups

- Author `HedgerowLaneChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` and wire 3-chunk recipes in `Epic 03`.

### Tooling / Invariant candidates

None.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `MultiChunkOcclusionAndPlannerTests.FogOfWarRenderer_StaticBake_samples_multiple_HeightMapShapes_within_local_footprints_fixing_ISS_1` |
| AC-2 | yes | `MultiChunkOcclusionAndPlannerTests.BuildingOcclusionController_discovers_cutaway_and_obstacle_buildings_inside_instanced_chunks_without_fading_chunk_roots_or_floors` |
| AC-3 | yes | `MultiChunkOcclusionAndPlannerTests.RaidLayoutPlanner_merges_three_chunk_routes_preserving_POI_campfire_northernmost_retreat_exit_and_unique_patrol_ids` |
| AC-4 | yes | `MultiChunkOcclusionAndPlannerTests.RaidLayoutPlanner_merges_three_chunk_routes_preserving_POI_campfire_northernmost_retreat_exit_and_unique_patrol_ids` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
