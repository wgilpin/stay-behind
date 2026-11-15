# Epic 03 — Manual `AttackTarget` Focus Fire Orders

**Phase:** 02 Sightlines, Cover, and Firefight
**Goal:** Enable players to right-click spotted living patrol enemies (live or while paused) so the selected soldier navigates into range/sightline and focuses fire on that target until downed.
**Done criteria covered:** DC-6, DC-7

## Behaviour

After this epic, right-clicking a spotted living patrol actor in `FarmsteadSlice1` while a living squad soldier is selected issues an `AttackTarget` command—both during live play and while `Spacebar` paused. If the target is already within weapon range and sightline, the soldier stops (snapping to adjacent cover if present) and prioritizes firing on that enemy over closer threats; if out of range or occluded, the soldier navigates along `NavigationRegion3D` until acquiring sightline and range, then stops and fires until the target drops at `0` HP and the soldier returns to `Hold`.

## Acceptance criteria

- **AC-1** — Given a living soldier with spotted living enemy `A` at `8m` and spotted living enemy `B` at `15m` (both within weapon range and `HasLineOfSight = true`), when `AttackTarget(soldier, B)` is issued and `Interop.Step` runs, then the soldier holds position, snaps to `AdjacentCover` if available, and fires on `B` instead of closer enemy `A`.
- **AC-2** — Given a living soldier ordered `AttackTarget(soldier, B)` while `B` is beyond weapon range or has `HasLineOfSight = false`, when `Interop.Step` runs with `NavSteer` toward `B`, then the soldier detaches from cover and advances at `BaseMoveSpeed` along `NavSteer` without firing until `B` is within weapon range and `HasLineOfSight = true`, then stops and fires on `B`.
- **AC-3** — Given a soldier executing `AttackTarget(soldier, B)`, when `B` reaches `0` HP (or when `AttackTarget` is issued to a `0` HP soldier or against an unknown/`0` HP target), then the soldier transitions back to `Hold` (or ignores the invalid command) without firing on a downed actor.
- **AC-4** — Given queued commands while paused, when `AttackTarget` is queued via `Interop.PreviewCommands` and then dispatched on the next positive-`dt` `Interop.Step`, then the preview snapshot immediately exposes `OrderKind.AttackTarget` and `AttackTargetId`, and unpausing executes the focus order cleanly.
- **AC-5** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when the player selects a living soldier and right-clicks a spotted living patrol collider on Layer 4 (both unpaused and while `Spacebar` paused), then a focus reticle highlights the targeted enemy and the soldier moves into sightline/range if needed and focuses fire on that enemy until downed at `0` HP.

## Tests

- `FocusFireOrderTests.AttackTarget_prioritizes_focused_enemy_over_closer_spotted_threat` — verifies target focus overrides default nearest-threat selection while preserving stationary cover snap (`AC-1`).
- `FocusFireOrderTests.AttackTarget_advances_along_NavSteer_until_in_range_and_LOS_then_stops_to_fire` — verifies pursuit along `NavSteer` when occluded or out of range and transition to stationary fire once in range + LOS (`AC-2`).
- `FocusFireOrderTests.AttackTarget_returns_to_Hold_when_target_reaches_zero_hp_and_ignores_downed_actors` — verifies clean return to `Hold` when target drops to `0` HP and rejection of `0` HP shooter/target commands (`AC-3`).
- `FocusFireOrderTests.Queued_AttackTarget_while_paused_previews_and_dispatches_on_unpause` — verifies `PreviewCommands` and paused command batching for `AttackTarget` (`AC-4`).
- `Manual: DC-7 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies right-clicking spotted patrol actors live and paused, focus reticle presentation, navigation into LOS/range, and target elimination (`AC-5`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/FocusFireOrderTests.fs`

## Out of scope

Russian patrol waypoint movement, enemy return fire, and >50% patrol rout (`Epic 04`), first-aid `ReviveAlly` clicking on downed teammates (Phase 03), and multi-select box drag.

## Notes

