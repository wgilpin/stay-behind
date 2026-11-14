# Issues — Stay-Behind UK (Slice 1)

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-1 — Visually verify the live Godot window layout for Farmstead greybox geometry and TacticalHud panels before Phase 05 polish.

**Raised:** 2026-11-13
**Status:** fixed 2026-11-13
**Lands in:** phase 05

Headless Godot verified all `FarmsteadSlice1.tscn` nodes, `NavigationMesh`, sightlines, `mouse_filter = 2`, and live HUD strings (`verify_epic04_farmstead_hud.gd`), while the desktop GUI walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`) from `epic-04-farmstead-layout-hud` (`DC-8` / `AC-4`) remained to be checked in a rendered window.

**Resolution (`epic-04-rural-farmstead-polish`):** Ran a rendered `1280x720` macOS Metal (`Forward+`) desktop verification (`verify_epic04_polish.gd`) and visually inspected captured HUD and Victory screenshots (`epic04_desktop_hud.png`, `epic04_desktop_victory.png`). Caught and fixed a `1280x720` overlap between `MissionCompleteBanner` and `TopRight/SquadRosterPanel` by narrowing `TopRight` (`offset_left = -370.0`) and tuning `MissionCompleteBanner` (`margin_left/right = 18`, `MissionCompleteLabel` `font_size = 22`) in `src/StayBehind/Scenes/Ui/TacticalHud.tscn`; all 4 corner panels plus `TopCenter` now render with zero overlap, zero clipping, and `mouse_filter = 2` (`51` controls).

## ISS-2 — Slice 1 scenario must start with the squad and patrol out of sight of each other across the opening patrol loop.

**Raised:** 2026-11-13
**Status:** fixed 2026-11-13
**Lands in:** fixed on main

`DefaultSlice1Config` in `src/StayBehind.Core/Interop.fs` now keeps all 6 patrol routes north at `Z <= -17.5` (`> 35m` sunken-lane Bergen detection range); proved by `Slice1ScenarioTests.DefaultSlice1Config_keeps_patrol_routes_outside_sunken_lane_detection_and_sightlines`.

## ISS-3 — Add manual Stand/Kneel keybind with visual indicator and visibility/detection effect.

**Raised:** 2026-11-13
**Status:** scheduled
**Lands in:** epic-05-stance-toggle

Needs a toggle keybind (`C`) switching soldiers between `Standing` and `Kneeling`, visual feedback in 3D and `TacticalHud`, and visibility/detection reduction when kneeling (routed as `epic-05-stance-toggle` under `phase-04-drone-weather`).

## ISS-4 — Make NavigationMesh_farmstead re-baking idempotent across the BarnOutbuilding doorway lintel.

**Raised:** 2026-11-13
**Status:** open
**Lands in:** unplanned

`BarnOutbuilding/WallsBody/DoorLintel` sits on the `NavigationMesh_farmstead` (`agent_height = 2.0`, `cell_height = 0.25`) voxel quantization boundary (`2.05m` floor-to-lintel clearance), causing `NavigationRegion3D.bake_navigation_mesh()` in headless CLI or editor runs to drop the doorway bridge (`147` -> `143` verts) while `RuralEnvironmentTests` correctly fails if that regression is saved. Raise `DoorLintel` clearance by `~0.25m` (or adjust navmesh bake height) before any future navmesh re-bake.

## ISS-5 — Units of both sides get stuck and flicker poses while obeying move orders before reaching their destination.

**Raised:** 2026-11-14
**Status:** fixed 2026-11-14
**Lands in:** fixed on main

Three C# shell seam defects caused UK squad soldiers and Russian patrol members to stall and flicker poses mid-move: (1) `SpatialSensorService.ComputeNavSteer` (and `CommandController.ProjectOntoNavMesh`) passed terrain-snapped 3D points (`~0.58m` below sloped `NavigationMesh_farmstead` triangles) into `NavigationServer3D.MapGetPath` with a `50mm` corner-skip radius, shifting `path[0]` `~0.10m` downhill in XZ and reversing steering 180° every tick across sloped polygon portals; (2) `SpatialSensorService.SampleNavSteers` / `SampleSightlines` omitted `Ai.effectiveSoldierDetectionRange` parity, dropped fallback waypoint `NavSteer` on the `Engaging -> Patrolling` transition tick, and oscillated every 2 ticks across obstacle raycast shadows (`FarmShed`) when closing from `22m..35m`; and (3) `SimulationHost.EnqueueCommand` called `ActorPresenter.Present(Interop.PreviewCommands(...))` with `dt = 0`, overwriting `_previousPositions` and dropping moving units out of `"move"` on player input or 1-tick `WeaponRange` boundary pauses. Fixed in `SpatialSensorService.cs`, `CommandController.cs`, and `ActorPresenter.cs` without modifying `StayBehind.Core`; covered by `MovementNavigationRegressionTests.fs` and headless Godot multi-scenario verification.

## ISS-6 — When the game is full screen, moving the mouse to a screen edge should scroll the camera in that direction.

**Raised:** 2026-11-14
**Status:** fixed 2026-11-14
**Lands in:** fixed on main

Added `EdgePanMarginPx` (`16.0f`), `FullscreenEdgePanEnabled`, `ComputeFullscreenEdgePan`, `CombinePanInput`, and focused fullscreen-window edge sampling in `src/StayBehind/Scripts/Camera/IsometricCameraRig.cs` without modifying `StayBehind.Core` or `Interop.fs`; proved by `CameraRigMathTests.EdgePanInput_scrolls_at_edges_and_corners_only_when_fullscreen` (`75/75` passing in `StayBehind.Core.Tests`).

## ISS-7 — Player units do not display a small red overhead health bar showing current vs. max HP above their heads (hidden when at full health).

**Raised:** 2026-11-14
**Status:** fixed 2026-11-14
**Lands in:** fixed on main

Added billboarded overhead `HealthBar` (`QuadMesh` + `ShaderMaterial` with `fill_ratio`, positioned at `Y = 2.24` above `Label3D`, hidden at `100/100` HP and rendering red current vs. dark `max - current` track when injured or downed) in `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` without modifying `StayBehind.Core` or `Interop.fs`; proved by `RiggedSoldiersGearTests.Soldier_overhead_health_bar_shows_red_current_vs_max_only_when_injured` (`76/76` passing in `StayBehind.Core.Tests`) and headless Godot verification (`verify_iss7.gd`).

## ISS-8 — Extract orders keep kneeling stance and non-sprinting speed instead of standing up and sprinting as fast as each soldier can.

**Raised:** 2026-11-14
**Status:** fixed 2026-11-14
**Lands in:** fixed on main

Updated `OrderExtract` and `OrderExtractSquad` in `src/StayBehind.Core/Simulation.fs` via `startExtract` to set `Stance = SoldierStance.Standing` and `IsSprinting = true` (clamped by `normalizeSoldierPostCommand` / `stepMovementStamina` to each soldier's readiness and stamina); proved by `ExtractionVictoryTests.Extract_commands_stand_every_soldier_up_and_sprint_at_each_soldiers_max_speed` (`107/107` passing in `StayBehind.Core.Tests`).

## ISS-9 — Verify 25%-HP limp audio and camera pan-back resumption in interactive desktop Godot walkthrough (`DC-4`).

**Raised:** 2026-11-14
**Status:** open
**Lands in:** Phase 10 interactive listening QA (`backlog`)

`AmbienceAndUiSfxTests` proves `EvaluateSquadMovementCues` `sfx_squad_limp_scuff` emission at `25%` HP and `isPositionOnScreen` resumption, and headless Godot (`verify_squad_movement_audio.gd`) verified `SquadMovement3D_*` 3D bus routing, walk/sprint/crouch/crawl playback, `Space` pause/resume, and off-screen muting, but did not trigger a `25%`-HP wounded revive or camera pan-back interactively. Run `godot --path src/StayBehind` manually once to confirm desktop stereo balance on `sfx_squad_limp_scuff.wav` and pan-back movement resumption.
