# Epic 03 — Squad-Wide `Weapons Hold / Tight / Free` ROE Controls and HUD Buttons

**Phase:** 11 Squad Stealth, Leopard Crawl, and ROE
**Goal:** Add squad-wide `Weapons Hold / Tight / Free` rules of engagement in `StayBehind.Core` with three clickable HUD buttons (`HOLD`, `TIGHT`, `FREE`) and `1`/`2`/`3` keyboard shortcuts so the player controls ambush timing.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, `SimulationState` tracks squad-wide `Roe` (`SquadRoe.WeaponsHold | WeaponsTight | WeaponsFree`, starting at ambush-safe `WeaponsTight` in `DefaultSlice1Config()`), changeable at any time—including while paused on `Space`—by clicking the three on-screen HUD buttons (`HOLD`, `TIGHT`, `FREE`) or pressing `1`, `2`, or `3`. Under `WeaponsHold`, stationary soldiers never auto-fire even if spotted or taking fire, firing only on explicit right-click `OrderAttackTarget`. Under `WeaponsTight`, stationary soldiers hold fire completely while the patrol is unengaged and has not detected any squadmate (preventing premature shots during a sneak or leopard-crawl approach), and once any patrol member engages or detects a squadmate, stationary soldiers return fire on spotted targets with viable hit probability (`>= 0.25`). Under `WeaponsFree`, stationary soldiers immediately engage the nearest spotted patrol target in weapon range, letting the player set up a close-range ambush under `Hold` or `Tight` and flip to `Free` (`3` or clicking `FREE`) for a synchronized opening volley.

## Acceptance criteria

- **AC-1** — Given a simulation state with stationary `Hold` soldiers and spotted patrol members in weapon range, when `SquadRoe.WeaponsHold` is active, then stationary soldiers never auto-fire across ticks (even when patrol members are `Engaging` and shooting them), whereas issuing an explicit `OrderAttackTarget(soldierId, patrolId)` still fires at the designated target.
- **AC-2** — Given stationary `Hold` soldiers with spotted patrol targets in weapon range under `SquadRoe.WeaponsTight`, when no living patrol member is in `PatrolPosture.Engaging` and no living patrol member currently detects any squadmate on the tick's sightlines, then stationary soldiers hold fire (`ShotFired` count is `0`); once any patrol member detects a squadmate or enters `PatrolPosture.Engaging`, stationary soldiers auto-engage spotted targets whose computed hit chance is `>= 0.25` while skipping sub-`0.25` low-odds potshots.
- **AC-3** — Given stationary `Hold` soldiers with any spotted patrol target in weapon range, when `SetSquadRoe(SquadRoe.WeaponsFree)` is stepped, then every eligible stationary soldier with ready weapon cooldown auto-fires on the next tick regardless of prior patrol posture or hit-chance floor, and `Interop.PreviewCommands` reflects `SetSquadRoe` in `SimulationSnapshotDto.Roe` immediately while paused.
- **AC-4** — Given `TacticalHud.tscn` and `CommandController` in `FarmsteadSlice1`, when the player left-clicks `RoeHoldButton`, `RoeTightButton`, or `RoeFreeButton` (configured with `mouse_filter = 0` / `Stop` while non-button HUD controls keep `mouse_filter = 2` / `Ignore`) or presses `1`, `2`, or `3`, then `SetSquadRoe` is queued on `SimulationHost` without clearing soldier selection or raycasting a world click, `TacticalHud` highlights the active ROE button and displays `ROE: HOLD` / `ROE: TIGHT` / `ROE: FREE`, and `ControlLegendLabel` includes `1/2/3 ROE`.

## Tests

