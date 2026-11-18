# Epic 06 — Whole-Squad Selection & Group Move Orders

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** Add whole-squad and multi-soldier selection (`ISS-6`) with multi-ring highlights, HUD group summary, and staggered formation group `Move` and `AttackTarget` orders across living squadmates.
**Done criteria covered:** DC-11

## Behaviour

Pressing `Tab` (`select_all_squad`) or clicking `SelectAllSquadButton` (`ALL [TAB]`) in `SquadRosterPanel` selects every living (`Hp > 0`) squadmate at once; `Shift+LMB` on a living soldier adds or removes them in the active selection, plain `LMB` on a living soldier narrows selection to that single operator, and `Esc` or empty-ground `LMB` clears all selection. Every selected living soldier displays `SelectionRing` in `ActorPresenter` and highlights (`>`) in `TacticalHud`'s squad roster, while `SelectedSoldierCard` switches to a multi-operator summary (`SQUAD SELECTED`) with per-operator `SelectedKitBar` hidden whenever two or more soldiers are selected. Right-clicking walkable terrain with multiple soldiers selected dispatches one `MoveSoldier` command per selected living soldier to deterministic staggered formation offsets (~`1.8m` spacing oriented along the group centroid → destination XZ vector, clamped to `MapBounds` and projected onto `NavigationRegion3D`), while right-clicking a spotted living patrol dispatches group `AttackTarget`, right-clicking a valid downed ally or interactable loot/breach node dispatches a single-operator order to the nearest eligible selected soldier, and `C` / `X` / `Shift` apply stance and sprint across eligible selected soldiers.

## Acceptance criteria

- **AC-1** — Given a `SimulationSnapshotDto` with living and `0`-HP squadmates, when whole-squad selection (`Tab` / `select_all_squad` or `SelectAllSquadButton`) runs, then `SelectedSoldierIds` contains all and only living squadmates in roster order, `Shift+LMB` on a living squadmate toggles membership in `SelectedSoldierIds`, plain `LMB` on a living squadmate selects only that soldier, `Esc` or empty-ground `LMB` clears `SelectedSoldierIds`, downed squadmates are pruned automatically without clearing surviving selected squadmates, and entering multi-selection (`Count > 1`) cancels active drone control and ordnance targeting modes.
- **AC-2** — Given `N ≥ 2` selected living squadmates and a walkable terrain destination, when `SquadFormation.computeGroupMoveDestinations` / `ResolveGroupRightClickCommands` runs, then each selected living soldier receives a distinct `PlayerCommandDto.Move` (`PlayerCommandKind` remains 16) with deterministic staggered formation offsets (~`1.8m` lateral/depth spacing oriented along the group centroid → target XZ direction and clamped inside `MapBounds`), a single selected soldier receives the exact clicked point with zero offset, and stepping `Interop.Step` advances all selected living soldiers independently to non-overlapping arrival positions while unselected or `0`-HP soldiers remain in `Hold`.
- **AC-3** — Given `N ≥ 2` selected living squadmates, when right-clicking a spotted living patrol member, then every selected living soldier receives `PlayerCommandDto.Attack(id, targetId)`; when right-clicking a valid downed ally (`Revive`) or interactable loot/breach fixture (`Interact`), then only the nearest eligible selected living soldier receives that order; and when pressing `C` (stance), `X` (prone), or `Shift` (sprint), then `SetStance` / `SetSprint` commands resolve across all eligible selected living soldiers.
- **AC-4** — Given `ActorPresenter` and `TacticalHud`, when `SelectedSoldierIds` contains multiple living soldiers, then `ActorPresenter` (`SetSelectedSoldiers` / `ShouldShowSelectionRing`) shows `SelectionRing` on every selected living soldier and hides it on unselected or `0`-HP soldiers (with zero `BoxMesh` across `ActorPresenter*.cs`), `TacticalHud` highlights every selected living row (`>`) in `SquadRosterPanel`, exposes `SelectAllSquadButton` (`mouse_filter = 0`, `focus_mode = 0`) while keeping every non-button `Control` at `mouse_filter = 2`, includes `TAB All Squad` in `ControlLegendLabel`, and renders a multi-operator summary (`SQUAD SELECTED`) on `SelectedSoldierCard` with `SelectedKitBar` hidden until a single soldier is selected.

## Tests

- `WholeSquadSelectionTests.SquadFormation_computes_distinct_clamped_offsets_and_steps_living_group_to_non_overlapping_positions` — AC-2.
- `WholeSquadSelectionTests.Group_selection_selects_living_toggles_shift_click_prunes_casualties_and_cancels_single_operator_modes` — AC-1.
- `WholeSquadSelectionTests.Group_right_click_and_stance_sprint_resolve_group_move_focus_fire_and_nearest_single_operator_actions` — AC-2, AC-3.
- `WholeSquadSelectionTests.ActorPresenter_and_TacticalHud_render_multi_rings_roster_button_and_group_card_without_BoxMesh_or_mouse_filter_regressions` — AC-4.
- Existing `SquadOrderTests`, `PresenterInputSplitTests`, `TacticalKitBarTests`, `AmbienceAndUiSfxTests`, `ScavengingLogisticsTests`, `BreachSensorsAndHudTests` must pass.

