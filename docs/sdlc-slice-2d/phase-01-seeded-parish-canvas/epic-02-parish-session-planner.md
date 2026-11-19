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

## Build note — 2026-11-19

### Tasks done

- Split `OperationSession.cs` (`366` lines) into `OperationSession.cs` + `OperationSession.Loadouts.cs` (`289` lines) and `SimulationHost.cs` (`388` lines) into `SimulationHost.cs` + `SimulationHost.Queries.cs` (`219` lines), keeping all source-scanned members (`OperationOutcomeKind.Active`, `ChangeSceneToFile`, `FarmsteadScenePath`, `RoadsideRelayScenePath`, `HideoutScenePath`, `ReturnToHideout`, `EnqueueCommand`, `StepEventsDispatched`, `TryOpenBreachObstacle`, `StartHatchExtraction`, `CompleteCampaignRaid`, `CurrentRoe`, `CanExtract`) in the primary files.
- Wired `OperationSessionCoordinator` and `OperationSession` for `14`-day Parish Sector campaigns (`CreateParish()`, `CreateParishWithSeed`, `StartNewParishOperation()`, `StartNewParishOperationWithSeed`, `ConsumeOrBeginParishRaid`, `TryGetParishBlueprint`, `IsParishOperation`, `RaidHostScenePath` snapshot routing, and defaulting live `OperationSession` autoload to `CreateParish()`) while preserving parameterless `new OperationSessionCoordinator()` legacy `DAY 1 / 7` `"farmstead"` compatibility.
- Updated `HideoutScreenViewModel.cs`, `HideoutScreenController.Formatting.cs` (`FormatParishTargetSiteText`), and `HideoutScreenController.Bindings.cs` to render `DAY 1 / 14` and parish sector status while hiding and disabling `CycleTargetSiteButton` when `IsParishOperation = true` (without adding scene paths or `ChangeSceneToFile` to `HideoutScreenController*.cs`).
- Added pure C# `ParishLayoutPlanner.cs` (`325` lines) transforming `ParishBlueprintDto` + `ChunkDescriptor`s (`woodland_base`, `farmstead_poi`, `roadside_relay_poi`) into `180m × 240m` `RaidMapDefinitionDto` with `<instanceId>:<id>` namespaced loot, tactical fixtures, and patrol `ActorId`s (`patrol-1..3` / `sweep-1..N`).
- Added pure C# `ParishGeometryBuilder.cs` (`366` lines) emitting `Quad` ground/road strips, `ArrayExtrusion` closed house bodies and garden hedges, and `Prism` gable roofs (`0` `BoxMesh` references) with road and POI footprint clearance checks, and registered `.cs.uid` files via Godot `--import --quit`.

### Tests added

- `tests/StayBehind.Core.Tests/ParishSessionAndPlannerTests.fs`:
  - `OperationSession_and_SimulationHost_partials_stay_under_600_lines_and_route_14_day_parish_vs_legacy_7_day_operations`
  - `ParishLayoutPlanner_namespaces_multi_POI_anchors_and_patrol_IDs_without_collision`
  - `ParishGeometryBuilder_emits_road_shell_and_hedge_specs_with_zero_BoxMesh`

### Suite

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Result: `Passed!  - Failed:     0, Passed:   331, Skipped:     0, Total:   331, Duration: 457 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Updated `SimulationPresets.tunePatrolForGoal` in `src/StayBehind.Core/SimulationPresets.fs` to strip optional `<instanceId>:` prefixes when matching `patrol-1..3` (mirroring `Acoustics.isDesignatedFlankLookoutId`), so namespaced `ParishLayoutPlanner` campfire warmers (`<instanceId>:patrol-1..3`) preserve `IsCampfireWarmer = true` in `Interop.CreateScenarioFromMapDefinition`.
- `ParishGeometryBuilder.cs` is `366` lines (below `400`-line soft cap and `600`-line hard cap, `16` lines over the `< 350L` estimate in `## Files`).

### Follow-ups

- None.

### Tooling / Invariant candidates

- `SquadRoeTests` and `OpenExtractionTests` scan `SimulationHost.cs` directly for `"CurrentRoe"` and `"CanExtract"`; keep those properties in `SimulationHost.cs` when extracting read-only query members into `SimulationHost.Queries.cs`.
- `PresenterInputSplitTests` reflects `HideoutScreenController.FormatTargetSiteText` without parameter types; use distinct method names (such as `FormatParishTargetSiteText`) instead of overloading existing reflected C# methods.


---

## Review — 2026-11-19

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishSessionAndPlannerTests.OperationSession_and_SimulationHost_partials_stay_under_600_lines_and_route_14_day_parish_vs_legacy_7_day_operations` |
| AC-2 | yes | `ParishSessionAndPlannerTests.OperationSession_and_SimulationHost_partials_stay_under_600_lines_and_route_14_day_parish_vs_legacy_7_day_operations` |
| AC-3 | yes | `ParishSessionAndPlannerTests.ParishLayoutPlanner_namespaces_multi_POI_anchors_and_patrol_IDs_without_collision` |
| AC-4 | yes | `ParishSessionAndPlannerTests.ParishGeometryBuilder_emits_road_shell_and_hedge_specs_with_zero_BoxMesh` |

### Drift

- `docs/adr/0001-fsharp-core-sensor-snapshot.md` L22 (`CONTEXT.md` L39): `src/StayBehind/Scripts/CoreBridge/OperationSession.cs:2,31` imports `Microsoft.FSharp.Core` and inspects `_operationState.Parish` via `OptionModule.IsSome` instead of calling `Interop.TryGetParishBlueprint(_operationState, out _)` or `CurrentSnapshot.IsParishOperation` (minor, non-blocking).

### Findings

- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs:2,31`: Direct `Microsoft.FSharp.Core.OptionModule.IsSome(_operationState.Parish)` bypasses the `Interop` façade (low severity — log as follow-up).

### Follow-ups

- Remove `using Microsoft.FSharp.Core;` and replace `OptionModule.IsSome(_operationState.Parish)` in `src/StayBehind/Scripts/CoreBridge/OperationSession.cs:2,31` with `Interop.TryGetParishBlueprint(_operationState, out _)` or `CurrentSnapshot.IsParishOperation`.
