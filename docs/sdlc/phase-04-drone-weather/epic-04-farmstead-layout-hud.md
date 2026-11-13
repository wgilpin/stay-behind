# Epic 04 — Finished Hand-Authored Farmstead Layout and Tactical HUD Polish

**Phase:** 04 Recon Drone, Weather, and Farmstead Polish
**Goal:** Complete the hand-authored rural UK `FarmsteadSlice1` tactical greybox layout (sunken lane, hedgerow gaps, stone walls, two farmstead outbuildings, baked navmesh, and 6-member patrol routes), wire `CreateSlice1Scenario`, and finish `TacticalHud` squad, patrol, and keybind readouts.
**Done criteria covered:** DC-7, DC-8

## Behaviour

After this epic, launching `godot --path src/StayBehind` starts the complete Slice 1 scenario (`CreateSlice1Scenario(Interop.DefaultSlice1Config())`) on the finished greybox `FarmsteadSlice1` map. The four-soldier squad enters at the southern sunken lane flanked by earth banks (giving immediate cover to cache bergens), approaches field hedgerows with deliberate flanking gaps and dry-stone farmyard walls (`Cover` layer `16`), and fights around two full-height single-storey structures (`FarmShed` and `BarnOutbuilding` on `Obstacles` layer `4`) patrolled by six coordinated Russian troops across a freshly baked `NavigationRegion3D` mesh. `TacticalHud` presents the full Slice 1 tactical picture: weather and sightline range, drone flight mode/battery/signal, bergen and first-aid status, patrol spotted/downed tally, a compact 4-soldier squad status strip, and a keybind prompt bar.

## Acceptance criteria

- **AC-1** — Given `Interop.DefaultSlice1Config()` passed to `Interop.CreateSlice1Scenario`, when `Interop.ToSnapshot` is inspected, then four squadmates spawn in the southern sunken lane (`CarryingBergen = true`, full readiness, `FirstAidKits = 2`, `soldier-1` assigned as `Grounded` `100%`-battery drone operator), `Weather = Clear`, and six Russian patrol members spawn with non-empty farmstead waypoint loops while all Phase 01–03 `Default*Config` helpers remain unchanged.
- **AC-2** — Given a `CreateSlice1Scenario` state, when stepped headlessly through `CacheBergens`, `PilotDrone` aerial spotting, `SetWeather`, ground cover combat downing >50% of the 6-member patrol (`IsPatrolRouted = true`), and squad `Extract` back to `CachedAt`, then `Outcome` transitions cleanly to `Victory` with accurate `ExtractedSoldierIds` and `LostSoldierIds`.
- **AC-3** — Given `FarmsteadSlice1.tscn` loaded in Godot, when `NavigationRegion3D` and physics colliders are queried across all four squad spawns, all six patrol waypoint loops, and `PatrolRetreatExit`, then every spawn and waypoint projects onto walkable navmesh without overlapping `Obstacles` (`layer 4`) or `Cover` (`layer 16`) colliders, and both `FarmShed` and `BarnOutbuilding` block ground-eye sightlines while permitting overhead `"drone"` sightlines.
- **AC-4** — Given `godot --path src/StayBehind`, when the player plays a full run on `FarmsteadSlice1`, then `TacticalHud` displays live weather/sightline, drone mode/battery/signal, bergen/first-aid status, patrol spotted/downed counts, the 4-soldier squad roster strip, and the control legend (`SPACE` Pause | `B` Bergens | `SHIFT` Sprint | `Q`/`G` Drone | `V` Weather | `E` Extract) through `MISSION COMPLETE — EXTRACTED`.

## Tests

- `Slice1ScenarioTests.DefaultSlice1Config_seeds_sunken_lane_squad_drone_operator_and_six_farmstead_patrol_routes` — verifies `DefaultSlice1Config` / `CreateSlice1Scenario` squad, drone, weather, kit, and 6-patrol waypoint seeding while confirming legacy `DefaultSurvivalConfig` compatibility (`AC-1`).
- `Slice1ScenarioTests.Slice1_scenario_completes_cache_drone_recon_weather_rout_and_extraction_loop` — verifies an end-to-end headless Slice 1 mission sequence from sunken-lane entry through bergen cache, drone recon, weather shift, >50% patrol rout, and extraction victory (`AC-2`).
- `Manual: DC-8 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` on the finished `FarmsteadSlice1` map and verifies sunken-lane entry, two-outbuilding sightline dead ground, hedgerow/wall flanking, full `TacticalHud` readouts, and mission extraction (`AC-3`, `AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/Camera/IsometricCameraRig.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/Slice1ScenarioTests.fs`

## Out of scope

Low-poly `.glb` terrain/building/hedgerow meshes and `Area3D` roof cutaways (Phase 05), rigged humanoid characters and animations (Phase 06), and fog-of-war/weather/drone shaders (Phase 07).

## Notes

- Depends on `Epic 01`, `Epic 02`, and `Epic 03`.
- Keep all `FarmsteadSlice1.tscn` greybox nodes cleanly named under `NavigationRegion3D` (`Ground`, `SunkenLaneBankWest`, `SunkenLaneBankEast`, `HedgerowNorth`, `HedgerowEast`, `HedgerowWest`, `StoneWallWest`, `StoneWallSouth`, `StoneWallYardEast`, `FarmShed`, `BarnOutbuilding`) with strict physics layer conventions (`Terrain = 1`, `Obstacles = 4`, `Cover = 16`) so Phase 05 can swap meshes in place without changing gameplay coordinates or `StayBehind.Core`.
- Widen `IsometricCameraRig` / `CameraMath.DefaultConfig` pan bounds slightly if needed (e.g. `±28m`) so the camera frames both the southern sunken lane and northern farmyard retreat exit comfortably, updating or preserving `CameraRigMathTests` accordingly.
- Ensure all new `TacticalHud` panels and labels set `mouse_filter = 2` (`Ignore`) so left-click selection and right-click terrain/actor raycasts never get swallowed by HUD overlays.
