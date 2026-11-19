# Test plan — Phase 02 Pre-War Town Fog, Occupation Recce & Field Stashes

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `ParishPersistenceAndStashesTests.ParishFold_persists_open_breaches_and_destroyed_or_offmap_PE8_fixtures_across_days_under_line_cap` | automated |
| DC-2 | `ParishPersistenceAndStashesTests.FightingOrder_extraction_converts_cached_bergens_into_persistent_FieldStashes_and_rearms_empty_bergens` | automated |
| DC-3 | `ParishPersistenceAndStashesTests.ParishGenerator_places_two_to_three_non_overlapping_20x20_scavenge_cottages_with_seeded_containers` + `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches` | automated |
| DC-4 | `PrewarFogAndRecceTests.FogOfWarRenderer_partials_stay_under_600_lines_fix_ISS17_and_prefill_parish_explored_grid_preserving_legacy_fog` + `ShadersAtmosphereTests` + `DynamicMapBoundsTests` | automated |
| DC-5 | `PrewarFogAndRecceTests.OccupationVisibility_and_LootInteractablePresenter_hide_undiscovered_parish_nodes_until_live_LOS_and_persist_across_days` + `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches` | automated |
| DC-6 | `ScavengeCottageSceneTests.ScavengeCottageChunk_and_POI_occupation_metadata_enforce_doorway_clearances_and_zero_BoxMesh` + `ScavengeCottageSceneTests.Headless_RaidHost_mounts_cottages_pre_fills_fog_gates_occupation_props_and_persists_breaches` (headless Godot `--script` + reflection) | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Headless Godot `ScavengeCottageChunk`, Day-1 pre-war fog, occupation LOS discovery & persistent breach verification (Epic 03):

```sh
HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <verification_script.gd>
```

## Test data

- Deterministic `uint32` seeds (`1u..25u`) verifying `2–3` `20m × 20m` `scavenge_cottage_poi` placements, `FixtureStates`, `FieldStashes`, and `DiscoveredOccupationIds` roundtrips in pure F#.
- Managed `FogOfWarRenderer` and `OccupationVisibilityController` / `LootInteractablePresenter` snapshot fixtures in `StayBehindAssemblyContext` reflection tests.
- Live `RaidHost.tscn` assembled with `ScavengeCottageChunk.tscn`, `FarmsteadPoiChunk.tscn`, and `RoadsideRelayPoiChunk.tscn` in headless Godot `4.7.2-stable` .NET (`HOME=/tmp/godot_home`).