## Files

- Add `src/StayBehind.Core/SquadFormation.fs` (compiled after `SimulationPresets.fs` in `StayBehind.Core.fsproj`): pure F# staggered formation offset calculation and `MapBounds` clamping (zero Godot references).
- Change `src/StayBehind/project.godot`: add `select_all_squad` (`Tab`) input action while preserving all existing input mappings.
- Add `src/StayBehind/Scripts/Input/CommandController.GroupSelection.cs` and wire minimal hooks in `CommandController.cs`, `CommandController.RaycastAndSelection.cs`, and `CommandController.Stance.cs` (keeping every `CommandController*.cs` file strictly `< 600` lines and preserving existing single-soldier public method names/signatures).
- Add `src/StayBehind/Scripts/Presentation/ActorPresenter.Selection.cs` (moving `UpdateSelectionRings` / `UpdateFocusReticles` out of `ActorPresenter.PatrolAndProps.cs` and adding `SetSelectedSoldiers` + `ShouldShowSelectionRing`); zero `BoxMesh` anywhere in `ActorPresenter*.cs`, comments included.
- Add `src/StayBehind/Scripts/Presentation/TacticalHud.GroupSelection.cs` and update `TacticalHud.Panels.cs`, `TacticalHud.BannersAndWiring.cs`, and `src/StayBehind/Scenes/Ui/TacticalHud.tscn` (`SelectAllSquadButton` with `mouse_filter = 0` and `focus_mode = 0`, all non-button `Control`s at `mouse_filter = 2`, `ControlLegendLabel` updated; split or keep `TacticalHud.cs` `< 600` lines).
- Add `tests/StayBehind.Core.Tests/WholeSquadSelectionTests.fs` and register it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

## Out of scope

Box/marquee drag-rectangle selection, custom numbered control groups (`Ctrl+1..9`), and multi-operator simultaneous ordnance aiming or drone piloting.

## Notes

- Keep `PlayerCommandKind` at 16 cases (`0..15`) and keep `AmbienceAndUiAudioPresenter*.cs` untouched (exact 3-file invariant); emit `SelectionChanged` with the lead selected living soldier ID (or `""` when cleared) so `sfx_ui_select` plays without changing signal signatures.
- Give all new public C# methods distinct names (`SetSelectedSoldiers`, `SelectAllLivingSoldiers`, `ToggleSoldierInSelection`, `ResolveGroupRightClickCommands`, `ResolveGroupStanceCommands`, `ResolveGroupSprintCommands`, `ShouldShowSelectionRing`) so `Type.GetMethod(name, flags)` in `PresenterInputSplitTests` never hits `AmbiguousMatchException`.
- Project each staggered formation offset individually through `ProjectOntoNavMesh` in `CommandController` so formation slots near walls, sheds, or hedgerows snap cleanly onto walkable `NavigationRegion3D` polygons.
- Independent of `epic-05-sabotage-fixture-scenes` (touches zero POI chunk `.tscn` scenes).

---

## Build note — 2026-11-18

**Result:** green

### Tasks done

- Added pure F# `src/StayBehind.Core/SquadFormation.fs` (`GroupMemberOrigin`, `GroupMoveSlot`, `SquadFormation.computeGroupMoveDestinations`) computing deterministic ~`1.8m` staggered lateral/depth formation slots oriented along the group centroid → target XZ direction, shifting the formation anchor inward near `MapBounds` edges so slots stay distinct without collapsing onto boundaries, and returning exact zero-offset target positions for single-soldier selection.
- Added `select_all_squad` (`Tab`) in `src/StayBehind/project.godot` and multi-soldier selection/order routing in `CommandController.GroupSelection.cs` (`269L`) and `CommandController.GroupOrders.cs` (`373L`), wired into `CommandController.cs`, `CommandController.RaycastAndSelection.cs`, `CommandController.Stance.cs`, and `CommandController.Extraction.cs`:
  - `Tab` / `SelectAllLivingSoldiers` selects all living squadmates in roster order; `Shift+LMB` toggles individual living squadmates; plain `LMB` selects a single squadmate; `Esc` or unshifted empty-ground `LMB` clears all selection; `_Process` prunes `0`-HP casualties without clearing surviving selected squadmates; entering multi-selection (`Count > 1`) cancels active drone control and ordnance targeting modes.
  - Right-click in multi-selection dispatches staggered `MoveSoldier` commands (each projected individually onto `NavigationRegion3D`), group `AttackTarget` focus fire on spotted living patrols, and single-operator `Revive` / `Interact` to the nearest eligible selected living soldier; `C` / `X` / `Shift` (`ResolveGroupCycleStanceCommands`, `ResolveGroupToggleProneCommands`, `ResolveGroupToggleSprintCommands`) apply stance and sprint across eligible selected living soldiers.
