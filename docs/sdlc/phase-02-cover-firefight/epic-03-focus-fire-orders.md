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
