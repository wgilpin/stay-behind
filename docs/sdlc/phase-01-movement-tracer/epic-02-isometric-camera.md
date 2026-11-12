# Epic 02 — Isometric Camera Pan and Zoom

**Phase:** 01 Isometric Squad Movement Tracer
**Goal:** Replace the static scene camera with an interactive orthogonal isometric camera rig supporting yaw-aligned panning within map bounds and clamped orthographic zoom.
**Done criteria covered:** DC-5

## Behaviour

After this epic, the player can pan the orthogonal isometric camera smoothly across the greybox UK farmstead using `WASD` or arrow keys (with equal cardinal and diagonal pan speed aligned to the screen's horizontal/vertical axes) and zoom in or out using the mouse wheel or `+`/`-` keys. Camera ground target position clamps cleanly to the map's playable XZ rectangle and orthographic size clamps between configured minimum and maximum bounds.

## Acceptance criteria

- **AC-1** — Given a camera rig at 45-degree isometric yaw and non-zero 2D screen pan input, when `Interop.CameraMath.StepPan` computes the next ground target, then screen-up and screen-right inputs translate along the yaw-rotated XZ ground axes and diagonal input moves at the same speed as cardinal input.
- **AC-2** — Given a camera ground target near any edge of `MapBounds`, when pan input pushes the target past `MinX`, `MaxX`, `MinZ`, or `MaxZ`, then `Interop.CameraMath.StepPan` clamps the XZ coordinates within `MapBounds` while preserving target Y elevation.
- **AC-3** — Given an orthographic camera size and repeated zoom-in or zoom-out deltas, when `Interop.CameraMath.StepZoom` runs, then orthographic size changes monotonically and clamps strictly within `[MinOrthoSize, MaxOrthoSize]`.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player pans with `WASD`/arrow keys and zooms with the mouse wheel or `+`/`-` keys, then the orthogonal isometric view glides across the farmstead and stops cleanly at the configured map and zoom bounds.

## Tests

- `CameraRigMathTests.StepPan_rotates_screen_input_to_isometric_xz_axes_with_normalized_diagonals` — verifies 45-degree yaw projection onto XZ and normalized diagonal pan speed (`AC-1`).
- `CameraRigMathTests.StepPan_clamps_camera_target_within_map_bounds` — verifies XZ clamping at all four map boundaries (`AC-2`).
- `CameraRigMathTests.StepZoom_clamps_orthographic_size_between_min_and_max` — verifies zoom scaling and `[MinOrthoSize, MaxOrthoSize]` clamping (`AC-3`).
- `Manual: DC-5 walkthrough (test-plan.md)` — verifies interactive `WASD`/arrow panning and mouse-wheel/`+`/`-` orthographic zoom clamping in `godot --path src/StayBehind` (`AC-4`).

## Files

- `src/StayBehind.Core/Primitives.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scripts/Camera/IsometricCameraRig.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/CameraRigMathTests.fs`

## Out of scope

Camera rotation/orbiting, edge-of-screen mouse panning, soldier click selection and movement orders (`Epic 03`), and spacebar pause (`Epic 04`).

## Notes

- Keep camera state out of `SimulationState` (`Domain.fs`) so the domain record matches `docs/sdlc/architecture.md` verbatim; place pure pan/zoom clamping math in `Primitives.fs` + `Interop.fs` (`CameraMath`) and hold live camera rig transform state in `IsometricCameraRig.cs`.
- Update `IsometricCameraRig.cs` in `_Process` (unscaled frame delta) rather than `_PhysicsProcess` so panning and zooming remain responsive while simulation ticks are paused in `Epic 04`.
- Independent of `Epic 03`: can be built either before or after `Epic 03` once `Epic 01` is merged.
