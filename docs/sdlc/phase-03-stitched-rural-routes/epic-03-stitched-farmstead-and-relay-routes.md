# Epic 03 — Stitched Farmstead & Roadside Relay Chunks and Recipes

**Phase:** 03 Stitched Rural Routes
**Goal:** Author `HedgerowLaneChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` plus `farmstead_route.json` and `roadside_relay_route.json`, switch `SiteManifest` campaign routes onto `RaidHost.tscn`, and verify end-to-end 3-chunk campaign parity.
**Done criteria covered:** DC-4, DC-5, DC-6, DC-7

## Behaviour

After this epic, both primary campaign targets—`Farmstead` and `Roadside Relay`—launch from `HideoutScreen` into `RaidHost.tscn` as `60m × 180m` (`[-30..30] × [-150..30]`) 3-chunk stitched corridors (`WoodlandBaseChunk` → `HedgerowLaneChunk` → `FarmsteadPoiChunk` or `RoadsideRelayPoiChunk`). Squads deploy inside the southern woodland clearing next to `WOODLAND BASE [E / RMB]`, advance north along the sunken/hedgerow lane into the farmstead or pharmacy/relay compound, enter cutaway buildings (`>= 2.35m` doorways, opaque split floors), scavenge all 4 site-specific containers (`Rations`/`Fuel`/`RelayCodes`/`DemoParts` at `Farmstead`; `Meds`/`Batteries`/`DemoParts` at `Roadside Relay`), stop broken-patrol runners before they reach the northern `RetreatExit`, rig `Comms Relay` (`relay-comms`) to start the QRF countdown, and fight or sprint all `~140m` back across both chunk seams into the woodland `BaseEntranceZone` (with or without bergens) to win the operation—while standalone `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn` fallbacks remain intact.

## Acceptance criteria

- **AC-1** — Given `Scenes/Chunks/HedgerowLaneChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` plus `RaidSceneAssembler.BuildDefaultChunkSceneCatalog()`, when inspected by automated geometry tests and headless Godot 4.7, then all three chunks span `60m × 60m` with flat `Y = 0.0m` (`|Y| <= 0.05m`) socket seam collars, zero `BoxMesh` resources, cutaway building doorways `>= 2.35m` high and `>= 1.4m` wide (`BarnOutbuilding` and `RoadsidePharmacy`), and complete `LootAnchor` (`4` containers per POI), tiered `PatrolSpawn` (`Bivouac`, `Sweep`, `Reinforcement`), `Campfire`, `QrfEntryAnchor`, `RetreatExit`, and `CommsRelay` (`RoadsideRelayPoiChunk`) markers.
- **AC-2** — Given `Data/MapRecipes/farmstead_route.json` and `Data/MapRecipes/roadside_relay_route.json` loaded in `RaidHost.tscn` inside the Godot `SceneTree`, when `RaidSceneAssembler` stitches `WoodlandBase → HedgerowLane → POI` (`Bounds = [-30..30] × [-150..30]`, fog grid `120 × 360`) and bakes runtime navigation (`ADR 0003`), then `NavigationServer3D.MapGetPath` produces continuous, walkable paths from `BaseEntranceZone` (`Z = +24`) across `Z = -30` and `Z = -90` into the interiors of both `BarnOutbuilding` and `RoadsidePharmacy` and into the fenced `CommsRelay` compound, and `BuildingOcclusionController` tracks the POI buildings individually.
- **AC-3** — Given `SiteManifest.farmsteadManifest` (`ScenePath = "res://Scenes/Maps/RaidHost.tscn"`, `RecipePath = "res://Data/MapRecipes/farmstead_route.json"`) and `SiteManifest.roadsideRelayManifest` (`ScenePath = "res://Scenes/Maps/RaidHost.tscn"`, `RecipePath = "res://Data/MapRecipes/roadside_relay_route.json"`), when an `OperationState` scavenges `DemoParts` + `RelayCodes` on stitched `Farmstead`, cycles to stitched `Roadside Relay`, rigs `relay-comms`, and extracts at the woodland `BaseEntranceZone`, then `Operation.resolveRaid` awards `OperationVictory` (while forfeiting unrecovered field bergens if extracted in Fighting Order and applying `BaseExposureSummary` compromise if pursued into the woods).
- **AC-4** — Given standalone `FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`, `"spike_woodland_approach"`, `ResolveRaidScenePath(RaidSiteKind)`, and updated campaign-snapshot scene assertions in `HideoutScreenTests` / `OperationSiteManifestTests`, when the full `StayBehind.Core.Tests` suite runs, then 100% of tests pass with zero `"Godot"` substrings in `StayBehind.Core`, zero `BoxMesh`, `PlayerCommandKind = 14`, and all modified `.fs`/`.cs` files `< 750` lines.

