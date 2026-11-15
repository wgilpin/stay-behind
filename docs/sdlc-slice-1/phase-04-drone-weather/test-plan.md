# Test plan — Phase 04 Recon Drone, Weather, and Farmstead Polish

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `DroneReconTests.PilotDrone_launches_quadcopter_locks_operator_kneeling_and_clamps_to_max_range` and `DroneReconTests.Airborne_drone_sightline_spots_patrol_members_within_recon_radius` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Select `soldier-1` (standing), press `Q` to enter drone control, and right-click behind `FarmShed`. 3. Confirm `soldier-1` drops to a stationary kneeling posture on the ground while `DroneActor` rises and flies to the clicked point, revealing patrol members hidden behind `FarmShed`. | manual |
| DC-3 | `DroneHoverBatteryTests.Operator_ground_order_or_downing_transitions_Piloted_drone_to_HoverLocked_preserving_spotting`, `DroneHoverBatteryTests.Battery_depletion_forces_drone_Grounded_and_releases_piloted_operator_to_Hold`, and `DroneHoverBatteryTests.GroundDrone_lands_airborne_drone_and_SignalQuality_scales_with_range_and_battery` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind`, select `soldier-1`, press `Q`, and fly `DroneActor` over the farmyard until at least one hidden patrol member is revealed. 2. Press `Q` to exit drone control and right-click walkable terrain to move `soldier-1`; confirm `soldier-1` walks while `DroneActor` stays hovering in place (`DRONE: HOVER-LOCKED` on `TacticalHud`), keeping the patrol member visible as battery ticks down. 3. Press `G` and confirm `DroneActor` grounds (`DRONE: GROUNDED`) and battery drain stops. | manual |
| DC-5 | `WeatherModifierTests.Weather_scales_effective_sight_range_and_expands_snow_patrol_detection`, `WeatherModifierTests.Rain_and_Fog_reject_PilotDrone_and_force_airborne_drones_to_Grounded`, and `WeatherModifierTests.Snow_limits_drone_range_and_recon_radius_and_accelerates_battery_drain` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind`, launch `DroneActor` with `soldier-1` (`Q` + right-click) under `WEATHER: CLEAR`. 2. Press `V` to switch to `RAIN` (and again to `FOG`); confirm `TacticalHud` updates `WEATHER`, ground spotting range tightens, `DroneActor` immediately grounds (`DRONE: GROUNDED`), and pressing `Q` will not launch in `RAIN`/`FOG`. 3. Press `V` to switch to `SNOW`; confirm `DroneActor` can launch again with shorter max link range and faster battery drain on `TacticalHud`. | manual |
| DC-7 | `Slice1ScenarioTests.DefaultSlice1Config_seeds_sunken_lane_squad_drone_operator_and_six_farmstead_patrol_routes` and `Slice1ScenarioTests.Slice1_scenario_completes_cache_drone_recon_weather_rout_and_extraction_loop` | automated |
| DC-8 | Manual step: 1. Run `godot --path src/StayBehind` on the finished `FarmsteadSlice1` map and confirm the 4-soldier squad spawns in the southern sunken lane with squad roster, patrol tally, weather, drone, bergen, first-aid, and keybind legend visible on `TacticalHud`. 2. Cache bergens (`B`) behind sunken-lane cover, scout the two outbuildings and hedgerow gaps with `DroneActor` (`Q`), maneuver through hedgerow/stone-wall cover under shifting weather (`V`) to down 4 of 6 patrol troops (`PATROL ROUTED`), and press `E` to rally at `BergenStashActor` and finish with `MISSION COMPLETE — EXTRACTED`. | manual |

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

Pure in-memory F# scenario configurations (`SurvivalScenarioConfigDto` and `Slice1ScenarioConfigDto`) with explicit `WeatherCondition` states (`Clear`, `Rain`, `Fog`, `Snow`), drone operator and battery configurations, deterministic RNG seeds (`Seed: uint32`), and `Interop` DTO sensor fixtures (`NavSteerEntryDto[]`, `SightlineEntryDto[]` including `"drone"` observer samples, and `AdjacentCoverEntryDto[]`) constructed inline per xUnit test. No database, external files, or running Godot instance required for automated tests.
