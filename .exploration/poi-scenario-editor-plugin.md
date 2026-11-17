# Godot POI Scenario EditorPlugin & Variation System

## Problem

As a solo developer building Stay-Behind UK's 8–12 district campaign, authoring new rural and urban POIs manually bakes in fixed patrol coordinates, fixed loot drops, and rigid objectives, making missions predictable once played and tedious to set up across custom map footprints. While Godot already provides a built-in visual 3D editor for terrain, elevation, roads, walls, trees, buildings, and navmesh baking, it has no native concept of Stay-Behind's K-of-N pools, jittered spawns, objective tagging, or rolled-seed population previews.

## Proposed change

Build an internal Godot `EditorPlugin` paired with a runtime scenario-variation layer so POIs authored visually in Godot support replayable randomness, flexible objectives, and fast verification. The plugin adds a custom POI starter (arbitrary bounds and shapes, plus an optional 60m flat stitch socket to interoperate with `WoodlandBase` and existing chunks), 3D viewport markers with gizmos for jittered patrol starts, edge entry points, K-of-N loot-possibility pools, and taggable mission objectives (Assassinate, Destroy/Sabotage, Recover), plus editor validation and two playtest modes: **Test Population (static)** to roll and inspect a seed in-viewport, and **Test Playthrough** to launch the squad into that rolled seed.

## Key decisions made during exploration

- **Internal developer tool only:** Not a player-facing skirmish editor; optimized for solo campaign and scenario authoring.
- **Godot EditorPlugin instead of standalone 3D/2D map painter:** Leverage Godot's built-in visual 3D editor for elevation/terrain, `GridMap` cover, roads, trees, and building placement rather than rebuilding gizmos, brushes, and undo stacks.
- **Custom POI shapes with chunk interoperability:** Allow arbitrary POI footprints and non-rectangular boundaries while supporting optional 60m flat stitch sockets so new POIs still plug into `WoodlandBase` and connector routes (or run standalone with direct squad spawns).
- **Pooled K-of-N + jitter variation:** Use pooled K-of-N rules alongside individual % chances and jitter radii for patrols, loot-possibilities, and candidate objective targets so every rolled seed stays balanced without fixed memorization.
- **Optional waypoint paths & edge entries:** Patrol starts default to local guard/investigation around their jittered spot with optional waypoint chains; edge entries march inward toward active alerts/objectives.
- **Locked-building spawns allowed:** Jittered or candidate patrol, VIP, and loot spawns inside locked/breachable buildings are valid; solid walls, obstacles, and off-map/off-navmesh regions are flagged as invalid.
- **Two playtest modes:** Provide both a static **Test Population** viewport roll preview and a live **Test Playthrough** launch for a chosen seed.

## Open questions

- Which terrain/road authoring workflow inside Godot's built-in editor (e.g., `HeightMapShape3D` sculpting helper vs. pre-configured brush/GridMap templates) gives the fastest elevation + road workflow for a Godot newcomer?
- Should rolled seed outputs serialize deterministically from a `CampaignSeed + DistrictId` so campaign runs can reproduce or reload an exact rolled POI layout?
- Which objective types beyond `Assassinate` and `Destroy/Sabotage` (e.g., `Recover/Intel` or `Survive/Exfiltrate`) belong in the first slice vs. later campaign slices?

## Red-team findings

The original idea—building a full custom map editor from scratch with shape definition, elevation sculpting, road strokes, palette painting, patrols, loot, and objectives—failed red-teaming as an unnecessary rebuild of Godot's own visual 3D editor. Once the user confirmed Godot's built-in visual editor covers 3D terrain, `GridMap`, props, and gizmos, rescoping onto a focused `EditorPlugin` for the missing Stay-Behind scenario layer (POI starter/sockets, jittered/edge spawns, K-of-N loot/objective markers, validation, and static/live playtest) survived red-teaming cleanly.

## Feasibility flags

- **Locked-interior vs. obstacle spawn validation:** Jittered spawn sampling and editor validation must distinguish walkable locked-building interiors (valid when reachable via breachable doors/fences) from solid walls/cliffs/off-map areas.
- **Elevation & socket edge seams:** Custom POIs with sculpted terrain that connect to existing `60m` chunks must enforce flat seam collars along tagged stitch edges so navmesh baking and fog height-sampling stay seamless.
- **Godot EditorPlugin ↔ C#/.NET Core boundary:** Scenario rolling (`K-of-N`, jitter validation, objective state) should remain deterministic and testable headlessly without requiring the Godot editor UI to run tests.

## Out of scope

- Player-facing in-game map editor, workshop sharing UI, or runtime terrain sculpting.
- Rebuilding Godot's 3D viewport, transform gizmos, `GridMap` painting, or mesh-import pipeline.
- Civilian schedules, grey-man crowd stealth, or regional 1:50,000 OS campaign map UI (owned by Slices 3–4).

## Ready for /specify?

Conditional — the product shape is concrete and rescoped cleanly; before writing a slice spec, finish or archive Slice 2C (`docs/sdlc/`, Phases 04–05) and settle the three open questions (default Godot elevation/road template, deterministic seed contract, and v1 objective list).
