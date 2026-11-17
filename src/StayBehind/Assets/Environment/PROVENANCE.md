# Environment Asset Provenance (CC0 / Procedural Godot `GltfDocument`)

All modular `.glb` environment kit assets in `src/StayBehind/Assets/Environment/` were generated procedurally inside the repository using Godot `4.7.2-stable` `GLTFDocument` + `SurfaceTool` (zero external third-party meshes or textures) and are dedicated to the public domain (CC0 1.0):

- `uk_terrain.glb` — sculpted UK pasture & recessed southern sunken-lane terrain mesh (Epic 01)
- `sunken_lane_bank.glb` — sculpted UK earthen sunken-lane bank mesh (Epic 01)
- `uk_hedgerow_segment.glb` — 1m modular low-poly UK hawthorn hedgerow segment (`1.60m` height above local base with `-0.35m` foundation plinth, Epic 02)
- `uk_stone_wall_segment.glb` — 1m modular low-poly UK dry-stone wall segment (`1.20m` height above local base with coping stones and `-0.35m` foundation plinth, Epic 02)
- `uk_farm_shed.glb` — low-poly UK stone/slate/timber closed farm shed (`6.0m x 4.5m` footprint with `-0.35m` foundation plinth and pitched slate roof, Epic 03)
- `uk_cutaway_outbuilding_shell.glb` — low-poly UK single-storey stone/timber farm outbuilding walls (`7.0m x 5.0m` footprint, `2.2m` south yard doorway, solid north wall, stone flagstone floor & threshold apron, Epic 03)
- `uk_cutaway_outbuilding_roof.glb` — low-poly pitched Welsh slate roof and timber ridge/gables for the cutaway farm outbuilding (visual-only cutaway mesh, zero colliders, Epic 03)
- `uk_field_gatepost.glb` — low-poly weathered oak field gatepost and swung-open five-bar gate with wrought-iron strap hinges flanking hedgerow/wall gaps (Epic 04)
- `uk_yard_trough.glb` — low-poly UK stone and iron farmyard water trough with inset water surface (Epic 04)
- `uk_hay_bale_stack.glb` — low-poly stacked UK straw/hay bales on weathered timber skids tucked beside farm buildings (Epic 04)

Surface shading uses repository-local procedural `NoiseTexture2D` `StandardMaterial3D` `.tres` overrides (`mat_uk_pasture_grass.tres`, `mat_uk_mud_track.tres`, `mat_uk_earth_bank.tres`, `mat_uk_hawthorn_hedge.tres`, `mat_uk_dry_stone.tres`, `mat_uk_farm_stone.tres`, `mat_uk_slate_roof.tres`, `mat_uk_weathered_timber.tres`, `mat_uk_straw_bale.tres`, `mat_uk_ironwork.tres`) bound via `.glb.import` `_subresources` and `RuralCoverMeshLibrary.tres`.

- `uk_pharmacy_shell.glb`: Procedurally generated CC0 binary glTF 2.0 single-storey UK village pharmacy shell (`8m x 10m`, east-facing shopfront with `3.0m` wide x `2.48m` high open doorway); author: procedural Godot SurfaceTool generator; license: CC0.
- `uk_pharmacy_roof.glb`: Procedurally generated CC0 binary glTF 2.0 Welsh-slate pitched pharmacy roof visual with timber ridge/eaves and chimney; author: procedural Godot SurfaceTool generator; license: CC0.
- `uk_comms_relay_compound.glb`: Procedurally generated CC0 binary glTF 2.0 fenced comms relay compound (`10m x 10m` concrete equipment pad, steel perimeter palisade fence with `3.0m` south gateway); author: procedural Godot SurfaceTool generator; license: CC0.
- `uk_comms_relay_mast.glb`: Procedurally generated CC0 binary glTF 2.0 tapered lattice steel communications relay mast with base transmitter cabinet and repeater aerials; author: procedural Godot SurfaceTool generator; license: CC0.
- `uk_roadside_terrain.glb` / `shape_uk_roadside_terrain.tres`: Procedurally generated CC0 binary glTF 2.0 UK B-road, verges, and roadside embankments (`60m x 60m`) + matching `HeightMapShape3D`; author: procedural Godot SurfaceTool generator; license: CC0.
- `mat_uk_pharmacy_render.tres`, `mat_uk_tarmac_road.tres`, `mat_uk_concrete_pad.tres`: Procedural `StandardMaterial3D` + `NoiseTexture2D` surface shaders; license: CC0.
- `uk_oak_tree.glb`, `uk_beech_tree.glb`, `uk_scots_pine.glb`: Procedurally generated CC0 1.0 binary glTF 2.0 low-poly UK woodland trees (separate `Trunk` and elevated `Canopy` `MeshInstance3D` nodes with `-0.25m` trunk plinths); author: procedural Godot SurfaceTool generator; license: CC0 1.0.
- `mat_uk_pine_foliage.tres`, `mat_uk_oak_foliage.tres`: Procedural `StandardMaterial3D` + `NoiseTexture2D` woodland foliage surface shaders; license: CC0 1.0.
