# Epic 02 — Parish Session Split, Hideout Routing & Multi-POI Layout Planner

**Phase:** 01 Seeded Parish Canvas & Multi-POI Village Tracer
**Goal:** Split `OperationSession.cs` and `SimulationHost.cs` below `600` lines, wire `OperationSession` and `HideoutScreenController` for `14`-day Parish campaigns alongside legacy `7`-day tests, and add pure C# `ParishLayoutPlanner` and `ParishGeometryBuilder`.
**Done criteria covered:** DC-3, DC-4, DC-5

## Behaviour

`OperationSession.cs` and `SimulationHost.cs` are refactored below `600` lines (targeting `<= 450` lines) via cohesive `partial` files without disturbing any existing reflection or source-text test. Launching the live game (`OperationSession` autoload or `StartNewParishOperation()`) boots into a `DAY 1 / 14` Parish Sector on `HideoutScreen` (displaying parish sector status and hiding/disabling the single-site cycler), while `new OperationSessionCoordinator()` in tests preserves `DAY 1 / 7` `"Farmstead"` defaults. Pure C# `ParishLayoutPlanner` transforms a `ParishBlueprintDto` plus `ChunkDescriptor`s into a collision-free namespaced `RaidMapDefinitionDto`, and `ParishGeometryBuilder` computes managed road-ribbon, closed house-shell, and hedge mesh/collider specs using zero `BoxMesh` types.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scripts/CoreBridge/`, when line counts and source scans are checked, then `OperationSession.cs`, `SimulationHost.cs`, and their extracted `partial` files each contain fewer than `600` lines (with primary files `<= 450` lines) while preserving all existing source-scanned members in `OperationSession.cs` and `SimulationHost.cs`.
- **AC-2** — Given `OperationSessionCoordinator`, when constructed via parameterless `new OperationSessionCoordinator()`, then `Day = 1`, `MaxDays = 7`, and `TargetSiteId = "farmstead"` (`StartNewOperation()` resets to `1 / 7`); when constructed via `OperationSessionCoordinator.CreateParish()` (used by live `OperationSession`) or `StartNewParishOperation()`, then `Day = 1`, `MaxDays = 14`, `IsParishOperation = true`, `StartNewOperation()` resets to a `14`-day parish, and `HideoutScreenController.BuildViewModel` formats `DAY 1 / 14` and parish sector target text.
- **AC-3** — Given a `ParishBlueprintDto` and `ChunkDescriptor`s for `woodland_base`, `farmstead_poi`, and `roadside_relay_poi`, when `ParishLayoutPlanner.Plan` executes, then `Bounds` equals `[-90..90] × [-120..120]`, `BaseEntrance` matches the placed `WoodlandBase` woodland zone, `CommsRelayAnchor` resolves from `roadside_relay_poi`, and all `LootAnchors`, `TacticalFixtures`, and patrol `ActorId`s are namespaced (`<instanceId>:<id>`) with zero duplicate keys while keeping `patrol-1..3` campfire-warmer semantics per POI (`AGENTS.md`).
- **AC-4** — Given a `ParishBlueprintDto`, when `ParishGeometryBuilder.BuildGeometryPlan` computes road strip segments, closed BUA house shell bodies/roofs, and garden hedge segments, then every generated primitive spec uses `Quad`, `Prism`, `ArrayExtrusion`, or `Cylinder` geometry kinds (zero `BoxMesh` references anywhere in source) and all shell/hedge AABBs stay outside road corridors and placed POI footprints.

## Tests

- `ParishSessionAndPlannerTests.OperationSession_and_SimulationHost_partials_stay_under_600_lines_and_route_14_day_parish_vs_legacy_7_day_operations` — verifies `< 600L` file splits, source-scan preservation, legacy `7`-day `new OperationSessionCoordinator()` vs. `14`-day `CreateParish()` / `StartNewParishOperation()`, and `HideoutScreenController.BuildViewModel` parish formatting (`AC-1`, `AC-2`).
- `ParishSessionAndPlannerTests.ParishLayoutPlanner_namespaces_multi_POI_anchors_and_patrol_IDs_without_collision` — verifies `180m × 240m` bounds, `BaseEntrance`, `CommsRelayAnchor`, and collision-free `<instanceId>:<id>` namespacing across `woodland_base`, `farmstead_poi`, and `roadside_relay_poi` descriptors (`AC-3`).
- `ParishSessionAndPlannerTests.ParishGeometryBuilder_emits_road_shell_and_hedge_specs_with_zero_BoxMesh` — verifies managed road/shell/hedge geometry specs, road/POI clearance, and zero `"BoxMesh"` text across all new and modified C# files (`AC-4`).

## Files

- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` (make `OperationSessionCoordinator` `partial`, `< 450L`)
- `src/StayBehind/Scripts/CoreBridge/OperationSession.Loadouts.cs` (new `partial`, `< 350L`)
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (`< 450L`)
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.Queries.cs` (new `partial`, `< 260L`)
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`, `src/StayBehind/Scripts/Presentation/HideoutScreenController.Formatting.cs`
- `src/StayBehind/Scripts/World/ParishLayoutPlanner.cs` (new, `< 380L`)
- `src/StayBehind/Scripts/World/ParishGeometryBuilder.cs` (new, `< 350L`)
- `tests/StayBehind.Core.Tests/ParishSessionAndPlannerTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Instantiating Godot `Node3D` parish geometry/chunks inside `RaidHost.tscn` or running `NavigationRegion3D.BakeNavigationMesh(false)` (Epic 03).
- Pre-filled Day-1 `_exploredGrid = 1.0f` town fog or `occupation_only` visibility gating (Phase 02).

## Notes

- **Source-scan invariants to preserve in primary files:**
  - Keep `OperationOutcomeKind.Active`, `ChangeSceneToFile`, `FarmsteadScenePath`, `RoadsideRelayScenePath`, `HideoutScenePath`, and `ReturnToHideout` inside `OperationSession.cs` (`HideoutScreenTests`, `RaidRoundtripTests`).
  - Keep `EnqueueCommand`, `StepEventsDispatched`, `TryOpenBreachObstacle`, `StartHatchExtraction`, and `CompleteCampaignRaid` inside `SimulationHost.cs` (`AmbienceAndUiSfxTests`, `CombatSfxTests`, `BreachSensorsAndHudTests`, `HideoutHatchTests`, `RaidRoundtripTests`).
  - Never add `ChangeSceneToFile`, `FarmsteadScenePath`, `RoadsideRelayScenePath`, or `"res://Scenes/"` to `HideoutScreenController.cs` or `HideoutScreenController.Formatting.cs` (`HideoutScreenTests.ISS_12`).
- Avoid overloading public C# methods tested via `Type.GetMethod(name, flags)` without parameter types (`AGENTS.md`: throws `AmbiguousMatchException`); give new methods distinct names (`CreateParish`, `StartNewParishOperation`, `ConsumeOrBeginParishRaid`).
- Run `Godot_mono.app --headless --path src/StayBehind --import --quit` (or provide matching `.cs.uid` files) if Godot requires `.uid` registration for new C# scripts.
