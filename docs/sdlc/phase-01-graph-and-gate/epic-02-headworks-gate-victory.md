# Epic 02 — Night 1 Headworks Gate, Leverage Folding & Victory

**Phase:** 01 Causal Graph & Headworks Gate
**Goal:** Project `ParishRuntimeModifiers` into tactical raids to block Night 1 charges on the Bunker Headworks, fold in-raid POI leverage pickups and fixture demolitions into graph nodes to open vectors, and award parish victory upon Headworks destruction.
**Done criteria covered:** DC-3, DC-4, DC-5

## Behaviour

At sortie start, `OperationRaidFold.beginRaidWithMap` projects `SabotageGraph` into `ParishRuntimeModifiers` (`IsHeadworksVulnerable`, `OpenVectorIds`, `ActiveLeveragePickups`) on `SimulationState`. While `IsHeadworksVulnerable = false` (including Night 1), `SabotageFixtures` rejects `pe8` and `thermite` planting on the Bunker Headworks (`russian_garrison_poi:garrison-hq-dump`), preserves squad charges, keeps the fixture `Intact`, and emits `SimEvent.HeadworksGateBlocked`. Searching graph-bound POI containers (`OrderInteract` on `loot-*` nodes listed in `ActiveLeveragePickups`) or sabotaging graph-bound POI fixtures records collected leverage in `SimulationState` and folds into `SabotageGraph` on raid resolution (`ParishFold.foldParishAfterRaid` -> `SabotageGraph.applyRaidOutcome`), advancing prerequisite nodes to `Prepared` and unlocking a `HeadworksVector` for subsequent sorties. Once `IsHeadworksVulnerable = true`, destroying `russian_garrison_poi:garrison-hq-dump` (in-raid blast/thermite or off-map `DelayArmed` / `BurningThermite`) and extracting with living soldiers awards `OperationOutcome.OperationVictory`, replacing pure `GarrisonReserve <= 0` attrition as the parish win condition.

## Acceptance criteria

- **AC-1** — Given a Day 1 parish raid (`IsHeadworksVulnerable = false`), when a soldier executes `UseKitItemAt(_, "pe8" | "thermite", headworksPos)` within plant range of `russian_garrison_poi:garrison-hq-dump`, then `DelayPe8Charges` / `ThermiteCharges` are not decremented, the fixture stays `Intact`, and `SimEvent.HeadworksGateBlocked` is emitted.
- **AC-2** — Given a parish raid where a soldier completes `OrderInteract` on a container mapped in `ParishRuntimeModifiers.ActiveLeveragePickups` or wrecks/arms a fixture mapped to a prerequisite `SabotageNode`, when `Operation.resolveRaid` folds the living extraction, then those graph nodes become `Prepared`, and once every `AND` prerequisite of a `HeadworksVector` is `Prepared`, `SabotageGraph.isHeadworksVulnerable` returns `true` for the next sortie.
- **AC-3** — Given a subsequent sortie with `IsHeadworksVulnerable = true`, when the squad destroys `russian_garrison_poi:garrison-hq-dump` (via blast, thermite, or off-map armed demolition on extraction) and extracts with living soldiers, then `Operation.resolveRaid` sets `Outcome = OperationOutcome.OperationVictory`; conversely, extracting with `GarrisonReserve = 0` while the Headworks is still intact keeps `Outcome = OperationActive` (when within 7 nights), and full squad wipe still yields `OperationDefeat`.
- **AC-4** — Given a standalone non-parish raid (`Parish = None`), when `pe8` or `thermite` is planted on any exterior/interior fixture, then `ParishRuntimeModifiers.Empty` imposes no gate and all existing standalone sabotage tests (`CommsRelayFinaleTests`, `SabotageResolutionTests`) stay green.

## Tests

- `HeadworksGateAndVictoryTests.Night_1_Headworks_gate_rejects_pe8_and_thermite_without_consuming_charges_and_emits_HeadworksGateBlocked` — proves AC-1 and AC-4.
- `HeadworksGateAndVictoryTests.Collecting_bound_POI_leverage_and_sabotaging_bound_fixtures_opens_HeadworksVector_for_next_sortie` — proves AC-2.
- `HeadworksGateAndVictoryTests.Vulnerable_Headworks_destruction_and_living_extraction_wins_parish_while_zero_reserve_alone_does_not` — proves AC-3.

## Files

