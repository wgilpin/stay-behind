# Test plan — Phase 05 UK Rural Environment

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `RuralEnvironmentTests.StayBehind_Core_and_Interop_remain_unmodified_from_Phase_04_baseline` and `RuralEnvironmentTests.FarmsteadSlice1_replaces_flat_ground_box_with_sculpted_sunken_lane_terrain_and_baked_navmesh` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Pan and zoom across the southern sunken lane and central pasture; confirm sculpted UK grass/mud terrain (`StandardMaterial3D`) renders with the sunken lane visibly recessed between raised earth banks and zero greybox `Ground` slab. 3. Select `soldier-1`, press `B` to cache bergens beside the sunken-lane bank (`[COV]`), then right-click up out of the sunken lane onto the field; confirm `soldier-1`, `BergenStashActor`, patrol troops, and shot tracers follow terrain elevation smoothly without floating or sinking and `soldier-1` transitions cleanly back to `Hold` on arrival. | manual |
| DC-3 | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind` and inspect the northern/eastern/western hawthorn hedgerows and dry-stone farmyard walls; confirm modular low-poly `GridMap` meshes and `StandardMaterial3D` textures replace all six greybox boxes while keeping tactical flanking gaps open. 2. Order a soldier to halt beside a dry-stone wall or hedgerow within sight of a patrol member and confirm `[COV]` (`CoverGrade.Partial`) engages and `Standing` shots clear the top. 3. Press `C` to kneel behind the wall/hedgerow and confirm enemy sightline breaks (`HasLineOfSight = false`), then order `MoveTo` through a hedgerow gap and confirm smooth `NavigationRegion3D` routing. | manual |
| DC-5 | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_buildings_with_glb_structures_walkable_doorway_and_Area3D_roof_cutaway` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind` and confirm low-poly `.glb` UK farm shed and single-storey outbuilding models render with their roofs visible at mission start and block ground-eye sightlines to northern patrols while `"drone"` (`Q`) still spots patrols overhead. 2. Select a living squad soldier and right-click inside the cutaway outbuilding footprint (or outside its doorway and then onto the interior floor); confirm the soldier walks through the doorway, the roof cuts away immediately on `Area3D` entry, left-clicking the soldier and right-clicking interior floor points work without roof occlusion, and walking all living squadmates back outside restores the roof. | manual |
| DC-7 | `RuralEnvironmentTests.Completed_FarmsteadSlice1_has_zero_greybox_environment_boxes_and_keeps_all_Slice1_spawns_and_waypoints_on_navmesh` | automated |
| DC-8 | Manual step: 1. Run `godot --path src/StayBehind` in a desktop window and verify rural UK `.glb` prop dressing (gates/fencing/yard props), overcast UK lighting/shadows, and crisp actor/cover readability across the map. 2. Visually inspect `TopLeft`, `TopRight`, `BottomLeft` (with a soldier selected), and `BottomRight` `TacticalHud` panels to confirm zero text clipping, zero panel overlap, and unimpeded left/right world clicks (`ISS-1`). 3. Play a full Slice 1 tactical run — cache bergens (`B`), scout by quadcopter (`Q`/`G`), cycle weather (`V`), flank through hedgerows/walls and the cutaway outbuilding to rout >50% of the patrol, and extract (`E`) to `MISSION COMPLETE — EXTRACTED`. | manual |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
dotnet test tests/StayBehind.Core.Tests
```

For manual desktop verification of the Godot 4.7.2 shell:

```sh
godot --path src/StayBehind
```

## Test data

 Headless automated tests in `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs` inspect the live repository files directly (`src/StayBehind.Core/*.fs` SHA-256 baseline hashes, compiled `StayBehind.Core` assembly references, binary glTF 2.0 `.glb` chunk headers/meshes under `src/StayBehind/Assets/Environment/`, `.tres` `MeshLibrary`/`StandardMaterial3D` resources, and `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` node hierarchy, collision layers `1`/`4`/`16`, `Area3D` bindings, and baked `NavigationMesh` polygon geometry against `Interop.DefaultSlice1Config()` coordinates) without launching Godot.
