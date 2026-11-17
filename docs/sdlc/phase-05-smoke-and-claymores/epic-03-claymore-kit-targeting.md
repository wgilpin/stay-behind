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