- `src/StayBehind.Core/Domain.fs` (add `ParishModifiers: ParishRuntimeModifiers`, `CollectedLeverageNodeIds: Set<SabotageNodeId>`, and `HeadworksGateBlocked` `SimEvent` — keep under 600L hard cap)
- `src/StayBehind.Core/SabotageGraph.fs`
- `src/StayBehind.Core/SabotageFixtures.fs`
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/SimulationInteractions.fs`
- `src/StayBehind.Core/Simulation.fs` (only if `CollectedLeverageNodeIds` wiring cannot sit directly in `SimulationInteractions` / `SabotageFixtures` — remember `Simulation.fs` is `598L`, do NOT exceed `600L`!)
- `src/StayBehind.Core/ParishFold.fs`
- `src/StayBehind.Core/OperationRaidFold.fs` (watch `494L` -> keep under `600L`, extract helper into `ParishFold.fs` or `SabotageGraph.fs` if needed)
- `src/StayBehind.Core/InteropEventDtos.fs`
- `src/StayBehind.Core/InteropStepMapping.fs`
- `tests/StayBehind.Core.Tests/HeadworksGateAndVictoryTests.fs` (new)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/GarrisonAttritionAndObCoreTests.fs` (update `Zero_remaining_parish_troops_awards_OperationVictory...` to match Headworks-victory semantics)

## Out of scope

- `GetSabotageGraphSnapshot` DTOs and HUD/Hideout presentation changes (Epic 03).
- Per-POI alert-hardening (`ParishAlertHardening`) and systemic world mutations (Phase 02).

## Notes

- **Critical line-cap guard:** `Simulation.fs` is `598L` (hard cap `600L`). Do NOT grow `Simulation.fs`! Notice `SimulationInteractions.resolveLootInteractions` returns updated `LootNodes` and `SimEvent`s — `ParishFold.foldParishAfterRaid` can compare `raid.LootNodes` emptied containers or inspect `CollectedLeverageNodeIds` passed through `SimulationInteractions` / `SabotageFixtures` without adding lines to `Simulation.fs` (or delegate a single line if replacing an existing line). Even cleaner: `SimulationInteractions.resolveLootInteractions` updates `LootNodes` (already empty when searched) AND `ParishFold.foldParishAfterRaid` can detect newly emptied containers in `raid.LootNodes` vs `parish.PersistentContainers` OR `ParishRuntimeModifiers.ActiveLeveragePickups`! Checking emptied bound containers in `ParishFold` + wrecked/armed bound fixtures in `foldedFixtureStates` avoids touching `Simulation.fs` altogether!
- **Headworks node identification:** Identify the Crown Jewel fixture cleanly via `ParishGarrison.matchesFixtureId "garrison-hq-dump"` (and `"headworks-core"` for forward compatibility) so existing `RussianGarrisonPoiChunk.tscn` works with zero `.tscn` changes.
- Check `CombatAudioPresenter.cs` / `SimulationHost.cs` if adding `SimEventKind.HeadworksGateBlocked` breaks any exhaustive switch or test; `CombatAudioPresenter` uses `switch (ev.Kind)` with `default: break`, and `AmbienceAndUiSfxTests` checks `PlayerCommandKind = 16`, not `SimEventKind`. Still, verify all tests in `StayBehind.Core.Tests`.

---

## Build note — 2026-11-23

**Result:** green

### Tasks done

- Moved `SabotageGraphTypes.fs` ahead of `Domain.fs` in `StayBehind.Core.fsproj`; added `ParishModifiers: ParishRuntimeModifiers` on `SimulationState` (default `ParishRuntimeModifiers.empty` in `SimulationPresets.createScenario`), `SimEvent.HeadworksGateBlocked`, and `SimEventKind.HeadworksGateBlocked = 30` across `Domain.fs`, `SortieResolution.fs`, `InteropEventDtos.fs`, `InteropFixtureMapping.fs`, and `InteropStepMapping.fs`.
- Implemented `SabotageGraph.openVectorIds`, `SabotageGraph.isHeadworksVulnerable`, `SabotageGraph.projectRuntimeModifiers`, and `SabotageGraph.applyRaidOutcome` to project open `HeadworksVector`s and active container leverage pickups into raids, advance collected/sabotaged nodes to `Prepared`, promote downstream `Hidden`/`Rumoured` nodes to `Verified`, unlock `HeadworksVector`s when all `AND` prerequisites are `Prepared`, and mark `CrownJewel` `Prepared` on vulnerable Headworks destruction.
- Enforced the Night 1 / non-vulnerable Bunker Headworks gate in `SabotageFixtures.fs` via `ParishIds.isParishSiteId state.SiteId && not state.ParishModifiers.IsHeadworksVulnerable && ParishGarrison.isHeadworksFixtureId fixture.Id` (matching `garrison-hq-dump` and `headworks-core`), preserving charges and `Intact` fixture state while emitting `HeadworksGateBlocked` and leaving standalone `Parish = None` raids ungated.
- Wired `ParishFold.projectModifiers`, `ParishFold.foldParishAfterRaid`, `ParishFold.isParishHeadworksVictory`, and `OperationRaidFold.beginRaidWithMap` / `resolveRaid` to fold emptied bound containers and wrecked/off-map armed fixtures into `SabotageGraph` and award `OperationOutcome.OperationVictory` on vulnerable Headworks destruction + living extraction (keeping `GarrisonReserve = 0` with an intact Headworks `OperationActive` within 7 nights).
- Updated `GarrisonAttritionAndObCoreTests.fs` (`Zero_remaining_parish_troops_stays_active_with_intact_Headworks_while_vulnerable_Headworks_destruction_wins_parish`) for Headworks-victory semantics.

