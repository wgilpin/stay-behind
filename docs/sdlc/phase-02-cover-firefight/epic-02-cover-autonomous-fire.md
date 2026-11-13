# Epic 02 — Directional Cover Snapping and Autonomous Squad Fire

**Phase:** 02 Sightlines, Cover, and Firefight
**Goal:** Add `AdjacentCover` sampling, stationary cover snapping, deterministic cover-aware hit rolls, `100 -> 0` HP downing, and autonomous squad fire on spotted patrol enemies.
**Done criteria covered:** DC-3, DC-4, DC-5

## Behaviour

After this epic, any living squad soldier standing in `Hold` near a hedgerow or stone wall automatically snaps to adjacent cover and opens fire on cooldown at the nearest spotted living patrol member, detaching from cover and holding fire while executing `MoveTo`. Shots resolve deterministically in `Combat.fs` using a seeded RNG, reducing hit probability when fire crosses the target's directional cover normal while rewarding flanking shots, clamping casualties to `0` HP, and rendering cover indicators, shot tracers, and downed (`0` HP) actors in `FarmsteadSlice1`.

## Acceptance criteria

- **AC-1** — Given a living soldier in `Hold` with an `AdjacentCover` slot in `SensorSnapshotDto`, when `Interop.Step` runs, then the soldier snaps to that `CoverSlot` (exposing its cover grade and outward cover normal in the snapshot), and when issued `MoveSoldier` to a new destination, immediately detaches to uncovered state while moving.
- **AC-2** — Given a living soldier in `Hold` with weapon cooldown `0` and two spotted living patrol members within weapon range, when `Interop.Step` runs with `dt > 0`, then the soldier fires autonomously at the nearest spotted living patrol member, resets its weapon cooldown, and emits `ShotFired` (plus `ActorDamaged` / `ActorDowned` on hit), whereas a soldier in `MoveTo` does not fire.
- **AC-3** — Given identical deterministic RNG seeds and range, when resolving a multi-shot burst against a target protected by directional cover facing the shooter versus a target flanked from behind its cover normal or standing in the open, then the directional-cover target takes strictly fewer hits than the flanked or exposed target.
- **AC-4** — Given damage that meets or exceeds an actor's remaining `Hp`, when `Interop.Step` resolves the hit, then `Hp` clamps to `0`, `ActorDowned` is emitted once, and on subsequent steps the `0` HP actor cannot move, snap to cover, spot enemies, fire, or be selected for autonomous fire.
- **AC-5** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when squad soldiers halt beside `StoneWallSouth` or `HedgerowNorth` within sight and weapon range of a patrol member, then stationary soldiers display cover posture, fire visible shot tracers on cooldown, reduce enemy HP from `100` to `0`, and leave `0` HP enemies in a downed visual state.

## Tests

