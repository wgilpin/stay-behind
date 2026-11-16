# Test plan — Phase 05 Roadside Pharmacy and Comms Relay Finale

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `RoadsideRelayMapTests.RoadsideRelay_tscn_wires_glb_cutaway_pharmacy_235m_doorway_fenced_compound_zero_BoxMesh_and_connected_navmesh` and `RoadsideRelayMapTests.SelectTargetSite_and_HideoutScreen_switch_between_Farmstead_and_RoadsideRelay_scene_paths` | automated |
| DC-2 | `SiteLootDemolitionPrepTests.Sites_seed_asymmetric_Farmstead_and_RoadsideRelay_loot_pools_with_walkable_RoadsideRelay_nodes`, `SiteLootDemolitionPrepTests.ResolveRaid_persists_per_site_container_depletion_across_visits_and_folds_DemoParts_and_RelayCodes`, and `SiteLootDemolitionPrepTests.HideoutScreen_displays_site_loot_intel_and_DemolitionParts_RelayCodes_readiness` | automated |
| DC-3 | `CommsRelayFinaleTests.OrderInteract_on_CommsRelay_requires_DemoParts_and_RelayCodes_ticks_RiggingRelay_and_cancels_on_interrupts` and `CommsRelayFinaleTests.LootInteractablePresenter_CommandController_and_TacticalHud_present_CommsRelay_without_BoxMesh_or_new_PlayerCommandKind` | automated |
| DC-4 | `CommsRelayFinaleTests.Completing_RiggingRelay_marks_IsRelayRigged_and_immediately_starts_Qrf_countdown_from_covert` | automated |
| DC-5 | `CommsRelayFinaleTests.Extracting_at_bergens_with_rigged_relay_awards_OperationVictory_even_on_final_day_while_retreat_or_scatter_does_not` and `CommsRelayFinaleTests.HideoutScreen_displays_OperationVictoryBanner_and_resets_via_StartNewOperation` | automated |
| DC-6 | Manual step (backed by `CommsRelayFinaleTests.Full_operation_scavenge_Farmstead_and_RoadsideRelay_rig_relay_and_extract_before_Qrf_victory_roundtrip`): 1. Run `dotnet build StayBehind.sln`, then launch `godot --path src/StayBehind` on `DAY 1 / 7` (`TARGET SITE: Farmstead`). 2. Raid `Farmstead`, search `loot-west-yard` (`RelayCodes`) and `loot-east-yard` (`DemoParts`) plus `Rations`/`Fuel`, extract at cached bergens (`E`), and verify `DEMO PARTS: 1/1 | RELAY CODES: 1/1` on `HideoutScreen`. 3. Toggle target site to `Roadside Relay`, launch the raid into `RoadsideRelay.tscn`, move a soldier through the pharmacy doorway (`>= 2.35m`) to confirm `RoofCutawayController` hides the pharmacy roof and reveals `Meds`/`Batteries` containers, then exit to confirm the roof restores. 4. Advance into the northern fenced comms relay compound while `QRF: COVERT`, right-click `Comms Relay`, confirm the `4.0s` `RIGGING` progress bar completes, `RELAY: RIGGED — EXTRACT` appears, and `QRF` immediately starts counting down from `MM:SS`. 5. Cache/reach bergens and extract (`E`) before `QRF` hits `00:00`, click `RETURN TO HIDEOUT`, and confirm `OPERATION COMPLETE — RELAY DESTROYED` appears with a working `NEW OPERATION` reset button. | manual |
| DC-7 | `RoadsideRelayMapTests.Standalone_RoadsideRelay_and_Farmstead_fallback_preserve_Slice1_and_ADR_0001_contracts` plus existing `RuralEnvironmentTests`, `AmbienceAndUiSfxTests`, `ScavengingLogisticsTests`, `HideoutArmouryTests`, and Phase 01–04 suites | automated |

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

Pure in-memory F# `OperationState`, `SimulationState`, `SensorSnapshotDto`, and `OperationSnapshotDto` fixtures constructed inline per xUnit test, paired with binary glTF (`.glb`) / `.tres` / `.tscn` doorway clearance (`>= 2.35m`), zero-`BoxMesh`, and baked `NavigationMesh_roadside_relay` triangle distance assertions plus compiled `StayBehind.dll` reflection checks in `StayBehind.Core.Tests`. No database, external files, or network access required.
