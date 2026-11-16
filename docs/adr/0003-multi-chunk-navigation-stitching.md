# 0003 — Multi-Chunk Navigation Stitching via Unified Runtime `NavigationRegion3D.BakeNavigationMesh`

**Status:** accepted
**Date:** 2026-11-16

## Context

[ADR 0002](0002-config-driven-chunk-assembly.md) deferred one Phase 01 architectural spike: across modular `60m × 60m` chunk scenes meeting along flat `Y = 0.0m` socket collars (`WoodlandBaseChunk.tscn` at `Z = [30..-30]` stitched to `RuralApproachChunk.tscn` at `Z = [-30..-90]`, seam at `Z = -30.0m`), should `RaidHost.tscn` connect navigation via:

- **(a)** Per-chunk pre-baked `NavigationRegion3D` meshes bridged at runtime by `NavigationLink3D` anchors at each socket, or
- **(b)** A single unified `NavigationRegion3D` in `RaidHost.tscn` calling `NavigationRegion3D.BakeNavigationMesh(false)` once at raid boot after `RaidSceneAssembler` instantiates all recipe chunks as children.

We tested both approaches headlessly in **Godot 4.7.2-stable (.NET, Jolt Physics 3D)** across `WoodlandBaseChunk.tscn` and `RuralApproachChunk.tscn` (`cell_size = 0.25`, `cell_height = 0.25`, `agent_height = 2.0`, `agent_radius = 0.5`, `agent_max_climb = 0.25`, `geometry_parsed_geometry_type = PARSED_GEOMETRY_STATIC_COLLIDERS`):

| Metric (`WoodlandBase` + `RuralApproach`, `60m × 120m`) | (a) Per-chunk `NavigationRegion3D` + `NavigationLink3D` | (b) Unified runtime `NavigationRegion3D.BakeNavigationMesh` |
|---|---|---|
| Runtime bake time | `11.42 ms` (`78 + 60 = 138` polys) | `12.06 ms` (`128` polys) |
| Center route `(0, 0, +18) → (0, 0, -72)` | `29` pts; jumps `(0, 0.5, -29) → (0, 0.5, -31)` via link | `23` pts; continuous segment `(0, 0.5, -26.00) → (0, 0.5, -43.25)` |
| Diagonal route `(12, 0, +18) → (-12, 0, -72)` | `26` pts; **funneled through `(0, 0.5, -29) → (0, 0.5, -31)`** | `31` pts; **direct seam crossing `(4.23, 0.5, -12.73) → (-3.48, 0.5, -43.25)`** |
| `TerrainLayer` seam raycasts (`Z = -29.5 / -30.0 / -30.5`) | `Y = 0.0000m` continuous | `Y = 0.0000m` continuous |

## Decision

Use **(b) Unified runtime `NavigationRegion3D.BakeNavigationMesh(false)`** inside `RaidHost.tscn`:

1. Chunk prefabs (`Scenes/Chunks/*.tscn`) are authored as `Node3D` roots without embedded `NavigationRegion3D` nodes, exposing flat `Y = 0.0m` (`|Y| <= 0.05m`) socket collars, `StaticBody3D` terrain/obstacle colliders, `CoverGridMap` cover, and `ChunkAnchorNode` (`Marker3D`) metadata.
2. `RaidSceneAssembler` instantiates all recipe chunks directly under `RaidHost/NavigationRegion3D` at their recipe world origins and right-angle rotations, then invokes `NavigationRegion3D.BakeNavigationMesh(false)` synchronously on raid boot (`~12 ms` for `60m × 120m`).
3. `SpatialSensorService`, `FogOfWarRenderer`, `BuildingOcclusionController`, and `CommandController` keep their existing single `../NavigationRegion3D` dependency unchanged, querying `NavigationServer3D.MapGetPath` and `SpatialSensorService.ComputeNavSteer` continuously across the `Z = -30.0m` seam with zero link funneling.

## Consequences

- **Easy:** Squadmates and patrol AI cross `60m`-wide stitched socket seams anywhere along the open collar (flanking, diagonal advances, multiple squads) without single-point `NavigationLink3D` bottlenecks or link snap discontinuities.
- **Easy:** Existing Slice 1/2A systems (`SpatialSensorService`, `FogOfWarRenderer`, `BuildingOcclusionController`, `CommandController`) work out-of-the-box against a single `NavigationRegion3D` hierarchy.
- **Hard:** Large future multi-block maps (e.g. `180m × 180m`) pay a one-time boot bake cost (`~12 ms` per `60m × 120m`, scaling linearly with area); if large town maps later exceed a comfortable load hitch, `BakeNavigationMesh(true)` on a background thread with a brief loading overlay can replace synchronous baking without changing chunk prefabs.

## Alternatives rejected

- **(a) Per-chunk pre-baked `NavigationRegion3D` + `NavigationLink3D`:** Rejected because a socket `NavigationLink3D` funnels all cross-seam traffic through discrete point links (verified empirically on the `(12, 0, +18) → (-12, 0, -72)` diagonal route), adds per-chunk `NavigationRegion3D` sub-trees that complicate `FogOfWarRenderer` / `BuildingOcclusionController` node discovery, and requires maintaining baked `NavigationMesh` resources inside every modular chunk `.tscn`.
