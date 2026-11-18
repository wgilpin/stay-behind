# Epic 02 — C# Breach Planner, Sensors, Input, Audio & Runtime Hooks

**Phase:** 03 Quiet Entry Breaches & Upgraded POI Routes
**Goal:** Split `CombatAudioPresenter.CovertCues.cs` (`< 750` lines), wire chunk breach descriptors and `RaidLayoutPlanner`, fix `SpatialSensorService` fixture navigation, gate right-click breach interactions in `CommandController`, present `[CUT WIRE]`/`[PRY DOOR]` markers and covert loot labels, and wire `RaidSceneAssembler` + `FogOfWarRenderer` open/rebake hooks on `BreachOpened`.
**Done criteria covered:** DC-3, DC-4

## Behaviour

`CombatAudioPresenter.cs` (`737L`) extracts procedural covert PCM synthesis into `CombatAudioPresenter.CovertCues.cs` (adding `"sfx_breach_wire"` and `"sfx_breach_pry"` `byte[]` builders while keeping all `CombatSfxTests` source-scanned tokens inside `CombatAudioPresenter.cs`). `ChunkAnchorKind` adds `WireFenceBreach = 12` and `LockedDoorBreach = 13`, `ChunkDescriptor` retains its 14-parameter constructor overload while adding a 15-parameter overload carrying `TacticalFixtures`, and `RaidLayoutPlanner` transforms local breach anchors into world-space `RaidMapDefinitionDto`. `SpatialSensorService.TryGetLootNodePosition` resolves `OrderKind.Interact` targets across `CommsRelay`, non-empty `LootNodes`, and `Locked` `TacticalFixtures` so soldiers navigate to within `2.2m` of breach points and relays automatically. `CommandController` adds `CanSoldierInteractWithNode(snapshot, selectedSoldierId, nodeId)` (without overloading the 2-arg `CanInteractWithLootNode`) so right-clicking a breach `InteractBody` (`CollisionLayer = 32`, `metadata/loot_node_id = nodeId`) dispatches `Interact` when the selected soldier carries the matching entry tool. `LootInteractablePresenter` displays `[CUT WIRE]` / `[PRY DOOR]` labels and `InteractBody` colliders while `Locked` and removes `InteractBody` once `Open`; `TacticalHud` and `HideoutScreenController` format `"BREACHING"` progress and covert `SupplyKind` labels; and `SimulationHost` responds to `SimEventKind.BreachOpened` by calling `RaidSceneAssembler.TryOpenBreachObstacle(nodeId)` (disabling the obstacle `CollisionShape3D` and re-running `NavigationRegion3D.BakeNavigationMesh(false)`) plus `FogOfWarRenderer.InvalidateStaticObstacles()`.

## Acceptance criteria

- **AC-1** — Given `ChunkDescriptor` invoked with 14 arguments (legacy reflection tests) or 15 arguments (including `WireFenceBreach` and `LockedDoorBreach` anchors), when `RaidLayoutPlanner.Plan` runs on a rotated/translated `MapRecipe`, then both constructors succeed and `RaidMapDefinitionDto` carries the transformed world-space `TacticalFixtures`.
- **AC-2** — Given a `SimulationSnapshotDto` with `CommsRelay` (`CanRigRelay = true`) and a `Locked` vs. `Open` `TacticalFixture`, when `SpatialSensorService` resolves `OrderKind.Interact` navigation targets and `CommandController.CanSoldierInteractWithNode` evaluates right-clicks across `BoltCutters`, `PryBar`, and `EntryToolKind.None` operators, then `SpatialSensorService` returns valid target positions for `CommsRelay` and `Locked` breaches (returning `false` once `Open`), `CanSoldierInteractWithNode` permits only matching-tool operators, and `CommandController.CanInteractWithLootNode` remains a single unambiguous 2-parameter static method.
- **AC-3** — Given `CombatAudioPresenter.CovertCues.cs` extracted from `CombatAudioPresenter.cs`, when source-file scans and reflection checks run on `SimEventKind.BreachOpened`, then every `.cs` file in `src/StayBehind/Scripts/` is `< 750` lines, `CombatAudioPresenter.cs` retains all `CombatSfxTests` / `StealthSensorsAndAudioTests` tokens, `AmbienceAndUiAudioPresenter*.cs` stays at `3` files, `ThreatAudioPresenter*.cs` stays at `2` files, `BuildCovertProceduralPcm16Data` returns `byte[]` for `"sfx_breach_wire"` and `"sfx_breach_pry"`, and `TryResolveActionOrStingCue` maps wire vs. door `BreachOpened` events to their distinct cues.
- **AC-4** — Given `SimulationSnapshotDto` containing `Locked` and `Open` breach fixtures, an `IsBreaching = true` soldier, and covert `SupplyKind` bundles, when `LootInteractablePresenter`, `TacticalHud`, and `HideoutScreenController` formatting helpers run, then `Locked` breaches display `[CUT WIRE]` / `[PRY DOOR]` labels (and hide/disable `InteractBody` when `Open` with zero `BoxMesh`), `TacticalHud` formats `"BREACHING"` progress and `"BRCH"` roster tags, and both `TacticalHud` and `HideoutScreenController` format readable labels for `.22 LR`, `9mm`, `SMOKE`, `THERMITE`, `PE8`, and `CLAYMORE` bundles.

