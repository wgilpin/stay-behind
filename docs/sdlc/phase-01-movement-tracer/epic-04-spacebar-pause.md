# Epic 04 — Spacebar Pause and Queued Orders

**Phase:** 01 Isometric Squad Movement Tracer
**Goal:** Add `Spacebar` real-time-with-pause, a visible `PAUSED` HUD indicator, and queued multi-soldier command execution on unpause.
**Done criteria covered:** DC-3, DC-7

## Behaviour

After this epic, pressing `Spacebar` toggles simulation pause and displays a clear `PAUSED` banner in `TacticalHud.tscn`. While paused, `SimulationHost.cs` halts simulation stepping so all four soldiers freeze in place, while camera pan/zoom, left-click soldier selection, and right-click `MoveTo` order queueing remain fully interactive; pressing `Spacebar` again clears `PAUSED` and flushes all queued commands into the next `Simulation.step` tick in FIFO order.

## Acceptance criteria

- **AC-1** — Given a simulation with one or more soldiers in `MoveTo`, when `Interop.Step` is called with `dt <= 0`, then `ElapsedSeconds` and every soldier's `Vec3` position remain unchanged.
- **AC-2** — Given a FIFO batch of `MoveSoldier` commands queued for three different squadmates, when `Interop.Step` runs on the first unpaused tick with positive `dt`, then all three soldiers transition to `MoveTo` and advance along their `NavSteer` vectors on that tick while the fourth remains in `Hold`.
- **AC-3** — Given a FIFO batch of commands containing two successive `MoveSoldier` orders for the same soldier (first toward A, then toward B), when `Interop.Step` runs on unpause, then the later command overrides the earlier one so the soldier steers toward B on that tick.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player presses `Spacebar` mid-movement, pans/zooms the camera, selects squadmates to issue `MoveTo` orders while `PAUSED` is shown on the HUD, and presses `Spacebar` again, then soldiers stay frozen while paused and immediately move toward their queued destinations upon unpausing.

## Tests

- `PauseQueueTests.Step_with_non_positive_dt_leaves_elapsed_time_and_positions_frozen` — verifies zero/negative `dt` never advances `ElapsedSeconds` or actor positions (`AC-1`).
- `PauseQueueTests.Queued_command_batch_dispatches_orders_across_squad_on_first_unpaused_step` — verifies multi-soldier FIFO command batching in a single `StepInput` (`AC-2`).
- `PauseQueueTests.Queued_command_batch_applies_latest_destination_when_soldier_reordered_while_paused` — verifies FIFO replacement order semantics within one queued batch (`AC-3`).
- `Manual: DC-7 walkthrough (test-plan.md)` — verifies `Spacebar` pause toggle, `TacticalHud` `PAUSED` indicator, frozen movement, active camera/selection while paused, and queued order execution on unpause in `godot --path src/StayBehind` (`AC-4`).

## Files

- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PauseQueueTests.fs`

## Out of scope

Time-dilation / slow-motion speed multipliers, readiness/ammo/drone HUD widgets (Phases 03–04), and queued multi-waypoint paths per soldier.

## Notes

- Per `docs/sdlc/architecture.md`, `SimulationHost.cs` owns the pause toggle rather than Godot's global `SceneTree.Paused` flag (or sets `ProcessMode = Always` on camera/input/HUD nodes if `SceneTree.Paused` is used) so `IsometricCameraRig.cs` and `CommandController.cs` remain responsive while paused.
- Handle `Spacebar` on key-press edge (`IsActionJustPressed`) so holding `Spacebar` does not flicker pause every frame.
