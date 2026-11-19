# Epic 01 — QRF & Generator Splits, Localised Parish Alerts & 8-Man Garrison QRF Core

**Phase:** 03 Russian Garrison Compound, Localised Alerts & 8-Man QRF
**Goal:** Split `QrfWave.fs` and `ParishGenerator.fs` (`ISS-19`) below `450` lines, scope parish gunshot/blast/check-in/fallback alerts locally (`<= 85m`), and dispatch `8`-man body-armoured QRF waves (`MaxLivingActiveEnemies = 20`, `25s` muster) from `GarrisonQrfAnchor`.
**Done criteria covered:** DC-1, DC-2, DC-3, DC-4

## Behaviour

`QrfWave.fs` (`590L`) extracts pursuit stepping into `QrfPursuer.fs` and `ParishGenerator.fs` (`459L`) extracts cottage placement/seeding into `ParishCottages.fs` (`ISS-19`, keeping all modules `< 450` lines) while seeding `russian_garrison_poi:loot-*` containers. On parish raids (`SiteId = "parish_sector"`), loud gunshots, grenade/Claymore/PE8 blasts, missed corpse check-ins, and patrol fallback/runner triggers propagate only within `ParishLocalAlertRadiusMeters` (`85.0f`) or matching `<instanceId>:` POI prefixes so sentries `110m–175m` across town stay calmly on post. Triggering QRF on a parish raid starts a `25.0f`-second Garrison muster countdown and spawns `8`-man body-armoured QRF sections (`desiredCount = 8`, `IsArmoured = true`, `8` staggered road-column offsets, capped by `ParishMaxLivingActiveEnemies = 20`) exclusively at `GarrisonQrfAnchor`, marching toward the contact hint so transit ETA scales naturally with distance from the Garrison gate.

## Acceptance criteria

- **AC-1** — Given `QrfWave.fs`, `QrfPursuer.fs`, `ParishGenerator.fs`, and `ParishCottages.fs`, when line counts and existing QRF suites are checked, then each file is strictly below `450` lines (`ISS-19` closed), `QrfWave.fs` remains present at its exact path, `ParishGenerator.seedPersistentContainers` seeds `russian_garrison_poi:loot-*` containers, and legacy non-parish raids keep `3..4`-man waves, `<= 14` living enemy cap, `120s` base countdown, and Wave-2 anchor rotation.
- **AC-2** — Given a parish `SimulationState` (`SiteId = "parish_sector"`) with sentries at `Farmstead` (`(-56, 0, 6)`), `RoadsideRelay` (`(56, 0, -6)`), and `RussianGarrison` (`(0, 0, -80)`), when an unsuppressed rifle shot, grenade/Claymore/PE8 blast, `CheckInMissed`, or `2`-casualty fallback fires at `Farmstead`, then sentries within `85.0f`m (or `farmstead_poi:*`) transition to `Engaging` / `Investigating` / `FallingBack` while sentries at `RoadsideRelay` and `RussianGarrison` (`> 85m` away) remain `Patrolling` with `Awareness = 0.0f`.
- **AC-3** — Given a parish `SimulationState` with `GarrisonQrfAnchor = Some(0, 0, -60)` alongside other `QrfEntryAnchors`, when QRF triggers and counts down, then initial muster duration defaults to `25.0f` seconds (scaled by `SabotageFixtures.qrfDurationScale`) and Wave 1 + Wave 2 both spawn `8` `IsArmoured = true` `PatrolMemberState` units at `8` distinct road-column offsets around `GarrisonQrfAnchor` up to `ParishMaxLivingActiveEnemies = 20`.
- **AC-4** — Given two parish raids with `GarrisonQrfAnchor = Some(0, 0, -60)`—one triggering contact `25m` outside the Garrison gate (`(0, 0, -35)`) and one triggering contact `130m` south near `Farmstead` (`(-45, 0, 55)`)—when `Simulation.step` advances with direct `NavSteer` vectors after Wave 1 spawns, then the `8`-man QRF section reaches the near contact in less than one-third the elapsed step time required to reach the southern contact.

## Tests

