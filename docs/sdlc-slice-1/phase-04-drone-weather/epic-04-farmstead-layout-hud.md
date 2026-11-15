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

## Build note — 2026-11-13

- **Tasks done:**
  - Added `Slice1ScenarioConfigDto`, `Interop.DefaultSlice1Config()`, and `Interop.CreateSlice1Scenario` in `src/StayBehind.Core/Interop.fs` (seeding 4 squadmates in the southern sunken lane with bergens, `FirstAidKits = 2`, `soldier-1` as `Grounded` `100%`-battery drone operator, `Weather = Clear`, and 6 Russian patrol members with farmstead waypoint loops) while leaving Phase 01–03 `Default*Config` helpers unchanged.
  - Widened map/drone/camera bounds to `±28m` in `Simulation.DefaultDroneMapBounds` (`src/StayBehind.Core/Simulation.fs`), `Interop.CameraMath.DefaultConfig` (`src/StayBehind.Core/Interop.fs`), and `IsometricCameraRig` (`src/StayBehind/Scripts/Camera/IsometricCameraRig.cs`).
  - Wired `SimulationHost._Ready()` (`src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`) to boot `Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())`.
  - Authored `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` greybox layout with all 11 named nodes under `NavigationRegion3D` (`Ground` layer `1`; `SunkenLaneBankWest`, `SunkenLaneBankEast`, `HedgerowNorth`, `HedgerowEast`, `HedgerowWest`, `StoneWallWest`, `StoneWallSouth`, `StoneWallYardEast` on `Cover` layer `16`; `FarmShed`, `BarnOutbuilding` on `Obstacles` layer `4`) and baked `NavigationMesh` (`NavigationMesh_farmstead`, 131 vertices, 127 polygons).
  - Updated `src/StayBehind/Scenes/Ui/TacticalHud.tscn` and `src/StayBehind/Scripts/Presentation/TacticalHud.cs` with `WeatherStatusLabel` LOS readout, `PatrolStatusLabel`, `TopRight/SquadRosterPanel` (`SquadRow0..3`, `[COV]` cover indicator), and `BottomRight/ControlLegendPanel` (`SPACE Pause | B Bergens | SHIFT Sprint | Q/G Drone | V Weather | E Extract`), all with `mouse_filter = 2` (`Ignore`).
- **Tests added:**
  - `Slice1ScenarioTests.DefaultSlice1Config_seeds_sunken_lane_squad_drone_operator_and_six_farmstead_patrol_routes` (`tests/StayBehind.Core.Tests/Slice1ScenarioTests.fs`)
  - `Slice1ScenarioTests.Slice1_scenario_completes_cache_drone_recon_weather_rout_and_extraction_loop` (`tests/StayBehind.Core.Tests/Slice1ScenarioTests.fs`)
  - Headless Godot verification script `/Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic04_farmstead_hud.gd` covering AC-3 (all 11 layout nodes, physics layers, navmesh reachability/clearance for squad spawns, patrol spawns/waypoints, and `PatrolRetreatExit`, ground-eye dead ground vs overhead `"drone"` LOS behind `FarmShed` and `BarnOutbuilding`, `±28m` camera bounds) and AC-4 (`TacticalHud` `mouse_filter = 2` check, initial/live readouts, bergen cache, drone recon, weather cycling, squad bounding/cover combat rout, and extraction through `MISSION COMPLETE — EXTRACTED`).
- **Suite result:**
  - `/usr/local/share/dotnet/dotnet build --no-restore /Users/will/projects/stay-behind/StayBehind.sln`: `Build succeeded. 0 Warning(s), 0 Error(s)`
  - `/usr/local/share/dotnet/dotnet test --no-build /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 51, Skipped: 0, Total: 51`
  - `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic04_farmstead_hud.gd`: `PASS: All Epic 04 FarmsteadSlice1 + TacticalHud verification checks passed!` (exit code 0)
- **Deviations from plan:**
  - `src/StayBehind.Core/Domain.fs` required no changes (`Simulation.fs`, `Interop.fs`, `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`, and `tests/StayBehind.Core.Tests/Slice1ScenarioTests.fs` held all Core/test updates cleanly within Phase 04's F# freeze boundary).
  - Manual interactive GUI walkthrough (`godot --path src/StayBehind`) remains to be visually inspected during review if desired; end-to-end scene/HUD/navmesh/combat/extraction flow was verified automatically via headless Godot.

## Review — 2026-11-13

**Verdict:** pass with follow-ups

| Criterion | Covered by test | Status |
|---|---|---|
| AC-1 | `Slice1ScenarioTests.DefaultSlice1Config_seeds_sunken_lane_squad_drone_operator_and_six_farmstead_patrol_routes` | yes |
| AC-2 | `Slice1ScenarioTests.Slice1_scenario_completes_cache_drone_recon_weather_rout_and_extraction_loop` | yes |
| AC-3 | `verify_epic04_farmstead_hud.gd` (headless Godot NavMesh, layers `1`/`4`/`16`, LOS/cover, `±28m` bounds) | yes |
| AC-4 | Manual: `DC-8` walkthrough (`test-plan.md`); `mouse_filter = 2`, live HUD strings, and loop verified headlessly via `verify_epic04_farmstead_hud.gd` | partial (manual GUI check deferred) |

**Drift:** None.

**Findings:** None.

**Follow-ups:**
1. Run one desktop Godot walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`) to visually verify `TopLeft`, `TopRight`, `BottomLeft`, and `BottomRight` HUD panel legibility and non-overlap in a live window before Phase 05 visual polish.