- Extracted `src/StayBehind/Scripts/Presentation/ActorPresenter.Selection.cs` (`143L`, shrinking `ActorPresenter.PatrolAndProps.cs` to `478L`) with `SetSelectedSoldiers`, `ShouldShowSelectionRing`, and multi-ring `UpdateSelectionRings` (zero prohibited mesh primitives).
- Added `src/StayBehind/Scripts/Presentation/TacticalHud.GroupSelection.cs` (`294L`) and updated `TacticalHud.tscn`, `TacticalHud.Panels.cs`, `TacticalHud.BannersAndWiring.cs`, and `TacticalHud.cs`: added `SelectAllSquadButton` (`ALL [TAB]`, `mouse_filter = 0`, `focus_mode = 0`) under `RosterHeaderRow` (`mouse_filter = 2`), added `TAB All Squad` to `ControlLegendLabel`, highlighted all selected living rows (`>`) in `SquadRosterPanel`, and rendered a `SQUAD SELECTED` summary on `SelectedSoldierCard` with `SelectedKitBar` hidden whenever 2+ living soldiers are selected.
- Ran headless Godot `--import` and `TacticalHud.tscn` load verification, keeping the `.cs.uid` files for the 4 new C# partial files.

### Tests added

- `tests/StayBehind.Core.Tests/WholeSquadSelectionTests.fs`:
  - `SquadFormation_computes_distinct_clamped_offsets_and_steps_living_group_to_non_overlapping_positions`
  - `Group_selection_selects_living_toggles_shift_click_prunes_casualties_and_cancels_single_operator_modes`
  - `Group_right_click_and_stance_sprint_resolve_group_move_focus_fire_and_nearest_single_operator_actions`
  - `ActorPresenter_and_TacticalHud_render_multi_rings_roster_button_and_group_card_without_BoxMesh_or_mouse_filter_regressions`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` → `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → `Passed!  - Failed:     0, Passed:   309, Skipped:     0, Total:   309, Duration: 406 ms - StayBehind.Core.Tests.dll (net10.0)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind res://Scenes/Ui/TacticalHud.tscn --quit` → exited `0`.

### Deviations from the plan

- Split C# group input into `CommandController.GroupSelection.cs` (`269L`) and `CommandController.GroupOrders.cs` (`373L`, with group stance/sprint resolvers co-located in `CommandController.Stance.cs` at `240L`) so every newly added source file stays strictly below the `400`-line soft limit as well as the `600`-line hard cap.

### Follow-ups

- Update `ISS-6` status in `docs/sdlc/issues.md` after popping the stashed `epic-05` working tree so `issues.md` does not conflict with stashed `ISS-11` notes.

### Tooling / Invariant candidates

- `SmokeSightlineTests` scans `CommandController.RaycastAndSelection.cs` for literal `SetGrenadeTargetingMode(false)` in `ClearSelection()`.

---

## Review — 2026-11-18

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `WholeSquadSelectionTests.Group_selection_selects_living_toggles_shift_click_prunes_casualties_and_cancels_single_operator_modes` |
| AC-2 | yes | `WholeSquadSelectionTests.SquadFormation_computes_distinct_clamped_offsets_and_steps_living_group_to_non_overlapping_positions` |
| AC-3 | yes | `WholeSquadSelectionTests.Group_right_click_and_stance_sprint_resolve_group_move_focus_fire_and_nearest_single_operator_actions` |
| AC-4 | yes | `WholeSquadSelectionTests.ActorPresenter_and_TacticalHud_render_multi_rings_roster_button_and_group_card_without_BoxMesh_or_mouse_filter_regressions` |

### Drift

None.

### Findings

1. `src/StayBehind/Scripts/Input/CommandController.cs:291` & `CommandController.KitActions.cs:32` *(low)* — `HandleRetrieveBergens` and `ResolveGKeyAction` still read single `_selectedSoldierId`, so pressing `G` near cached bergens while 2+ squadmates are selected does nothing (right-clicking `BergenCache` in multi-selection already retrieves with the nearest selected squadmate).
2. `src/StayBehind/Scripts/Input/CommandController.GroupOrders.cs:232` & `CommandController.Stance.cs:195` *(low)* — Enqueuing `N` per-soldier group `MoveSoldier` / `AttackTarget` / `SetStance` / `SetSprint` commands invokes `SimulationHost.CommandEnqueued` `N` times in one frame, triggering `N` simultaneous plays of the same UI order cue across `AmbienceAndUiAudioPresenter._uiPool`.

### Follow-ups

1. Extend `HandleRetrieveBergens` / `ResolveGKeyAction` to check any selected living soldier within `DefaultExtractionRadius` when `_selectedSoldierIds.Count > 1`.
2. Deduplicate same-frame identical UI order SFX cues in `AmbienceAndUiAudioPresenter` if stacked group-order clicks sound louder than single-soldier orders in desktop play.
3. Mark `ISS-6` fixed in `docs/sdlc/issues.md` after popping/landing the stashed `epic-05` working tree.
