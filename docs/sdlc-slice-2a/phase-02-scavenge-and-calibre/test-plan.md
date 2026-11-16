# Test plan — Phase 02 Scavenging, Bergens, and Calibre Scarcity

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `ScavengingLogisticsTests.Logistics_classifies_light_vs_heavy_bundles_and_enforces_FightingOrder_single_pocket_vs_bergen_capacity` and `ScavengingLogisticsTests.Caching_and_retrieving_bergens_transfers_CarriedBergenLoot_and_PocketItem_into_CachedBergenLoot_without_breaking_CachedAt` | automated |
| DC-2 | `ScavengingLogisticsTests.Campaign_Farmstead_seeds_containers_and_downed_patrol_spawns_corpse_with_545_rifle_and_ammo` and `ScavengingLogisticsTests.Timed_OrderInteract_transfers_compatible_loot_after_duration_and_cancels_on_move_stance_or_damage` | automated |
| DC-3 | `ScavengingLogisticsTests.FarmsteadSlice1_LootInteractablePresenter_CommandController_and_TacticalHud_wire_layer32_loot_without_BoxMesh_or_mouse_filter_regressions` | automated |
| DC-4 | `MapEdgeRetreatTests.OrderRetreatSquad_and_OrderRetreatMapEdge_drop_bergens_and_resolve_RetreatedMapEdge_at_south_lane_exit` and `MapEdgeRetreatTests.RetreatedMapEdge_preserves_survivor_PocketItem_while_forfeiting_CachedBergenLoot_CarriedBergenLoot_and_downed_casualties` | automated |
| DC-5 | `CalibreScarcityTests.Campaign_raid_tracks_556_and_545_rounds_blocks_fire_when_dry_and_tops_up_matching_calibre_from_field_ammo` and `CalibreScarcityTests.Operation_beginRaid_and_resolveRaid_allocate_finite_ammo_and_fold_bergen_vs_retreat_loot_into_SupplyStock` | automated |
| DC-6 | `HideoutArmouryTests.HideoutScreen_renders_SupplyStock_and_toggles_living_soldiers_between_556_and_captured_545_rifles_into_next_raid` | automated |
| DC-7 | Manual step (backed by `HideoutArmouryTests.Multi_raid_scavenge_retreat_and_545_swap_roundtrip_end_to_end`): 1. Run `dotnet build StayBehind.sln`, then launch `godot --path src/StayBehind` and confirm `HideoutScreen` displays `DAY 1 / 7`, starting `5.56MM` rounds, `0` `5.45MM` / `5.45 RIFLES`, and all 4 squadmates on `5.56MM`. 2. Click `LAUNCH RAID`, move to a `FarmsteadSlice1` yard crate while wearing bergens, right-click the crate to complete the timed search bar and pack bulk `Rations`/`Fuel` + light supplies, engage and down one patrol soldier, right-click the downed corpse to loot `5.45mm` rifle + ammo, cache bergens (`B`), extract (`E`), and click `RETURN TO HIDEOUT`. 3. On `DAY 2 / 7`, verify `RATIONS`, `FUEL`, `5.45MM`, and `5.45 RIFLES` increased and `5.56MM` decreased by rounds fired; click a living soldier's calibre swap button to equip `5.45MM` (`5.45 RIFLES` free count drops by `1`) and launch Raid 2. 4. In Raid 2, cache bergens (`B`), pick up `1` light item in Fighting Order while rejecting a heavy `Fuel`/`Rations` crate, then press `R` to emergency-retreat down the southern sunken lane; click `RETURN TO HIDEOUT` and verify only the `1` pocket item returned while cached bergen haul was lost. | manual |
| DC-8 | `ScavengingLogisticsTests.Standalone_Slice1_scenarios_preserve_CachedAt_Victory_and_unlimited_ammo_defaults` plus all existing Slice 1 and Phase 01 xUnit suites (`BergenCachingTests`, `ExtractionVictoryTests`, `Slice1ScenarioTests`, `RuralEnvironmentTests`, `RaidRoundtripTests`) | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
dotnet test tests/StayBehind.Core.Tests
```

For manual desktop verification of the Godot 4.7.2 shell:

```sh
godot --path src/StayBehind
```

## Test data

Pure in-memory F# `OperationState`, `SimulationState`, `SupplyStock`, `LootNode`, and `Interop` DTO fixtures constructed inline per xUnit test, alongside direct `.tscn` and `.cs` wiring/controller tests in `StayBehind.Core.Tests`. No database, external files, or network access required.
