# 0002 — Scene-First Config-Driven Chunk Assembly (`SiteManifest` + `MapRecipe` → `RaidMapDefinition`)

**Status:** accepted
**Date:** 2026-11-16

## Context

In Slices 1 and 2A, `StayBehind.Core` hardcoded world-space coordinates for soldier spawns, patrol waypoints, campfires, retreat exits, and `LootNode` positions inside `SimulationPresets.fs` and `Logistics.fs`, paired with a closed `RaidSiteId` (`Farmstead | RoadsideRelay`) union, fixed `60m × 60m` (`[-30, 30]`) camera/fog bounds, and two monolithic `.tscn` map files with raised perimeter berms. As Slice 2B introduces a physical woodland base entrance stitched to target POIs—and future slices add multi-block built-up towns—hardcoding map geometry in F# and hand-assembling monolithic route scenes causes N×M scene duplication and coordinate drift, while moving *all* site metadata into 3D scenes would break `HideoutScreen` when no 3D raid scene is loaded.

## Decision

Extend [ADR 0001](0001-fsharp-core-sensor-snapshot.md) with a two-tier data-driven map boundary:

1. **`SiteManifest` (pre-raid campaign metadata in `StayBehind.Core`):** Key sites by string `SiteId` (retaining `RaidSiteKind` convenience shims in `Interop` for legacy callers) and store scene-independent site metadata (recipe path, patrol/QRF alert parameters, initial container IDs/contents) so `OperationState` and `HideoutScreen` run with zero 3D scenes loaded.
2. **Config-Driven Chunk Assembly (`MapRecipe` → `RaidSceneAssembler` → `RaidMapDefinition`):** Godot chunk prefabs (`.tscn`) own 3D geometry, flat `Y = 0.0m` socket seam collars, cover, navigation geometry, and local `Marker3D` gameplay anchors (`BaseEntranceZone`, `SquadSpawn`, `PatrolSpawn`, `LootAnchor`, `QrfEntryAnchor`, `RetreatExit`). Declarative `MapRecipe` configs define chunk placement; at raid boot, `RaidSceneAssembler` stitches chunks inside `RaidHost.tscn`, bridges navigation seams, updates dynamic `MapBounds` on `IsometricCameraRig`, `FogOfWarRenderer` (non-square `~0.5m/cell` grid + shader uniforms), and `SpatialSensorService` (sight-range culling), and passes the extracted `RaidMapDefinition` DTO to `Operation.beginRaid`.

## Consequences

- **Easy:** New rural routes, multi-POI corridors, and large built-up town grids compose purely from config files and reusable flat-collared chunk prefabs without adding coordinate tables to `StayBehind.Core`.
- **Easy:** Pure F# unit tests and `HideoutScreen` flows remain 100% Godot-free via `SiteManifest` and `RaidMapDefinition` fixtures, while `RaidSiteKind` shims keep existing Slice 1/2A tests green.
- **Hard:** Requires settling per-chunk `NavigationLink3D` vs. runtime `NavigationRegion3D` baking in Phase 01 and updating camera, fog-of-war, and building-occlusion discovery to operate over dynamic multi-chunk bounds and child chunk instances.

## Alternatives rejected

- **Single-tier scene-only `RaidMapDefinition` (no `SiteManifest`):** Rejected because `Operation.createNew`, radio intel previews, and persistent `SiteIntelState.Containers` must exist on the 2D `HideoutScreen` before any 3D raid scene is assembled.
- **F#-Driven Grid Blueprint (`40m × 40m` template registry):** Rejected because duplicating building doorways, interiors, and loot coordinates outside Godot `.tscn` files reintroduces drift and locks dense built-up towns to rigid square tiles.
- **Pre-Stitched Composite `.tscn` Maps per Route:** Rejected because every route or POI layout requires a separate hand-baked monolithic `.tscn` file and prevents config-driven composition.
