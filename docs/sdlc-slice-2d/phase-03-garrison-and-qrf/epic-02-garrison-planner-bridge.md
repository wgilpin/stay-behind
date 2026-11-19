# Epic 02 — Garrison Gate Planner, Interop Bridge & 8-Man QRF Presentation

**Phase:** 03 Russian Garrison Compound, Localised Alerts & 8-Man QRF
**Goal:** Expose `GarrisonQrfAnchor` on `RaidMapDefinitionDto` (preserving existing constructor overloads), bind `RussianGarrison` gate/containers/fixtures in `ParishLayoutPlanner`, and verify `8`-man QRF audio/HUD/presenter wiring.
**Done criteria covered:** DC-3, DC-4

## Behaviour

`RaidMapDefinitionDto` and `InteropSimulationConfigs` project `HasGarrisonQrfAnchor` and `GarrisonQrfAnchor` between C# and F# while preserving every older `RaidMapDefinitionDto` constructor overload. `ParishLayoutPlanner.Plan` transforms `blueprint.RussianGarrison`'s gate `QrfEntryAnchor`, armoured sentry spawns, `LootAnchors`, and sabotage/breach `TacticalFixtures` (`russian_garrison_poi:garrison-fuel-depot`, `russian_garrison_poi:garrison-hq-dump`, wire/door breaches) into the namespaced `RaidMapDefinitionDto` (falling back cleanly to `blueprint.RussianGarrison.Origin` when legacy unit tests omit the `russian_garrison_poi` descriptor). `Operation.beginRaidWithMap` hydrates parish raids with `BaseQrfSeconds = 25.0f` and `GarrisonQrfAnchor`, and C# `ThreatAudioPresenter`, `TacticalHud`, `LootInteractablePresenter`, and `SimulationHost` surface `8`-man `QrfWaveSpawned` events and Garrison sabotage fixture labels cleanly.

## Acceptance criteria

- **AC-1** — Given `RaidMapDefinitionDto`, when constructed via its new trailing `GarrisonQrfAnchor` overload or any pre-existing Slice 2B/2C constructor overload, then `Interop.CreateScenarioFromMapDefinition` and `Interop.BeginRaidWithMap` map `HasGarrisonQrfAnchor` / `GarrisonQrfAnchor` onto `SimulationState.GarrisonQrfAnchor` without breaking existing callers.
- **AC-2** — Given a `ParishBlueprintDto` and `ChunkDescriptor` catalog containing `russian_garrison_poi` (with gate `QrfEntryAnchor`, armoured patrols, `loot-*` anchors, `WireFenceBreach`, `LockedDoorBreach`, `garrison-fuel-depot` `InteriorThermiteTarget`, and `garrison-hq-dump` `ExteriorPe8Target`), when `ParishLayoutPlanner.Plan` runs, then `HasGarrisonQrfAnchor = true`, `GarrisonQrfAnchor` equals the world-transformed Garrison gate anchor, and all Garrison patrols, containers, and fixtures are namespaced under `russian_garrison_poi:*` with zero ID collisions; when `russian_garrison_poi` is omitted from a legacy 3-descriptor test catalog, `GarrisonQrfAnchor` falls back to `blueprint.RussianGarrison.Origin`.
- **AC-3** — Given a parish raid hydrated via `OperationSessionCoordinator.ConsumeOrBeginRaidForMap` from that planned `RaidMapDefinitionDto`, when QRF triggers and Wave 1 spawns through `Interop.Step`, then `SimEventKind.QrfWaveSpawned` carries `RemainingHp = 8` (`8` spawned armoured troopers) at `GarrisonQrfAnchor`, `ThreatAudioPresenter.ResolveQrfWaveArrivalCue` resolves a 3D arrival cue at the Garrison gate, and `LootInteractablePresenter` formats `[BURN WITH THERMITE]` / `[PLANT PE8]` labels for discovered Garrison fuel/HQ fixtures while all modified C# files remain `< 600` lines.

## Tests

- `GarrisonPlannerAndBridgeTests.ParishLayoutPlanner_and_Interop_bind_RussianGarrison_gate_anchor_containers_and_fixtures_preserving_legacy_overloads` — verifies `RaidMapDefinitionDto` constructor overload compatibility, `ParishLayoutPlanner` Garrison gate `GarrisonQrfAnchor` + namespaced `russian_garrison_poi:*` containers/fixtures/patrols, and 3-descriptor fallback (`AC-1`, `AC-2`).
- `GarrisonPlannerAndBridgeTests.Parish_raid_bridge_hydrates_25s_muster_and_presents_8_man_Garrison_QRF_wave_and_sabotage_labels_under_600_lines` — verifies `OperationSessionCoordinator` → `Interop.Step` `25s` muster + `8`-man `QrfWaveSpawned` at `GarrisonQrfAnchor`, `ThreatAudioPresenter` cue resolution, `LootInteractablePresenter` Garrison fixture labels, and `< 600L` C# file caps (`AC-3`).

## Files

