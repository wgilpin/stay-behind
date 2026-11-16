# Test plan — Phase 03 Stitched Rural Routes

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `PresenterInputSplitTests.ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts` | automated |
| DC-2 | `MultiChunkOcclusionAndPlannerTests.FogOfWarRenderer_StaticBake_samples_multiple_HeightMapShapes_within_local_footprints_fixing_ISS_1` and `MultiChunkOcclusionAndPlannerTests.BuildingOcclusionController_discovers_cutaway_and_obstacle_buildings_inside_instanced_chunks_without_fading_chunk_roots_or_floors` | automated |
| DC-3 | `MultiChunkOcclusionAndPlannerTests.RaidLayoutPlanner_merges_three_chunk_routes_preserving_POI_campfire_northernmost_retreat_exit_and_unique_patrol_ids` | automated |
| DC-4 | `StitchedRuralRoutesTests.HedgerowLane_FarmsteadPoi_and_RoadsideRelayPoi_chunks_enforce_flat_seams_235m_doorways_zero_BoxMesh_and_three_chunk_recipe_bounds` (plus batched headless Godot 4.7 `--script` runtime navmesh & interior doorway pathfinding check across both `60m × 180m` routes during Epic 03 build) | automated |
| DC-5 | `StitchedRuralRoutesTests.SiteManifest_routes_Farmstead_and_RoadsideRelay_through_RaidHost_recipes_and_completes_scavenge_relay_rig_and_woodland_extract_victory` | automated |
| DC-6 | Manual step (backed by `StitchedRuralRoutesTests.SiteManifest_routes_Farmstead_and_RoadsideRelay_through_RaidHost_recipes_and_completes_scavenge_relay_rig_and_woodland_extract_victory`): 1. Run `/usr/local/share/dotnet/dotnet build StayBehind.sln`, then launch `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`. 2. On `HideoutScreen` (`DAY 1 / 7`, `TARGET SITE: Farmstead`), click `LAUNCH RAID` to boot the `60m × 180m` `WoodlandBase → HedgerowLane → FarmsteadPoi` corridor in `RaidHost.tscn`; pan north (`Z ≈ -120`), advance through the hedgerow lane, cache bergens (`B`), enter `BarnOutbuilding` (`>= 2.35m` doorway) to verify roof cutaway + opaque stone floor, loot `DemoParts` + `RelayCodes`, re-shoulder bergens, and extract back at `WOODLAND BASE` (`Z ≈ +24`). 3. On `DAY 2 / 7`, click `CYCLE SITE` to select `Roadside Relay`, launch into `WoodlandBase → HedgerowLane → RoadsideRelayPoi`, enter `RoadsidePharmacy` to verify roof cutaway + opaque concrete floor, rig `Comms Relay` (`4.0s` bar starting `QRF` countdown), sprint back across both chunk seams into `WOODLAND BASE`, click `RETURN TO HIDEOUT`, and confirm `OPERATION COMPLETE — RELAY DESTROYED`. | manual |
| DC-7 | `StitchedRuralRoutesTests.Standalone_FarmsteadSlice1_RoadsideRelay_and_WoodlandApproach_contracts_remain_green` plus the full existing `StayBehind.Core.Tests` suite | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

For headless Godot 4.7 verification and manual desktop walkthrough:

```sh
/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind
```

## Test data

Inline `MapRecipe` JSON and `ChunkDescriptor` fixtures, pure-F# `OperationState` / `SimulationState` / `RaidMapDefinition` scenarios, `StayBehindAssemblyContext` collectible reflection checks against `StayBehind.dll`, `.tscn` / `.glb` doorway and collar inspection, and `Data/MapRecipes/farmstead_route.json` + `Data/MapRecipes/roadside_relay_route.json`. No database, network, or external services required.
