# Test plan — Phase 01 Seeded Parish Canvas & Multi-POI Village Tracer

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `ParishBlueprintCoreTests.CreateNewParishWithSeed_generates_180x240_non_overlapping_POIs_roads_BUA_shells_and_preserves_legacy_CreateNew` | automated |
| DC-2 | `ParishBlueprintCoreTests.ParishGenerator_is_seed_deterministic_and_freezes_blueprint_across_multi_day_raid_folds` | automated |
| DC-3 | `ParishBlueprintCoreTests.Multi_POI_parish_raid_fold_namespaces_containers_persists_both_POIs_and_keeps_14_day_operation_active_on_relay_rig` + `ParishSessionAndPlannerTests.ParishLayoutPlanner_namespaces_multi_POI_anchors_and_patrol_IDs_without_collision` | automated |
| DC-4 | `ParishSessionAndPlannerTests.OperationSession_and_SimulationHost_partials_stay_under_600_lines_and_route_14_day_parish_vs_legacy_7_day_operations` + `HideoutScreenTests` | automated |
| DC-5 | `ParishSessionAndPlannerTests.ParishGeometryBuilder_emits_road_shell_and_hedge_specs_with_zero_BoxMesh` + `ParishCanvasAssemblyTests.Parish_assembler_and_scenes_contain_zero_BoxMesh_and_suppress_duplicate_child_GroundBody` | automated |
| DC-6 | `ParishCanvasAssemblyTests.Headless_RaidHost_assembles_seeded_parish_bakes_unified_navmesh_and_routes_around_BUA_shells_to_both_POIs` (headless Godot `--script` + reflection) | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Headless Godot `180m × 240m` parish assembly, unified navmesh & Jolt collider verification (Epic 03):

```sh
HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <verification_script.gd>
```

## Test data

- Deterministic `uint32` seeds (`1u..25u` sweep for non-overlap/bounds invariants) exercising `ParishGenerator.generate` and `Operation.createNewParishWithSeed` in pure F#.
- Inline and extracted `ChunkDescriptor` fixtures for `woodland_base`, `farmstead_poi`, and `roadside_relay_poi` passed to `ParishLayoutPlanner` and `StayBehindAssemblyContext` reflection tests.
- Live `RaidHost.tscn` assembled from a seeded `ParishBlueprintDto` inside headless Godot `4.7.2-stable` .NET (`HOME=/tmp/godot_home`) verifying `NavigationServer3D.map_get_iteration_id` and `NavigationServer3D.map_get_path`.