- `src/StayBehind.Core/InteropScenarioConfigDtos.fs`, `src/StayBehind.Core/InteropSimulationConfigs.fs`, `src/StayBehind.Core/InteropOperation.fs` (trailing `GarrisonQrfAnchor` on `RaidMapDefinitionDto` + mapping)
- `src/StayBehind/Scripts/World/ParishLayoutPlanner.cs` (`< 400L`, resolve `GarrisonQrfAnchor` from `RussianGarrison` `QrfEntryLocalAnchors` with origin fallback)
- `tests/StayBehind.Core.Tests/GarrisonPlannerAndBridgeTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Authoring `RussianGarrisonPoiChunk.tscn` or registering it as `required: true` in `ParishSceneAssembler` (Epic 03).
- Shared `28`-troop `GarrisonReserve` depletion or Comms/Fuel/HQ sabotage multipliers (Phase 04).

## Notes

- Remember `AGENTS.md`: `RaidMapDefinitionDto` is a C#-consumed `[<Struct>]` DTO — add `(hasGarrisonQrfAnchor: bool, garrisonQrfAnchor: Vec3)` as a trailing `new(...)` constructor overload and keep all existing constructor arities delegating with `(false, Vec3.zero)`.
- Do not add a 3rd partial file to `ThreatAudioPresenter*.cs` or a 4th partial file to `AmbienceAndUiAudioPresenter*.cs` (`architecture.md`: exact partial-file counts `2` and `3` are asserted by tests!).

## Build note — 2026-11-19

### Tasks done
- Added trailing `(hasGarrisonQrfAnchor: bool, garrisonQrfAnchor: Vec3)` constructor overload and `HasGarrisonQrfAnchor` / `GarrisonQrfAnchor` members on `RaidMapDefinitionDto` in `src/StayBehind.Core/InteropScenarioConfigDtos.fs`, preserving 14-arg and 15-arg legacy constructors and wiring `GarrisonQrfAnchor` in `src/StayBehind.Core/InteropSimulationConfigs.fs`.
- Updated `Acoustics.assignDefaultCampaignPatrolArmour` in `src/StayBehind.Core/Acoustics.fs` so `russian_garrison_poi:*` sentries hydrate as `IsArmoured = true`.
- Updated `ParishLayoutPlanner.Plan` in `src/StayBehind/Scripts/World/ParishLayoutPlanner.cs` to resolve `HasGarrisonQrfAnchor` / `GarrisonQrfAnchor` from `blueprint.RussianGarrison`'s world-transformed `QrfEntryLocalAnchors` with fallback to `blueprint.RussianGarrison.Origin` when `russian_garrison_poi` is omitted from legacy 3-descriptor catalogs.
- Extended `LootInteractablePresenter.ShouldDisplayTacticalFixture`, `LootInteractablePresenter.FormatTacticalFixtureLabelText` (`src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs`), and `BuildTacticalFixturePropVisual` (`src/StayBehind/Scripts/Presentation/LootInteractablePresenter.Props.cs`) to display intact `ExteriorPe8Target` (`[PLANT PE8]`) and `InteriorThermiteTarget` (`[BURN WITH THERMITE]`) fixtures with non-`BoxMesh` visuals and Parish LOS discovery support.

### Tests added
- `tests/StayBehind.Core.Tests/GarrisonPlannerAndBridgeTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
  - `ParishLayoutPlanner_and_Interop_bind_RussianGarrison_gate_anchor_containers_and_fixtures_preserving_legacy_overloads` (`AC-1`, `AC-2`)
  - `Parish_raid_bridge_hydrates_25s_muster_and_presents_8_man_Garrison_QRF_wave_and_sabotage_labels_under_600_lines` (`AC-3`)

### Suite
- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Output: `Passed!  - Failed:     0, Passed:   347, Skipped:     0, Total:   347, Duration: 3 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan
- Also updated `src/StayBehind.Core/Acoustics.fs` (`assignDefaultCampaignPatrolArmour`) so any sentry namespaced under `russian_garrison_poi:*` is guaranteed armoured regardless of suffix, and updated `src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs` + `LootInteractablePresenter.Props.cs` so `ShouldDisplayTacticalFixture` / `FormatTacticalFixtureLabelText` surface intact `ExteriorPe8Target` (`[PLANT PE8]`) and `InteriorThermiteTarget` (`[BURN WITH THERMITE]`) sabotage targets in Parish mode.

### Follow-ups
- None.

### Tooling / Invariant candidates
- None.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `GarrisonPlannerAndBridgeTests.ParishLayoutPlanner_and_Interop_bind_RussianGarrison_gate_anchor_containers_and_fixtures_preserving_legacy_overloads` |
| AC-2 | yes | `GarrisonPlannerAndBridgeTests.ParishLayoutPlanner_and_Interop_bind_RussianGarrison_gate_anchor_containers_and_fixtures_preserving_legacy_overloads` |
| AC-3 | yes | `GarrisonPlannerAndBridgeTests.Parish_raid_bridge_hydrates_25s_muster_and_presents_8_man_Garrison_QRF_wave_and_sabotage_labels_under_600_lines` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
