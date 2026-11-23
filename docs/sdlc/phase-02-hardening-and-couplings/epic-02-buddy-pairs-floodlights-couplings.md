# Epic 02 — Buddy-Pair Spawns, Floodlight Vision & Systemic Couplings

**Phase:** 02 Sector Alert-Hardening & Systemic Couplings
**Goal:** Derive cross-POI systemic couplings (`FeederPowerCut`, `FuelLineDisrupted`, `DieselLouvresOpen`), project floodlights and buddy pairs into raids (`ParishGarrison`, `AiVision`, `SpatialSensorService`), and expose hardening/couplings through `Interop.GetSabotageGraphSnapshot`.
**Done criteria covered:** DC-3, DC-4, DC-5

## Behaviour

`SabotageGraphRuntime.applyRaidOutcome` derives `ActiveCouplings` (`FeederPowerCut` when `sys-feeder-power` is `Prepared`, `FuelLineDisrupted` when `sys-motor-fuel` is `Prepared`, `DieselLouvresOpen` when `vec-diesel-exhaust` is `Prepared` or `FeederPowerCut` is active alongside fuel disruption). `SabotageGraphRuntime.projectRuntimeModifiers` populates `ActiveFloodlightPois` (POIs where `FloodlightsActive = true` and `not (ActiveCouplings.Contains FeederPowerCut)`), `ActiveFloodlightZones` (resolved from `ParishBlueprint` POI `FootprintAabb`s), and `HardenedBuddyPois` (`BuddyPairsEnabled = true`). During sortie hydration, `ParishGarrison.deploySentriesForSortie` injects paired buddy sentries (`<poi>:<localId>-buddy` offset `<= 3.0m` XZ from their partner, inside the `5.5m` close-huddle witness radius) for POIs in `HardenedBuddyPois` without exceeding `ParishMaxLivingActiveEnemies` (`20`) or changing Day-1 (`<= 12`) counts. `AiVision` applies a `1.35x` floodlight detection multiplier when a soldier or corpse stands inside an `ActiveFloodlightZones` box (and `SpatialSensorService.Sightlines.cs` expands its raycast envelope accordingly when any floodlight zone is active). Finally, `InteropSabotageGraphDtos.fs` extends `SabotageGraphSnapshotDto` with `ActiveCouplings`, `ActiveFloodlightPois`, and `SectorHardening` (preserving existing constructor overloads).

## Acceptance criteria

