# Epic 01 — Roadside Relay Map and Multi-Site Routing

**Phase:** 05 Roadside Pharmacy and Comms Relay Finale
**Goal:** Author `RoadsideRelay.tscn` (procedural CC0 `.glb` cutaway pharmacy with `>= 2.35m` doorway, fenced comms relay compound, baked `NavigationMesh_roadside_relay`, and B-road patrol routes) and wire `RaidSiteId.RoadsideRelay` target selection and scene routing on `HideoutScreen`.
**Done criteria covered:** DC-1, DC-6, DC-7

## Behaviour

After this epic, the player can toggle `TargetSite` on `HideoutScreen` between `Farmstead` and `Roadside Relay` and launch raids into the new hand-authored `RoadsideRelay.tscn` B-road POI. `RoadsideRelay.tscn` features sculpted UK roadside/verge terrain, `RuralCoverMeshLibrary` hedgerows and dry-stone walls, a single-storey cutaway village pharmacy (`uk_pharmacy_shell.glb` + `uk_pharmacy_roof.glb` driven by `RoofCutawayController` with a doorway `>= 2.35m` high and `>= 1.4m` wide), a northern fenced comms relay compound (`uk_comms_relay_compound.glb` + `uk_comms_relay_mast.glb` with an open gate `>= 2.2m` wide), and a baked `NavigationMesh_roadside_relay` connecting southern verge spawns, the pharmacy interior floor, and the relay compound—allowing full combat, open bergen extraction, and map-edge retreat round-trips back to `HideoutScreen`.

## Acceptance criteria

- **AC-1** — Given `Domain.fs`, `Operation.fs`, and `Interop.fs`, `RaidSiteId` adds `RoadsideRelay` (`Operation.createNew` defaults `TargetSite = Farmstead` for Day 1 backwards compatibility), `Operation.selectTargetSite` (`Interop.SelectTargetSite`) switches `TargetSite` while `Outcome = OperationActive`, and `Operation.beginRaid` configures `RoadsideRelay` raids with `Simulation.RoadsideRelaySoldierSlots`, `Simulation.RoadsideRelayPatrolSpawns` (`WaypointPatrol` / `VillageSweep`), and `Simulation.RoadsideRelayRetreatExit`.
- **AC-2** — Given `src/StayBehind/Scenes/Maps/RoadsideRelay.tscn` and `src/StayBehind/Assets/Environment/`, all new procedural `.glb` assets (`uk_pharmacy_shell.glb`, `uk_pharmacy_roof.glb`, `uk_comms_relay_compound.glb`, `uk_comms_relay_mast.glb`) are valid binary glTF 2.0 files documented in `PROVENANCE.md` with `.glb.import` external `.tres` `StandardMaterial3D` bindings, `RoadsideRelay.tscn` contains zero `BoxMesh` resources, and `RoadsidePharmacy` wires `WallsBody` (`collision_layer = 4`), `FloorBody` (`collision_layer = 1`), `RoofVisual` (zero colliders), and `InteriorCutawayArea` (`RoofCutawayController.cs`, `collision_layer = 0`, `collision_mask = 2`) with doorway lintel bottom clearance `>= 2.35m` and doorway width `>= 1.4m`.
- **AC-3** — Given baked `NavigationMesh_roadside_relay` (`agent_height = 2.0`, `agent_radius = 0.5`, `cell_size = 0.25`, `cell_height = 0.25`), every `RoadsideRelaySoldierSlots` spawn, `RoadsideRelayPatrolSpawns` spawn/waypoint (including `ParishAlert` reinforcement slots), `RoadsideRelayRetreatExit`, the pharmacy doorway threshold and interior floor, and the fenced comms relay compound interior project within `<= 0.6m` XZ of baked walkable triangles without overlapping `Obstacles` (layer 4) or `CoverGridMap` (layer 16) footprints.
- **AC-4** — Given `OperationSession.cs`, `HideoutScreen.tscn`, `HideoutScreenController.cs`, and `SimulationHost.cs`, `HideoutScreen` exposes a site-switch control (`CycleTargetSiteButton` / `SelectTargetSite`) updating `TargetSiteLabel`, `HideoutScreenController.ResolveRaidScenePath` maps `Farmstead` → `res://Scenes/Maps/FarmsteadSlice1.tscn` and `RoadsideRelay` → `res://Scenes/Maps/RoadsideRelay.tscn`, and booting `RoadsideRelay.tscn` standalone without a queued campaign raid falls back cleanly to standalone defaults (`AllowOpenExtraction = false`, `TrackAmmo = false`).

