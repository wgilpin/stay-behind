# Epic 05 — Sabotage fixture scenes

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** The Roadside Relay and Farmstead chunks declare the exterior and interior sabotage fixtures, and the assembled raid exposes them.
**Done criteria covered:** DC-9, DC-10

## Behaviour

On the Roadside Relay site the mast can be rigged with PE8 from outside, and the relay rack (behind the backroom door) and a site generator can be burned with thermite. On the Farmstead a patrol vehicle can be burned. The raid map definition lists these fixtures. This epic is Godot scene authoring only; no `StayBehind.Core` logic changes.

## Acceptance criteria

- **AC-1** — Given `RoadsideRelayPoiChunk.tscn`, when the chunk descriptor is built, then it lists `relay-mast-pe8` (`ExteriorPe8Target`), `relay-rack-thermite` and `relay-generator` (`InteriorThermiteTarget`), within 3 m reach of a walkable navmesh point.
- **AC-2** — Given `FarmsteadPoiChunk.tscn`, when the chunk descriptor is built, then it lists `farm-vehicle` (`InteriorThermiteTarget`).
- **AC-3** — Given a stitched `RoadsideRelay` raid layout, when the planner builds the map definition, then `TacticalFixtures` contains the new fixtures with unique ids and the anchor kinds map to the right `TacticalFixtureKind`.
- **AC-4** — Given both chunks loaded headless in a live `SceneTree`, when the batched check runs, then the scenes parse, the fixtures resolve, and no `BoxMesh` is present.
- **AC-5** — Given the playtest steps in `test-plan.md`, when a person runs them, then each check passes (DC-10).

## Tests

- `SabotageFixtureScenesTests.Roadside_and_Farmstead_chunks_declare_sabotage_fixture_anchors_with_expected_kinds` — AC-1, AC-2.
- `SabotageFixtureScenesTests.Planner_lists_sabotage_fixtures_in_map_definition` — AC-3.
- `tests/headless/verify_sabotage_fixtures.gd` (one batched `--script` pass, outside the sandbox) — AC-4.
- Manual playtest in `test-plan.md` — AC-5.
- Existing `UpgradedPoiRoutesTests`, `RoadsideRelayMapTests`, `MultiChunkOcclusionAndPlannerTests`, `RaidMapContractsTests` must pass.

## Files

- Change `src/StayBehind/Scripts/World/ChunkAnchorNode.cs` (223): add `ExteriorPe8Target = 14`, `InteriorThermiteTarget = 15` and the two `tacticalFixtures.Add` cases.
- Change `src/StayBehind/Scenes/Chunks/RoadsideRelayPoiChunk.tscn`: mast, rack, generator anchors (`Kind = 14` / `15`, `AnchorId`, `FixtureLabel`) and `CylinderMesh`, `.glb` or `QuadMesh` props. Never `BoxMesh`.
- Change `src/StayBehind/Scenes/Chunks/FarmsteadPoiChunk.tscn`: vehicle anchor and prop.
- Check `src/StayBehind/Scripts/World/RaidLayoutPlanner.cs` (587) passes descriptors through; avoid edits (near cap).
- Add `tests/StayBehind.Core.Tests/SabotageFixtureScenesTests.fs` and register it in the test `.fsproj`.
- Add `tests/headless/verify_sabotage_fixtures.gd` (first tracked `.gd` file; strict type annotations, attach scenes in `_initialize()`, defer assertions with `call_deferred`).

## Out of scope

Core rules, HUD, DTOs. Navmesh re-bake changes (Phase 03 owns them). Do not re-bake `FarmsteadSlice1.tscn` (`ISS-4`).

## Notes

- Fixture ids must contain `generator` or `vehicle` where epic 02 expects QRF degradation.
- Keep the backroom door breach (`breach-relay-backroom-door`) as the gate to the rack: place the rack inside the room, and keep doorways at least 2.35 m high and 1.4 m wide.
- Run the headless script outside the sandbox with `HOME=/tmp/godot_home`.
- Check `.tscn` and source-text tests for hardcoded chunk node names before renaming anything.
- Independent of epics 03 and 04. Needs epic 01 for the id constants only.
