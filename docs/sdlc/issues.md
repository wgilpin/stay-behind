# Issues — Stay-Behind UK

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-1 — Support sampling multiple HeightMapShape3D nodes across stitched chunks in FogOfWarRenderer

**Raised:** 2026-11-16
**Status:** fixed
**Lands in:** epic-02-multi-chunk-occlusion-and-planner

`CollectStaticCollidersRecursive` in `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs` tracks only a single `HeightMapShape3D` (`epic-02-dynamic-bounds-sensor-fog-split`). If multiple stitched chunks use `HeightMapShape3D` terrain colliders, only the last heightmap is sampled across the whole fog grid.

## ISS-2 — Grounding a HoverLocked drone via G loses priority when selected soldier holds grenades

**Raised:** 2026-11-16
**Status:** fixed
**Lands in:** epic-03-tactical-kit-bar-and-iss2-fix

`CommandController.cs` (`epic-03-grenades-command-vfx-and-finale`) routes `G` (`throw_grenade` / `ground_drone`) through `HandleToggleGrenadeTargeting()` before the fallback `HandleGroundDrone()`, so a `HoverLocked` drone (`_isDroneControlMode == false`) cannot be grounded with `G` while the selected soldier has grenades. Fixed in `CommandController.KitActions.cs` (`HandleGKeyPressed` / `ResolveGKeyAction`) so `HandleGroundDrone()` runs before `HandleRetrieveBergens()` and `HandleToggleGrenadeTargeting()`.

## ISS-3 — Replace primitive symmetrical woodland tree meshes in WoodlandBaseChunk.tscn with varied low-poly UK tree assets

**Raised:** 2026-11-17
**Status:** fixed
**Lands in:** unplanned

`src/StayBehind/Scenes/Chunks/WoodlandBaseChunk.tscn` (`WoodlandTrees`) renders 8 symmetrically placed `CylinderMesh` / `SphereMesh` / cone trees (asserted by `tests/StayBehind.Core.Tests/NavStitchSpikeTests.fs`). Replaced with procedural CC0 `.glb` UK deciduous/conifer variants (`uk_oak_tree.glb`, `uk_beech_tree.glb`, `uk_scots_pine.glb` with separate `Trunk` and elevated `Canopy` meshes) and 13 irregularly placed `StaticBody3D` trees.

## ISS-4 — Make trees fade semi-transparently when soldiers or spotted/in-LOS patrols are behind them

**Raised:** 2026-11-17
**Status:** fixed
**Lands in:** unplanned

`src/StayBehind/Scripts/Presentation/BuildingOcclusionController.Discovery.cs` (`ShouldExcludeFromBuildingOcclusion`, asserted by `tests/StayBehind.Core.Tests/MultiChunkOcclusionAndPlannerTests.fs`) excluded `"Trees"` and `"Tree*"` from camera occlusion transparency, leaving soldiers and spotted patrols hidden behind canopies. Removed the tree name exclusion and added `IsTreeGroupContainer` descent through `Trees` group containers so each `StaticBody3D` tree fades individually.
