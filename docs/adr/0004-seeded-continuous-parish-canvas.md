# 0004 — Seeded Continuous Parish Canvas and Persistent Sector State

**Status:** accepted
**Date:** 2026-11-18

## Context

[ADR 0002](0002-config-driven-chunk-assembly.md) introduced static JSON `MapRecipe` files stitching `60m × 60m` chunk prefabs end-to-end along cardinal sockets (`WoodlandBase → HedgerowLane → single POI`). In playtesting through Slice 2C, single-target `60m × 180m` corridors blocked quiet lateral flanking (`ISS-12`), encouraged farming 4-man QRF waves, and prevented the core two-week Auxiliary loop of climbing out of one woodland Operational Base into a home parish purely to recce and scavenge, dodging roving foot patrols, leaving forward stashes, and bleeding down a local Russian garrison across multiple walking-distance targets. Meanwhile, over 60 existing automated test suites assert legacy 7-day `Farmstead` and `RoadsideRelay` campaign rules (`Operation.createNew()`).

## Decision

Extend [ADR 0001](0001-fsharp-core-sensor-snapshot.md), [ADR 0002](0002-config-driven-chunk-assembly.md), and [ADR 0003](0003-multi-chunk-navigation-stitching.md) with a seeded continuous parish sector architecture:

1. **Pure-F# Seeded `ParishBlueprint` & Opt-In `ParishSectorState` (`OperationState.Parish: ParishSectorState option`):** At sector start (`MaxDays = 14`), `ParishGenerator.fs` deterministically generates a `180m × 240m` parish layout containing `1–2` country road polylines, a Built-Up Area (BUA) polygon, the `WoodlandBase` hatch on one fringe, an opposite-side `RussianGarrison` (`>= 150m` away), non-overlapping AABB placements of existing/new `.tscn` POI chunks (`Farmstead`, `RoadsideRelay`, enterable scavenge cottages), and roadside closed UK house shells with garden hedges. Keeping `Parish = None` on legacy `Operation.createNew()` preserves every Slice 1–2C test contract unchanged.
2. **Continuous Canvas Assembly (`ParishSceneAssembler`):** At raid boot, `ParishSceneAssembler` builds one unified `180m × 240m` ground collider under `RaidHost/NavigationRegion3D`, stamps procedural road ribbons and closed BUA house shells (`ArrayMesh`/`PrismMesh`/`.glb`, zero `BoxMesh`), instantiates placed POI sub-scenes (suppressing duplicate base ground quads and namespacing node IDs as `<instanceId>:<nodeId>`), applies persistent open breaches and destroyed fixtures, pre-fills `FogOfWarRenderer._exploredGrid = 1.0f` while gating `occupation_only` props behind `DiscoveredOccupationIds`, and executes one unified `NavigationRegion3D.BakeNavigationMesh(false)` pass.
3. **Persistent Multi-Day Field & Garrison State (`ParishGarrison.fs`, `ParishFold.fs`):** Across sorties, `ParishSectorState` persists container contents, open breaches, wrecked sabotage fixtures, discovered occupation IDs, Fighting-Order `BergenCache` drops converted into `FieldStashes`, a finite `28`-troop `GarrisonReserve` (dispatching `8`-man armoured QRF waves from the Garrison gate, modified by Comms/Fuel/HQ sabotage until `0` remaining troops wins the sector), and `100%` OB compromise bunker destruction.

## Consequences

- **Easy:** Layout generation, road/POI non-overlap invariants, forward stashes, garrison attrition, and OB compromise run deterministically in milliseconds in `StayBehind.Core.Tests` without touching the Godot editor UI, while reusing playtested `Farmstead` and `RoadsideRelay` POI scenes and keeping all legacy Slice 1–2C tests green.
- **Hard:** Requires maintaining `ParishSceneAssembler` alongside `RaidSceneAssembler`, namespacing multi-instance anchor IDs (`<instanceId>:<nodeId>`), and preventing Z-fighting or duplicate static-collider baking where embedded POI chunks sit on the continuous `180m × 240m` ground plane.

## Alternatives rejected

- **`3 × 4` Grid Mosaic of `60m × 60m` Socketed Chunks:** Rejected because snapping every road and village street to `60m` tile centers produces rigid checkerboard blocks and requires hand-authoring combinatoric straight, corner, T-junction, and crossroads BUA `.tscn` chunks in Godot.
- **Interactive Godot `EditorPlugin` Map Painter (`ISS-7`):** Rejected for now because authoring bespoke UI tools inside Godot slows solo iteration compared to seeded pure-F# generation and is unnecessary once seeds produce consistent persistent parishes automatically.
- **100% Procedural Building & Interior Generation (dropping `.tscn` POIs):** Rejected because discarding authored cutaway interiors and breachable doorways in `FarmsteadPoiChunk` and `RoadsideRelayPoiChunk` re-introduces procedural doorway/camera geometry bugs.
