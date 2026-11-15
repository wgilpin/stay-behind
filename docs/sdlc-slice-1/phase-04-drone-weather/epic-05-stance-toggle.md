# Epic 05 — Manual Soldier Stand / Kneel Stance Toggle and Visibility

**Phase:** 04 Recon Drone, Weather, and Farmstead Polish
**Goal:** Add a manual Stand/Kneel toggle keybind (`C`) with unmistakable 3D and HUD visual feedback and kneeling visibility/detection reductions (addressing `ISS-3`).
**Done criteria covered:** ISS-3

## Behaviour

After this epic, the player can select any living soldier (not locked into drone piloting) and press **`C`** (`toggle_stance`) to toggle between `SoldierStance.Standing` and `SoldierStance.Kneeling`. Toggling to `Kneeling` cancels active sprinting/movement into stationary `Hold` while keeping the soldier crouched (`SoldierStance.Kneeling`) across ticks; issuing a movement (`MoveTo`), `ReviveAlly`, `Extract`, or sprint order returns the soldier to `Standing`. `PilotDrone` continues to lock the drone operator in `Kneeling` and rejects manual `Standing` toggles until the drone is grounded. Visually, kneeling soldiers render lowered/crouched in `ActorPresenter` with a `[KNEEL]` status indicator in their `Label3D` and `TacticalHud` squad roster/selected-soldier card, and `ControlLegendLabel` lists `C Stance`. Tactically, `Kneeling` shrinks patrol open-ground detection range by `0.70x` in `Ai.effectiveSoldierDetectionRange` and lowers `SpatialSensorService` sightline height (`0.85m` vs `1.5m`) including `Cover` (`layer 16`) occlusion so kneeling behind low stone walls, banks, or hedgerows hides soldiers out of enemy sightlines.

## Acceptance criteria

- **AC-1** — Given a living selected soldier in `Standing` (and not piloting the drone), when `PlayerCommandDto.SetStance(actorId, SoldierStance.Kneeling)` is stepped, then `Stance` transitions to `Kneeling`, active movement/sprint stops (`OrderKind.Hold`, `IsSprinting = false`), `Kneeling` persists across subsequent stationary ticks, and stepping `SoldierStance.Standing` (or issuing `MoveTo` / `Extract`) returns `Stance` to `Standing` — while a drone-piloting operator (`ActiveOrder = PilotDrone`) ignores `SetStance(..., Standing)` until grounded.
- **AC-2** — Given identical unobstructed sightline distances and weather, when a stationary soldier is `Kneeling` vs `Standing`, then `Ai.effectiveSoldierDetectionRange` scales detection range by `0.70x` (combining multiplicatively with `BergenDetectionRangeMultiplier` and `Weather`), so patrols detect and engage `Standing` soldiers from farther away than `Kneeling` soldiers at intermediate range.
- **AC-3** — Given `SpatialSensorService` sampling sightlines on `FarmsteadSlice1.tscn`, when a soldier is `Kneeling` (`0.85m` sample height) directly behind a `Cover` (`layer 16`) hedgerow, bank, or stone wall vs `Standing` (`1.5m` eye height), then `Cover` layer geometry occludes the `Kneeling` sightline (`HasLineOfSight = false`) while leaving `Standing` sightlines clear over the low cover.
- **AC-4** — Given `FarmsteadSlice1` running with `TacticalHud` and `ActorPresenter`, when pressing `C` (`toggle_stance`) on a selected living soldier, then the soldier mesh lowers/crouches, its `Label3D` and `TacticalHud` squad roster / selected card display `[KNEEL]` / `STANCE: KNEEL`, and the bottom-right control legend displays `C Stance`.

## Tests

