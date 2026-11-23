# Test plan — Phase 02 Sector Alert-Hardening & Systemic Couplings

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `ParishAlertHardeningTests.Per_POI_incidents_escalate_SectorHardening_while_clean_and_scrubbed_sorties_leave_hardening_unchanged` | automated |
| DC-2 | `ParishAlertHardeningTests.Lockdown_burns_compromised_leads_preserving_solvability_and_sloppy_aborts_stop_free_reserve_drain` | automated |
| DC-3 | `SystemicCouplingsAndHardeningTests.Hardened_POIs_deploy_buddy_pairs_within_huddle_radius_while_preserving_Day_1_and_max_enemy_caps` | automated |
| DC-4 | `SystemicCouplingsAndHardeningTests.Powered_floodlights_boost_AiVision_and_sensor_envelope_until_FeederPowerCut_darkens_them` | automated |
| DC-5 | `SystemicCouplingsAndHardeningTests.Systemic_sabotage_activates_couplings_and_Interop_GetSabotageGraphSnapshot_exposes_hardening_and_couplings` | automated |
| DC-6 | `ParishWorldMutationsTests.Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh` | automated |

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

## Test data

- Deterministic parish seeds (`101u`, `202u`, `777u`) via `Operation.createNewParishWithSeed`.
- Existing POI instance IDs (`farmstead_poi`, `roadside_relay_poi`, `russian_garrison_poi`, `scavenge_cottage_01`) and existing fixtures (`relay-generator`, `relay-rack-thermite`, `garrison-fuel-depot`, `farm-vehicle`, `garrison-hq-dump`).
- Live headless Godot `--script` scene assembly check on `RaidHost.tscn` / `ParishSceneAssembler` (`HOME=/tmp/godot_home`, `BypassSandbox: true`).