- Independent of `Epic 04` once `Epic 02` is complete: `AttackTarget` works directly against the patrol actors seeded in `Epic 01` and damaged via `Combat.fs` in `Epic 02`.
- In `SpatialSensorService.cs`, sample `NavSteer` for soldiers in `OrderKind.AttackTarget` toward the target's current position whenever the soldier still needs to close into weapon range or sightline.
- In `CommandController.cs`, right-click raycasting should include `PatrolCollisionLayer` (`8u`): only issue `AttackTarget` if the hit patrol actor is currently visible (`IsSpotted` and `Hp > 0`) and the selected squad soldier has `Hp > 0` (also clear selection if the selected soldier reaches `0` HP).
- Keep `PlayerCommandDto` construction ergonomic for Phase 01 tests (for example, static factory helpers `PlayerCommandDto.Move(...)` / `PlayerCommandDto.Attack(...)` or optional `TargetId` field updates across existing test literals).

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `Domain.fs`, `Ai.fs`, `Simulation.fs`, and `Interop.fs` with `OrderAttackTarget`, `PlayerCommandKind.AttackTarget`, `PlayerCommandDto.TargetId` (plus `PlayerCommandDto.Move` / `PlayerCommandDto.Attack` helpers), and `SoldierSnapshotDto.AttackTargetId`.
- Implemented focused target prioritization (`Ai.tryGetEngageableTarget`) with stationary cover snap when in range + LOS, `NavSteer` pursuit with cover detachment and fire hold while closing into range/LOS, automatic return to `Hold` when the focused target reaches `0` HP (including same-tick kills), and invalid-command ignoring for `0` HP soldiers or unknown/`0` HP targets.
- Updated `SpatialSensorService.cs` to sample `NavigationServer3D` `NavSteer` vectors toward the targeted living patrol member for `OrderKind.AttackTarget`.
- Updated `CommandController.cs` to include `PatrolCollisionLayer` (`8u`) on right-click raycasts, validate living selected soldiers and spotted living patrol targets, enqueue `AttackTarget` orders, and clear selection if the selected soldier reaches `0` HP.
- Added `FocusReticle` to `PatrolActor.tscn`, updated `ActorPresenter.cs` to display focus reticles on targeted spotted living patrol actors, and updated `SimulationHost.cs` to project queued commands via `Interop.PreviewCommands` immediately on `EnqueueCommand` so focus reticles appear while paused.

### Tests added

- `tests/StayBehind.Core.Tests/FocusFireOrderTests.fs`: `AttackTarget_prioritizes_focused_enemy_over_closer_spotted_threat`
- `tests/StayBehind.Core.Tests/FocusFireOrderTests.fs`: `AttackTarget_advances_along_NavSteer_until_in_range_and_LOS_then_stops_to_fire`
- `tests/StayBehind.Core.Tests/FocusFireOrderTests.fs`: `AttackTarget_returns_to_Hold_when_target_reaches_zero_hp_and_ignores_downed_actors`
- `tests/StayBehind.Core.Tests/FocusFireOrderTests.fs`: `Queued_AttackTarget_while_paused_previews_and_dispatches_on_unpause`

### Suite result

- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`: `Passed!  - Failed:     0, Passed:    25, Skipped:     0, Total:    25, Duration: 26 ms - StayBehind.Core.Tests.dll (net10.0)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/1dc2bb51-00e6-40cc-9e82-d60361cf6ca1/scratch/verify_dc7.gd`: `PASS: DC-7 / AC-5 headless Godot verification succeeded!`

### Deviations from the plan

- Also updated `PatrolActor.tscn` and `SimulationHost.cs` (beyond the files listed in `## Files`) to host the `FocusReticle` mesh and present `PreviewCommands` snapshots immediately on `EnqueueCommand` while `Spacebar` paused.
- Updated `PlayerCommandDto` record literals in existing Phase 01/02 test files (`InteropSeamTests.fs`, `MovementTracerTests.fs`, `SquadOrderTests.fs`, `PauseQueueTests.fs`, `CoverCombatTests.fs`) to include `TargetId = ""` alongside the new `PlayerCommandDto.Move` / `PlayerCommandDto.Attack` static factory helpers.

### Follow-ups

- None (patrol waypoint movement, enemy return fire, and >50% patrol rout remain in Epic 04).

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `FocusFireOrderTests.AttackTarget_prioritizes_focused_enemy_over_closer_spotted_threat` |
| AC-2 | yes | `FocusFireOrderTests.AttackTarget_advances_along_NavSteer_until_in_range_and_LOS_then_stops_to_fire` |
| AC-3 | yes | `FocusFireOrderTests.AttackTarget_returns_to_Hold_when_target_reaches_zero_hp_and_ignores_downed_actors` |
| AC-4 | yes | `FocusFireOrderTests.Queued_AttackTarget_while_paused_previews_and_dispatches_on_unpause` |
| AC-5 | yes | `Manual: DC-7 walkthrough (test-plan.md)` (`verify_dc7.gd` passed) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