## Tests

- `RoadsideRelayMapTests.RoadsideRelay_tscn_wires_glb_cutaway_pharmacy_235m_doorway_fenced_compound_zero_BoxMesh_and_connected_navmesh` — proves `AC-2` and `AC-3`.
- `RoadsideRelayMapTests.SelectTargetSite_and_HideoutScreen_switch_between_Farmstead_and_RoadsideRelay_scene_paths` — proves `AC-1` and `AC-4`.
- `RoadsideRelayMapTests.Standalone_RoadsideRelay_and_Farmstead_fallback_preserve_Slice1_and_ADR_0001_contracts` — proves `AC-4` and `DC-7`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Assets/Environment/PROVENANCE.md`
- `src/StayBehind/Assets/Environment/uk_pharmacy_shell.glb`
- `src/StayBehind/Assets/Environment/uk_pharmacy_roof.glb`
- `src/StayBehind/Assets/Environment/uk_comms_relay_compound.glb`
- `src/StayBehind/Assets/Environment/uk_comms_relay_mast.glb`
- `src/StayBehind/Scenes/Maps/RoadsideRelay.tscn`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/RoadsideRelayMapTests.fs`

## Out of scope

Asymmetric site loot tables and persistent container depletion (`Epic 02`), and `CommsRelay` rigging / `OperationVictory` (`Epic 03`).

## Notes