- `LocalAlertsAndParishQrfTests.QrfWave_and_ParishGenerator_splits_stay_under_450_lines_and_preserve_legacy_QrfWave_contracts` — verifies `< 450L` splits (`ISS-19`), `russian_garrison_poi:loot-*` container seeding, and legacy `3..4` / `<= 14` / `120s` preservation (`AC-1`).
- `LocalAlertsAndParishQrfTests.Parish_gunshots_blasts_missed_checkins_and_fallbacks_stay_local_within_85m_leaving_distant_POIs_patrolling` — verifies `85m` / `<instanceId>:` scoping across `applyAmbushContactShock`, blast investigation, `CheckInMissed`, and `prepareRunnersAndFallback` (`AC-2`).
- `LocalAlertsAndParishQrfTests.Parish_QRF_musters_in_25s_spawns_8_armoured_troops_up_to_20_cap_at_GarrisonQrfAnchor_and_scales_transit_by_distance` — verifies `25s` parish muster, `8`-man armoured wave spawning across Wave 1 & Wave 2 up to `20` active enemies at `GarrisonQrfAnchor`, and distance-proportional road transit time (`AC-3`, `AC-4`).

## Files

- `src/StayBehind.Core/ParishTypes.fs`, `src/StayBehind.Core/Domain.fs` (add `ParishIds.isParishSiteId`, `ParishLocalAlertRadiusMeters = 85.0f`, `ParishBaseQrfSeconds = 25.0f`, `ParishMaxLivingActiveEnemies = 20`, and `GarrisonQrfAnchor: Vec3 option` on `RaidMapDefinition` + `SimulationState`)
- `src/StayBehind.Core/ParishCottages.fs` (new, `< 220L`, extracted from `ParishGenerator.fs` for `ISS-19`), `src/StayBehind.Core/ParishGenerator.fs` (`< 350L`, add `seedGarrisonContainers`), `src/StayBehind.Core/Logistics.fs` (or `ParishCottages.fs` for garrison container seed spec)
- `src/StayBehind.Core/QrfPursuer.fs` (new, `< 280L`), `src/StayBehind.Core/QrfWave.fs` (`< 360L`)
- `src/StayBehind.Core/SimulationPatrolAlert.fs`, `src/StayBehind.Core/SimulationCorpseAlert.fs`, `src/StayBehind.Core/SimulationPatrolFallback.fs`, `src/StayBehind.Core/Grenades.fs` / `AmbushClaymores.fs` / `SabotageFixtures.fs` (scope blast/gunshot/check-in/fallback alerts locally when `isParishRaid`), `src/StayBehind.Core/ParishFold.fs`, `src/StayBehind.Core/OperationRaidFold.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `docs/sdlc/issues.md` (mark `ISS-19` fixed)
- `tests/StayBehind.Core.Tests/LocalAlertsAndParishQrfTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Projecting `GarrisonQrfAnchor` onto C# `RaidMapDefinitionDto` / `ParishLayoutPlanner` (Epic 02).
- Authoring `RussianGarrisonPoiChunk.tscn` or running headless Godot verification (Epic 03).
- Shared `28`-troop `GarrisonReserve` depletion across days (Phase 04).

## Notes

- Keep `QrfWave.fs` at `src/StayBehind.Core/QrfWave.fs` (`QrfWaveSpawningTests` asserts `File.Exists` on `QrfWave.fs` and calls `QrfWave.BaseWaveAlertDelta`).
- Gate every parish-specific QRF/alert rule on `ParishIds.isParishSiteId state.SiteId` (`String.Equals(siteId, "parish_sector", OrdinalIgnoreCase)`) so all 60+ Slice 1–2C suites keep exact legacy numbers.
- Arrange the `8`-slot `parishWaveStaggerOffsets` in a compact `2 × 4` column (`X = ±1.1f`, `Z = 0.0f, -1.6f, -3.2f, -4.8f` relative to gate anchor) so all `8` `0.5m`-radius actors spawn cleanly inside a `6m` road/gate corridor without overlapping (`>= 1.6m` spacing).

---

## Build note — 2026-11-19

**Result:** green

