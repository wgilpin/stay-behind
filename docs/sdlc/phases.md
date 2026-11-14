# Phases — Stay-Behind UK (Slice 1)

Slice 1 builds vertically from an end-to-end F#/Godot movement tracer (Phase 01), into the highest-risk 3D sightline, directional cover, and patrol firefight mechanics (Phase 02), then closes the initial ground survival, wound, and bergen-extraction loop (Phase 03), and layers quadcopter recon, UK weather effects, and farmstead layout/HUD polish (Phase 04). A presentation-only Graphical Improvements track upgrades `src/StayBehind` through UK rural environment visuals (Phase 05), rigged humanoid soldiers and gear (Phase 06), and tactical shaders and atmosphere (Phase 07), followed by combat/action SFX (Phase 08). Next, a Stealth & Tactical AI track deepens core skirmish play with crouch-walking, leopard crawling, and squad-wide `Weapons Hold / Tight / Free` ROE (Phase 11) and goal-driven patrol AI with awareness, shock, cover-seeking, fallback-and-regroup, and full-wipe extraction (Phase 12), before finishing Slice 1 audio with off-screen threat cues (Phase 09) and movement, drone, ambience, and UI SFX (Phase 10).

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

## Phase 05 — UK Rural Environment

**Goal:** Replace greybox CSG geometry on `FarmsteadSlice1` with low-poly UK rural terrain, hedgerows, stone walls, and a cutaway farm outbuilding using Godot 4.7 native workflows (`Terrain3D`, `GridMap`, `StandardMaterial3D` overrides) and CC0 `.glb` kits, without touching `StayBehind.Core` or `Interop.fs`.

**Works after this phase:** Play Slice 1 on sculpted UK terrain with a sunken lane, hedgerows, stone walls, and a single-storey outbuilding whose roof cuts away via `Area3D`, while preserving Jolt cover/LOS collision layers and `NavigationRegion3D` baking.

**Not in this phase:** Blender authoring, `StayBehind.Core` or `Interop.fs` changes, rigged character meshes, weapon attachments, bergen meshes, or fog/weather/drone shaders.

**Depends on:** Phase 01, Phase 02, Phase 04

## Phase 06 — Rigged Soldiers and Gear

**Goal:** Upgrade capsule actor placeholders in `src/StayBehind` to `SkeletonProfileHumanoid`-retargeted CC0 `.glb` soldiers with Mixamo "In Place" `.fbx` `AnimationTree` blending, `BoneAttachment3D` rifles, and droppable `BergenStashActor` meshes, without modifying `StayBehind.Core` or `Interop.fs`.

**Works after this phase:** Watch squadmates and patrol troops animate through idle, cover, fire, downed, and `HpRatio`-scaled movement down to a 25%-HP limp while holding attached rifles and dropping/caching physical bergen meshes.

**Not in this phase:** Blender authoring, `StayBehind.Core` or `Interop.fs` changes, terrain/building swaps, fog-of-war terrain shaders, weather particles, or drone static shaders.

**Depends on:** Phase 01, Phase 02, Phase 03, Phase 05

## Phase 07 — Shaders and Atmosphere

**Goal:** Add a 2D fog-of-war terrain dimming shader, `WorldEnvironment` + `GPUParticles3D` rain/fog/snow visuals, and presentation-only drone-view signal-degradation static inside `src/StayBehind`, keeping `StayBehind.Core` and `Interop.fs` untouched.

**Works after this phase:** See unexplored/unseen terrain darken under the fog-of-war shader, observe rain/fog/snow atmosphere matching Phase 04 `Weather` state, and see visual-only signal static (range/battery/weather-driven) on the drone camera feed.

**Not in this phase:** Blender authoring, `StayBehind.Core` or `Interop.fs` changes, EW jammer gameplay rules, or environment/character mesh replacements.

**Depends on:** Phase 02, Phase 04, Phase 05, Phase 06

## Phase 08 — Combat and Action SFX

