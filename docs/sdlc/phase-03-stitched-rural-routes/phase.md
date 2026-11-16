# Phase 03 — Stitched Rural Routes

**Goal:** Split `ActorPresenter.cs`, `CommandController.cs`, `TacticalHud.cs`, and `HideoutScreenController.cs` (`< 750` lines) and convert `Farmstead` and `RoadsideRelay` into flat-collared POI chunks stitched from `WoodlandBase` via `MapRecipe` configs.

## Scope

Decomposes `ActorPresenter.cs` (`1,646` lines), `CommandController.cs` (`1,247` lines), `TacticalHud.cs` (`917` lines), and `HideoutScreenController.cs` (`764` lines) into cohesive `< 750`-line `partial` files; resolves `ISS-1` in `FogOfWarRenderer.StaticBake.cs` (bounded multi-`HeightMapShape3D` sampling), upgrades `BuildingOcclusionController.DiscoverBuildings` to track individual cutaway and obstacle buildings inside instanced child chunks without fading chunk roots, and hardens `RaidLayoutPlanner` 3-chunk anchor precedence; and authors `HedgerowLaneChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` plus `farmstead_route.json` and `roadside_relay_route.json`, switching `SiteManifest` campaign launches for `Farmstead` and `Roadside Relay` onto `RaidHost.tscn` (`60m × 180m` stitched routes) while keeping standalone Slice 1/2A scenes green.

## Done criteria

1. **DC-1** — `ActorPresenter.cs`, `CommandController.cs`, `TacticalHud.cs`, and `HideoutScreenController.cs` are decomposed into `partial` files so every `.cs` file across all four families is strictly `< 750` lines while preserving all `.tscn` script bindings, source-text scan tokens, and unambiguous reflection signatures. *(Epic 01)*
2. **DC-2** — `FogOfWarRenderer.StaticBake.cs` resolves `ISS-1` by sampling multiple `HeightMapShape3D` terrain colliders strictly within each shape's world/local XZ bounds (leaving adjacent flat-collider chunk heights intact), and `BuildingOcclusionController.DiscoverBuildings` recursively tracks individual cutaway (`RoofCutawayController` parent) and obstacle `StaticBody3D` buildings inside child chunk instances without fading chunk container `Node3D`s or `TerrainLayer` ground meshes (preserving `ISS-32` opaque split floors). *(Epic 02)*
3. **DC-3** — `RaidLayoutPlanner` merges 3+ stitched chunks without duplicate patrol ID collisions and resolves `Campfire` and primary `RetreatExit` anchors so intermediate connector chunks never shadow the northern destination POI's campfire or retreat exit. *(Epic 02)*
4. **DC-4** — `HedgerowLaneChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` author flat-collared (`Y = 0.0m` socket seams, zero perimeter berms on connected sockets, zero `BoxMesh`, doorways `>= 2.35m` high × `>= 1.4m` wide) `60m × 60m` chunks registered in `RaidSceneAssembler`, and `farmstead_route.json` / `roadside_relay_route.json` assemble `60m × 180m` (`[-30..30] × [-150..30]`) `WoodlandBase → HedgerowLane → POI` corridors with continuous runtime `NavigationServer3D` pathfinding across `Z = -30m`, `Z = -90m`, `BarnOutbuilding`, and `RoadsidePharmacy`. *(Epic 03)*
5. **DC-5** — `SiteManifest.farmsteadManifest` and `SiteManifest.roadsideRelayManifest` route campaign raids to `RaidHost.tscn` via `farmstead_route.json` and `roadside_relay_route.json`, spawning all 4 persistent site containers per site, alert-scaled patrols (`4..8`), runner `RetreatExit`s, and `RoadsideRelay`'s `CommsRelay` node so scavenging `DemoParts` + `RelayCodes`, rigging `relay-comms`, and extracting at the woodland `BaseEntranceZone` awards `OperationVictory`. *(Epic 03)*
6. **DC-6** — Launching the desktop game on `HideoutScreen`, raiding stitched `Farmstead` (`60m × 180m`) to scavenge `DemoParts` + `RelayCodes` and extract at `WOODLAND BASE`, then switching to stitched `Roadside Relay` (`60m × 180m`), entering the cutaway pharmacy (confirming roof hide/restore and wall fade with opaque floor), rigging `Comms Relay`, and extracting back across both seams at `WOODLAND BASE` completes `OPERATION COMPLETE — RELAY DESTROYED`. *(Epic 03)*
7. **DC-7** — Standalone direct boots of `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn` (`ResolveRaidScenePath(RaidSiteKind)`, `ResolveBootScenario*`), `"spike_woodland_approach"`, `StayBehind.Core` engine-free purity (`zero` `"Godot"` substrings), zero `BoxMesh`, and `PlayerCommandKind = 14` remain green across the full `StayBehind.Core.Tests` suite. *(Epic 01, Epic 02, Epic 03)*

