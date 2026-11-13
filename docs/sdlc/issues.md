# Issues — Stay-Behind UK (Slice 1)

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-1 — Visually verify the live Godot window layout for Farmstead greybox geometry and TacticalHud panels before Phase 05 polish.

**Raised:** 2026-11-13
**Status:** open
**Lands in:** phase 05

Headless Godot verified all `FarmsteadSlice1.tscn` nodes, `NavigationMesh`, sightlines, `mouse_filter = 2`, and live HUD strings (`verify_epic04_farmstead_hud.gd`), while the desktop GUI walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`) from `epic-04-farmstead-layout-hud` (`DC-8` / `AC-4`) remains to be checked in a rendered window.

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
