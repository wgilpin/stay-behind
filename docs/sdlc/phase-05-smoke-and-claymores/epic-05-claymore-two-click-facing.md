# Epic 05 — Claymore Two-Click Facing & Aim Cursor

**Phase:** 05 Visual Smoke & Claymore Ambush Ordnance
**Goal:** Replace single-click Claymore emplacement with a two-click position-then-aim flow (`ISS-10`), switching from the grenade placement cursor to a target cursor after the first click so the player explicitly aims the mine's facing on the second click.
**Done criteria covered:** DC-4, DC-7

## Behaviour

Selecting `CLAY TRIP` or `CLAY CMD` enters Claymore position-targeting mode with the grenade/ordnance placement cursor (and out-of-range slash beyond `3m`). Clicking a valid ground point within `3m` locks the mine's emplacement position and transitions to aim-targeting mode, switching the mouse pointer to a target/aim cursor. Moving the mouse previews the aimed facing from the locked position; clicking a second time aims the mine's facing toward that second point and dispatches emplacement with explicit position and facing. Right-click or `Esc` during either step cancels targeting without consuming a mine.

## Acceptance criteria

- **AC-1** — Given a living soldier with `ClaymoreMines >= 1`, when `CLAY TRIP` or `CLAY CMD` is selected, then the cursor uses the grenade/ordnance placement state (in-range vs out-of-range slash at `3m`), and a first left-click within `3m` locks the pending position without dispatching a command and switches the cursor to the target/aim cursor state.
- **AC-2** — Given a locked pending Claymore position, when the player left-clicks a second world point (other than the exact locked point), then emplacement is dispatched with the locked position and a normalised XZ facing vector pointing from the locked position toward the second click, targeting ends, and the cursor resets. Clicking the exact locked point falls back to facing away from the soldier (or `defaultFacing` if on the soldier).
- **AC-3** — Given Claymore targeting is in either the position-select step or the aim-facing step, when the player right-clicks or presses `Esc`, then pending state clears, the cursor resets, and no command is dispatched.
- **AC-4** — Given the F# simulation receives the emplaced position and explicit facing, when `AmbushClaymores.step` processes it, then the `EmplacedClaymore` is created at the locked position with the explicit normalised XZ facing (preserving `3m` range validation, `1.5s` arming, tripwire/clacker triggers, and `60°` cone resolution).

## Tests

- `ClaymoreAmbushTests` — AC-4: explicit facing is preserved on `EmplacedClaymore` and `ClaymoreEmplaced` regardless of soldier-to-mine direction; range and zero-offset fallbacks hold.
- `OrdnanceKitTargetingTests` — AC-1, AC-2, AC-3: two-click state transition (position lock → target cursor → second-click facing dispatch), plus right-click and `Esc` cancel in both steps.

## Files

- `src/StayBehind.Core/Domain.fs`, `InteropSimulationDtos.fs`, `InteropSnapshotMapping.fs`, `AmbushClaymores.fs`: carry explicit facing (or aim point) for Claymore emplacement while keeping existing `UseKitItemAt` smoke/kit behaviour intact.
- `src/StayBehind/Scripts/Input/CommandController.Claymores.cs`, `CommandController.Grenades.cs`, `CommandController.OrdnanceCursor.cs`, `CommandController.RaycastAndSelection.cs`: two-step Claymore targeting state, target/aim cursor icon, and click/cancel handling.
- `src/StayBehind/Scripts/Presentation/ActorPresenter.CovertOrdnance.cs` (optional preview) and `TacticalHud.Formatting.cs` (status prompt).
- `tests/StayBehind.Core.Tests/ClaymoreAmbushTests.fs`, `tests/StayBehind.Core.Tests/OrdnanceKitTargetingTests.fs`.

## Out of scope

- Multi-mine queued placement or changing the `3m` emplacement range or `60°` blast arc.

## Notes

- Keep new public static helpers uniquely named (no overloads), per `AGENTS.md`.
- Respect the 600-line file cap; split or keep helpers in `CommandController.Claymores.cs` and `CommandController.OrdnanceCursor.cs`.
