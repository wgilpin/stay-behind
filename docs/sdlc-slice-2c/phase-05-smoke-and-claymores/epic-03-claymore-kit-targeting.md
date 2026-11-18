# Epic 03 — Claymore Kit Buttons & Targeting

**Phase:** 05 Visual Smoke & Claymore Ambush Ordnance
**Goal:** Let the player emplace tripwire or command Claymores and fire the clacker from the selected soldier's kit bar.
**Done criteria covered:** DC-7

## Behaviour

A selected soldier carrying Claymores shows `CLAY TRIP` and `CLAY CMD` on the kit bar. Either button starts a `3m` world-targeting mode, using the out-of-range slash cursor from `ISS-5`. A left-click in range sends `UseKitItemAt` with the matching key. Once that soldier owns an armed command mine, a `CLACKER` button appears and fires their command mines at once. Right-click or `Esc` cancels targeting. The `G` key keeps its `ISS-2` priorities.

## Acceptance criteria

- **AC-1** — Given a selected soldier with `ClaymoreMines = 1` and no emplaced mines, when the kit bar refreshes, then `CLAY TRIP` and `CLAY CMD` are visible with `mouse_filter = 0` and `CLACKER` is hidden. With `ClaymoreMines = 0` the Claymore buttons are hidden.
- **AC-2** — Given the snapshot shows an armed `Command` mine owned by the selected soldier, when the kit bar refreshes, then `CLACKER` is visible, and pressing it produces `PlayerCommandDto.UseKitItem(actorId, "claymore:detonate")` with no targeting mode. An unarmed command mine, or a mine owned by another soldier, keeps `CLACKER` hidden.
- **AC-3** — Given `CLAY TRIP` (or `CLAY CMD`) was pressed, when the player clicks `2.5m` from the soldier, then `UseKitItemAt(actorId, "claymore:tripwire" | "claymore:command", point)` is produced and targeting ends. A click `3.5m` away produces nothing and shows the out-of-range cursor state.
- **AC-4** — Given any ordnance targeting mode is active, when the player right-clicks or presses `Esc`, then targeting ends with no command. `ResolveGKeyAction` returns the same results as before this epic for every existing drone, Bergen, and frag case.

## Tests

- `OrdnanceKitTargetingTests.Kit_bar_shows_claymore_and_clacker_buttons_and_dispatches_commands` — AC-1, AC-2.
- `OrdnanceKitTargetingTests.Claymore_targeting_respects_3m_range_cancel_and_G_key_unchanged` — AC-3, AC-4.
- Existing `TacticalKitBarTests` and `PresenterInputSplitTests` stay green.

## Files

- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`: `KitClaymoreTripButton`, `KitClaymoreCommandButton`, `KitClackerButton` under `KitOrdnanceRow` (`mouse_filter = 0`).
- `src/StayBehind/Scripts/Presentation/TacticalHud.KitBar.cs` (360): button visibility and wiring. If it would pass 400 lines, move ordnance button logic to `TacticalHud.KitBarOrdnance.cs`.
- `src/StayBehind/Scripts/Input/CommandController.KitActions.cs`, `CommandController.Grenades.cs` (374): Claymore targeting kinds with a `3m` range, plus static `Resolve*` helpers for reflection tests.
- `tests/StayBehind.Core.Tests/OrdnanceKitTargetingTests.fs` (new).

## Out of scope

- Mine meshes, tripwire lines, and blast visuals and audio (epic 04).

## Notes

- Builds on epic 01's targeting kind. Do not add a separate targeting state machine.
- Keep new public static helpers uniquely named (no overloads), per the reflection rule in `AGENTS.md`.
- `KitActions.cs` and `Grenades.cs` are read by path in tests. Add a new partial rather than renaming either.

## Build note — 2026-11-17

**Result:** green

### Tasks done

1. Pre-split (epic 01/02 follow-ups): moved stance and sprint handlers out of `CommandController.cs` (690 → 571) into `CommandController.Stance.cs`; moved cursor-state, cursor-texture and cursor-reset code out of `CommandController.Grenades.cs` (498 → 348) into `CommandController.OrdnanceCursor.cs`. No test or `.tscn` path changed.
2. `OrdnanceTargetKind` gained `ClaymoreTripwire = 2` and `ClaymoreCommand = 3` on the existing targeting state machine. Range is `AmbushClaymores.EmplaceRangeMeters` (3m). Left-click sends `UseKitItemAt` with `claymore:tripwire|command`.
3. New `CommandController.Claymores.cs`: key and count resolvers, `HasArmedCommandClaymore`, `TryResolveClaymoreClackerCommand`, and the `HandleUseKitClaymoreTripwire/Command/Clacker` handlers. Right-click now cancels Claymore targeting.
4. New `TacticalHud.KitBarOrdnance.cs` and three buttons in `TacticalHud.tscn` (`KitClaymoreTripButton`, `KitClaymoreCommandButton`, `KitClackerButton`, `mouse_filter = 0`, hidden by default). `TacticalHud.KitBar.cs` and `TacticalHud.Panels.cs` have small wiring edits. The frag pressed state now ignores Claymore targeting.

### Tests added

`tests/StayBehind.Core.Tests/OrdnanceKitTargetingTests.fs` (2, new, registered in the fsproj):
- `Kit_bar_shows_claymore_and_clacker_buttons_and_dispatches_commands`
- `Claymore_targeting_respects_3m_range_cancel_and_G_key_unchanged`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln` then `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`:
`Passed!  - Failed:     0, Passed:   281, Skipped:     0, Total:   281, Duration: 367 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Claymore logic is in new partials (`CommandController.Claymores.cs`, `TacticalHud.KitBarOrdnance.cs`) rather than `KitActions.cs`; `KitActions.cs` is untouched, so `ResolveGKeyAction` is byte-for-byte unchanged.
- Static HUD helpers are `ShouldShowKitClaymoreButtons` / `ShouldShowKitClackerButton`. `IsKitClackerButtonVisible` is already an instance property name, and C# forbids a same-named static.
- `TacticalHud` caches the latest snapshot in `_kitBarSnapshot` (set in `UpdateSelectedSoldierCard`) so the clacker check can read `EmplacedClaymores`.
- The tests passed on their first run: the code was written before them, so there was no watched red run.
- Cancel paths (right-click, Esc via `ClearSelection`) are proved by source scan, as for smoke. No headless Godot scene check was run for the new buttons.

### Follow-ups

- Still over the 600-line cap: `RaycastAndSelection.cs` is 586 (near), `SimulationCommands.fs` 619, `InteropSimulationDtos.fs` 633, `InteropSnapshotMapping.fs` 614. `TacticalHud.cs` is 594.
- Epic 04 owns mine visuals and audio.

### Tooling / Invariant candidates

- A `TacticalHud` static helper cannot share a name with an instance property (`CS0102`); prefix static predicates with `ShouldShow…`.
- New test files must be added to `StayBehind.Core.Tests.fsproj` by hand; an unregistered file is silently skipped.

## Review

Verdict: fail (reviewed 2026-11-17)

AC-1 met (Kit_bar_shows_claymore_and_clacker_buttons_and_dispatches_commands). AC-2 met (same test). AC-3 met (Claymore_targeting_respects_3m_range_cancel_and_G_key_unchanged). AC-4 NOT met: right-click and Esc cancel are proved only by source-text scans, not by a behavioural test.

Other findings: stray untracked file CommandController.OrdnanceCursor.cs-z (duplicate, delete). architecture.md L76 and the epic Files list name CommandController.KitActions.cs but code is in CommandController.Claymores.cs, CommandController.Grenades.cs and CommandController.OrdnanceCursor.cs (doc out of date). New partials lack .uid files (Godot makes them on import).


## Repair build note

Repair for review FAIL on AC-4 (cancel proved only by source scans).

- Extracted the cancel decision into `CommandController.ShouldCancelOrdnanceTargetingOnInput(bool isTargetingMode, OrdnanceTargetKind kind, bool isEscape)` (in `CommandController.Claymores.cs`). The right-click path (`HandleRightClickAt`) and the Esc path (`_UnhandledInput`) both call it before ending targeting.
- Added behavioural reflection test `Right_click_and_Esc_cancel_smoke_and_claymore_targeting_only_when_targeting` (written RED first; method missing). It proves right-click and Esc cancel Smoke, ClaymoreTripwire and ClaymoreCommand targeting, that a non-targeting state is unaffected, and that Frag right-click is unchanged (Esc still cancels).
- Updated the two older source-text scans (`OrdnanceKitTargetingTests`, `SmokeSightlineTests`) to the new wiring call.
- Deleted stray `CommandController.OrdnanceCursor.cs-z`.
- Suite: `dotnet test tests/StayBehind.Core.Tests --no-build` → Passed 282, Failed 0.

## Review (after repair)

Verdict: pass with follow-ups (reviewed 2026-11-17). AC-4 now met by Right_click_and_Esc_cancel_smoke_and_claymore_targeting_only_when_targeting, which calls CommandController.ShouldCancelOrdnanceTargetingOnInput by reflection. The right-click and Esc paths both call it. Suite: Passed 282, Failed 0, Skipped 0. The stray .cs-z file is deleted.

Follow-ups:
1. Doc out of date: architecture.md L76 and the epic Files list name CommandController.KitActions.cs. Update them.
2. New partials need .uid files from a Godot import pass.
3. Files over the 600 cap remain: SimulationCommands.fs (619), InteropSimulationDtos.fs (633), InteropSnapshotMapping.fs (614). TacticalHud.cs (594) and RaycastAndSelection.cs (586) are near it.
4. No headless Godot scene check ran for the new kit buttons.
