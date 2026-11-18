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

## Build note

Built 2026-11-18 on branch `epic-05-sabotage-fixture-scenes`. Status: green (DC-10 manual playtest pending).

### Tasks done

1. `ChunkAnchorNode.cs`: added `ExteriorPe8Target = 14` and `InteriorThermiteTarget = 15` plus the two `tacticalFixtures.Add` cases (file now ~237 lines).
2. `RoadsideRelayPoiChunk.tscn`: anchors `relay-mast-pe8` (Kind 14, 12.9, 0, -14.9, reachable from outside the east fence), `relay-rack-thermite` (Kind 15, -13.4, 0, -1.2, inside the backroom behind `breach-relay-backroom-door`), `relay-generator` (Kind 15, 8, 0, -5.5, outside the compound). Props: `CylinderMesh` rack, generator body and exhaust, mast PE8 pad. No collision added, so navmesh and doorways are untouched.
3. `FarmsteadPoiChunk.tscn`: anchor `farm-vehicle` (Kind 15, -7, 0, -5) with a cylinder-built vehicle (body + 4 wheels). No `FarmsteadSlice1.tscn` change or re-bake.
4. `RaidLayoutPlanner.cs` checked: descriptors already pass through; no edit.
5. Tests and headless script (below). `UpgradedPoiRoutesTests.fs` helpers widened from `private` to `internal` for reuse; its text-based extractor learned kinds 14/15; its fixture-count assertions moved 2→3 (farm) and 2→5 (relay).

### Tests added (2 xUnit, 1 headless script)

- `SabotageFixtureScenesTests.Roadside_and_Farmstead_chunks_declare_sabotage_fixture_anchors_with_expected_kinds` (AC-1, AC-2; also checks the rack sits in the backroom, 3 m stand point off the wall boxes, no `BoxMesh`).
- `SabotageFixtureScenesTests.Planner_lists_sabotage_fixtures_in_map_definition` (AC-3; unique ids, kind mapping, POI origin applied).
- `tests/headless/verify_sabotage_fixtures.gd` (AC-4).

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` — Build succeeded, 0 warnings, 0 errors.
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` — `Passed! - Failed: 0, Passed: 307, Skipped: 0, Total: 307`.
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/projects/stay-behind/tests/headless/verify_sabotage_fixtures.gd` — `verify_sabotage_fixtures: PASS (2 scenes, 4 fixtures)`, exit 0.

### DC-10 / AC-5 manual playtest — PENDING (not run by the build agent)

- [ ] Step 2: PE8 on the relay mast within 3 m: no alarm, ~60 s timer, no QRF.
- [ ] Step 3: extract before the timer ends: campaign victory and a raised Parish Alert.
- [ ] Step 4: pry the backroom door, thermite the rack: quiet ~8 s burn, wrecked rack, no blast sound, no QRF unless a patrol sees it.
- [ ] Step 5: burn the generator too: a later QRF timer runs longer.
- [ ] Also eyeball: farm vehicle burn; the fixtures read as props; the new Relay Interact path.

### Deviations from the plan

- Existing `UpgradedPoiRoutesTests` asserted exactly 2 fixtures per site from the real chunk text; updated to 3 and 5 (a necessary consequence of AC-1/AC-2).
- Made `UpgradedPoiRoutesTests` helpers `internal` (reuse) rather than copying ~150 lines.
- AC-1's "3 m reach of a walkable navmesh point" is approximated in the xUnit test by a stand point outside wall boxes; no live navmesh query was run (the headless script does not bake).

### Follow-ups

- Run the DC-10 playtest. Epic 04 follow-up 3 (relay Interact path closed) is not touched here; only the fixtures now exist.
- The relay mast anchor sits on the glb mast base; PE8 charge visuals are the epic 04 presenter's job.

### Tooling / Invariant candidates

- `ChunkAnchorKind` values are mirrored as integer literals in `UpgradedPoiRoutesTests.extractDescriptorWithFixtures` (text-based tscn parser); add new anchor kinds there too.
- Headless `--script` check: `env HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <abs>.gd` (needs BypassSandbox) and reads C# `[Export]` values via `node.get("Kind")` after `call_deferred`.

## Review

Verdict: fail (reviewed 2026-11-18)

AC-1 to AC-4 met (SabotageFixtureScenesTests; tests/headless/verify_sabotage_fixtures.gd PASS). Suite: Passed 307, Failed 0, Skipped 0.

AC-5 NOT met: the DC-10 manual desktop playtest is pending. The build note records no walkthrough and no result.

Drift: none that blocks. The mast anchor is 2.1 m inside the east fence line (still within the 3 m plant range from outside), "Interior" is a misnomer for the generator, and the chunk .tscn files are over 600 lines (the cap is for source files).

To continue: run the DC-10 steps in test-plan.md, record the result in this epic, then run /sdlc:review 05 and /sdlc:push-epic 05.

### DC-10 manual walkthrough result (2026-11-18, partial)

The user ran the playtest on the stitched RoadsideRelay site and reported:
- PE8 plant on the relay mast works once the fixture scenes are in the build. An earlier run on a build without them rejected the plant silently.
- The 60s fuse ran out while the squad was still in the raid. The mast blasted, the relay was destroyed, and the campaign ended with OPERATION COMPLETE - RELAY DESTROYED. Parish Alert was 18 percent.
- NOT tested: extracting before the fuse ends (the off-map path and its +15 alert), and the thermite route on the rack and generator.
- Issues found: no route to the mast without engaging the patrol (logged as ISS-12); 60s may be too short to reach the woodland base; armoury PE8 and thermite stock are not consumed; the hideout screen still shows the old DEMO PARTS / RELAY CODES line.

## Review decision

The review above stays `fail` on AC-5 as written, because the full DC-10 was not completed. On 2026-11-18 the user chose to commit and merge the epic anyway. The untested DC-10 parts are carried as follow-ups, not as met criteria.
