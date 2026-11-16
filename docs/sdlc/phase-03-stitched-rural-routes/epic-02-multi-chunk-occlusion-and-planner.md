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
