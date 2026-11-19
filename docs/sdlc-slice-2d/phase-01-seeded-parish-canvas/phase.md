# Phase 01 — Seeded Parish Canvas & Multi-POI Village Tracer

**Goal:** Split `OperationSession.cs` and `SimulationHost.cs`, generate a deterministic `180m × 240m` `ParishBlueprint` (`OperationState.Parish = Some ...`, `MaxDays = 14`), and assemble roads, BUA closed shells/hedges, `WoodlandBase`, and namespaced `Farmstead` + `RoadsideRelay` POIs under one unified `NavigationRegion3D`.

## Scope

- **Pure F# (`src/StayBehind.Core/`):** Add `ParishTypes.fs` and `ParishGenerator.fs` (seeded `180m × 240m` bounds, country road polylines, BUA polygon, pairwise non-overlapping `WoodlandBase` + `Farmstead` + `RoadsideRelay` POI placements, and roadside closed house shell/hedge lots with road/POI clearance); extend `OperationState` with `Parish: ParishSectorState option` (`Operation.createNewParishWithSeed`, `MaxDays = 14`), namespace multi-POI container/fixture IDs (`<instanceId>:<localId>`), persist multi-POI containers across parish sorties without ending the `14`-day campaign early when `RoadsideRelay` is sabotaged, and expose `ParishBlueprintDto` + trailing `OperationSnapshotDto` parish fields via `Interop`.
- **C# CoreBridge & UI (`src/StayBehind/Scripts/CoreBridge/`, `Presentation/`):** Split `OperationSession.cs` (`711L`) and `SimulationHost.cs` (`658L`) below `600` lines (targeting `<= 450` lines) via `partial` files while keeping `new OperationSessionCoordinator()` legacy `7`-day compatibility intact; default live `OperationSession` autoload boot to the `14`-day Parish campaign and update `HideoutScreenController` when `IsParishOperation = true`.
- **C# World Planning & Godot Scene Assembly (`src/StayBehind/Scripts/World/`, `Scenes/Maps/RaidHost.tscn`):** Add pure `ParishLayoutPlanner` + `ParishGeometryBuilder` (zero `BoxMesh`) and `ParishSceneAssembler` under `RaidHost/NavigationRegion3D` to construct the continuous `180m × 240m` ground collider, road strips, closed BUA house shells + hedges, and placed POI chunks (suppressing duplicate child `GroundBody` nodes), bake one unified `NavigationRegion3D` mesh, and configure `180m × 240m` camera and fog bounds.

## Done criteria

1. **DC-1:** `Operation.createNewParishWithSeed` creates an active `14`-day operation (`MaxDays = 14`, `Parish.IsSome`) whose `ParishBlueprint` spans `180m × 240m` (`[-90..90] × [-120..120]`), generates `1–2` road polylines and a BUA polygon, places `WoodlandBase`, `Farmstead`, and `RoadsideRelay` inside bounds with zero AABB overlap, and stamps closed BUA house shells/hedges outside road and POI clearances—while `Operation.createNew()` remains an unchanged `7`-day operation (`Parish = None`).
2. **DC-2:** Calling `ParishGenerator` with the same `uint32` seed produces identical road polylines, BUA vertices, POI transforms, and roadside shell transforms, and running multi-day parish sorties (`beginRaidWithMap` → `resolveRaid` → next day) preserves the exact `ParishBlueprint` coordinates across days.
3. **DC-3:** Multi-POI parish planning and raid folding namespace container, tactical-fixture, and patrol IDs as `<instanceId>:<localId>` so placing `Farmstead` and `RoadsideRelay` on one map causes zero ID collisions, persists looted container contents for both POIs across sorties, and keeps `OperationOutcome.OperationActive` when `RoadsideRelay` is rigged inside a Parish operation.
4. **DC-4:** `OperationSession.cs` and `SimulationHost.cs` are split below `600` lines via `partial` files while preserving existing reflection/source-scan invariants (`new OperationSessionCoordinator()` stays `DAY 1 / 7` `"Farmstead"`), `OperationSession` autoload / `StartNewParishOperation()` boots `DAY 1 / 14` Parish mode, and `HideoutScreenController.BuildViewModel` displays parish sector status instead of single-site cycling when `IsParishOperation = true`.
5. **DC-5:** `ParishGeometryBuilder` and `ParishSceneAssembler` build the `180m × 240m` ground plane, country road ribbons, and closed BUA house shells + garden hedges using `ArrayMesh`, `PrismMesh`, `QuadMesh`, or `CylinderMesh` (zero `BoxMesh` in source or scenes) and disable duplicate embedded `GroundBody` meshes/colliders on instanced child POI chunks.
6. **DC-6:** Assembling a seeded parish inside `RaidHost.tscn` instantiates the unified `180m × 240m` ground, roads, BUA shells, `WoodlandBaseChunk`, `FarmsteadPoiChunk`, and `RoadsideRelayPoiChunk` under `NavigationRegion3D`, bakes one unified navigation mesh, expands `IsometricCameraRig` and `FogOfWarRenderer` to `180m × 240m` bounds, and produces continuous `NavigationServer3D.MapGetPath` routes from the woodland hatch to both `Farmstead` and `RoadsideRelay` while routing around closed BUA house shells.