## Not in this phase

Spawned QRF combat waves replacing the `QRF = 0:00` countdown (`Phase 04`), `ThreatAudioPresenter.cs` splitting (`Phase 04`), and `AmbienceAndUiAudioPresenter.cs` splitting, firefight suppression, or thrown grenades (`Phase 05`).

## Epics

1. `epic-01-presenter-input-split.md` — Decompose `ActorPresenter.cs`, `CommandController.cs`, `TacticalHud.cs`, and `HideoutScreenController.cs` below `750` lines via `partial` files while preserving all test/reflection/scene contracts (`DC-1`, `DC-7`).
2. `epic-02-multi-chunk-occlusion-and-planner.md` — Fix `ISS-1` multi-heightmap fog baking, enable recursive child-chunk building discovery in `BuildingOcclusionController`, and harden `RaidLayoutPlanner` 3-chunk anchor merging (`DC-2`, `DC-3`, `DC-7`).
3. `epic-03-stitched-farmstead-and-relay-routes.md` — Author `HedgerowLaneChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` plus `farmstead_route.json` and `roadside_relay_route.json`, switch `SiteManifest` campaign routes onto `RaidHost.tscn`, and verify end-to-end 3-chunk campaign parity (`DC-4`, `DC-5`, `DC-6`, `DC-7`).

Independence: `epic-01` and `epic-02` are independent (touching disjoint C# files with zero `.tscn` authoring) and can run in either order; `epic-03` depends on both `epic-01` and `epic-02`.

## Risks

- **Source-text substring assertions in `StayBehind.Core.Tests`:** Existing tests read `ActorPresenter.cs`, `CommandController.cs`, `TacticalHud.cs`, and `HideoutScreenController.cs` directly from disk and assert method bodies (`SpawnShotTracer`, `_Process`, `HandleSetSquadRoe`) and string tokens. Keep those exact scanned tokens/methods in the primary `.cs` files when extracting `partial` files in `epic-01`.
- **Legacy campaign scene-path assertions in `HideoutScreenTests` & `OperationSiteManifestTests`:** Switching `farmsteadManifest` and `roadsideRelayManifest` onto `RaidHost.tscn` + JSON recipes changes `OperationSnapshotDto.TargetRecipePath` (from `""` to the recipe path) and `ResolveRaidScenePathForSnapshot` / `TryQueueRaidScenePath` (from legacy standalone `.tscn` paths to `RaidHost.tscn`). Update those two campaign-routing assertions intentionally in `epic-03` while keeping `ResolveRaidScenePath(RaidSiteKind)` returning standalone `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn`.
- **Doorway lintel navmesh clearance (`>= 2.35m`):** In `FarmsteadPoiChunk.tscn` (`BarnOutbuilding`) and `RoadsideRelayPoiChunk.tscn` (`RoadsidePharmacy`), keep doorway lintel bottom clearances `>= 2.35m` (`agent_height = 2.0`, `cell_height = 0.25`) so runtime `BakeNavigationMesh(false)` (`ADR 0003`) never drops interior navmesh bridges (`ISS-4`).