## Tests

- `BreachSensorsAndHudTests.Planner_SpatialSensorService_and_CommandController_project_and_gate_breach_fixtures_preserving_14arg_ctor` — proves AC-1 and AC-2 (`ChunkDescriptor` 14-arg & 15-arg reflection, `RaidLayoutPlanner` transform, `SpatialSensorService` fixture + `CommsRelay` nav resolution, `CanSoldierInteractWithNode` tool gating, single `CanInteractWithLootNode` method).
- `BreachSensorsAndHudTests.CombatAudioPresenter_split_LootInteractablePresenter_and_Hud_present_breach_cues_markers_and_covert_loot_labels` — proves AC-3 and AC-4 (`< 750` lines across all `.cs` files, `CombatAudioPresenter.CovertCues.cs` PCM `byte[]` cues, `3`/`2` partial counts, breach marker visibility/text, `"BREACHING"` HUD text, covert `SupplyKind` formatting, zero `BoxMesh`).

## Files

- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs`
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.CovertCues.cs` (new partial)
- `src/StayBehind/Scripts/World/ChunkAnchorNode.cs`
- `src/StayBehind/Scripts/World/ChunkMetadata.cs` (keep 14-arg `ChunkDescriptor` ctor intact!)
- `src/StayBehind/Scripts/World/RaidLayoutPlanner.cs`
- `src/StayBehind/Scripts/World/RaidSceneAssembler.cs` (`TryOpenBreachObstacle` + `BakeNavigationMesh(false)` hook)
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (`BreachOpened` dispatch to `RaidSceneAssembler` & `FogOfWarRenderer`)
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs` (`InvalidateStaticObstacles` — place in `.StaticBake.cs` [`594L`] rather than bloating `FogOfWarRenderer.cs` [`703L`])
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` (`TryGetLootNodePosition` / `TryGetInteractTargetPosition`)
- `src/StayBehind/Scripts/Input/CommandController.RaycastAndSelection.cs` (`CanSoldierInteractWithNode`)
- `src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs` & `.Props.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`, `TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Formatting.cs`
- `tests/StayBehind.Core.Tests/BreachSensorsAndHudTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)

## Out of scope

- Authoring physical wire fences, locked doors, and NW pharmacy partition geometry inside `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` (Epic 03).

## Notes

- **No ambiguous reflection overloads (`AGENTS.md`):** Do **not** overload `CanInteractWithLootNode`, `ShouldDisplayLootNode`, `FormatLootNodeLabelText`, `ResolveContainerPropKind`, `ResolveLabelHeight`, `ResolveShotFiredCueKeys`, `TryResolveActionOrStingCue`, or `BuildCovertProceduralPcm16Data`. Use distinct method names (`CanSoldierInteractWithNode`, `ShouldDisplayTacticalFixture`, `FormatTacticalFixtureLabelText`) for new fixture presenters.
- **Procedural Audio Reflection Safety (`AGENTS.md`):** `BuildCovertProceduralPcm16Data` in `CombatAudioPresenter.CovertCues.cs` must return managed `byte[]` PCM buffers, wrapped into `AudioStreamWav` inside `LoadStreams()`.
- **Keep `CombatSfxTests` & `StealthSensorsAndAudioTests` source scans green:** Leave `StepEventsDispatched`, `PauseChanged`, `ResolveShotFiredCueKeys`, `ResolveWoundAndRevivalCueKeys`, `TryResolveActionOrStingCue` (including `CorpseDiscovered`, `CheckInMissed`, `SimEventKind.PatrolRouted`, `"sting_patrol_routed"`), `Active2DPlayerCount`, and `Play2DCue` inside `CombatAudioPresenter.cs` when extracting `CombatAudioPresenter.CovertCues.cs`.

---

## Build note — 2026-11-17

**Result:** green

### Tasks done

- Added `ChunkAnchorKind.WireFenceBreach` (`12`), `ChunkAnchorKind.LockedDoorBreach` (`13`), and `FixtureLabel` export to `ChunkAnchorNode.cs`; added `ChunkTacticalFixtureDescriptor` and a 15-parameter `ChunkDescriptor` constructor overload in `ChunkMetadata.cs` while keeping the 14-parameter constructor intact; and updated `RaidLayoutPlanner.cs` to transform local tactical fixtures into world-space `RaidMapDefinitionDto.TacticalFixtures`.
- Fixed `SpatialSensorService.TryGetLootNodePosition` / `TryGetInteractTargetPosition` in `SpatialSensorService.cs` to resolve `OrderKind.Interact` targets across `CommsRelay` (when `CanRigRelay`), non-empty `LootNodes`, and `Locked` `TacticalFixtures` (returning `false` once `Open`).
- Added `CommandController.CanSoldierInteractWithNode` in `CommandController.RaycastAndSelection.cs` and wired `CommandController.cs` `TryResolveLootNodeRightClick` through it so breach right-clicks dispatch `Interact` only when the selected soldier carries the matching `EntryTool` while `CanInteractWithLootNode` remains an unambiguous 2-parameter static method.
- Split procedural covert PCM synthesis into `CombatAudioPresenter.CovertCues.cs` (adding `"sfx_breach_wire"` and `"sfx_breach_pry"` `byte[]` builders), kept all `CombatSfxTests` / `StealthSensorsAndAudioTests` source-scanned tokens inside `CombatAudioPresenter.cs` (`684` lines), and mapped `SimEventKind.BreachOpened` in `TryResolveActionOrStingCue` and `OnStepEventsDispatched`.
- Added `ShouldDisplayTacticalFixture`, `FormatTacticalFixtureLabelText`, and `PresentTacticalFixtures` in `LootInteractablePresenter.cs` + `LootInteractablePresenter.Props.cs` (`[CUT WIRE]` / `[PRY DOOR]` markers and `InteractBody` colliders while `Locked`, disabling and freeing `InteractBody` once `Open`, zero `BoxMesh`).
- Updated `TacticalHud.cs`, `TacticalHud.Formatting.cs`, `TacticalHud.Panels.cs`, and `HideoutScreenController.Formatting.cs` to format `"BREACHING"` progress, `"BRCH"` roster tags, and readable `.22 LR`, `9mm`, `SMOKE`, `THERMITE`, `PE8`, and `CLAYMORE` labels.
- Added `RaidSceneAssembler.TryOpenBreachObstacle` (`NavigationRegion3D.BakeNavigationMesh(false)`), `FogOfWarRenderer.InvalidateStaticObstacles()` in `FogOfWarRenderer.StaticBake.cs`, and `SimulationHost` `BreachOpened` signal + runtime dispatch in `SimulationHost.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/BreachSensorsAndHudTests.fs` (wired into `StayBehind.Core.Tests.fsproj`):
  - `BreachSensorsAndHudTests.Planner_SpatialSensorService_and_CommandController_project_and_gate_breach_fixtures_preserving_14arg_ctor`
  - `BreachSensorsAndHudTests.CombatAudioPresenter_split_LootInteractablePresenter_and_Hud_present_breach_cues_markers_and_covert_loot_labels`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   262, Skipped:     0, Total:   262, Duration: 420 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Added `TacticalHud.Panels.cs` to the edited file list alongside `TacticalHud.cs` and `TacticalHud.Formatting.cs` so the `SelectedSearchLabel` / `SelectedSearchBar` visibility guard also displays during `soldier.IsBreaching`.
- Exposed `SpatialSensorService.TryGetInteractTargetPosition` and `HideoutScreenController.FormatSupplyKindLabel` as `public static` helpers alongside `TryResolveSoldierNavTarget` and `FormatSiteLootIntelText` so both reflection assertions and runtime formatting share a single source of truth without overloading existing methods.

### Follow-ups

- Epic 03 authors physical wire-fence and locked-door obstacle geometry (`breach_node_id` metadata) inside `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` and verifies runtime navmesh + LOS + fog opening headlessly in `RaidHost.tscn`.

### Tooling / Invariant candidates

- **Breach obstacle node contract:** `RaidSceneAssembler.TryOpenBreachObstacle(nodeId)` matches obstacle nodes under `NavigationRegion3D` by `metadata/breach_node_id == nodeId` (or node name `== nodeId`), disables all descendant `CollisionShape3D`s (and clears `CollisionLayer`/`CollisionMask`), hides or rotates the visual node, and re-runs `NavigationRegion3D.BakeNavigationMesh(false)`.

---

## Review — 2026-11-17

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `BreachSensorsAndHudTests.Planner_SpatialSensorService_and_CommandController_project_and_gate_breach_fixtures_preserving_14arg_ctor` |
| AC-2 | yes | `BreachSensorsAndHudTests.Planner_SpatialSensorService_and_CommandController_project_and_gate_breach_fixtures_preserving_14arg_ctor` |
| AC-3 | yes | `BreachSensorsAndHudTests.CombatAudioPresenter_split_LootInteractablePresenter_and_Hud_present_breach_cues_markers_and_covert_loot_labels` |
| AC-4 | yes | `BreachSensorsAndHudTests.CombatAudioPresenter_split_LootInteractablePresenter_and_Hud_present_breach_cues_markers_and_covert_loot_labels` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
