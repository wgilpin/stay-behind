# Epic 03 — Visible Quadcopter Takeoff and Rotor Hum

**Phase:** 10 Movement, Drone, Ambience, and UI SFX
**Goal:** Add pause-synced spatialized 3D quadcopter takeoff, landing, and continuous rotor hum in `AmbienceAndUiAudioPresenter.cs` when `DroneActor` is airborne (`Piloted` / `HoverLocked`) and visible on screen, without modifying `StayBehind.Core` or `Interop.fs`.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, launching the recon quadcopter (`Q` with `soldier-1` selected in `Clear` or `Snow` weather) while the drone is in the main `IsometricCameraRig/Camera3D` view plays a crisp 3D motor spool-up (`sfx_drone_takeoff.wav`) and starts a seamless spatialized 3D rotor hum (`sfx_drone_rotor_loop.wav`) tracking `DroneActor` at `(Drone.Position.X, DroneAltitude, Drone.Position.Z)` on the `SquadSfx` bus. Flying the drone in `Piloted` mode raises rotor pitch slightly compared to steady `HoverLocked` mode (entered when ordering `soldier-1` to move). Panning the main camera completely away from the airborne `DroneActor` mutes the 3D rotor hum until panned back into view; pressing `Space` pauses and resumes drone streams cleanly; and grounding the drone (`G`, switching weather to `Rain`/`Fog`, or draining battery to `0%`) immediately stops the rotor loop and plays a brief spin-down cue (`sfx_drone_land.wav`) if on screen.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Audio/`, when inspected by automated tests, then valid non-silent 16-bit PCM drone `.wav` files exist (`sfx_drone_rotor_loop.wav` `1.0s..5.0s` seamless loop, `sfx_drone_takeoff.wav` `0.20s..1.50s`, and `sfx_drone_land.wav` `0.20s..1.50s`, each with `.wav.import` metadata and `PROVENANCE.md` entries) while every file in `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-2** — Given `AmbienceAndUiAudioPresenter.cs` compiled into `StayBehind.dll`, when `EvaluateDroneAudioState` is called across `Interop.CreateSlice1Scenario` and `Interop.Step` snapshots (`Grounded`, `Piloted`, `HoverLocked`, `Battery == 0`, `Rain`/`Fog` auto-grounding, `Victory`/`Defeat`, and on-screen vs off-screen frustum checks), then continuous rotor hum is active at `(Drone.Position.X, SpatialSensorService.DroneAltitude, Drone.Position.Z)` exclusively when `HasDrone && (FlightMode == Piloted || FlightMode == HoverLocked) && Battery > 0.0f && Outcome == MissionOutcomeKind.InProgress && isDroneOnScreen`, with higher `PitchScale` in `Piloted` than `HoverLocked`.
- **AC-3** — Given transitions between `DroneFlightMode` states in `AmbienceAndUiAudioPresenter`, when `FlightMode` transitions from `Grounded` to `Piloted`/`HoverLocked` while on-screen, then `sfx_drone_takeoff` is emitted once; when `FlightMode` transitions from `Piloted`/`HoverLocked` to `Grounded` (or `Battery <= 0`) while on-screen, then the rotor loop stops immediately and `sfx_drone_land` is emitted once (without emitting `sfx_drone_land` on initial `_Ready` or `CyclePatrolGoal` scenario resets); and `SimulationHost.PauseChanged` synchronizes `StreamPaused` across the rotor loop and transition players.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player launches the drone (`Q`), flies it across stereo, moves `soldier-1` to trigger `HoverLocked`, pans the camera away and back, toggles `Space` pause, and grounds the drone (`G` or `V` -> `Rain`), then 3D takeoff, `Piloted`/`HoverLocked` rotor hum, off-screen muting, pause sync, and landing spin-down behave cleanly.

## Tests

