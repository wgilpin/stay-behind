# Phases — Stay-Behind UK (Slice 1)

Slice 1 builds vertically from an end-to-end F#/Godot movement tracer (Phase 01), into the highest-risk 3D sightline, directional cover, and patrol firefight mechanics (Phase 02), then closes the full ground survival, wound, and bergen-extraction loop (Phase 03), and finishes with quadcopter recon, UK weather effects, and final farmstead map/HUD polish (Phase 04).

## Phase 01 — Isometric Squad Movement Tracer

**Goal:** Prove the F# `StayBehind.Core` and C# Godot 4.7.2 `SensorSnapshot` seam end-to-end with pauseable four-soldier movement on a greybox UK map.

**Works after this phase:** Launch the game, pan/zoom the isometric camera, toggle spacebar pause, select any of the four soldiers, order them across `NavigationRegion3D` terrain, and run `dotnet test` headlessly.

**Not in this phase:** Combat, line-of-sight fog of war, cover snapping, enemy patrols, readiness buffs, bergens, drones, or weather.

**Depends on:** nothing

## Phase 02 — Sightlines, Cover, and Firefight

**Goal:** Deliver playable real-time-with-pause firefights with Jolt 3D sightlines, autonomous directional cover/return fire, and the Russian patrol rout rule.

**Works after this phase:** Maneuver through fog-of-war sightlines, watch stationary soldiers auto-snap to hedgerow/wall cover and return fire, focus targets manually, take `100 -> 0` HP damage, and break a Russian patrol at >50% casualties.

**Not in this phase:** Readiness buffs/sprint stamina, HP-scaled movement speed, first-aid revival, physical bergen caching/extraction, drones, or weather.

**Depends on:** Phase 01

## Phase 03 — Readiness, Wounds, and Bergen Extraction

**Goal:** Complete the entry-to-extraction ground mission loop with readiness buffs, bergen caching, wound penalties, first-aid revival, and extraction.

**Works after this phase:** Enter with decaying food+hydration sprint stamina and warmth+dryness accuracy modifiers, cache bergens to shed penalties and mark extraction, limp at HP-scaled speed, revive `0` HP allies to `25%` HP, and extract after patrol rout (losing unrevived casualties).

**Not in this phase:** Quadcopter recon drone, weather sightline/drone modifiers, and final farmstead map/HUD polish.

**Depends on:** Phase 01, Phase 02

## Phase 04 — Recon Drone, Weather, and Farmstead Polish

**Goal:** Layer hover-locking quadcopter recon, UK weather modifiers, and the complete hand-authored rural farmstead layout onto the working mission loop.

**Works after this phase:** Pilot the quadcopter (locking the operator stationary, auto-switching to a draining `HoverLocked` camera on move), play under clear/rain/fog/snow sightline and drone limits, and complete full tactical runs on the finished `FarmsteadSlice1` map with HUD readouts.

**Not in this phase:** Electronic warfare, calibre-specific ammo, morale/suppression subsystems, civilian stealth, hideouts, or the regional campaign layer.

**Depends on:** Phase 01, Phase 02, Phase 03
