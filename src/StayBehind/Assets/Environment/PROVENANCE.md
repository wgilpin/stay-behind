# Environment Asset Provenance (CC0 / Procedural Godot `GltfDocument`)

All modular `.glb` environment kit assets in `src/StayBehind/Assets/Environment/` were generated procedurally inside the repository using Godot `4.7.2-stable` `GLTFDocument` + `SurfaceTool` (zero external third-party meshes or textures) and are dedicated to the public domain (CC0 1.0):

- `uk_terrain.glb` — sculpted UK pasture & recessed southern sunken-lane terrain mesh (Epic 01)
- `sunken_lane_bank.glb` — sculpted UK earthen sunken-lane bank mesh (Epic 01)
- `uk_hedgerow_segment.glb` — 1m modular low-poly UK hawthorn hedgerow segment (`1.60m` height above local base with `-0.35m` foundation plinth, Epic 02)
- `uk_stone_wall_segment.glb` — 1m modular low-poly UK dry-stone wall segment (`1.20m` height above local base with coping stones and `-0.35m` foundation plinth, Epic 02)

Surface shading uses repository-local procedural `NoiseTexture2D` `StandardMaterial3D` `.tres` overrides (`mat_uk_pasture_grass.tres`, `mat_uk_mud_track.tres`, `mat_uk_earth_bank.tres`, `mat_uk_hawthorn_hedge.tres`, `mat_uk_dry_stone.tres`) bound via `.glb.import` `_subresources` and `RuralCoverMeshLibrary.tres`.