- `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_drives_visible_3D_drone_takeoff_land_and_rotor_hum_across_Piloted_HoverLocked_and_Grounded` — verifies RIFF/WAVE PCM16 non-silent `sfx_drone_*.wav` + `.wav.import` + `PROVENANCE.md`, unchanged `StayBehind.Core` digests, airborne + battery + `InProgress` + on-screen rotor loop gating at `Y = SpatialSensorService.DroneAltitude`, `Piloted` vs `HoverLocked` pitch scaling, one-shot `sfx_drone_takeoff` / `sfx_drone_land` transition cues (suppressed on scenario reset), and `PauseChanged` `StreamPaused` wiring (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-6 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies 3D takeoff, stereo rotor hum, `Piloted` -> `HoverLocked` pitch shift, off-screen muting, `Space` pause/resume, and `G` / weather grounding (`AC-4`).

## Files

- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_drone_rotor_loop.wav`
- `src/StayBehind/Assets/Audio/sfx_drone_rotor_loop.wav.import`
- `src/StayBehind/Assets/Audio/sfx_drone_takeoff.wav`
- `src/StayBehind/Assets/Audio/sfx_drone_takeoff.wav.import`
- `src/StayBehind/Assets/Audio/sfx_drone_land.wav`
- `src/StayBehind/Assets/Audio/sfx_drone_land.wav.import`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs`
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`

## Out of scope

HUD/selection/order/toggle UI SFX (`Epic 04`), drone acoustic detection by patrol AI (`StayBehind.Core` is frozen), `DroneFeedPanel` shader changes (already delivered in Phase 07), and Jolt audio-occlusion raycasts.

## Notes

- **Altitude-accurate frustum check:** `ActorPresenter.PresentDrone` places `DroneActor` at `(drone.Position.X, SpatialSensorService.DroneAltitude, drone.Position.Z)` (`Y = 12.0f`). Test `_camera.IsPositionInFrustum(droneWorldPos)` at `Y = SpatialSensorService.DroneAltitude` (not ground `Y = 0`) and position the rotor `AudioStreamPlayer3D` at that same world point (`Bus = "SquadSfx"`, `AttenuationModel = InverseDistance`, `UnitSize ~ 8.5f`, `MaxDistance ~ 46.0f`) so audio presence and stereo panning match the visible `DroneActor` mesh.
- **Sourcing/synthesizing drone audio:** `src/StayBehind/Assets/Audio/drone takeoff.wav` (48 kHz stereo) is already staged in the repo; either extract/downsample mono 44.1 kHz PCM16 takeoff/loop segments or synthesize clean 44.1 kHz mono PCM16 quadcopter buzz + harmonic blade-pass cues (`sfx_drone_rotor_loop.wav` seamless loop with `edit/loop_mode=1`, `sfx_drone_takeoff.wav`, `sfx_drone_land.wav`), leaving `drone takeoff.wav` untouched and documenting all three new files in `PROVENANCE.md`.
- **Pause-preview launch handling:** Pressing `Q` while paused enqueues `PilotDrone` via `Interop.PreviewCommands`, flipping `CurrentSnapshot.Drone.FlightMode` to `Piloted` while `_areWorldStreamsPaused` is `true`; ensure rotor/takeoff players honour `StreamPaused = _areWorldStreamsPaused` so they stay frozen while paused and spin up cleanly on unpause.

---

## Build note — 2026-11-14

**Result:** green

### Tasks done
- Extracted and downsampled 3 mono 44.1 kHz 16-bit PCM drone `.wav` assets from `src/StayBehind/Assets/Audio/drone takeoff.wav` (`sfx_drone_rotor_loop.wav` `2.50s` equal-power crossfade loop with `edit/loop_mode=1`, `sfx_drone_takeoff.wav` `1.35s` with `edit/loop_mode=0`, and `sfx_drone_land.wav` `1.10s` with `edit/loop_mode=0`), imported via Godot 4.7.2 headless `--import`, and documented all three in `src/StayBehind/Assets/Audio/PROVENANCE.md` without modifying `drone takeoff.wav` or `src/StayBehind.Core/`.
- Added `DroneAudioTrackerState`, `DroneAudioEvaluation`, and `EvaluateDroneAudioState` in `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs` covering `HasDrone`, `Piloted`/`HoverLocked`/`Grounded` states, `Battery > 0.0f`, `MissionOutcomeKind.InProgress`, altitude-accurate frustum gating (`Y = SpatialSensorService.DroneAltitude`), `Piloted` (`1.12x`) vs `HoverLocked` (`0.96x`) pitch scaling, `dt == 0` duplicate-snapshot guard, and `CyclePatrolGoal` / rewind reset suppression of `sfx_drone_land`.
- Added 3D `SquadSfx` `AudioStreamPlayer3D` nodes (`DroneRotor3DPlayer`, `DroneTransition3DPlayer`, `UnitSize = 8.5f`, `MaxDistance = 46.0f`, `InverseDistance`), `_Ready` / `_Process` / `_ExitTree` lifecycle wiring, `OnDroneRotorFinished` fallback loop, and `SimulationHost.PauseChanged` `StreamPaused` / pause-preview launch queuing in `AmbienceAndUiAudioPresenter.cs`.

### Tests added
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`:
  - `AmbienceAndUiAudioPresenter_drives_visible_3D_drone_takeoff_land_and_rotor_hum_across_Piloted_HoverLocked_and_Grounded`

### Suite result
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false` -> `Passed!  - Failed:     0, Passed:   115, Skipped:     0, Total:   115, Duration: 125 ms - StayBehind.Core.Tests.dll (net10.0)`
- `git diff --name-only -- src/StayBehind.Core/` -> empty (`0` core file diffs).

### Godot walkthrough (`AC-4` / `DC-6`)
- Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/7af2199d-cba6-40bb-88f8-55bedc869cd8/scratch/verify_drone_rotor_audio.gd`
- Observed output: `ALL DRONE ROTOR AUDIO VERIFICATIONS PASSED!` (verified initial `Grounded` silence, `Q` launch `sfx_drone_takeoff` + `Piloted` rotor loop at `Y = 12.0` on `SquadSfx`, `soldier-1` move -> `HoverLocked` lower pitch, camera pan off-screen muting & pan-back resume without spurious cues, `Space` pause/resume, `G` grounding `sfx_drone_land`, pause-preview `Q` launch frozen until unpause, and `Rain` weather auto-grounding).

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
| AC-1 | yes | `AmbienceAndUiSfxTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10` & `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_drives_visible_3D_drone_takeoff_land_and_rotor_hum_across_Piloted_HoverLocked_and_Grounded` |
| AC-2 | yes | `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_drives_visible_3D_drone_takeoff_land_and_rotor_hum_across_Piloted_HoverLocked_and_Grounded` |
| AC-3 | yes | `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_drives_visible_3D_drone_takeoff_land_and_rotor_hum_across_Piloted_HoverLocked_and_Grounded` |
| AC-4 | yes | `Manual: DC-6 walkthrough (test-plan.md)` (`verify_drone_rotor_audio.gd` headless Godot verification recorded in build note) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
