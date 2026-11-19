# Test plan — Phase 03 Russian Garrison Compound, Localised Alerts & 8-Man QRF

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `LocalAlertsAndParishQrfTests.QrfWave_and_ParishGenerator_splits_stay_under_450_lines_and_preserve_legacy_QrfWave_contracts` + `QrfWaveSpawningTests` | automated |
| DC-2 | `LocalAlertsAndParishQrfTests.Parish_gunshots_blasts_missed_checkins_and_fallbacks_stay_local_within_85m_leaving_distant_POIs_patrolling` | automated |
| DC-3 | `LocalAlertsAndParishQrfTests.Parish_QRF_musters_in_25s_spawns_8_armoured_troops_up_to_20_cap_at_GarrisonQrfAnchor_and_scales_transit_by_distance` | automated |
| DC-4 | `GarrisonPlannerAndBridgeTests.ParishLayoutPlanner_and_Interop_bind_RussianGarrison_gate_anchor_containers_and_fixtures_preserving_legacy_overloads` | automated |
| DC-5 | `RussianGarrisonSceneTests.RussianGarrisonPoiChunk_authors_gate_breaches_HQ_lintel_sabotage_fixtures_occupation_tags_and_zero_BoxMesh` | automated |
| DC-6 | `RussianGarrisonSceneTests.Headless_RaidHost_mounts_RussianGarrison_routes_8_man_QRF_down_parish_road_and_keeps_distant_POIs_unalerted` (headless Godot `--script` + reflection) | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Headless Godot `RussianGarrisonPoiChunk`, road navmesh & `8`-man QRF march verification (Epic 03):

```sh
HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <verification_script.gd>
```

## Test data

- Multi-POI `SimulationState` parish fixtures (`SiteId = "parish_sector"`, `Farmstead` at `(-56, 0, 6)`, `RoadsideRelay` at `(56, 0, -6)`, `RussianGarrison` gate at `(0, 0, -62)`) vs. legacy non-parish fixtures.
- `ChunkDescriptor` fixtures including `russian_garrison_poi` (`garrison-fuel-depot`, `garrison-hq-dump`, wire/door breaches, gate `QrfEntryAnchor`) in `StayBehindAssemblyContext` reflection tests.
- Live `RaidHost.tscn` assembled with `RussianGarrisonPoiChunk.tscn`, `FarmsteadPoiChunk.tscn`, `RoadsideRelayPoiChunk.tscn`, `ScavengeCottageChunk.tscn`, and `WoodlandBaseChunk.tscn` in headless Godot `4.7.2-stable` .NET (`HOME=/tmp/godot_home`).