- `SoldierStanceTests.Toggle_stance_transitions_between_Standing_and_Kneeling_while_respecting_movement_and_drone_lock` (`AC-1`)
- `SoldierStanceTests.Kneeling_reduces_patrol_detection_range_by_thirty_percent` (`AC-2`)
- Headless Godot verification script in scratch covering `AC-3` (`Cover` layer occlusion behind `StoneWallWest`/`HedgerowNorth` when `Kneeling` vs `Standing`) and `AC-4` (`C` keybind toggle, crouched capsule scale, `Label3D` `[KNEEL]`, `TacticalHud` roster/selected/legend text).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/SoldierStanceTests.fs`

## Out of scope

Prone / `Crawl` stance, crawling movement while crouched, or Phase 06 rigged crouch animation blending (Phase 06 consumes `SoldierSnapshotDto.Stance`).

## Notes

- Depends on `Epic 01`–`Epic 04` of Phase 04.
- Keep `Core` / `Interop` changes backwards-compatible with all existing 53 tests; Phase 06 humanoid rigs will drive crouch animation state directly from the existing `SoldierSnapshotDto.Stance` field.

## Build note — 2026-11-13

- **Tasks done:**
  - Added `SetStance of actorId: ActorId * stance: SoldierStance` in `src/StayBehind.Core/Domain.fs`, exposed `PlayerCommandKind.SetStance = 9` / `PlayerCommandDto.SetStance` / enum-guarded parsing in `src/StayBehind.Core/Interop.fs`, and implemented `SetStance` handling in `src/StayBehind.Core/Simulation.fs` (cancels `MoveTo`/`ReviveAlly`/`Extract` and clears `IsSprinting` into `Hold` + `Kneeling`, persists across idle ticks, stands up on `MoveTo`/`ReviveAlly`/`Extract`/`SetSprint(_, true)`, and rejects `SetStance(..., Standing)` while `ActiveOrder = PilotDrone`).
  - Added `KneelingDetectionRangeMultiplier = 0.70f` to `src/StayBehind.Core/Ai.fs` and applied it in `effectiveSoldierDetectionRange` alongside `BergenDetectionRangeMultiplier` and `Weather.patrolDetectionMultiplier`.
  - Updated `SpatialSensorService.SampleSightlines` in `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` to sample `KneelingHeight = 0.85f` against `TerrainLayer | ObstacleLayer | CoverLayer` (`1 | 4 | 16`) when `soldier.Stance == SoldierStance.Kneeling`.
  - Added `toggle_stance` (`C`, physical keycode `67`) in `src/StayBehind/project.godot` and `HandleToggleStance()` in `src/StayBehind/Scripts/Input/CommandController.cs`.
  - Updated `ActorPresenter` (`src/StayBehind/Scripts/Presentation/ActorPresenter.cs`) to apply distinct crouched capsule scale/position (`(1.12, 0.56, 1.12)` / `(0, 0.45, 0)`) and `[KNEEL]` label suffix when `Kneeling`.
  - Updated `TacticalHud` (`src/StayBehind/Scenes/Ui/TacticalHud.tscn`, `src/StayBehind/Scripts/Presentation/TacticalHud.cs`) with `SelectedStanceLabel` (`STANCE: STAND` / `STANCE: KNEEL`), `[KNEEL]` roster flag, and `C Stance` control legend entry, all keeping `mouse_filter = 2`.
- **Tests added:**
  - `SoldierStanceTests.Toggle_stance_transitions_between_Standing_and_Kneeling_while_respecting_movement_and_drone_lock` (`tests/StayBehind.Core.Tests/SoldierStanceTests.fs`)
  - `SoldierStanceTests.Kneeling_reduces_patrol_detection_range_by_thirty_percent` (`tests/StayBehind.Core.Tests/SoldierStanceTests.fs`)
  - Headless Godot verification script `/Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic05_stance.gd` (AC-3 cover raycast + live behind-`StoneWallWest` kneel occlusion vs standing acquisition; AC-4 `C` hotkey toggle, `PilotDrone` guard, capsule crouch transform, `Label3D`/`TacticalHud` `[KNEEL]` / `STANCE: KNEEL` / `C Stance`, `mouse_filter = 2`).
- **Suite result:**
  - `/usr/local/share/dotnet/dotnet build --no-restore /Users/will/projects/stay-behind/StayBehind.sln`: `Build succeeded. 0 Warning(s), 0 Error(s)`
  - `/usr/local/share/dotnet/dotnet test --no-build /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 55, Skipped: 0, Total: 55`
  - `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic05_stance.gd`: `PASS: All Epic 05 Stance Toggle + Cover Occlusion + HUD checks passed!` (exit code 0)
  - `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic04_farmstead_hud.gd` (with legend assertion updated for `C Stance`): `PASS: All Epic 04 FarmsteadSlice1 + TacticalHud verification checks passed!` (exit code 0)
- **Deviations from plan:** None.
- **Follow-ups skipped:** None.

## Review — 2026-11-13

**Verdict:** pass with follow-ups

| Criterion | Covered by test | Status |
|---|---|---|
| AC-1 | `SoldierStanceTests.Toggle_stance_transitions_between_Standing_and_Kneeling_while_respecting_movement_and_drone_lock` | yes |
| AC-2 | `SoldierStanceTests.Kneeling_reduces_patrol_detection_range_by_thirty_percent` | yes |
| AC-3 | `verify_epic05_stance.gd` (`Cover` layer `0.85m` vs `1.5m` raycast + live behind-`StoneWallWest` kneel occlusion vs standing acquisition) | yes |
| AC-4 | `verify_epic05_stance.gd` (`toggle_stance`, `C` hotkey toggle, `PilotDrone` guard, crouched capsule scale/pos, `Label3D` `[KNEEL]`, `TacticalHud` `STANCE: KNEEL`/`[KNEEL]`/`C Stance`, `mouse_filter = 2`) | yes |

**Drift:**
- `docs/sdlc/phase-04-drone-weather/phase.md` (`## Scope`, `## Done criteria`, `## Epics`): doc out of date — only enumerates `epic-01`..`epic-04` (`DC-1`..`DC-8`) and does not yet list `ISS-3` / `epic-05-stance-toggle`.
- `docs/sdlc/phase-04-drone-weather/test-plan.md` (`## Coverage`): doc out of date — does not yet list `ISS-3` / `SoldierStanceTests`.
- Zero drift against `docs/sdlc/architecture.md`, `docs/adr/0001-fsharp-core-sensor-snapshot.md`, or `docs/sdlc/concept.md`.