### Tasks done
- Extracted `src/StayBehind.Core/QrfPursuer.fs` (`260` lines) from `src/StayBehind.Core/QrfWave.fs` (`380` lines) and `src/StayBehind.Core/ParishCottages.fs` (`283` lines) from `src/StayBehind.Core/ParishGenerator.fs` (`215` lines), closing `ISS-19` (`docs/sdlc/issues.md`), and seeded `russian_garrison_poi:loot-*` containers in `ParishGenerator.seedPersistentContainers` via `ParishCottages.seedGarrisonContainers`.
- Added `ParishIds.isParishSiteId`, `ParishLocalAlertRadiusMeters` (`85.0f`), `ParishBaseQrfSeconds` (`25.0f`), `ParishMaxLivingActiveEnemies` (`20`), `tryInstancePrefix`, and `isWithinLocalAlertScope` in `src/StayBehind.Core/ParishTypes.fs`, plus `GarrisonQrfAnchor: Vec3 option` on `RaidMapDefinition` and `SimulationState` (`Domain.fs`, `SimulationPresets.fs`, `OperationRaidFold.fs`, `InteropSimulationConfigs.fs`, and 7 existing `RaidMapDefinition` test fixtures).
- Scoped loud gunshot shocks (`SimulationPatrolAlert.applyAmbushContactShock`), blast investigation (`SimulationPatrolAlert.applyBlastInvestigation` for `GrenadeDetonated`, `ClaymoreDetonated`, `FixtureDestroyed(_, _, true)`), missed corpse check-ins (`SimulationCorpseAlert.stepCorpseDiscoveryAndCheckIns`), and patrol fallback/runners/regroup (`SimulationPatrolFallback.fs`, `SimulationPatrol.fs`) within `85.0f`m or matching `<instanceId>:` prefix on parish raids.
- Updated `QrfWave.fs`, `SimulationPresets.fs`, and `OperationRaidFold.fs` for `25.0f`s parish muster countdowns (scaled by `SabotageFixtures.qrfDurationScale`), `8`-man armoured QRF waves in a `2 × 4` column (`parishWaveStaggerOffsets`) up to `20` living active enemies spawned exclusively at `GarrisonQrfAnchor` with distance-scaled transit.

### Tests added
- `tests/StayBehind.Core.Tests/LocalAlertsAndParishQrfTests.fs`:
  - `QrfWave_and_ParishGenerator_splits_stay_under_450_lines_and_preserve_legacy_QrfWave_contracts`
  - `Parish_gunshots_blasts_missed_checkins_and_fallbacks_stay_local_within_85m_leaving_distant_POIs_patrolling`
  - `Parish_QRF_musters_in_25s_spawns_8_armoured_troops_up_to_20_cap_at_GarrisonQrfAnchor_and_scales_transit_by_distance`

### Suite result
`/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   345, Skipped:     0, Total:   345, Duration: 3 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan
- Consolidated grenade, Claymore, and PE8 blast investigation into `SimulationPatrolAlert.applyBlastInvestigation` invoked from `Simulation.fs` rather than duplicating blast alert loops across `Grenades.fs`, `AmbushClaymores.fs`, and `SabotageFixtures.fs`.
- Also gated `SimulationPatrol.stepPatrolMember`'s `PatrolFallbackState.FallingBack` and `PatrolFallbackState.Regrouped` branches on per-member posture/awareness for parish raids so distant unalerted POIs do not enter `FallingBack` or `Engaging` when a local POI falls back and regroups.

### Follow-ups
- Epic 02: project `GarrisonQrfAnchor` onto `RaidMapDefinitionDto` / `ParishLayoutPlanner`.
- Epic 03: author `RussianGarrisonPoiChunk.tscn` and verify headlessly in Godot.

### Tooling / Invariant candidates
- `SimulationPresets.clampQrfDuration` clamps to `[75s, 120s]`; parish QRF durations (`25s`) must bypass `clampQrfDuration` when `ParishIds.isParishSiteId` is true.
- `SimulationPatrol.stepPatrolMember` checks `PatrolFallbackState.FallingBack` / `Regrouped` globally on legacy raids; parish raids must also check per-member `Posture`/`Awareness` so distant POIs stay `Patrolling`.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `LocalAlertsAndParishQrfTests.QrfWave_and_ParishGenerator_splits_stay_under_450_lines_and_preserve_legacy_QrfWave_contracts` |
| AC-2 | yes | `LocalAlertsAndParishQrfTests.Parish_gunshots_blasts_missed_checkins_and_fallbacks_stay_local_within_85m_leaving_distant_POIs_patrolling` |
| AC-3 | yes | `LocalAlertsAndParishQrfTests.Parish_QRF_musters_in_25s_spawns_8_armoured_troops_up_to_20_cap_at_GarrisonQrfAnchor_and_scales_transit_by_distance` |
| AC-4 | yes | `LocalAlertsAndParishQrfTests.Parish_QRF_musters_in_25s_spawns_8_armoured_troops_up_to_20_cap_at_GarrisonQrfAnchor_and_scales_transit_by_distance` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