- `SquadRoeTests.WeaponsHold_suppresses_all_autonomous_fire_while_allowing_explicit_AttackTarget` — proves `WeaponsHold` blocks stationary auto-fire even under incoming patrol fire while preserving manual `OrderAttackTarget` (`AC-1`).
- `SquadRoeTests.WeaponsTight_holds_fire_while_unspotted_and_returns_fire_on_viable_shots_once_compromised` — proves ambush silence while unengaged/unspotted and `>= 0.25` hit-chance gating once patrol detects or engages (`AC-2`).
- `SquadRoeTests.WeaponsFree_opens_synchronized_volley_and_PreviewCommands_updates_Roe_while_paused` — proves immediate squad-wide opening volley on `WeaponsFree`, `DefaultSlice1Config()` `WeaponsTight` seeding, and paused `PreviewCommands` snapshot preview (`AC-3`).
- `SquadRoeTests.TacticalHud_ROE_buttons_and_hotkeys_switch_posture_without_world_click_leak` — proves `RoeHoldButton`/`RoeTightButton`/`RoeFreeButton` exist in `TacticalHud.tscn` with `mouse_filter = 0`, non-button HUD controls retain `mouse_filter = 2`, button presses and `1`/`2`/`3` actions queue `SetSquadRoe` while preserving `SelectedSoldierId`, and active button/label state updates (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/SquadRoeTests.fs`
- `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`

## Out of scope

Per-soldier individual ROE overrides (ROE is intentionally squad-wide per design), Phase 12 patrol gunshot shock delays or patrol awareness cones, and Phase 10 UI click SFX.

## Notes

- Independent of `epic-02-leopard-crawl-prone.md` once `epic-01-crouch-walk-stealth.md` is merged; building after `epic-02` keeps edits in `Domain.fs`, `Simulation.fs`, `Interop.fs`, `CommandController.cs`, and `TacticalHud.cs` conflict-free.
- Backwards-compatibility seam: keep legacy unit-test scenario builders (`CreateScenario`, `CreateCombatScenario`, `CreatePatrolAiScenario`, `CreateSurvivalScenario`) defaulting to `SquadRoe.WeaponsFree` so existing Phase 02–04 autonomous-fire tests remain green unchanged, while `DefaultSlice1Config()` defaults `InitialRoe = SquadRoe.WeaponsTight` (note `Slice1ScenarioTests.fs:346-377` already places `soldier-1` within `patrol-3`/`patrol-4` sightlines on tick 1 with `CoverGrade.None`, so `soldier-1` is already detected and returns fire on tick 1 under `WeaponsTight` as well).
- Update `ShadersAtmosphereTests.fs:269` (`TacticalHud.tscn` `mouse_filter` scan) so `type="Button"` ROE controls explicitly require `mouse_filter = 0` (`Stop`) while every other `Control` node in `TacticalHud.tscn` requires `mouse_filter = 2` (`Ignore`). Also set `focus_mode = 0` (`FocusModeEnum.None`) on the three ROE `Button` nodes so Spacebar never re-presses a focused HUD button instead of toggling pause!

---

## Build note — 2026-11-14

**Result:** green

### Tasks done

- Added `SquadRoe` (`WeaponsHold = 0 | WeaponsTight = 1 | WeaponsFree = 2`), `SimulationState.Roe`, and `PlayerCommand.SetSquadRoe` in `src/StayBehind.Core/Domain.fs`.
- Extracted `Combat.shotHitProbabilityForStance` in `src/StayBehind.Core/Combat.fs` and reused it in `Combat.resolveShotWithAccuracyForStance` and `Ai.fs`.
- Implemented `Ai.WeaponsTightMinHitChance = 0.25f`, `Ai.isSquadCompromised`, and `Ai.selectAutonomousPatrolTarget` in `src/StayBehind.Core/Ai.fs`, and wired `Simulation.applyCommand` (including `DeltaSeconds <= 0.0f` preview ticks) and `stepInProgress` in `src/StayBehind.Core/Simulation.fs` so `WeaponsHold` blocks autonomous fire while preserving explicit `OrderAttackTarget`, `WeaponsTight` holds fire until any living non-routing patrol member is `Engaging` or detects a squadmate on the tick's sightlines and filters to `>= 0.25f` hit chance, and `WeaponsFree` engages the nearest spotted patrol target immediately.
- Extended `src/StayBehind.Core/Interop.fs` with `PlayerCommandKind.SetSquadRoe = 10`, `PlayerCommandDto.SetSquadRoe`, `Slice1ScenarioConfigDto.InitialRoe`, and `SimulationSnapshotDto.Roe`, keeping legacy scenario builders (`CreateScenario`, `CreatePatrolScenario`, `CreateCombatScenario`, `CreatePatrolAiScenario`, `CreateSurvivalScenario`) defaulting to `WeaponsFree` and `DefaultSlice1Config()` defaulting to `WeaponsTight`.
- Bound `set_roe_hold` (`1`), `set_roe_tight` (`2`), and `set_roe_free` (`3`) in `src/StayBehind/project.godot` and `CommandController._UnhandledInput` (with `!CtrlPressed && !MetaPressed && !AltPressed` modifier guard via `IsUnmodifiedActionOrKey` and `HandleSetSquadRoe`), added `CurrentRoe` and `SetSquadRoe` to `SimulationHost.cs`, and added `RoeStatusLabel` + `RoeHoldButton`/`RoeTightButton`/`RoeFreeButton` (`mouse_filter = 0`, `focus_mode = 0`), active button/label highlighting, and `1/2/3 ROE` legend text in `TacticalHud.tscn` and `TacticalHud.cs`.
- Updated `ShadersAtmosphereTests.fs` so `Button` nodes in `TacticalHud.tscn` assert `mouse_filter = 0` and `focus_mode = 0` while all other `Control` nodes assert `mouse_filter = 2`.

### Tests added

- `SquadRoeTests.WeaponsHold_suppresses_all_autonomous_fire_while_allowing_explicit_AttackTarget` (`tests/StayBehind.Core.Tests/SquadRoeTests.fs`)
- `SquadRoeTests.WeaponsTight_holds_fire_while_unspotted_and_returns_fire_on_viable_shots_once_compromised` (`tests/StayBehind.Core.Tests/SquadRoeTests.fs`)
- `SquadRoeTests.WeaponsFree_opens_synchronized_volley_and_PreviewCommands_updates_Roe_while_paused` (`tests/StayBehind.Core.Tests/SquadRoeTests.fs`)
- `SquadRoeTests.TacticalHud_ROE_buttons_and_hotkeys_switch_posture_without_world_click_leak` (`tests/StayBehind.Core.Tests/SquadRoeTests.fs`)

### Suite result

- `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:    90, Skipped:     0, Total:    90, Duration: 82 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

None.

### Follow-ups

None.

---

## Review — 2026-11-14

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `SquadRoeTests.WeaponsHold_suppresses_all_autonomous_fire_while_allowing_explicit_AttackTarget` |
| AC-2 | yes | `SquadRoeTests.WeaponsTight_holds_fire_while_unspotted_and_returns_fire_on_viable_shots_once_compromised` |
| AC-3 | yes | `SquadRoeTests.WeaponsFree_opens_synchronized_volley_and_PreviewCommands_updates_Roe_while_paused` |
| AC-4 | yes | `SquadRoeTests.TacticalHud_ROE_buttons_and_hotkeys_switch_posture_without_world_click_leak` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