## Tests

- `StitchedRuralRoutesTests.HedgerowLane_FarmsteadPoi_and_RoadsideRelayPoi_chunks_enforce_flat_seams_235m_doorways_zero_BoxMesh_and_three_chunk_recipe_bounds` — proves `AC-1` and `AC-2` (paired with one batched headless Godot 4.7 `--script` verification pass testing both `farmstead_route.json` and `roadside_relay_route.json` inside `RaidHost.tscn`).
- `StitchedRuralRoutesTests.SiteManifest_routes_Farmstead_and_RoadsideRelay_through_RaidHost_recipes_and_completes_scavenge_relay_rig_and_woodland_extract_victory` — proves `AC-3`.
- `StitchedRuralRoutesTests.Standalone_FarmsteadSlice1_RoadsideRelay_and_WoodlandApproach_contracts_remain_green` — proves `AC-4`.

## Files

- `src/StayBehind.Core/SiteManifest.fs`
- `src/StayBehind/Data/MapRecipes/farmstead_route.json`
- `src/StayBehind/Data/MapRecipes/roadside_relay_route.json`
- `src/StayBehind/Scenes/Chunks/HedgerowLaneChunk.tscn`
- `src/StayBehind/Scenes/Chunks/FarmsteadPoiChunk.tscn`
- `src/StayBehind/Scenes/Chunks/RoadsideRelayPoiChunk.tscn`
- `src/StayBehind/Scripts/World/RaidSceneAssembler.cs`
- `tests/StayBehind.Core.Tests/HideoutScreenTests.fs`
- `tests/StayBehind.Core.Tests/OperationSiteManifestTests.fs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/StitchedRuralRoutesTests.fs`

## Out of scope

Modifying legacy `Scenes/Maps/FarmsteadSlice1.tscn` or `Scenes/Maps/RoadsideRelay.tscn`, spawned QRF combat waves (`Phase 04`), and suppression or grenades (`Phase 05`).

## Notes

- **Exact Container `NodeId` Parity (`Logistics.fs`):**
  - In `FarmsteadPoiChunk.tscn`, name the 4 `LootAnchor` `AnchorId`s identically to `Logistics.seedFarmsteadContainers`: `"loot-shed"`, `"loot-barn"`, `"loot-west-yard"`, and `"loot-east-yard"`.
  - In `RoadsideRelayPoiChunk.tscn`, name the 4 `LootAnchor` `AnchorId`s identically to `Logistics.seedRoadsideRelayContainers` (check `Logistics.fs` for exact IDs, e.g. `"loot-pharmacy-dispensary"`, `"loot-pharmacy-storeroom"`, `"loot-relay-van"`, `"loot-relay-cabinet"`) plus one `ChunkAnchorKind.CommsRelay` (`10`) anchor inside the fenced relay compound!
- **Doorway Clearance (`>= 2.35m`):** In `FarmsteadPoiChunk.tscn`, place `BarnOutbuilding`'s `DoorLintel` `BoxShape3D` high enough (`bottom Y >= 2.35m`, unlike Slice 1 `FarmsteadSlice1.tscn`'s `2.05m` `ISS-4` lintel) and `RoadsidePharmacy`'s `DoorLintel` at `bottom Y >= 2.35m` so runtime `BakeNavigationMesh(false)` (`ADR 0003`) produces clean interior doorway polygons automatically!
- **Intentional Test Contract Updates:** Update `OperationSiteManifestTests.fs` (lines 59 & 68, where Phase 02 asserted `TargetRecipePath = ""` before Phase 03 recipes existed) and `HideoutScreenTests.fs` (lines 301–323, where `ResolveRaidScenePathForSnapshot`, `ResolveTargetRaidScenePath`, and `TryQueueRaidScenePath` on campaign `OperationState` now return `"res://Scenes/Maps/RaidHost.tscn"`, while `ResolveRaidScenePath(RaidSiteKind)` still returns standalone `FarmsteadSlice1.tscn` / `RoadsideRelay.tscn`).
