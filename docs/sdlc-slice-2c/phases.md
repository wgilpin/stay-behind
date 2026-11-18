# Phases — Stay-Behind UK (Slice 2C)

Slice 2C starts with an end-to-end tracer from Hideout per-soldier loadouts and `UseKitItem` (`15 → 16`) to an interactive tactical kit bar (Phase 01), splits near-cap F# files and replaces global gunshot alerts with three-tier weapon acoustics, body armour, and corpse-discovery windows (Phase 02), adds `BoltCutters`/`PryBar` breaches and runtime navmesh re-baking on upgraded `Farmstead` and `RoadsideRelay` chunks (Phase 03), adds visual break-contact smoke and directional Claymore mines (Phase 05, built before Phase 04), and finishes by layering delayed exterior PE8 and silent interior thermite sabotage onto those routes (Phase 04).

## Phase 01 — Explicit Loadouts & Selected-Soldier Kit Bar

**Goal:** Wire `ArmouryStock` and explicit per-soldier `SoldierLoadout` (with 4 Day-1 role presets) from `HideoutScreen` through `UseKitItem` (`PlayerCommandKind` `15 → 16`) to an interactive kit strip on `SelectedSoldierCard` for weapon switching, while fixing `ISS-2`.

**Works after this phase:** Assign each operator's primary rifle, `9mm` sidearm, F-S dagger, entry tool, and ordnance on `HideoutScreen`, click any living squadmate in-raid to view their carried kit strip, switch active weapons (`Primary`, `Sidearm9mm`, `DaggerFs`), and ground hover-locked drones cleanly without `G`-key collisions.

**Not in this phase:** Three-tier gunshot acoustics, body armour, corpse discovery, quiet entry breaches, timed PE8 or thermite sabotage, smoke grenades, or Claymore mines.

**Depends on:** nothing

## Phase 02 — Three-Tier Acoustics, Armour & Corpse Discovery

**Goal:** Split `SimulationPatrol.fs`, `SimulationSoldiers.fs`, and `Simulation.fs` (`< 750` lines) and replace map-wide gunshot alerts with three-tier weapon acoustics, `IsArmoured` regulars vs. unarmoured lookouts, and corpse-discovery / missed-check-in alert windows.

**Works after this phase:** Dispatch unarmoured sentries silently with `.22 LR` inside `75m`, suppressed `9mm` inside `12m`, or F-S daggers inside `2.2m` without starting QRF, watch `.22 LR` glance off armoured regulars, mask shooter origin with suppressed `5.56mm`, and race corpse-LOS and missed-check-in windows before patrols sweep the post.

**Not in this phase:** Quiet fence/door breaching, POI chunk geometry upgrades, two-mode PE8/thermite sabotage, visual smoke grenades, or Claymore mines.

**Depends on:** Phase 01

## Phase 03 — Quiet Entry Breaches & Upgraded POI Routes

**Goal:** Add `BoltCutters` (wire fences) and `PryBar` (locked doors) quiet breaching with obstacle-collider disable and `~12 ms` runtime `BakeNavigationMesh(false)` across upgraded `Farmstead` and `RoadsideRelay` chunks containing flanking bypasses, unarmoured lookout posts, and locked covert stashes.

**Works after this phase:** Order an operator carrying `BoltCutters` or a `PryBar` to breach perimeter wire or locked outbuilding doors quietly, pathfind and see cleanly through the opened gap inside `RaidHost`, eliminate unarmoured lookouts along flanking lanes, and scavenge scarce covert resupply from locked rooms.

**Not in this phase:** Delay-fuzed PE8 ghost timers, silent thermite equipment burns, visual smoke grenades, or Claymore mines.

**Depends on:** Phase 01, Phase 02

## Phase 05 — Visual Smoke & Claymore Ambush Ordnance

**Goal:** Add visual break-contact smoke grenades (masking `SensorSnapshot.Sightlines` in F# and clearing C# pursuit holds) and emplaced command/tripwire Claymores (`60°` directional shrapnel/suppression cones) with VFX and audio cues.

**Works after this phase:** Select smoke or Claymores on an operator's kit bar to throw visual smoke walls that sever patrol, drone, and base-exposure sightlines during withdrawal, emplace tripwire Claymores along QRF pursuit corridors, or fire command Claymores via clacker to open ambushes across the Slice 2C loop built so far (re-checked against PE8 and thermite sabotage once Phase 04 lands).

**Not in this phase:** Slice 3 regional OS map, dedicated depot/checkpoint POIs, Tier 1–3 buried caches, and anti-armour; Slice 4 grey-man towns and DPX9 cuts; Slice 5 guard dogs, cameras, floodlights, night vision, and thermal smoke-blocking.

**Depends on:** Phase 01, Phase 02, Phase 03

## Phase 04 — Delay-Fuzed PE8 & Silent Thermite Sabotage

**Goal:** Replace single-mode instant-QRF relay rigging with two-mode sabotage driven from soldier loadouts: exterior `DelayPe8` ghost timers and interior `SilentThermite` silent burns on breached relay cabinets, generators, and patrol vehicles.

**Works after this phase:** Rig the exterior relay mast with `DelayPe8` and extract at the woodland base before detonation (resolving campaign victory and post-blast alert off-map without an in-raid QRF fight), or breach inside to burn relay racks, generators, and patrol vehicles with `SilentThermite` with zero blast alarm unless spotted.

**Not in this phase:** Changes to visual break-contact smoke grenades or command/tripwire Claymore mines (built earlier in Phase 05).

**Depends on:** Phase 01, Phase 02, Phase 03, Phase 05
