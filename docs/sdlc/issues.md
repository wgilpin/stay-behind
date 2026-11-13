# Issues — Stay-Behind UK (Slice 1)

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-1 — Visually verify the live Godot window layout for Farmstead greybox geometry and TacticalHud panels before Phase 05 polish.

**Raised:** 2026-11-13
**Status:** open
**Lands in:** phase 05

Headless Godot verified all `FarmsteadSlice1.tscn` nodes, `NavigationMesh`, sightlines, `mouse_filter = 2`, and live HUD strings (`verify_epic04_farmstead_hud.gd`), while the desktop GUI walkthrough (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`) from `epic-04-farmstead-layout-hud` (`DC-8` / `AC-4`) remains to be checked in a rendered window.
