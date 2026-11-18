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