- Author the `.glb` meshes procedurally via a headless Godot `GLTFDocument` + `SurfaceTool` builder script (just like Slice 1's `uk_cutaway_outbuilding_shell.glb`) and bake `NavigationMesh_roadside_relay` via `NavigationServer3D` so `RoadsideRelay.tscn` ships with real baked vertices and polygons.
- Keep `DoorLintel` bottom `Y >= 2.40m` above floor level (`>= 2.35m` hard floor from `architecture.md`) so `agent_height = 2.0` + `cell_height = 0.25` voxelization never clips the pharmacy threshold (`ISS-4`).
- Keep `Operation.createNew()` defaulting to `TargetSite = Farmstead` so `HideoutScreenTests` (`Assert.Contains("Farmstead", targetSiteProp...)`) remains untouched.

## Build note — 2026-11-15

**Result:** green

### Tasks done
- Core (`Domain.fs`, `Simulation.fs`, `Operation.fs`, `Interop.fs`): Added `RaidSiteId.RoadsideRelay` and `RaidSiteKind`, defined `RoadsideRelaySoldierSlots`, `RoadsideRelayBivouacPatrolSpawns`, `RoadsideRelayVillageSweepPatrolSpawns`, `RoadsideRelayPatrolSpawns`, `RoadsideRelayReinforcementPatrol7`, `RoadsideRelayReinforcementPatrol8`, `RoadsideRelayCampfirePosition`, and `RoadsideRelayRetreatExit`, added `Operation.selectTargetSite` and `Interop.SelectTargetSite` / `Interop.CycleTargetSite` / `Interop.DefaultRoadsideRelayConfig` / `Interop.CreateRoadsideRelayConfigForGoal`, routed `Operation.beginRaid` & alert profile lookups by `op.TargetSite`, and extended `OperationSnapshotDto` with `TargetSiteKind` while keeping `Operation.createNew().TargetSite` defaulting to `Farmstead` and preserving all legacy constructors.
- Assets & Scene (`src/StayBehind/Assets/Environment/`, `src/StayBehind/Scenes/Maps/RoadsideRelay.tscn`): Procedurally generated binary glTF 2.0 assets (`uk_pharmacy_shell.glb`, `uk_pharmacy_roof.glb`, `uk_comms_relay_compound.glb`, `uk_comms_relay_mast.glb`, `uk_roadside_terrain.glb` + `shape_uk_roadside_terrain.tres`) and `StandardMaterial3D` shaders (`mat_uk_pharmacy_render.tres`, `mat_uk_tarmac_road.tres`, `mat_uk_concrete_pad.tres`), bound external `.tres` materials via `.glb.import`, updated `PROVENANCE.md`, authored `RoadsideRelay.tscn` with `RoadsidePharmacy` (`WallsBody` layer 4, `FloorBody` layer 1, non-colliding `RoofVisual`, `InteriorCutawayArea` layer 0 / mask 2 with `RoofCutawayController.cs`, `3.0 m` wide doorway with `2.46 m` lintel clearance above floor), `CommsRelayCompound` (`3.2 m` south gateway gap), `CoverGridMap` (`RuralCoverMeshLibrary.tres`, layer 16, `bake_navigation = false`), zero `BoxMesh`, full tactical/audio/weather node wiring, and baked `NavigationMesh_roadside_relay` (`89` vertices, `111` polygons).
- C# Bridge & Hideout UI (`OperationSession.cs`, `SimulationHost.cs`, `HideoutScreen.tscn`, `HideoutScreenController.cs`): Exposed `SelectTargetSite` / `CycleTargetSite` on `OperationSessionCoordinator` & `OperationSession`, added `CycleTargetSiteButton` (`mouse_filter = 0`) to `HideoutScreen.tscn`, wired `HideoutScreenController.ResolveRaidScenePath` and scene-switching in `LaunchRaid()`, and added `SimulationHost.ResolveFallbackSiteForScenePath` + `ResolveBootScenarioForSite` so standalone `RoadsideRelay.tscn` boots with Slice 1 flags (`AllowOpenExtraction = false`, `TrackAmmo = false`, `EnablePatrolRunners = false`, `EnableQrfTimer = false`) while keeping `ResolveBootScenario(OperationSessionCoordinator)` defaulting to Farmstead.

### Tests added
- `tests/StayBehind.Core.Tests/RoadsideRelayMapTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
  - `RoadsideRelay_tscn_wires_glb_cutaway_pharmacy_235m_doorway_fenced_compound_zero_BoxMesh_and_connected_navmesh`
  - `SelectTargetSite_and_HideoutScreen_switch_between_Farmstead_and_RoadsideRelay_scene_paths`
  - `Standalone_RoadsideRelay_and_Farmstead_fallback_preserve_Slice1_and_ADR_0001_contracts`

### Suite result
- `/usr/local/share/dotnet/dotnet build StayBehind.sln`: Build succeeded, 0 Warning(s), 0 Error(s).
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests`: 166 passed, 0 failed, 0 skipped (166 total).
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --quit`, `res://Scenes/Maps/RoadsideRelay.tscn --quit`, and `res://Scenes/Ui/HideoutScreen.tscn --quit`: exited 0 cleanly.

### Deviations from the plan
- Named the site-aware simulation host helper `ResolveBootScenarioForSite(OperationSessionCoordinator, RaidSiteKind)` and snapshot helper `ResolveRaidScenePathForSnapshot(OperationSnapshotDto)` rather than overloading `ResolveBootScenario` / `ResolveRaidScenePath` by name, so existing reflection calls (`GetMethod("ResolveBootScenario")`) in earlier test suites remain unambiguous.
- Added `uk_roadside_terrain.glb` + `shape_uk_roadside_terrain.tres` alongside the four named structure/mast `.glb` files so `RoadsideRelay.tscn` has a dedicated B-road carriageway and pull-in/gate aprons instead of reusing the Farmstead terrain mesh.

### Follow-ups
- None for Epic 01; Epics 02 (`epic-02-site-loot-and-demolition-prep`) and 03 (`epic-03-comms-relay-rigging-finale`) will populate site-specific pharmacy loot containers and the `relay-comms` rigging interactable inside `CommsRelayCompound`.

---

## Review — 2026-11-15

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RoadsideRelayMapTests.SelectTargetSite_and_HideoutScreen_switch_between_Farmstead_and_RoadsideRelay_scene_paths` |
| AC-2 | yes | `RoadsideRelayMapTests.RoadsideRelay_tscn_wires_glb_cutaway_pharmacy_235m_doorway_fenced_compound_zero_BoxMesh_and_connected_navmesh` |
| AC-3 | yes | `RoadsideRelayMapTests.RoadsideRelay_tscn_wires_glb_cutaway_pharmacy_235m_doorway_fenced_compound_zero_BoxMesh_and_connected_navmesh` |
| AC-4 | yes | `RoadsideRelayMapTests.SelectTargetSite_and_HideoutScreen_switch_between_Farmstead_and_RoadsideRelay_scene_paths`, `RoadsideRelayMapTests.Standalone_RoadsideRelay_and_Farmstead_fallback_preserve_Slice1_and_ADR_0001_contracts` |

### Drift

None.

### Findings

None — clean diff, zero `BoxMesh` placeholders, `2.46m` doorway lintel clearance (`>= 2.35m`), ADR 0001 Godot-free `StayBehind.Core/*.fs` verified, `166/166` tests passing with `0` warnings and `0` errors.

### Follow-ups

None.
