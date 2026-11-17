# Epic 03 — Upgraded `Farmstead` & `RoadsideRelay` POI Chunks & Navmesh Re-Bake

**Phase:** 03 Quiet Entry Breaches & Upgraded POI Routes
**Goal:** Author wire-fence flanking breaches, `PryBar`-locked covert-stash rooms, and unarmoured lookout posts on `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn`, and verify runtime collider disable, `BakeNavigationMesh(false)`, Jolt sightlines, and fog invalidation headlessly in `RaidHost.tscn`.
**Done criteria covered:** DC-5, DC-6

## Behaviour

`FarmsteadPoiChunk.tscn` adds a physical perimeter barrier across the southern/western yard choke featuring a breachable wire-fence section on the west flank (`breach-farm-wire`, `WireFenceBreach`, blocking navmesh pathfinding while keeping standing sightlines open through the wire), a `PryBar`-locked door (`breach-farm-barn-door`, `LockedDoorBreach` on `ObstacleLayer = 4`) across `BarnOutbuilding`'s south doorway `(8.5, 0, -13.2)` gating `loot-barn`'s covert stash, and an unarmoured lookout post watching the flank. `RoadsideRelayPoiChunk.tscn` splits `CommsRelayCompound`'s east chain-link fence around `(15.0, 0, -13.5)` for a `BoltCutters` wire breach (`breach-relay-wire`, bypassing the guarded south gate at `(8.0, 0, -9.0)`), partitions the NW corner of `RoadsidePharmacy` (`X ∈ [-14.3, -10.6], Z ∈ [-1.8, +2.2]`) with a compliant doorway lintel (`>= 2.35m` high × `>= 1.4m` wide) and a `PryBar`-locked door (`breach-relay-backroom-door`, `ObstacleLayer = 4`) sealing `loot-pharmacy-backroom` (`(-12.2, 0, +0.5)`) without obstructing `patrol-2` / `sweep-2` waypoints at `X = -9.5`, and positions an unarmoured flank lookout. Inside `RaidHost.tscn`, unbreached obstacles block `NavigationServer3D.MapGetPath` (and closed doors block Jolt `ObstacleLayer` raycasts and static fog visibility) until `BreachOpened` disables their colliders, re-bakes the unified navmesh (`~12 ms`), and invalidates static fog obstacles.

## Acceptance criteria

- **AC-1** — Given `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn`, when parsed by `UpgradedPoiRoutesTests` and `StitchedRuralRoutesTests`, then each chunk declares one `WireFenceBreach` and one `LockedDoorBreach` anchor paired with `metadata/breach_id` `StaticBody3D` obstacles, retains `4` `LootAnchor`s and existing `Bivouac`/`Sweep`/`Reinforcement` patrol counts (with `patrol-1..3` campfire warmers and distinct `sweep-1..6` IDs intact), keeps every `*WallsBody/*Lintel` doorway `>= 2.35m` high × `>= 1.4m` wide, and contains zero `BoxMesh` sub-resources.
- **AC-2** — Given `RaidHost.tscn` assembled headlessly from `farmstead_route.json` and `roadside_relay_route.json` before breaching, when querying `NavigationServer3D.MapGetPath` and Jolt `ObstacleLayer` raycasts, then no short path routes through `breach-farm-wire`, `breach-farm-barn-door` (into `loot-barn`), `breach-relay-wire` (across east fence `X = 15.0`), or `breach-relay-backroom-door` (into `loot-pharmacy-backroom`), closed `LockedDoorBreach` colliders block `ObstacleLayer` sightlines while `WireFenceBreach` leaves standing `ObstacleLayer` sightlines clear, and all patrol waypoints (`patrol-2`/`sweep-2` at `X = -9.5`) remain reachable on the initial navmesh.
- **AC-3** — Given `RaidHost.tscn` running `SimulationHost` on both routes, when `soldier-1` (`BoltCutters`) breaches the wire fence and `soldier-3` (`PryBar`) breaches the locked door (`SimEventKind.BreachOpened`), then the corresponding `CollisionShape3D` disables, `NavigationRegion3D.BakeNavigationMesh(false)` completes synchronously, `FogOfWarRenderer.InvalidateStaticObstacles` refreshes static door occlusion, Jolt sightlines pass cleanly through the opened doorway, and `NavigationServer3D.MapGetPath` finds a direct walkable path across the breached wire gap and straight into `loot-barn` and `loot-pharmacy-backroom`.

## Tests

- `UpgradedPoiRoutesTests.Farmstead_and_RoadsideRelay_chunks_author_wire_and_door_breaches_compliant_lintels_zero_BoxMesh_and_unarmoured_lookouts` — proves AC-1 (`.tscn` anchor/metadata/lintel/`BoxMesh`/patrol-count verification across both POI chunks + `RaidLayoutPlanner` route hydration).
- `UpgradedPoiRoutesTests.Headless_RaidHost_blocks_unbreached_routes_and_opens_navmesh_LOS_and_fog_on_BreachOpened` — proves AC-2 and AC-3 (batched headless Godot `4.7.2` `--script` verification on `farmstead_route.json` and `roadside_relay_route.json` testing pre-breach navmesh/Jolt blocking, patrol waypoint reachability, `BreachOpened` re-bake, post-breach `MapGetPath` into `loot-barn` and `loot-pharmacy-backroom`, and doorway LOS/fog opening).

## Files

- `src/StayBehind/Scenes/Chunks/FarmsteadPoiChunk.tscn`
- `src/StayBehind/Scenes/Chunks/RoadsideRelayPoiChunk.tscn`
- `tests/StayBehind.Core.Tests/UpgradedPoiRoutesTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)

## Out of scope

- Modifying legacy standalone `FarmsteadSlice1.tscn` or `RoadsideRelay.tscn` (`SiteLootDemolitionPrepTests` and `ISS-4` rely on their existing pre-baked standalone navmeshes).
- Adding Phase 04 `ExteriorPe8Target` / `InteriorThermiteTarget` sabotage props or Phase 05 smoke/Claymore visuals.

## Notes

- **WireFence vs. LockedDoor collision layers:** Put `LockedDoorBreach` `StaticBody3D` nodes on `collision_layer = 4` (`ObstacleLayer`, height `>= 2.4m`) as siblings *outside* `*WallsBody` (so `StitchedRuralRoutesTests.assertDoorwayClearance` continues checking only permanent `*WallsBody/*Lintel` openings). Put `WireFenceBreach` `StaticBody3D` nodes on `collision_layer = 16` (`CoverLayer`) or `64` (parsed by `NavigationRegion3D`'s `StaticColliders` bake so pathfinding is blocked when intact, while excluded from standing `ObstacleLayer = 4` sightline raycasts so operators and sentries see through wire).
- **Zero `BoxMesh` (`CONTEXT.md`):** Build fence posts, wire strands, door leaves, and partition wall meshes from `CylinderMesh`, `QuadMesh`, `PrismMesh`, `PlaneMesh`, or `.glb` assets—never `BoxMesh` (`BoxShape3D` for physics collision is allowed).
- **Headless Godot execution (`AGENTS.md` & `CONTEXT.md`):** Run `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <script.gd>` outside the sandbox (`BypassSandbox: true`) with strict GDScript type annotations, attaching `RaidHost.tscn` to `get_root()` in `_initialize()` and deferring assertions via `call_deferred` so C# `_Ready()` and `RaidSceneAssembler` run first.
