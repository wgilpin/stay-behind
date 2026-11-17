# Test plan — Phase 03 Quiet Entry Breaches & Upgraded POI Routes

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `QuietBreachAndStashesTests.Interact_gates_wire_and_door_breaches_on_BoltCutters_and_PryBar_and_completes_silently_without_QRF` | automated |
| DC-2 | `QuietBreachAndStashesTests.Covert_stash_bundles_seed_in_locked_containers_and_fold_into_ArmouryStock_under_750_lines` + `SiteLootDemolitionPrepTests` + `ContainerPropsTests` | automated |
| DC-3 | `BreachSensorsAndHudTests.Planner_SpatialSensorService_and_CommandController_project_and_gate_breach_fixtures_preserving_14arg_ctor` | automated |
| DC-4 | `BreachSensorsAndHudTests.CombatAudioPresenter_split_LootInteractablePresenter_and_Hud_present_breach_cues_markers_and_covert_loot_labels` + `CombatSfxTests` | automated |
| DC-5 | `UpgradedPoiRoutesTests.Farmstead_and_RoadsideRelay_chunks_author_wire_and_door_breaches_compliant_lintels_zero_BoxMesh_and_unarmoured_lookouts` + `StitchedRuralRoutesTests` | automated |
| DC-6 | `UpgradedPoiRoutesTests.Headless_RaidHost_blocks_unbreached_routes_and_opens_navmesh_LOS_and_fog_on_BreachOpened` (headless Godot `--script` + reflection) | automated |

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Headless Godot stitched-route navmesh & Jolt sightline verification (Epic 03):

```sh
HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <verification_script.gd>
```

## Test data

- Deterministic `SimulationState` fixtures with `TacticalFixture` entries (`breach-farm-wire`, `breach-farm-barn-door`, `breach-relay-wire`, `breach-relay-backroom-door`) and Day-1 `SoldierLoadout` presets (`soldier-1` `BoltCutters`, `soldier-3` `PryBar`, `soldier-4` `EntryToolKind.None`).
- `Operation.createNew ()` campaign raids recovering covert `SupplyKind` bundles (`Ammo22Lr`, `Ammo9mm`, `SmokeGrenades`, `ThermiteCharges`, `DelayPe8Charges`, `ClaymoreMines`) from `loot-barn` and `loot-pharmacy-backroom`.
- Live stitched `RaidHost.tscn` assembled from `farmstead_route.json` and `roadside_relay_route.json` inside headless Godot `4.7.2-stable` .NET (`HOME=/tmp/godot_home`).
