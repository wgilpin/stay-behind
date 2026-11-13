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
