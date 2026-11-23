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