## Not in this phase

- Pre-filled Day-1 `_exploredGrid = 1.0f` town fog or `occupation_only` prop/crate LOS gating (Phase 02).
- Persistent open breaches/wrecked fixtures across days, Fighting-Order `FieldStashes`, or `ScavengeCottageChunk.tscn` (Phase 02).
- `RussianGarrisonPoiChunk.tscn`, localised POI alert scoping, or `8`-man armoured QRF waves (Phase 03).
- `28`-troop `GarrisonReserve` depletion, Comms/Fuel/HQ sabotage multipliers, `0`-troop sector victory, or `100%` OB bunker destruction (Phase 04).

## Epics

Epics run sequentially (`01 → 02 → 03`); none are independent because Epic 02 consumes Epic 01's `ParishBlueprintDto` / `OperationState.Parish` contracts and Epic 03 mounts Epic 02's planner and geometry specs inside `RaidHost.tscn`.

1. `epic-01-parish-blueprint-core.md` — Add pure-F# `ParishTypes`, `ParishGenerator`, `OperationState.Parish` (`MaxDays = 14`), multi-POI container persistence, and `Interop` parish DTOs (`DC-1`, `DC-2`, `DC-3`).
2. `epic-02-parish-session-planner.md` — Split `OperationSession.cs` and `SimulationHost.cs`, wire `HideoutScreen` 14-day Parish mode, and build pure C# `ParishLayoutPlanner` and `ParishGeometryBuilder` (`DC-3`, `DC-4`, `DC-5`).
3. `epic-03-parish-canvas-assembly.md` — Assemble the `180m × 240m` parish canvas, BUA shells, roads, and placed POI chunks under `RaidHost/NavigationRegion3D` with unified navmesh baking and headless Godot verification (`DC-5`, `DC-6`).

## Risks

- **Exact-path source-scan tests on `OperationSession.cs` and `SimulationHost.cs`:** `HideoutScreenTests`, `RaidRoundtripTests`, `AmbienceAndUiSfxTests`, and `CombatSfxTests` assert specific method/constant strings inside the primary `.cs` files (`OperationOutcomeKind.Active`, `ChangeSceneToFile`, `FarmsteadScenePath`, `RoadsideRelayScenePath`, `HideoutScenePath`, `ReturnToHideout`, `EnqueueCommand`, `StepEventsDispatched`). Epic 02 keeps those members in the primary files and moves loadout/query bulk into `OperationSession.Loadouts.cs` and `SimulationHost.Queries.cs`.
- **Child POI `GroundBody` overlap on the `180m × 240m` canvas:** `WoodlandBaseChunk`, `FarmsteadPoiChunk`, and `RoadsideRelayPoiChunk` each include a local `60m × 60m` `GroundBody` at `Y = 0.0m`. Epic 03 disables child `GroundBody` visuals and colliders when instancing onto the unified `180m × 240m` parish ground so road ribbons (`Y = +0.02m`) never Z-fight and Jolt/`NavigationRegion3D` never double-bake overlapping ground planes.
