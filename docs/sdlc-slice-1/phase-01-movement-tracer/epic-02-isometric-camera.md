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

---

## Build note — 2026-11-12

**Result:** green

### Tasks done

- Added `Vec2` and `MapBounds` (`create`, `clampXZ`) to `src/StayBehind.Core/Primitives.fs`.
- Added `CameraRigConfigDto` and `Interop.CameraMath` (`DefaultConfig`, `StepPan`, `StepZoom`) to `src/StayBehind.Core/Interop.fs`, implementing 45-degree yaw XZ projection with normalized diagonals, map-bounds XZ clamping with preserved Y elevation, and monotonic `[MinOrthoSize, MaxOrthoSize]` orthographic zoom clamping.
- Added `src/StayBehind/Scripts/Camera/IsometricCameraRig.cs` running pan/zoom updates in `_Process` / `_UnhandledInput` with smooth exponential damping toward clamped targets so camera controls remain decoupled from simulation physics ticks.
- Configured `camera_pan_up`, `camera_pan_down`, `camera_pan_left`, `camera_pan_right`, `camera_zoom_in`, and `camera_zoom_out` input actions in `src/StayBehind/project.godot` for `WASD`, arrow keys, mouse wheel, and `+`/`=`/`-` keys.
- Replaced the static `Camera3D` in `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` with `IsometricCameraRig` parenting `Camera3D` at the existing orthogonal isometric offset and `size = 24.0`.

### Tests added

- `tests/StayBehind.Core.Tests/CameraRigMathTests.fs`:
  - `StepPan_rotates_screen_input_to_isometric_xz_axes_with_normalized_diagonals`
  - `StepPan_clamps_camera_target_within_map_bounds`
  - `StepZoom_clamps_orthographic_size_between_min_and_max`

### Suite result

- Build: `DOTNET_CLI_HOME=/tmp/dotnet_home NUGET_PACKAGES=/Users/will/.nuget/packages /usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false -p:UseSharedCompilation=false -m:1` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- Unit tests: `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed! - Failed: 0, Passed: 9, Skipped: 0, Total: 9, Duration: 21 ms - StayBehind.Core.Tests.dll (net10.0)`
- Headless Godot DC-5 walkthrough: `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/4d64fc50-9180-4f20-b1ea-74137c85ba51/scratch/verify_dc5.gd` -> exited `0` with zero warnings/errors:
  - `DC-5 [init] pos=(0.0, 0.0, 0.0) ortho_size=24.0`
  - `DC-5 [pan W] pos=(-2.399163, 0.0, -2.399163)`
  - `DC-5 [pan Right] pos=(-0.971157, 0.0, -5.769483)`
  - `DC-5 [clamp MinZ] target=(0.0, 0.0, -26.0) pos=(0.0, 0.0, -26.0)`
  - `DC-5 [clamp MaxZ] target=(0.0, 0.0, 26.0) pos=(0.0, 0.0, 25.99978)`
  - `DC-5 [zoom in clamp] target_size=8.0 camera_size=8.00454330444336`
  - `DC-5 [zoom out clamp] target_size=40.0 camera_size=39.9909133911133`
  - `DC-5 VERIFICATION PASSED`

### Deviations from the plan

None.

### Follow-ups

None.

---

## Review — 2026-11-12

**Verdict:** pass

### Acceptance criteria

| Criterion | Met | Proved by | Reason |
|---|---|---|---|
| AC-1 | yes | `CameraRigMathTests.StepPan_rotates_screen_input_to_isometric_xz_axes_with_normalized_diagonals` | — |
| AC-2 | yes | `CameraRigMathTests.StepPan_clamps_camera_target_within_map_bounds` | — |
| AC-3 | yes | `CameraRigMathTests.StepZoom_clamps_orthographic_size_between_min_and_max` | — |
| AC-4 | yes | `Manual: DC-5 walkthrough (test-plan.md)` (`verify_dc5.gd` passed) | — |

### Drift

None.

### Correctness & security

None.

### Follow-ups

None.