**Findings:**
1. **Medium (`src/StayBehind.Core/Simulation.fs:324-330`, `564-584`):** `SetStance(..., Kneeling)` leaves `ActiveOrder = AttackTarget _` unchanged; if kneeling behind cover immediately breaks LOS or the target moves out of range, `stepSoldier`'s `AttackTarget` branch advances `Position` while `Stance` remains `Kneeling`.
2. **Low (`src/StayBehind/Scripts/Input/CommandController.cs:161-172`):** `Key.C` fallback does not mask out `Ctrl`/`Meta`/`Alt` modifiers (same as sibling hotkeys `V`/`G`/`Q`/`E`/`B`).
3. **Low (`Manual GUI walkthrough`):** Run one desktop Godot session (`godot --path src/StayBehind`) to visually confirm `SelectedStanceLabel` and `ControlLegendLabel` layout alongside `Epic 04`'s manual check.

**Follow-ups:**
1. Cancel `AttackTarget _` -> `Hold` inside `SetStance(..., Kneeling)` (or stand on chase movement in `AttackTarget`) so kneeling soldiers never slide forward while crouched.
2. Add `ISS-3` / `epic-05-stance-toggle` rows to `docs/sdlc/phase-04-drone-weather/phase.md` and `test-plan.md`, and include modifier checks (`!Ctrl && !Meta && !Alt`) across keyboard hotkeys in `CommandController.cs` if needed.
