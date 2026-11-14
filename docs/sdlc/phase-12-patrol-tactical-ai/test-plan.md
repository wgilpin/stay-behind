# Test plan — Phase 12 Patrol Goals, Awareness, and Fallback AI

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `PatrolGoalsTests.Bivouac_seeds_campfire_warmers_facing_fire_and_perimeter_sentries_with_scan_dwells`, `PatrolGoalsTests.VillageSweep_advances_patrol_southward_with_building_inspection_dwells_and_updates_Facing_and_MoveTarget`, `PatrolGoalsTests.Bivouac_and_VillageSweep_presets_project_onto_baked_navmesh_and_clear_obstacles_and_cover`, and `PatrolGoalsTests.Campfire_presentation_goal_cycle_hotkey_and_HUD_wiring_preserve_ADR_0001_boundary` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Confirm `TacticalHud` shows `BIVOUAC` on `PatrolStatusLabel`, launch `DroneActor` (`Q`) north to the farmyard clearing, and verify 3 Russian troops rest/kneel facing a lit 3D campfire while 3 sentries walk perimeter loops and pause to scan outward. 3. Press `P` (`cycle_patrol_goal`) to switch to `VillageSweep` (`SWEEP`), scout north with `DroneActor` (`Q`), and verify the 6-member patrol advances southward from northern spawns, dwells for several seconds at `BarnOutbuilding` and `FarmShed` thresholds, and sweeps toward the southern entry-lane wall. | manual |
| DC-3 | `PatrolAwarenessShockTests.Directional_vision_cones_detect_in_front_reduce_peripheral_range_and_blind_rear_approaches`, `PatrolAwarenessShockTests.Gradual_awareness_accumulates_under_exposure_decays_when_hidden_and_alerts_at_threshold`, `PatrolAwarenessShockTests.Ambush_gunfire_triggers_RNG_staggered_contact_shock_and_turns_patrol_toward_rough_gunshot_origin`, and `PatrolAwarenessShockTests.SpatialSensorService_and_ActorPresenter_sync_patrol_facing_and_awareness_state` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind`, cache bergens (`B`), keep ROE on `TIGHT` (`2`) or `HOLD` (`1`), and crawl (`X`) or crouch-walk (`C`) a soldier into the rear arc behind a `Bivouac` campfire soldier or sentry (`> 2.5m`); confirm the patrol remains unalerted. 2. Briefly cross a distant gap in peripheral sight and duck back behind `StoneWallWest`; confirm the sentry does not instantly snap-fire. 3. Position two squadmates in ambush range and press `3` (`FREE`); confirm the opening volley visibly shocks unalerted patrol members (turning/ducking with staggered delay before survivors return fire). | manual |
| DC-5 | `PatrolCoverSeekingTests.Alerted_patrol_scrambles_to_NearbyCover_aligned_against_KnownThreatPosition_and_snaps_on_arrival`, `PatrolCoverSeekingTests.NearbyCover_assigns_distinct_non_overlapping_standpoints_across_patrol_members`, `PatrolCoverSeekingTests.Open_ground_patrol_without_NearbyCover_drops_to_Kneeling_with_ranged_partial_cover_floor`, and `PatrolCoverSeekingTests.SpatialSensorService_SampleNearbyCover_and_MoveTarget_nav_steering_are_wired` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind`, move the squad up to engage patrol members near `FarmShed`, yard troughs, or `CoverGridMap` walls/hedgerows, and confirm alerted enemies without cover run to nearby sheltered wall/obstacle positions facing the squad. 2. Engage a patrol member caught in open ground away from walls/obstacles and confirm the enemy drops into a kneeling firing pose rather than standing upright in the open. | manual |
| DC-7 | `PatrolFallbackWipeTests.Slice1_patrol_spawns_with_two_hit_60_HP_durability_against_35_damage_squad_rifles`, `PatrolFallbackWipeTests.Two_or_more_casualties_trigger_one_time_Fallback_to_deeper_farmstead_before_Regrouped_combat`, `PatrolFallbackWipeTests.Extraction_remains_locked_at_four_and_five_kills_and_unlocks_only_on_full_patrol_wipe`, and updated full-wipe assertions in `PatrolAiRoutTests.fs` and `Slice1ScenarioTests.fs` | automated |
| DC-8 | Manual step: 1. Run `godot --path src/StayBehind`, cache bergens (`B`) in the sunken lane, and engage the 6-member patrol; confirm each patrol member survives a first rifle hit (`60 -> 25 HP`) and goes down on the second hit. 2. Down 2 patrol members and confirm the surviving 4 (`[FALLBACK]`) sprint back to deeper northern farmstead cover behind `FarmShed` / `BarnOutbuilding` to regroup and fight again, and confirm pressing `E` at `4/6` or `5/6` down does NOT extract. 3. Eliminate all `6/6` patrol members, confirm `PATROL ELIMINATED` and `EXTRACT [E / RMB]` appear, and press `E` to rally at the cached bergens for `MISSION COMPLETE — EXTRACTED`. | manual |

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

Pure in-memory F# scenario configurations (`PatrolAiScenarioConfigDto`, `SurvivalScenarioConfigDto`, and `Slice1ScenarioConfigDto` with `PatrolGoalKind.WaypointPatrol`, `Bivouac`, and `VillageSweep`) using deterministic RNG seeds (`Seed: uint32`), inline `Interop` sensor DTO fixtures (`NavSteerEntryDto[]`, `SightlineEntryDto[]`, `AdjacentCoverEntryDto[]`, `NearbyCoverEntryDto[]`), baked `NavigationMesh_farmstead` / `CoverGridMap` geometry parsing from `FarmsteadSlice1.tscn`, and collectible `AssemblyLoadContext` reflection checks on `StayBehind.dll` in `StayBehind.Core.Tests`. No database, network access, or running Godot editor required for automated tests.
