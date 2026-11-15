# Test plan — Phase 02 Sightlines, Cover, and Firefight

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `SightlineFogTests.Patrol_member_is_spotted_iff_any_living_soldier_has_LOS_within_range` and `SightlineFogTests.Downed_zero_hp_soldier_does_not_contribute_sightlines` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Confirm patrol members behind `FarmShed` out of initial squad sightlines are hidden in fog of war while patrol members on clear sightlines are visible. 3. Select a soldier, right-click ground with a clear line past `FarmShed`, and confirm the occluded patrol members appear immediately once LOS opens and disappear again when all squadmates move back behind `FarmShed`. | manual |
| DC-3 | `CoverCombatTests.Holding_soldier_snaps_to_adjacent_cover_and_fires_on_nearest_spotted_target_while_MoveTo_detaches` | automated |
| DC-4 | `CoverCombatTests.Directional_cover_reduces_hit_rate_versus_flanked_or_exposed_fire` and `CoverCombatTests.Lethal_damage_clamps_hp_to_zero_and_disables_movement_spotting_and_firing` | automated |
| DC-5 | Manual step: 1. Run `godot --path src/StayBehind` and order two squadmates to halt beside `StoneWallSouth` or `HedgerowNorth` within sight and weapon range of a patrol member. 2. Confirm stationary soldiers display their cover indicator and fire periodic visible shot tracers at the spotted patrol member while moving soldiers do not fire. 3. Confirm patrol HP decreases across hits down to `0` and the `0` HP enemy switches to its downed visual state and ceases to draw further fire. | manual |
| DC-6 | `FocusFireOrderTests.AttackTarget_prioritizes_focused_enemy_over_closer_spotted_threat`, `FocusFireOrderTests.AttackTarget_advances_along_NavSteer_until_in_range_and_LOS_then_stops_to_fire`, and `FocusFireOrderTests.AttackTarget_returns_to_Hold_when_target_reaches_zero_hp_and_ignores_downed_actors` | automated |
| DC-7 | Manual step (backed by `FocusFireOrderTests.Queued_AttackTarget_while_paused_previews_and_dispatches_on_unpause`): 1. Run `godot --path src/StayBehind`, select a living soldier with two patrol enemies visible, and right-click the farther enemy; confirm a target-focus marker appears on that enemy and the soldier shoots the focused target ahead of the closer one. 2. Press `Spacebar` to pause, select a second soldier out of range/LOS, right-click another spotted enemy, and unpause; confirm the second soldier navigates into weapon range and sightline, stops, and fires until the target drops at `0` HP. | manual |
| DC-8 | `PatrolAiRoutTests.Unrouted_patrol_walks_waypoints_then_engages_spotted_squad_with_cover_fire`, `PatrolAiRoutTests.All_four_soldiers_downed_sets_Outcome_to_Defeat`, and `PatrolAiRoutTests.Exceeding_fifty_percent_patrol_casualties_transitions_survivors_to_Routing_and_halts_patrol_fire` | automated |
| DC-9 | Manual step: 1. Run `godot --path src/StayBehind` and observe the 6-person Russian patrol walking its route until spotting the squad and returning fire from cover. 2. Press `Spacebar` mid-firefight and confirm `PAUSED` freezes all squad and patrol movement, cooldowns, and tracers until unpaused. 3. Maneuver squadmates into cover/flanking positions to down 4 of the 6 patrol members (>50%) and confirm surviving patrol members immediately stop shooting, flee toward the map exit, and trigger `PATROL ROUTED` on the HUD. | manual |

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

Pure in-memory F# scenario configurations with explicit deterministic RNG seeds (`Seed: uint32`), patrol spawn/waypoint lists, and `Interop` DTO sensor fixtures (`NavSteerEntryDto[]`, `SightlineEntryDto[]`, `AdjacentCoverEntryDto[]`) constructed inline per xUnit test. No database, external files, or running Godot instance required for automated tests.