- `CoverCombatTests.Holding_soldier_snaps_to_adjacent_cover_and_fires_on_nearest_spotted_target_while_MoveTo_detaches` — verifies stationary cover snap, nearest-threat autonomous fire, cooldown gating, and `MoveTo` cover detachment (`AC-1`, `AC-2`).
- `CoverCombatTests.Directional_cover_reduces_hit_rate_versus_flanked_or_exposed_fire` — verifies deterministic RNG seeding and cover normal dot-product directional protection vs flanking (`AC-3`).
- `CoverCombatTests.Lethal_damage_clamps_hp_to_zero_and_disables_movement_spotting_and_firing` — verifies `0` HP clamping, single `ActorDowned` emission, and downed actor inactivity (`AC-4`).
- `Manual: DC-5 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies hedgerow/wall cover indicators, tracer visuals, HP reduction, and downed enemy rendering (`AC-5`).

## Files

- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Primitives.fs`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scenes/Actors/PatrolActor.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/CoverCombatTests.fs`

## Out of scope

Manual right-click `AttackTarget` focus orders (`Epic 03`), patrol waypoint/return-fire/rout AI (`Epic 04`), HP-scaled movement speed (`Hp / 100.0` belongs to Phase 03 — living `Hp > 0` actors move at `BaseMoveSpeed` in Phase 02), and first-aid revival (Phase 03).

## Notes

- Keep F# compile order in `StayBehind.Core.fsproj` strictly top-down: `Primitives.fs` -> `Domain.fs` -> `Combat.fs` -> `Ai.fs` -> `Simulation.fs` -> `Interop.fs`.
- Thread an immutable struct RNG (`DeterministicRng` using xorshift32 or PCG seeded from `ScenarioConfig`) inside `SimulationState` so combat rolls never touch `System.Random`.
- Directional cover check in `Combat.fs`: a target's `CoverSlot` protects against a shooter at `shooterPos` when `Vec3.dot coverNormal (Vec3.normalize (Vec3.sub shooterPos targetPos)) > 0.35f` (the cover wall sits between target and shooter) or when Jolt's `Sightline.TargetCover` reports intervening `Cover` geometry near the target; shots from behind/flanking the wall normal bypass that cover bonus.
- `SpatialSensorService.cs` can sample `AdjacentCover` by casting short cardinal/diagonal rays (within ~`1.4m` snap radius at `Y = 0.6f`) against `Cover | Obstacles` (`16u | 4u`) to pick the nearest cover surface normal.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Added immutable xorshift32 `DeterministicRng`, `Vec3.flattenXZ`, `CoverSlot`, `WeaponCooldown`, `AdjacentCover`, combat configuration fields, and `ShotFired` / `ActorDamaged` / `ActorDowned` events + DTOs in `Primitives.fs`, `Domain.fs`, `Simulation.fs`, and `Interop.fs`.
- Implemented stationary `Hold` cover snapping, `MoveTo` cover detachment, weapon cooldown gating, and nearest-spotted-target autonomous squad fire (`Ai.fs`, `Simulation.fs`).
- Implemented directional cover evaluation (`Vec3.dot coverNormal toShooter > 0.35f` and `Sightline.TargetCover`) and deterministic hit resolution (`Combat.fs`).
- Implemented `0` HP damage clamping, single `ActorDowned` emission, and full `0` HP inactivity (no movement, cover snapping, spotting, firing, or target selection).
- Extended `SpatialSensorService.cs` with 8-direction `AdjacentCover` Jolt raycasting (`Cover | Obstacles`), `ActorPresenter.cs` + `SoldierActor.tscn` + `PatrolActor.tscn` + `FogOfWarRenderer.cs` with crouched cover posture, directional `CoverIndicator`, shot tracers, HP labels, and downed `0` HP visuals, and `SimulationHost.cs` with `CreateCombatScenario(DefaultCombatConfig())`.

### Tests added

- `tests/StayBehind.Core.Tests/CoverCombatTests.fs`: `Holding_soldier_snaps_to_adjacent_cover_and_fires_on_nearest_spotted_target_while_MoveTo_detaches`
- `tests/StayBehind.Core.Tests/CoverCombatTests.fs`: `Directional_cover_reduces_hit_rate_versus_flanked_or_exposed_fire`
- `tests/StayBehind.Core.Tests/CoverCombatTests.fs`: `Lethal_damage_clamps_hp_to_zero_and_disables_movement_spotting_and_firing`

### Suite result

- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`: `Passed!  - Failed:     0, Passed:    21, Skipped:     0, Total:    21, Duration: 24 ms - StayBehind.Core.Tests.dll (net10.0)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/1dc2bb51-00e6-40cc-9e82-d60361cf6ca1/scratch/verify_dc5.gd`: `DC-5 HEADLESS VERIFICATION PASSED`

### Deviations from the plan

- Also updated `FogOfWarRenderer.cs` and `SimulationHost.cs` (beyond the files listed in `## Files`) so spotted `0` HP patrol actors keep their selection collider disabled without disappearing from fog of war, and `SimulationHost.cs` initializes via `Interop.CreateCombatScenario(Interop.DefaultCombatConfig())`.
- Added `CoverIndicator` to `PatrolActor.tscn` alongside `SoldierActor.tscn` and tagged spawned tracer nodes with `shooter_id`/`target_id` metadata in `ActorPresenter.cs` for visual consistency and headless verification.

### Follow-ups

- None (focus-fire `AttackTarget` orders remain in Epic 03 and patrol AI/rout remains in Epic 04).

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `CoverCombatTests.Holding_soldier_snaps_to_adjacent_cover_and_fires_on_nearest_spotted_target_while_MoveTo_detaches` |
| AC-2 | yes | `CoverCombatTests.Holding_soldier_snaps_to_adjacent_cover_and_fires_on_nearest_spotted_target_while_MoveTo_detaches` |
| AC-3 | yes | `CoverCombatTests.Directional_cover_reduces_hit_rate_versus_flanked_or_exposed_fire` |
| AC-4 | yes | `CoverCombatTests.Lethal_damage_clamps_hp_to_zero_and_disables_movement_spotting_and_firing` |
| AC-5 | yes | `Manual: DC-5 walkthrough (test-plan.md)` (`verify_dc5.gd` passed) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
