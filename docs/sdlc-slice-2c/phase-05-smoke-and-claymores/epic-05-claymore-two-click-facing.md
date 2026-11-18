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

## Build note (2026-11-17)

Built test-first; suite green: `dotnet test StayBehind.sln --no-build` → Passed 288, Failed 0 (baseline 284, +4 tests).

- **Core:** new `ClaymoreAim.fs` (compiled after `Loadout.fs`) encodes the aim facing as a kit-key suffix (`claymore:tripwire@fx,fz`). New domain command `UseKitItemAimed(actor, key, target, facing)`; `InteropSnapshotMapping.toCommandList` routes via `ClaymoreAim.toKitCommand` (file shrank 614 → 611). `AmbushClaymores.emplaceOne` takes `aimFacing: Vec3 option`; zero or absent facing keeps the old away-from-soldier facing. `PlayerCommandKind` stays at 16.
- **Controller:** new `CommandController.ClaymoreAim.cs` with the pure resolvers `ResolveClaymoreClick`, `ResolveClaymoreAimFacing` and `ResolveClaymoreStepCursorState`, a `GrenadeCursorState.Aim` cursor, and the lock state. `CommandController.Grenades.cs` routes Claymore clicks to it and clears the lock on every targeting-mode change, cancel, kind switch and selection change.
- **Tests added (4):** two in `ClaymoreAmbushTests` (explicit facing, range/fallback/malformed key), two in `OrdnanceKitTargetingTests` (two-click transitions, cursor, cancel).
- **Deviations:** no new DTO field. `PlayerCommandDto` is a struct record built literally in many tests, so the facing rides the kit-key string. Cancel is covered by the step-independent `ShouldCancelOrdnanceTargetingOnInput` resolver (a Godot Node can't be instantiated in tests). The optional HUD prompt and preview were not done. The new `.cs` file needs a `.uid` from a Godot import pass.

### Tooling / Invariant candidates
- `PlayerCommandDto` is constructed literally in many tests; adding a field breaks them. Extra payload rides `TargetId` (see `ClaymoreAim`).
- A new `PlayerCommand` DU case needs an arm in `SimulationCommands.fs` (grouped with `UseKitItemAt _`) and in `AmbushClaymores.step`.
- The aimed key `claymore:*@x,z` is only recognised by `ClaymoreAim.toKitCommand`; `Loadout.isPositionedKitKey` rejects the suffixed form.
- Click-flow logic belongs in pure static `Resolve*` methods on `CommandController`, so reflection tests can cover it.

## Review

Verdict: pass with follow-ups (reviewed 2026-11-17)

| AC | Met | Test |
|---|---|---|
| AC-1 | yes | OrdnanceKitTargetingTests two-click test (ResolveClaymoreClick, ResolveClaymoreStepCursorState) |
| AC-2 | yes | same two-click test; Claymore_cancel_input_applies_in_both_steps_and_aimed_command_never_for_frag_or_smoke |
| AC-3 | yes | Claymore_cancel_input_applies_in_both_steps_and_aimed_command_never_for_frag_or_smoke |
| AC-4 | yes | ClaymoreAmbushTests explicit-facing test; range, fallback and malformed-key test |

Suite (run by the reviewer): build 0 warnings, 0 errors. Passed 288, Failed 0, Skipped 0.

Drift (doc out of date): the epic Files list names files that did not change and omits ClaymoreAim.fs and CommandController.ClaymoreAim.cs. AC-4 and Behaviour say facing is a DTO field, but it rides a kit-key suffix. architecture.md and CONTEXT.md do not mention the suffix convention. The aim preview was not built.

Follow-ups:
1. ClaymoreAim.fs decode accepts Infinity. Normalising it gives a NaN facing. Reject non-finite values with Single.IsFinite.
2. toKitCommand turns `smoke@1,0` into UseKitItemAimed, and the throw is silently dropped. Gate on the Claymore keys only.
3. ResolveClaymoreClick re-checks range on click 2. If the soldier moves beyond 3m after click 1, the click is ignored with no feedback. Cancel targeting or keep the click 1 check.
4. Soldier death may not clear the locked position. Not traced.
5. Click wiring and the lock clearing in SetGrenadeTargetingMode have no direct test. The new .cs file needs a .uid from a Godot import pass.
