# Epic 01 — Seeded Causal DAG & 7-Night Operational Clock

**Phase:** 01 Causal Graph & Headworks Gate
**Goal:** Generate the seeded 4-tier `AND`/`OR` sabotage graph on every new parish run with a guaranteed non-burnable fallback vector and enforce the 7-night operational countdown clock.
**Done criteria covered:** DC-1, DC-2

## Behaviour

Calling `Operation.createNewParishWithSeed` initializes `SabotageGraphState` on `ParishSectorState` with a 4-tier DAG (Tier 0 Intel Sources → Tier 1 Physical Access & Sub-systems → Tier 2 three `OR` Headworks Vectors with `AND` prerequisites → Tier 3 Bunker Headworks Crown Jewel), deterministic seed-driven shuffling across real parish POIs, a non-burnable heavy-ordnance fallback vector, and `OperationalClockTotalNights = 7` (`ParishMaxDays = 7`). Advancing nights in the hideout (`OperationHideout.stepHideoutDay` / `relocateHideout`) ticks `NightsElapsed` and transitions active parish operations to `OperationDefeat` once Night 7 passes without destroying the Crown Jewel, while leaving `Parish = None` legacy operations untouched.

## Acceptance criteria

- **AC-1** — Given any seed `S`, when `Operation.createNewParishWithSeed S` runs, then `op.Parish.Value.SabotageGraph` has nodes spanning tiers `0..3`, 3 top-level `HeadworksVector` nodes linked via `OrGate` edges to the `CrownJewel` node, `OperationalClockTotalNights = 7`, `NightsElapsed = 0`, and `SabotageGraph.isGraphSolvable` returns `true`.
- **AC-2** — Given distinct seeds (e.g. `101u`, `202u`, `777u`, `4242u`), when graphs are generated, then node/POI/pickup bindings vary deterministically across seeds and at least one `HeadworksVector` (and its prerequisite chain) has `IsBurnable = false`, so `SabotageGraph.isGraphSolvable` stays `true` even after every burnable node in the graph is marked `Burned`.
- **AC-3** — Given an active parish operation (`Parish = Some _`, `MaxDays = 7`), when `OperationHideout.stepHideoutDay` or `relocateHideout` advances past Night 7 (`NightsElapsed >= 7` / `nextDay > 7`) with the Crown Jewel not `Prepared`, then `Outcome` becomes `OperationOutcome.OperationDefeat`; legacy `Parish = None` operations preserve their existing `DefaultMaxDays = 7` and forced-bug-out rules.

## Tests

- `SabotageGraphCoreTests.Generated_4_tier_AND_OR_graph_varies_across_seeds_and_preserves_solvability_when_all_burnable_nodes_burn` — proves AC-1 and AC-2 across multiple seeds.
- `SabotageGraphCoreTests.Parish_7_night_operational_clock_defeats_after_night_7_without_headworks_destruction_leaving_legacy_untouched` — proves AC-3 for `stepHideoutDay`, `relocateHideout`, and `Parish = None` regression safety.

## Files

- `src/StayBehind.Core/SabotageGraphTypes.fs` (new, `< 400L`)
- `src/StayBehind.Core/SabotageGraph.fs` (new, `< 400L`)
- `src/StayBehind.Core/ParishTypes.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/OperationHideout.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/SabotageGraphCoreTests.fs` (new)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/GarrisonAttritionAndObCoreTests.fs` (update Day 14 -> Day 7 expectation if needed)
- `tests/StayBehind.Core.Tests/NightClockTests.fs` / `ParishHideoutAndHudBridgeTests.fs` (if `ParishMaxDays = 14` is asserted)

## Out of scope

- Projecting `ParishRuntimeModifiers` into `SimulationState` or enforcing the Night 1 Headworks physical gate (Epic 02).
- `Interop` DTOs and HUD/Corkboard UI (Epic 03 and Phase 03).

## Notes

- Keep `SabotageGraphTypes.fs` and `SabotageGraph.fs` pure F# with zero Godot references (`CONTEXT.md`).
- Bind graph Tier 0 / Tier 1 nodes only to real parish POI instance IDs and real container/fixture IDs present in `ParishGenerator` (`scavenge_cottage_01`, `farmstead_poi`, `roadside_relay_poi`, `russian_garrison_poi`, e.g., `loot-pantry`, `loot-study`, `loot-barn`, `loot-shed`, `loot-pharmacy-backroom`, `loot-relay-cabinet`, `loot-garrison-stores`, `relay-mast-pe8`, `relay-rack-thermite`, `farm-vehicle`, `garrison-fuel-depot`, `relay-generator`), keeping the non-burnable heavy fallback vector reachable using existing fixtures (e.g., `roadside_relay_poi:relay-mast-pe8` / `russian_garrison_poi:garrison-fuel-depot` / `farmstead_poi:farm-vehicle`) so multi-night flows stay playable without new `.tscn` assets.
- `ParishTypes.fs` sets `ParishMaxDays = 7` (down from `14`). Check `GarrisonAttritionAndObCoreTests.fs`, `ParishHideoutAndHudBridgeTests.fs`, `NightClockTests.fs`, and `ParishFinaleEndToEndTests.fs` for hardcoded `14` expectations (`DAY 1 / 14`) and update them cleanly.
