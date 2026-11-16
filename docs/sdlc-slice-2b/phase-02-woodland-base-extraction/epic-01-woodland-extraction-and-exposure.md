# Epic 01 — Physical Woodland Base Extraction & Exposure Summary

**Phase:** 02 Woodland Base Extraction & Hideout Exposure
**Goal:** Add physical `BaseEntranceZone` extraction (with/without bergens, disabling `RetreatMapEdge`) and extraction-tick `BaseExposureSummary` across `StayBehind.Core`, `SpatialSensorService`, `CommandController`, and `TacticalHud.Formatting`.
**Done criteria covered:** DC-1, DC-2, DC-7

## Behaviour

After this epic, any raid configured with `BaseEntrance = Some zone` (`zone.IsWoodland = true`) replaces instant `BergenCache` / `RetreatMapEdge` extraction with physical withdrawal back to the woodland `BaseEntranceZone`. `CanExtract` is `true` from the start of an open-extraction woodland raid whether squadmates are wearing their bergens or left them cached forward, while `OrderRetreatMapEdge` / `OrderRetreatSquad` are disabled (`CanRetreatMapEdge = false`). Ordering `Extract` (`E` or right-clicking a `base_entrance` collider) steers all living (`Hp > 0`) soldiers to `zone.Center` (while right-clicking `bergen_cache` retrieves/moves to cached packs rather than extracting there). Once all living mobile squadmates enter `zone.Radius`, the raid resolves `Victory(extracted, lost)`—recording unrevived `0`-HP teammates as `lost`, forfeiting `CachedBergenLoot` if `BergenCache` was left outside `zone.Radius`, and capturing `BaseExposureSummary` (`AnySquadmateInEnemyLos`, `NearestEnemyDistance`, `CompromiseDelta`) from `SensorSnapshot.Sightlines` and active enemy positions. Legacy scenarios with `BaseEntrance = None` behave identically to Slice 1/2A.

## Acceptance criteria

- **AC-1** — Given a `SimulationState` with `BaseEntrance = Some zone` (`IsWoodland = true`) and `AllowOpenExtraction = true`, when `BergenCache = Uncached` (`CarryingBergen = true`) or `BergenCache = CachedAt fieldPos`, then `SimulationSnapshotDto.HasBaseEntrance` and `CanExtract` are `true`, `CanRetreatMapEdge` is `false`, `OrderRetreatMapEdge` / `OrderRetreatSquad` are ignored, and `OrderExtract` / `OrderExtractSquad` place living (`Hp > 0`) soldiers into `ActiveOrder = Extract` sprinting toward `zone.Center`.
- **AC-2** — Given a woodland-base raid where `soldier-4` is downed (`Hp = 0`) outside `zone.Radius`, `BergenCache = CachedAt fieldPos` lies outside `zone.Radius` holding heavy loot, and living `soldier-1..3` hold `PocketItem`s (or worn `CarriedBergenLoot`), when `soldier-1..3` enter `zone.Radius` with `ActiveOrder = Extract`, then `Outcome` resolves to `Victory(["soldier-1"; "soldier-2"; "soldier-3"], ["soldier-4"])`; when `fieldPos` is outside `zone.Radius`, `BergenCache` resets to `Uncached` and `CachedBergenLoot` is cleared (`[]`) while worn `CarriedBergenLoot` and `PocketItem`s remain intact.
- **AC-3** — Given woodland `BaseEntranceZone` extraction completing on tick `T`, when `Simulation.step` evaluates `input.Sensors.Sightlines` and living non-escaped patrol positions, then `SimulationState.BaseExposure` (and `SimulationSnapshotDto.BaseExposure`) records `AnySquadmateInEnemyLos` (`+35` `CompromiseDelta` when any living active enemy has `HasLineOfSight = true` to an extracted survivor) plus proximity `CompromiseDelta` (`+25` when `NearestEnemyDistance <= 15.0f`, `+12` when `15.0f < NearestEnemyDistance <= 30.0f`, `+0` when `> 30.0f` or no active enemies remain, reporting `NearestEnemyDistance = 999.0f`).
- **AC-4** — Given `SpatialSensorService.TryResolveSoldierNavTarget`, `CommandController`, and `TacticalHud.Formatting`, when `snapshot.HasBaseEntrance` is `true`, then `OrderKind.Extract` steers to `snapshot.BaseEntranceZone.Center`, `CanTriggerRetreatSquad` returns `false`, right-clicking a `base_entrance` collider issues `PlayerCommandDto.Extract(selectedId)`, right-clicking `bergen_cache` retrieves/moves to the cache instead of extracting, and `TacticalHud` formats woodland base extraction and victory exposure status while `BaseEntrance = None` scenarios preserve all Slice 1/2A behaviour.

