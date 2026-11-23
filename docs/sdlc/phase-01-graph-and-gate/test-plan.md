# Test plan — Phase 01 Causal Graph & Headworks Gate

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `SabotageGraphCoreTests` (`Generated_4_tier_AND_OR_graph_varies_across_seeds_and_preserves_solvability_when_all_burnable_nodes_burn`) | automated |
| DC-2 | `SabotageGraphCoreTests` (`Parish_7_night_operational_clock_defeats_after_night_7_without_headworks_destruction_leaving_legacy_untouched`) | automated |
| DC-3 | `HeadworksGateAndVictoryTests` (`Night_1_Headworks_gate_rejects_pe8_and_thermite_without_consuming_charges_and_emits_HeadworksGateBlocked`) | automated |
| DC-4 | `HeadworksGateAndVictoryTests` (`Collecting_bound_POI_leverage_and_sabotaging_bound_fixtures_opens_HeadworksVector_for_next_sortie`) | automated |
| DC-5 | `HeadworksGateAndVictoryTests` & `ParishFinaleEndToEndTests` (`Vulnerable_Headworks_destruction_and_living_extraction_wins_parish_while_zero_reserve_alone_does_not`) | automated |
| DC-6 | `SabotageGraphInteropAndHudTests` & `ParishFinaleEndToEndTests` (`Interop_GetSabotageGraphSnapshot_SimulationHost_and_TacticalHud_surface_gate_and_Headworks_status`) | automated |

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

## Test data

- Deterministic parish seeds (`101u`, `202u`, `777u`, `4242u`) via `Operation.createNewParishWithSeed`.
- Existing procedural parish chunk IDs (`scavenge_cottage_*`, `farmstead_poi`, `roadside_relay_poi`, `russian_garrison_poi`) and existing anchor IDs (`loot-barn`, `loot-shed`, `loot-pharmacy-backroom`, `loot-relay-cabinet`, `loot-study`, `loot-garrison-stores`, `relay-mast-pe8`, `relay-rack-thermite`, `farm-vehicle`, `garrison-fuel-depot`, `garrison-hq-dump`).
- Live headless Godot `--script` campaign flow in `ParishFinaleEndToEndTests.fs` using `HideoutScreen.tscn` and `RaidHost.tscn`.
