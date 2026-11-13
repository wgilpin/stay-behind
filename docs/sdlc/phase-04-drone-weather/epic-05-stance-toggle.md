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
