# Epic 03 — Withdrawal-Corridor QRF Anchors & End-to-End Break-Contact Verification

**Phase:** 04 Spawned QRF Combat Waves
**Goal:** Add withdrawal-corridor `QrfEntryAnchor`s to `HedgerowLaneChunk.tscn` and prove end-to-end multi-chunk QRF wave spawning, seam navigation, and woodland break-contact extraction in Godot 4.7.
**Done criteria covered:** DC-5, DC-6, DC-7

## Behaviour

After this epic, `Scenes/Chunks/HedgerowLaneChunk.tscn` carries east and west flank `QrfEntryAnchor`s alongside the northern POI `QrfEntryAnchor`s on `FarmsteadPoiChunk` and `RoadsideRelayPoiChunk`, giving stitched `60m × 180m` campaign routes (`farmstead_route.json` and `roadside_relay_route.json`) walkable QRF entry points both at the target POI and along the `HedgerowLane` withdrawal corridor back to the woods. Triggering loud contact or completing `Comms Relay` rigging inside `RaidHost.tscn` counts down to `00:00`, spawns real `PatrolActor` QRF squads onto the unified runtime `NavigationMesh` (`ADR 0003`), steers them southward across chunk seams (`Z = -90m` and `Z = -30m`) via `SpatialSensorService`, and forces the player squad to break contact into `WoodlandBaseChunk`'s `BaseEntranceZone` to extract.

## Acceptance criteria

- **AC-1** — Given `Scenes/Chunks/HedgerowLaneChunk.tscn` (`qrf-lane-west`, `qrf-lane-east` with `Kind = 7` / `ChunkAnchorKind.QrfEntryAnchor`), `farmstead_route.json`, and `roadside_relay_route.json`, when `RaidLayoutPlanner` and `RaidSceneAssembler` assemble either 3-chunk route in `RaidHost.tscn`, then `RaidMapDefinitionDto.QrfEntryAnchors` contains `>= 4` anchors spanning both the northern POI chunk (`Z < -90m`) and the middle `HedgerowLane` corridor (`-90m < Z < -30m`) with zero `BoxMesh` resources, and every `QrfEntryAnchor` projects within `<= 0.5m` XZ of a walkable polygon on the baked unified `NavigationMesh`.
- **AC-2** — Given `QrfWave.spawnWave` selecting entry anchors across waves on a multi-anchor route, when Wave 1 spawns at `0:00` and Wave 2 spawns on follow-up expiry, then Wave 1 enters from the northern/contact-nearest `QrfEntryAnchors` while follow-up waves include corridor flank anchors, and `SpatialSensorService.Sample` produces non-zero `NavSteer` vectors advancing spawned `"patrol-qrf-*"` `PatrolActor`s across the `Z = -90m` and `Z = -30m` chunk seams toward the squad.
- **AC-3** — Given a live `OperationSession` campaign raid on `roadside_relay_route.json` in `RaidHost.tscn`, when a squadmate rigs `relay-comms`, waits past `QRF = 00:00` so Wave 1 `PatrolActor`s spawn (`Outcome = InProgress`, `TacticalHud` showing `QRF WAVE 1 DEPLOYED`), and extracts at `BaseEntranceZone` (`Z = +24`), then `OperationSession` resolves `OperationVictory` (or advances `Day` on `Farmstead` with wave `ParishAlert` + `BaseExposureSummary` `HideoutCompromise` applied).
- **AC-4** — Given the full `StayBehind.Core.Tests` suite and headless Godot 4.7 verification, when all tests run, then standalone `FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`, `"spike_woodland_approach"`, and all Slice 1/2A/2B Phase 01–04 tests pass with every `.fs` and split `.cs` file `< 750` lines.

## Tests

- `CorridorQrfVerificationTests.HedgerowLane_and_stitched_routes_provide_navmesh_valid_POI_and_corridor_QrfEntryAnchors_and_steer_spawned_waves_across_seams` — proves `AC-1` and `AC-2` (paired with one batched headless Godot 4.7 `--script` verification pass checking `NavigationServer3D` projection and cross-seam QRF steering on `RaidHost.tscn`).
- `CorridorQrfVerificationTests.Stitched_RoadsideRelay_rigging_spawns_live_Qrf_waves_and_requires_physical_woodland_extraction` — proves `AC-3` and `AC-4`.

## Files

- `src/StayBehind/Scenes/Chunks/HedgerowLaneChunk.tscn`
- `src/StayBehind.Core/QrfWave.fs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/CorridorQrfVerificationTests.fs`

## Out of scope

Firefight suppression (`Phase 05`), thrown grenades (`Phase 05`), and `AmbienceAndUiAudioPresenter.cs` splitting (`Phase 05`).

## Notes

- **Place `HedgerowLaneChunk` `QrfEntryAnchor`s on clear pasture/verge away from `CoverGridMap` hedgerows and `StaticBody3D` props:** Verify in the batched headless Godot 4.7 `--script` pass that `NavigationServer3D.map_get_closest_point` for each `QrfEntryAnchor` (plus staggered spawn offsets in `QrfWave.fs`) lands on walkable `Y ≈ 0.42m..0.50m` navmesh with `XZ` offset `< 0.5m` so spawned QRF units never snag on hedge banks or gateposts.
- **Headless GDScript ↔ C# Interop (`AGENTS.md`):** Remember GDScript `--script` tests cannot call C# autoload methods returning non-`Variant` DTO/F# types; drive campaign launch/return via button `pressed` signals or `Variant`-returning methods on `OperationSession` / `SimulationHost`.
