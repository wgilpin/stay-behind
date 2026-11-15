# Phase 02 — Sightlines, Cover, and Firefight

**Goal:** Deliver playable real-time-with-pause firefights with Jolt 3D sightlines, autonomous directional cover/return fire, and the Russian patrol rout rule.

## Scope

Extends the pure F# core (`Primitives.fs`, `Domain.fs`, new `Combat.fs` and `Ai.fs`, `Simulation.fs`, `Interop.fs`) with deterministic RNG, pairwise sightlines, squad fog-of-war spotting, stationary directional cover snapping, cover-aware hit resolution, `100 -> 0` HP downing, `AttackTarget` focus-fire orders, Russian patrol waypoint/combat AI, and the >50% casualty rout rule. Extends the Godot 4.7.2 C# shell (`project.godot`, `FarmsteadSlice1.tscn`, new `PatrolActor.tscn`, `SpatialSensorService.cs`, new `FogOfWarRenderer.cs`, `ActorPresenter.cs`, `CommandController.cs`, `TacticalHud.tscn`, `TacticalHud.cs`) with Jolt 3D sightline and cover sampling, enemy fog-of-war visibility, cover/shot/downed visuals, enemy right-click targeting, and firefight status banners.

## Done criteria

1. **DC-1** — Stepping the headless simulation with sampled sightlines marks a patrol member as spotted by the squad if and only if at least one living (`Hp > 0`) squad soldier has unobstructed line of sight within maximum sight range. *(Epic 01)*
2. **DC-2** — Launching `godot --path src/StayBehind` spawns a Russian patrol on `FarmsteadSlice1`, hides unspotted patrol actors behind full-height sightline blockers (such as the farm shed), and reveals them as soon as a living squad soldier moves onto an unobstructed Jolt 3D sightline. *(Epic 01)*
3. **DC-3** — Stepping the headless simulation snaps any stationary (`Hold`) living soldier to an adjacent cover slot and fires on cooldown at the nearest spotted living patrol member, while issuing `MoveTo` detaches the soldier from cover and suspends firing until stationary again. *(Epic 02)*
4. **DC-4** — Resolving weapon fire in the headless simulation deterministically reduces hit probability when incoming fire crosses the target's directional cover arc compared to flanked or exposed shots, clamps HP in `0..100`, and prevents `0` HP actors from moving, spotting, or firing. *(Epic 02)*
5. **DC-5** — Positioning squad soldiers beside a hedgerow or stone wall within sight of a patrol member in `godot --path src/StayBehind` visibly shows cover posture, exchanges shot tracers and HP loss (`100 -> 0`), and renders `0` HP casualties as downed. *(Epic 02)*
6. **DC-6** — Stepping the headless simulation with an `AttackTarget` order advances a living soldier along `NavSteer` until within weapon range and sightline of that target, prioritizes firing on the focused target over closer threats, and returns the soldier to `Hold` when the target hits `0` HP (ignoring orders issued to `0` HP soldiers or against `0` HP targets). *(Epic 03)*
7. **DC-7** — Right-clicking a spotted living patrol actor in `godot --path src/StayBehind` (while running or while `Spacebar` paused) highlights the focused target, navigates the selected soldier into weapon range and sightline if needed, and focuses fire on that enemy until downed at `0` HP. *(Epic 03)*
8. **DC-8** — Stepping the headless simulation moves unrouted patrol members along patrol waypoints until they spot a squad soldier, engages spotted squad soldiers with deterministic cover-aware fire (setting `Outcome` to `Defeat` if all four squadmates hit `0` HP), and transitions every surviving patrol member to `Routing` toward the map exit with zero further shots once downed patrol casualties strictly exceed 50% of initial patrol strength. *(Epic 04)*
9. **DC-9** — Playing a full firefight in `godot --path src/StayBehind` shows the Russian patrol patrolling and returning fire, freezes all squad and patrol combat and movement while `Spacebar` `PAUSED` is active, and drives surviving patrol members toward the map edge under a `PATROL ROUTED` HUD banner once >50% of the patrol is downed (or displays `SQUAD WIPED` if all four squadmates reach `0` HP). *(Epic 04)*

## Not in this phase

Readiness buffs/sprint stamina, HP-scaled movement speed (`Hp > 0` actors still move at full `BaseMoveSpeed`; `0` HP is immobile), first-aid revival, physical bergen caching/extraction, drones, or weather.

## Epics

1. `epic-01-sightline-fog.md` — Seed the Russian patrol, sample Jolt 3D pairwise sightlines, and hide/reveal enemies via squad fog of war (`DC-1`, `DC-2`).
2. `epic-02-cover-autonomous-fire.md` — Add directional cover snapping, deterministic cover-aware hit rolls, `100 -> 0` HP downing, and autonomous stationary squad fire (`DC-3`, `DC-4`, `DC-5`).
3. `epic-03-focus-fire-orders.md` — Add right-click `AttackTarget` focus-fire orders (live and paused) that close into range/sightline and prioritize the chosen enemy (`DC-6`, `DC-7`).
4. `epic-04-patrol-ai-rout.md` — Add Russian patrol waypoint/engagement AI, cover-aware return fire, `Defeat` on squad wipe, and the >50% casualty `Routing` retreat (`DC-8`, `DC-9`).

Independence: `epic-03-focus-fire-orders.md` and `epic-04-patrol-ai-rout.md` are independent once `epic-02-cover-autonomous-fire.md` is built and can run in either order.

## Risks

- **Cover vs full-blocker raycast classification in Jolt 3D:** `SpatialSensorService.cs` must separate full sightline blockers (`Terrain` layer `1` and tall `Obstacles` layer `4` like `FarmShed`) from waist/chest-high directional cover (`Cover` layer `16` on stone walls and hedgerows) so partial cover grants directional hit protection without falsely blocking eye-level line of sight.
- **Deterministic combat across physics ticks:** Weapon hit rolls must thread an explicit deterministic RNG state inside `SimulationState` rather than `System.Random`, and fire cooldowns must advance purely via `DeltaSeconds` so `StayBehind.Core.Tests` remains 100% deterministic.
