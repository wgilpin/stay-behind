# Test plan — Phase 01 Navigation Stitching Spike & Chunk Tracer

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `RaidMapContractsTests.CreateScenarioFromMapDefinition_seeds_spawns_waypoints_retreat_exit_and_bounds_without_hardcoded_presets` | automated |
| DC-2 | `RaidMapContractsTests.MapRecipeLoader_and_RaidLayoutPlanner_compose_stitched_bounds_and_rotated_world_anchors` and `RaidMapContractsTests.RaidLayoutPlanner_rejects_unknown_chunks_socket_mismatches_and_missing_or_non_woodland_base_entrance` | automated |
| DC-3 | `DynamicMapBoundsTests.SpatialSensorService_partial_files_stay_under_750_lines_and_cull_distant_sightlines_while_preserving_30m_bergen_and_drone_envelopes` | automated |
| DC-4 | `DynamicMapBoundsTests.FogOfWarRenderer_partial_files_stay_under_750_lines_and_allocate_non_square_half_meter_grid_and_shader_bounds` and `DynamicMapBoundsTests.IsometricCameraRig_ConfigureMapBounds_expands_stitched_pan_clamps_and_preserves_legacy_defaults` | automated |
| DC-5 | `NavStitchSpikeTests.WoodlandBase_and_RuralApproach_chunks_enforce_flat_seam_collars_woodland_concealment_zero_BoxMesh_and_ADR_0003_nav_contract` (plus batched headless Godot 4.7 `--script` seam pathfinding & `TerrainLayer` raycast check run during Epic 03 build) | automated |
| DC-6 | Manual step (backed by `NavStitchSpikeTests.RaidHost_tscn_and_RaidSceneAssembler_boot_stitched_woodland_approach_recipe_and_step_across_seam`): 1. Run `/usr/local/share/dotnet/dotnet build StayBehind.sln`, then launch `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind Scenes/Maps/RaidHost.tscn`. 2. Pan the camera with `WASD` from the southern woodland base (`Z ≈ +20`) across the `Z = -30` seam to the northern rural approach (`Z ≈ -80`) and confirm camera clamping covers the full `60m × 120m` corridor. 3. Select all four squadmates inside the woodland clearing, right-click north of the seam (`Z < -45`), unpause (`Space`), and confirm soldiers walk smoothly across the `Z = -30` chunk boundary with no ridge snagging and circular (`1:1`, undistorted) fog-of-war sight circles clearing ahead of them. | manual |
| DC-7 | `RaidMapContractsTests.Core_remains_engine_free_and_PlayerCommandKind_stays_at_14_cases` and `NavStitchSpikeTests.Standalone_FarmsteadSlice1_and_RoadsideRelay_preserve_legacy_boot_and_bounds` plus the full existing `StayBehind.Core.Tests` suite | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

For headless Godot 4.7 scene/navmesh verification and manual desktop walkthrough:

```sh
/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind Scenes/Maps/RaidHost.tscn
```

## Test data

Inline pure-F# `RaidMapDefinition`, `MapBounds`, and `SimulationSnapshotDto` fixtures, inline JSON `MapRecipe` payloads, `StayBehindAssemblyContext` collectible reflection checks against compiled `StayBehind.dll`, and `.tscn`/`.glb` geometry/navmesh inspection in `StayBehind.Core.Tests`—plus `src/StayBehind/Data/MapRecipes/spike_woodland_approach.json` for `RaidHost.tscn`. No database, network, or external services required.