**Goal:** Add Godot-side spatialized combat, wound, and mission-event SFX in `src/StayBehind` driven by existing `SimEvent` and actor state, without modifying `StayBehind.Core` or `Interop.fs`.

**Works after this phase:** Hear gunshots, bullet impacts, hit/downed screams, first-aid revivals, bergen caching, and victory/defeat/rout stings in sync with tactical events, pausing cleanly when spacebar pause is active.

**Not in this phase:** `StayBehind.Core` or `Interop.fs` changes, off-screen threat cues, footsteps, drone rotor loops, weather ambience loops, UI/order sounds, or Jolt audio-occlusion raycasts.

**Depends on:** Phase 01, Phase 02, Phase 03, Phase 04

## Phase 11 — Squad Stealth, Leopard Crawl, and ROE

**Goal:** Let the squad crouch-walk unseen behind walls, leopard-crawl across low ground after caching bergens, and control ambush timing with squad-wide `Weapons Hold / Tight / Free` rules of engagement.

**Works after this phase:** Cache bergens, set squad ROE via HUD buttons or hotkeys (`Hold`, `Tight`, `Free`), crouch-walk behind stone walls without standing up, leopard-crawl slowly into ambush range with procedural crawl animations, and trigger a synchronized opening volley.

**Not in this phase:** Patrol campfire/sweep goals, enemy vision cones, recognition or shock delays, patrol cover-seeking, casualty fallback AI, or replacing the `>50%` rout rule.

**Depends on:** Phase 01, Phase 02, Phase 03, Phase 04, Phase 05, Phase 06

## Phase 12 — Patrol Goals, Awareness, and Fallback AI

**Goal:** Upgrade the Russian patrol with campfire and building-sweep goals, directional awareness and contact shock, nearby cover-seeking, casualty fallback-and-regroup tactics, two-hit durability, and a full-wipe extraction requirement.

**Works after this phase:** Scout patrols warming by a fire or sweeping village buildings toward the entry lane, exploit vision cones and staggered gunshot shock in an ambush, fight through two-hit patrol durability as survivors scramble to cover or fall back to deeper farmstead positions to fight again, and eliminate all patrol members to unlock extraction.

**Not in this phase:** Post-fight runner escape consequences on hideouts/districts (Slice 2), off-screen threat audio, or squad/UI footstep and ambience SFX.

**Depends on:** Phase 02, Phase 03, Phase 04, Phase 05, Phase 06, Phase 11

## Phase 09 — Off-Screen Threat Audio Cues

**Goal:** Add lightweight presentation-only directional audio cues for unseen and off-screen threats using Godot `AudioStreamPlayer3D` panning and distance attenuation, without touching `StayBehind.Core` or `Interop.fs`.

**Works after this phase:** Hear directional footsteps, campfire crackle, and distant patrol gunfire indicating off-screen or fogged threat direction and proximity while hidden enemies remain visually masked.

**Not in this phase:** `StayBehind.Core` acoustic-detection rules, `Interop.fs` changes, Jolt audio-occlusion raycasts, visual screen-edge sound chevrons, weather ambience loops, on-screen squad/UI sounds, or voice-acted radio dialogue trees.

**Depends on:** Phase 02, Phase 04, Phase 08, Phase 12

## Phase 10 — Movement, Drone, Ambience, and UI SFX

**Goal:** Add on-screen squad movement cues, visible drone rotor hum, weather ambience loops, and HUD/order-confirmation SFX in `src/StayBehind`, without touching `StayBehind.Core` or `Interop.fs`.

**Works after this phase:** Hear pace- and stance-matched squad movement (walk, sprint, crouch, crawl, 25%-HP limp), visible quadcopter hum, Clear/Rain/Fog/Snow ambient loops, and crisp audio feedback when selecting soldiers, issuing orders, or toggling pause, stance, and ROE.

**Not in this phase:** `StayBehind.Core` or `Interop.fs` changes, off-screen threat cues, combat/wound SFX, Jolt audio-occlusion raycasts, or adaptive music.

**Depends on:** Phase 01, Phase 03, Phase 04, Phase 08, Phase 11