- **AC-1** — Given a parish with `farmstead_poi` hardened (`BuddyPairsEnabled = true`), when `ParishGarrison.deploySentriesForSortie` deploys sentries for the next sortie, then paired `<poi>:<localId>-buddy` sentries spawn within `<= 3.0m` XZ of their base partner (triggering Slice 2E's `5.5m` close-huddle witness escalation if one is shot), total deployed sentries never exceed `min available ParishMaxLivingActiveEnemies`, and Day-1 unhardened parish sorties remain `<= 12` mounted sentries.
- **AC-2** — Given a parish raid with an active powered floodlight zone covering `farmstead_poi`, when `AiVision.effectiveSoldierDetectionRange` / `AiVision.effectiveCorpseDetectionRange` (and `Ai.selectNearestConeVisibleSoldierTarget`) evaluate a soldier or corpse inside that zone, then detection range increases by `1.35x` (and `SpatialSensorService.Sightlines` expands its raycast envelope to match); when `FeederPowerCut` is active in `SabotageGraph.ActiveCouplings`, `ActiveFloodlightPois` and `ActiveFloodlightZones` are empty and detection range returns to baseline.
- **AC-3** — Given a parish raid that sabotages `sys-feeder-power` and `sys-motor-fuel` (or opens `vec-diesel-exhaust`), when `Operation.resolveRaid` folds the raid, then `SabotageGraph.ActiveCouplings` contains `FeederPowerCut`, `FuelLineDisrupted`, and `DieselLouvresOpen`.
- **AC-4** — Given a parish `OperationState` with hardened POIs and active couplings, when `Interop.GetSabotageGraphSnapshot(op)` is called, then `SabotageGraphSnapshotDto` returns accurate `ActiveCouplings`, `ActiveFloodlightPois`, and `SectorHardening` entries (and returns empty arrays for `Parish = None` without breaking existing constructor overloads).

## Tests

- `SystemicCouplingsAndHardeningTests.Hardened_POIs_deploy_buddy_pairs_within_huddle_radius_while_preserving_Day_1_and_max_enemy_caps` — proves AC-1.
- `SystemicCouplingsAndHardeningTests.Powered_floodlights_boost_AiVision_and_sensor_envelope_until_FeederPowerCut_darkens_them` — proves AC-2.
- `SystemicCouplingsAndHardeningTests.Systemic_sabotage_activates_couplings_and_Interop_GetSabotageGraphSnapshot_exposes_hardening_and_couplings` — proves AC-3 and AC-4.

## Files

- `src/StayBehind.Core/SabotageGraphTypes.fs` (add `ActiveFloodlightZones: MapBounds list` to `ParishRuntimeModifiers`)
- `src/StayBehind.Core/SabotageGraphRuntime.fs` (derive `ActiveCouplings` in `applyRaidOutcome`; populate `ActiveFloodlightPois`, `ActiveFloodlightZones`, and `HardenedBuddyPois` in `projectRuntimeModifiers`)
- `src/StayBehind.Core/SabotageGraph.fs` (update re-export signature if `blueprint` is passed to `projectRuntimeModifiers`, keeping explicit parameters)
- `src/StayBehind.Core/ParishAlertHardening.fs` (add `expandBuddyPairSpawns` helper called from `ParishGarrison.deploySentriesForSortie`)
- `src/StayBehind.Core/ParishGarrison.fs` & `src/StayBehind.Core/ParishFold.fs`
- `src/StayBehind.Core/AiVision.fs`, `src/StayBehind.Core/Ai.fs`, `src/StayBehind.Core/SimulationCorpseAlert.fs` (pass/apply floodlight zone multiplier)
- `src/StayBehind.Core/InteropSabotageGraphDtos.fs`, `src/StayBehind.Core/InteropSimulationSnapshotDto.fs`, `src/StayBehind.Core/InteropSnapshotMapping.fs` (expose `ActiveCouplings`, `ActiveFloodlightPois`, `SectorHardening`, and `HasActiveFloodlights` / `MaxFloodlightSightMultiplier` on `SimulationSnapshotDto` as trailing overload)
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs` (minimal 1–5 line envelope multiplier when `snapshot.HasActiveFloodlights`)
- `tests/StayBehind.Core.Tests/SystemicCouplingsAndHardeningTests.fs` (new)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Procedural 3D floodlight `SpotLight3D` spawning and Bunker Headworks exhaust louvre mesh/metadata mutations in `ParishSceneAssembler` (Epic 03).
- OB Corkboard UI rendering (Phase 03).

## Notes

- Keep `SpatialSensorService.Sightlines.cs` (`481L`) changes minimal (`<= 5` lines) and preserve all legacy `SimulationSnapshotDto` and `SabotageGraphSnapshotDto` constructor overloads.
- Buddy-pair patrol IDs must keep `<poiInstanceId>:` prefix and avoid `patrol-1..3` base names (use `<poi>:<localId>-buddy`) so `SimulationPatrolTuning` campfire-warmer detection and `ParishIds.tryInstancePrefix` work seamlessly.
- In `ParishGarrison.deploySentriesForSortie`, cap buddy-pair expansion so total mounted enemies never exceed `min available ParishIds.ParishMaxLivingActiveEnemies` (`20`), and leave Day 1 (`HardenedBuddyPois` empty) completely untouched (`<= 12`).

---

## Build note — 2026-11-23

**Result:** green

### Tasks done

- Extended `SabotageGraphTypes.fs` (`ParishRuntimeModifiers.ActiveFloodlightZones`), `SabotageGraphRuntime.fs` (`applyRaidOutcome` deriving `FeederPowerCut`, `FuelLineDisrupted`, `DieselLouvresOpen` in `ActiveCouplings`; `projectRuntimeModifiers` populating `ActiveFloodlightPois`, `ActiveFloodlightZones` from `ParishBlueprint` POIs including `RussianGarrison`, and `HardenedBuddyPois` for subsequent nights `NightsElapsed + 1 > LastIncidentNight`), `SabotageGraph.fs`, and `ParishFold.fs`.
- Moved `resolveAlertedPoiPrefixesForSortie` and `newlyBlastedPoiPrefixes` into `ParishAlertHardening.fs` (`204L`) ordered before `ParishGarrison.fs` (`347L`) in `StayBehind.Core.fsproj`, added `ParishAlertHardening.expandBuddyPairSpawns` (`<poi>:<localId>-buddy`, `1.8m / 1.2m` XZ offset inside `5.5m` close-huddle witness radius), and wired `ParishGarrison.deploySentriesForSortie` to deploy buddy pairs up to `min available ParishMaxLivingActiveEnemies` (`20`).
- Added `1.35x` floodlight zone detection multipliers (`FloodlightDetectionRangeMultiplier`) in `AiVision.fs` / `Ai.fs` (`effectiveSoldierDetectionRangeInZones`, `effectiveCorpseDetectionRangeInZones`, `selectNearestConeVisibleSoldierTargetInZones`, `canPatrolMemberSeeSoldierInZones`, `selectNearestVisibleSoldierTargetInZones`, `isSquadCompromisedForGoalInZones`) and threaded `ActiveFloodlightZones` through `Simulation.fs`, `SimulationPatrolAlert.fs`, `SimulationPatrol.fs`, `SimulationCorpseAlert.fs`, `SimulationRadioAlarm.fs`, `SimulationAmbush.fs`, `QrfPursuer.fs`, and `QrfWave.fs`.
- Extended `SabotageGraphSnapshotDto` (`SystemicCouplingKindDto`, `SectorHardeningEntryDto`, `ActiveCouplings`, `ActiveFloodlightPois`, `SectorHardening`) in `InteropSabotageGraphDtos.fs` and `SimulationSnapshotDto` (`HasActiveFloodlights`, `MaxFloodlightSightMultiplier`) in `InteropSimulationSnapshotDto.fs` / `InteropSnapshotMapping.fs` with all legacy constructor overloads preserved, and updated `SpatialSensorService.Sightlines.cs` (`ComputePairSightlineEnvelope` and `SelectUndiscoveredCorpseSightlinePairs`) in 3 changed lines.

### Tests added

- `tests/StayBehind.Core.Tests/SystemicCouplingsAndHardeningTests.fs`:
  - `Systemic_sabotage_activates_couplings_and_Interop_GetSabotageGraphSnapshot_exposes_hardening_and_couplings` (AC-3, AC-4)
  - `Hardened_POIs_deploy_buddy_pairs_within_huddle_radius_while_preserving_Day_1_and_max_enemy_caps` (AC-1)
  - `Powered_floodlights_boost_AiVision_and_sensor_envelope_until_FeederPowerCut_darkens_them` (AC-2)

### Suite result

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

`Passed!  - Failed:     0, Passed:   405, Skipped:     0, Total:   405, Duration: 18 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Ordered `ParishAlertHardening.fs` ahead of `ParishGarrison.fs` in `StayBehind.Core.fsproj` (moving `resolveAlertedPoiPrefixesForSortie` and `newlyBlastedPoiPrefixes` into `ParishAlertHardening.fs`) so `ParishGarrison.deploySentriesForSortie` can call `ParishAlertHardening.expandBuddyPairSpawns` directly without circular dependencies while keeping `ParishGarrison.fs` under `400L` (`347L`).
- Gated `HardenedBuddyPois` in `SabotageGraphRuntime.projectRuntimeModifiers` on `currentNight > lastNight` (`NightsElapsed + 1 > LastIncidentNight`, or `true` when `LastIncidentNight = None`) so same-night Day-1 re-deployments preserve Day-1 patrol counts and QRF headroom (`ParishFinaleEndToEndTests` and same-night `GarrisonAttritionAndObCoreTests`), and updated `GarrisonAttritionAndObCoreTests.Cleared_and_killed_POI_sentries_do_not_respawn_same_night_and_reset_overnight` Night-2 count (`6 -> 12`) to reflect Phase-02 buddy-pair deployment on hardened POIs after overnight reset.
- Added `*InZones` variants in `AiVision.fs` / `Ai.fs` alongside existing `effectiveSoldierDetectionRange` / `effectiveCorpseDetectionRange` / `selectNearestConeVisibleSoldierTarget` signatures so legacy callers (`NightClockTests`, `LeopardCrawlTests`, and `SpatialSensorService.Sightlines.cs`) remain backwards-compatible.

### Follow-ups

None.

### Tooling / Invariant candidates

- **Floodlight & buddy-pair hardening timing:** `HardenedBuddyPois` activates on subsequent nights (`NightsElapsed + 1 > LastIncidentNight`), preserving same-night Day-1 patrol counts and Wave-1 QRF spawn capacity.
- **F# compile order for `ParishGarrison` / `ParishAlertHardening`:** `ParishAlertHardening.fs` compiles before `ParishGarrison.fs` in `StayBehind.Core.fsproj` and owns `resolveAlertedPoiPrefixesForSortie`, `newlyBlastedPoiPrefixes`, and `expandBuddyPairSpawns` so `ParishGarrison.fs` stays under `400L`.

---

## Review — 2026-11-23

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `SystemicCouplingsAndHardeningTests.Hardened_POIs_deploy_buddy_pairs_within_huddle_radius_while_preserving_Day_1_and_max_enemy_caps` |
| AC-2 | yes | `SystemicCouplingsAndHardeningTests.Powered_floodlights_boost_AiVision_and_sensor_envelope_until_FeederPowerCut_darkens_them` |
| AC-3 | yes | `SystemicCouplingsAndHardeningTests.Systemic_sabotage_activates_couplings_and_Interop_GetSabotageGraphSnapshot_exposes_hardening_and_couplings` |
| AC-4 | yes | `SystemicCouplingsAndHardeningTests.Systemic_sabotage_activates_couplings_and_Interop_GetSabotageGraphSnapshot_exposes_hardening_and_couplings` |

### Drift

- `docs/sdlc/architecture.md` (line 126) says buddy-pair hardening pairs/replaces sentries within the `<= 12` mounted cap, whereas `phase.md` (DC-3), `epic-02` (AC-1), and `ParishGarrison.deploySentriesForSortie` allow expansion up to `ParishMaxLivingActiveEnemies` (`20`) on hardened subsequent nights (`doc out of date`).
- `docs/sdlc/architecture.md` (line 12, lines 38, 107–113) omits `ActiveFloodlightZones` on `ParishRuntimeModifiers`, names `SectorHardeningDto` instead of `SectorHardeningEntryDto`, and predates `InteropSimulationSnapshotDto.fs` growing from `522L` to `528L` for trailing overload compatibility (`doc out of date`).

### Findings

- `src/StayBehind.Core/ParishGarrison.fs` / `ParishAlertHardening.fs`: deploying buddy pairs up to `ParishMaxLivingActiveEnemies` (`20`) across multiple hardened POIs leaves `0` QRF wave capacity until mounted sentries die (non-blocking; matches `epic-02` AC-1).

### Follow-ups

1. Sync `docs/sdlc/architecture.md` (`ParishRuntimeModifiers.ActiveFloodlightZones`, `SectorHardeningEntryDto`, `InteropSimulationSnapshotDto.fs`, and buddy-pair cap) and decide whether hardened multi-POI deployments should reserve QRF wave headroom below `20`.
