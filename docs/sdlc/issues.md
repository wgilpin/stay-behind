# Issues — Stay-Behind UK (Slice 2B)

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-1 — Support sampling multiple HeightMapShape3D nodes across stitched chunks in FogOfWarRenderer

**Raised:** 2026-11-16
**Status:** fixed
**Lands in:** epic-02-multi-chunk-occlusion-and-planner

`CollectStaticCollidersRecursive` in `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs` tracks only a single `HeightMapShape3D` (`epic-02-dynamic-bounds-sensor-fog-split`). If multiple stitched chunks use `HeightMapShape3D` terrain colliders, only the last heightmap is sampled across the whole fog grid.
