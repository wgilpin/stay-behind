# Test plan — Phase 02 Woodland Base Extraction & Hideout Exposure

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `WoodlandBaseExtractionTests.Woodland_base_raid_unlocks_immediate_extract_rejects_map_edge_retreat_and_rallies_living_squad_while_marking_downed_field_casualties_lost`, `WoodlandBaseExtractionTests.Extracting_in_Fighting_Order_forfeits_unrecovered_field_BergenCache_while_keeping_worn_bergen_and_pocket_loot`, and `WoodlandBaseExtractionTests.SpatialSensorService_CommandController_and_TacticalHud_route_extract_to_BaseEntranceZone_and_preserve_bergen_retrieve` | automated |
| DC-2 | `WoodlandBaseExtractionTests.Extracting_at_BaseEntranceZone_computes_BaseExposureSummary_from_enemy_LOS_and_proximity_tiers` | automated |
| DC-3 | `OperationSiteManifestTests.Operation_modules_stay_under_750_lines_and_SiteManifest_previews_catalog_intel_while_preserving_RaidSiteKind_and_CycleTargetSite_contracts` | automated |
| DC-4 | `OperationSiteManifestTests.BeginRaidWithMap_hydrates_persistent_squad_and_loot_anchors_and_ResolveRaid_folds_BaseExposure_compromise_forfeiture_and_100pct_bugout` | automated |
| DC-5 | `RaidHostBaseRoundtripTests.RaidHost_tscn_wires_BaseEntrancePresenter_LootInteractablePresenter_zero_BoxMesh_and_OperationSession_recipe_boot` (plus batched headless Godot 4.7 `--script` scene/collider/roundtrip verification during Epic 03 build) | automated |
| DC-6 | Manual step (backed by `RaidHostBaseRoundtripTests.OperationSession_WoodlandApproach_roundtrip_carries_over_loot_forfeiture_and_exposure_compromise_to_next_hideout_day`): 1. Run `/usr/local/share/dotnet/dotnet build StayBehind.sln`, then launch `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`. 2. On `HideoutScreen` (`DAY 1 / 7`), click `CYCLE SITE` twice (`Farmstead` → `Roadside Relay` → `Woodland Approach`), confirm `1/1` container intel displays without loading a 3D map, and click `LAUNCH RAID`. 3. Confirm the squad spawns in the southern woodland clearing next to `WOODLAND BASE [E / RMB]` and `TacticalHud` shows `BASE: WOODLAND [EXTRACT E]` while `R` (`RetreatMapEdge`) is disabled. 4. Advance north across the seam, press `B` to cache bergens, search `Approach Crate` (`loot-approach-crate`), then press `E` (or right-click `WOODLAND BASE`) *without* picking bergens back up; confirm survivors sprint back into `BaseEntranceZone`, unrecovered bergen bulk loot is forfeited (pocket item kept), and `RETURN TO HIDEOUT` opens `DAY 2 / 7` reflecting any enemy LOS/proximity `HIDEOUT COMPROMISE` increase. | manual |
| DC-7 | `WoodlandBaseExtractionTests.Legacy_BaseEntrance_None_scenarios_preserve_BergenCache_extract_and_MapEdge_retreat`, `OperationSiteManifestTests.Core_files_remain_engine_free_and_reflection_methods_stay_unambiguous`, plus the full existing `StayBehind.Core.Tests` suite | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

For headless Godot 4.7 verification and manual desktop walkthrough:

```sh
/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind
```

## Test data

Inline pure-F# `SimulationState`, `OperationState`, `RaidMapDefinition`, `SiteManifest`, and `SensorSnapshot` fixtures, `StayBehindAssemblyContext` collectible reflection checks against compiled `StayBehind.dll`, and `.tscn` / `.json` inspection in `StayBehind.Core.Tests`—plus `src/StayBehind/Data/MapRecipes/spike_woodland_approach.json`. No database, network, or external services required.