### Tests added

- `tests/StayBehind.Core.Tests/HeadworksGateAndVictoryTests.fs`:
  - `Night_1_Headworks_gate_rejects_pe8_and_thermite_without_consuming_charges_and_emits_HeadworksGateBlocked`
  - `Collecting_bound_POI_leverage_and_sabotaging_bound_fixtures_opens_HeadworksVector_for_next_sortie`
  - `Vulnerable_Headworks_destruction_and_living_extraction_wins_parish_while_zero_reserve_alone_does_not`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   399, Skipped:     0, Total:   399, Duration: 16 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept `Simulation.fs` (`598L`) and `SimulationInteractions.fs` untouched by detecting collected leverage pickups directly in `ParishFold.foldParishAfterRaid` (comparing `raid.LootNodes` against `parish.PersistentContainers` for `ParishModifiers.ActiveLeveragePickups`) instead of adding `CollectedLeverageNodeIds` to `SimulationState` (`Domain.fs`).
- Added `ParishGarrison.isHeadworksFixtureId` / `hasWreckedHqFixtureState`, `InteropFixtureMapping.toSabotageEventDto` mapping, and `SortieResolution.isMaterialSortieEvent` handling for `HeadworksGateBlocked`, and moved `SabotageGraphTypes.fs` before `Domain.fs` in `StayBehind.Core.fsproj`.
- `ParishFinaleEndToEndTests.fs` already passed with no edits because Day 1 (`Seed = 23`) sabotaged both heavy vector prerequisites (`relay-mast-pe8` and `garrison-fuel-depot`) before Day 2's `garrison-hq-dump` demolition.

### Follow-ups

- Expose `GetSabotageGraphSnapshot` and `IsHeadworksVulnerable`, forward `HeadworksGateBlocked` in `SimulationHost`, and update `TacticalHud` / `HideoutScreenController` formatting in Epic 03.

### Tooling / Invariant candidates

- None.


---

## Review — 2026-11-23

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `HeadworksGateAndVictoryTests.Night_1_Headworks_gate_rejects_pe8_and_thermite_without_consuming_charges_and_emits_HeadworksGateBlocked` |
| AC-2 | yes | `HeadworksGateAndVictoryTests.Collecting_bound_POI_leverage_and_sabotaging_bound_fixtures_opens_HeadworksVector_for_next_sortie` |
| AC-3 | yes | `HeadworksGateAndVictoryTests.Vulnerable_Headworks_destruction_and_living_extraction_wins_parish_while_zero_reserve_alone_does_not` |
| AC-4 | yes | `HeadworksGateAndVictoryTests.Night_1_Headworks_gate_rejects_pe8_and_thermite_without_consuming_charges_and_emits_HeadworksGateBlocked` |

### Drift

- `docs/sdlc/architecture.md` lines 34 & 65 (`< 400L` per new module): `src/StayBehind.Core/SabotageGraph.fs` reached `407L` (over `400L` soft cap, under `600L` hard cap).
- `docs/sdlc/architecture.md` line 12: `Domain.fs` (`540L -> 542L`), `SimulationPresets.fs` (`566L -> 567L`), and `OperationRaidFold.fs` (`494L -> 495L`) grew by 1–2 lines to add `ParishModifiers` / `HeadworksGateBlocked` required by lines 19 & 87 (`doc out of date`, still well under `600L`).
- `docs/sdlc/architecture.md` line 45 (`headworks-core`): `ParishGarrison.isHeadworksFixtureId` gates both `garrison-hq-dump` (existing `.tscn` chunk anchor) and `headworks-core` (`doc out of date`).

### Findings

- Minor (non-blocking): `src/StayBehind.Core/SabotageGraph.fs` is at `407` lines (`> 400L` soft cap). Split runtime projection/outcome folding into a sibling module before adding Phase 02 couplings/hardening.

### Follow-ups

1. Split `src/StayBehind.Core/SabotageGraph.fs` (`407L`) into cohesive `< 400L` modules (e.g., generation vs. runtime projection/folding) before Phase 02 grows it.