## Tests

- `WoodlandBaseExtractionTests.Woodland_base_raid_unlocks_immediate_extract_rejects_map_edge_retreat_and_rallies_living_squad_while_marking_downed_field_casualties_lost` — proves `AC-1` and `AC-2` (casualty & rally rules).
- `WoodlandBaseExtractionTests.Extracting_in_Fighting_Order_forfeits_unrecovered_field_BergenCache_while_keeping_worn_bergen_and_pocket_loot` — proves `AC-2` (bergen forfeiture vs. recovery).
- `WoodlandBaseExtractionTests.Extracting_at_BaseEntranceZone_computes_BaseExposureSummary_from_enemy_LOS_and_proximity_tiers` — proves `AC-3`.
- `WoodlandBaseExtractionTests.SpatialSensorService_CommandController_and_TacticalHud_route_extract_to_BaseEntranceZone_and_preserve_bergen_retrieve` — proves `AC-4`.
- `WoodlandBaseExtractionTests.Legacy_BaseEntrance_None_scenarios_preserve_BergenCache_extract_and_MapEdge_retreat` — proves `DC-7` backwards compatibility.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/SimulationCommands.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSimulationSnapshotDto.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Input/CommandController.Extraction.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/WoodlandBaseExtractionTests.fs`

## Out of scope

`Operation.fs` splitting, `SiteManifest`, and `HideoutCompromise` campaign folding (`Epic 02`), and 3D `BaseEntrancePresenter` / `RaidHost.tscn` scene wiring (`Epic 03`).

## Notes

- Keep `PlayerCommandKind` at exactly `14` cases (`OrderExtract` / `OrderExtractSquad` already exist!) and never write `"Godot"` anywhere in `src/StayBehind.Core/*.fs` (even in comments).
- Preserve all existing `SimulationSnapshotDto` constructors and `CommandController.CanTriggerRetreatSquad(bool, int)` signature (add a distinct helper such as `CanTriggerRetreatSquadForSnapshot(SimulationSnapshotDto)` rather than overloading `CanTriggerRetreatSquad`, avoiding `AmbiguousMatchException` per `AGENTS.md`).
- Put any new `CommandController` right-click `base_entrance` / `bergen_cache` resolution helpers into a `CommandController.Extraction.cs` `partial` file so `CommandController.cs` does not grow before its Phase 03 split.

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `BaseExposureSummary` and `SimulationState.BaseExposure: BaseExposureSummary option` in `src/StayBehind.Core/Domain.fs` (initialized to `None` in `SimulationPresets.fs`).
- Added `SimulationPresets.hasWoodlandBaseEntrance`, updated `SimulationCommands.applyCommand` (`OrderExtract` / `OrderExtractSquad` unlocked without requiring `BergenCache` and `OrderRetreatMapEdge` / `OrderRetreatSquad` disabled when `hasWoodlandBase` is active), and updated `SimulationSoldiers.stepSoldier` (`Extract` steers to `zone.Center` within `zone.Radius` on XZ).
- Updated `Simulation.fs` to resolve woodland `BaseEntranceZone` `Victory(extracted, lost)` for all living mobile (`Hp > 0`) soldiers inside `zone.Radius`, mark unrevived `0`-HP teammates as `lost`, forfeit unrecovered `CachedBergenLoot` (`BergenCache -> Uncached`, `CachedBergenLoot -> []`) when left outside `zone.Radius` while keeping worn `CarriedBergenLoot` and `PocketItem`s, and compute extraction-tick `BaseExposureSummary` (`+35` if any living non-escaped patrol member has `HasLineOfSight = true` to an extracted survivor, plus `+25` for `NearestEnemyDistance <= 15.0f`, `+12` for `<= 30.0f`, or `0` when `> 30.0f` / no active enemies with `NearestEnemyDistance = 999.0f`).
- Extended `SimulationSnapshotDto` and `InteropSnapshotMapping.ToSnapshot` with `HasBaseEntrance`, `BaseEntranceZone`, `CanRetreatMapEdge`, `HasBaseExposure`, and `BaseExposure`, preserving all legacy constructor overloads and keeping `InteropSimulationSnapshotDto.fs` under 750 lines (`718` lines).
- Updated `SpatialSensorService.TryResolveSoldierNavTarget` (`OrderKind.Extract` targets `BaseEntranceZone.Center` when `HasBaseEntrance`), added `CommandController.Extraction.cs` (`CanTriggerRetreatSquadForSnapshot`, `TryResolveBaseEntranceRightClick`, `TryResolveBergenCacheRightClick`), updated `CommandController.cs` (`RightClickHitCandidate` 7-arg constructor chaining legacy 6-arg overload, `base_entrance` extract, `bergen_cache` retrieve/move in woodland mode), and added `FormatSquadExtractionStatusText` / `FormatVictoryExtractionSummaryText` in `TacticalHud.Formatting.cs` wired via `TacticalHud.cs` and `TacticalHud.Panels.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/WoodlandBaseExtractionTests.fs`:
  - `Woodland_base_raid_unlocks_immediate_extract_rejects_map_edge_retreat_and_rallies_living_squad_while_marking_downed_field_casualties_lost`
  - `Extracting_in_Fighting_Order_forfeits_unrecovered_field_BergenCache_while_keeping_worn_bergen_and_pocket_loot`
  - `Extracting_at_BaseEntranceZone_computes_BaseExposureSummary_from_enemy_LOS_and_proximity_tiers`
  - `SpatialSensorService_CommandController_and_TacticalHud_route_extract_to_BaseEntranceZone_and_preserve_bergen_retrieve`
  - `Legacy_BaseEntrance_None_scenarios_preserve_BergenCache_extract_and_MapEdge_retreat`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   215, Skipped:     0, Total:   215, Duration: 252 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Also touched `src/StayBehind.Core/SimulationPresets.fs`, `src/StayBehind.Core/SimulationSoldiers.fs`, and `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs` (in addition to `## Files`) to initialize `BaseExposure = None`, share `hasWoodlandBaseEntrance`, steer `Extract` soldiers to `BaseEntranceZone.Center`, and keep `TacticalHud.cs` panel updates concise; did not need to change `src/StayBehind.Core/InteropSimulationDtos.fs`.

### Follow-ups

- Epic 02 (`Operation` split, `SiteManifest`, `HideoutCompromise` folding) and Epic 03 (`BaseEntrancePresenter`, `RaidHost.tscn` wiring, campaign roundtrip).

### Tooling / Invariant candidates

None.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `WoodlandBaseExtractionTests.Woodland_base_raid_unlocks_immediate_extract_rejects_map_edge_retreat_and_rallies_living_squad_while_marking_downed_field_casualties_lost` |
| AC-2 | yes | `WoodlandBaseExtractionTests.Extracting_in_Fighting_Order_forfeits_unrecovered_field_BergenCache_while_keeping_worn_bergen_and_pocket_loot` |
| AC-3 | yes | `WoodlandBaseExtractionTests.Extracting_at_BaseEntranceZone_computes_BaseExposureSummary_from_enemy_LOS_and_proximity_tiers` |
| AC-4 | yes | `WoodlandBaseExtractionTests.SpatialSensorService_CommandController_and_TacticalHud_route_extract_to_BaseEntranceZone_and_preserve_bergen_retrieve` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
