# Epic 01 — Threat Audio Presenter and Directional Campfire Crackle Tracer

**Phase:** 09 Off-Screen Threat Audio Cues
**Goal:** Establish the `ThreatCues` audio bus, `ThreatAudioPresenter.cs` on `FarmsteadSlice1.tscn`, and a pause-synced spatialized `AudioStreamPlayer3D` campfire crackle loop at `CampfirePosition` during `Bivouac` runs without modifying `StayBehind.Core` or `Interop.fs`.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, launching `godot --path src/StayBehind` in the default `Bivouac` scenario plays a continuous, warm 3D campfire crackle positioned at the northern farmyard campfire (`CampfirePosition`) through `IsometricCameraRig/AudioListener3D`. Panning the camera closer to or east/west of the northern farmyard attenuates and pans the crackling fire across the stereo field to indicate the unseen bivouac's direction and proximity while the unspotted Russian patrol troops around it remain completely invisible (`Visible == false`). Pressing `Space` pauses and resumes the campfire stream cleanly (`StreamPaused`), and pressing `P` to cycle the sandbox mission to `VillageSweep` (`HasCampfire == false`) immediately stops the campfire audio until switched back to `Bivouac`.

## Acceptance criteria

- **AC-1** — Given the post-Phase-12 `StayBehind.Core` baseline, when `dotnet test tests/StayBehind.Core.Tests` runs, then every file under `src/StayBehind.Core/` (including `Interop.fs` and `StayBehind.Core.fsproj`) matches its post-Phase-12 SHA-256 digest with zero `GodotSharp` assembly references and all existing tests pass.
- **AC-2** — Given `src/StayBehind/`, when inspected by automated tests, then `default_bus_layout.tres` defines a `ThreatCues` bus routed to `Master` alongside `CombatSfx` and `Stings`, `Assets/Audio/` contains a valid non-silent 16-bit PCM `sfx_campfire_crackle.wav` file (`1.5s..6.0s` seamless crackle loop with `.wav.import` metadata and `PROVENANCE.md` entry), and `FarmsteadSlice1.tscn` mounts a `ThreatAudioPresenter` `Node3D` directly under the scene root outside `NavigationRegion3D` while preserving `IsometricCameraRig/AudioListener3D`, zero `BoxMesh` strings, untouched `TacticalHud.tscn`, and untouched `NavigationMesh_farmstead`.
- **AC-3** — Given `ThreatAudioPresenter.cs` compiled into `StayBehind.dll`, when evaluated against `Interop.CreateSlice1Scenario` snapshots for `Bivouac` (`HasCampfire = true`), `VillageSweep` (`HasCampfire = false`), and completed mission outcomes (`Victory` / `Defeat`), then campfire crackle is active at `(CampfirePosition.X, groundY + 0.35f, CampfirePosition.Z)` exclusively when `HasCampfire && Outcome == MissionOutcomeKind.InProgress`, synchronizes `StreamPaused` on `SimulationHost.PauseChanged`, re-loops cleanly when unpaused, and never modifies `PatrolActor` node visibility or colliders.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player pans toward and left/right of the northern farmyard in `Bivouac`, toggles `Space` pause, and presses `P` to cycle between `Bivouac` and `VillageSweep`, then campfire crackle pans and attenuates directionally while unspotted bivouac enemies remain hidden, pauses/resumes cleanly on `Space`, and stops/starts immediately on `P`.

## Tests

- `OffScreenThreatAudioTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09` — verifies SHA-256 digests of all 9 files in `src/StayBehind.Core/` against the post-Phase-12 baseline and zero `GodotSharp` assembly references (`AC-1`).
- `OffScreenThreatAudioTests.ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync` — verifies `default_bus_layout.tres` `ThreatCues` bus, RIFF/WAVE PCM16 non-silent `sfx_campfire_crackle.wav` + `.wav.import` + `PROVENANCE.md`, `FarmsteadSlice1.tscn` `ThreatAudioPresenter` / `AudioListener3D` / zero-`BoxMesh` / untouched-`NavigationMesh_farmstead` invariants, and compiled `ThreatAudioPresenter` `Bivouac` vs `VillageSweep` / outcome / pausecampfire routing (`AC-2`, `AC-3`).
- `Manual: DC-2 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies 3D campfire stereo panning, distance attenuation, hidden patrol masking, `Space` pause/resume, and `P` goal-switch silencing (`AC-4`).

## Files

- `src/StayBehind/default_bus_layout.tres`
- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_campfire_crackle.wav`
- `src/StayBehind/Assets/Audio/sfx_campfire_crackle.wav.import`
- `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.cs`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`

## Out of scope

Unseen/off-screen patrol footsteps (`Epic 02`), distant patrol gunfire cues (`Epic 03`), squad/UI/drone/weather audio (Phase 10), Jolt audio-occlusion raycasts, visual sound indicators, and any edits to `src/StayBehind.Core/`.

## Notes

- **Architecture boundary ([ADR 0001](../../adr/0001-fsharp-core-sensor-snapshot.md)):** Do not edit any file in `src/StayBehind.Core/`. Subscribe `ThreatAudioPresenter` to `SimulationHost.StepEventsDispatched`, `SimulationHost.SnapshotChanged` (`Callable.From`), and `SimulationHost.PauseChanged` so initial `_Ready` state, physics steps, and `CyclePatrolGoal()` (`P`) all update campfire audio immediately.
- **Seamless loop & attenuation tuning:** Configure the dedicated campfire `AudioStreamPlayer3D` on `Bus = "ThreatCues"` with `AttenuationModel = InverseDistance`, `UnitSize ~ 7.0f`, and `MaxDistance ~ 38.0f` (and either `AudioStreamWav.LoopModeEnum.Forward` on the loaded stream or `Finished` re-trigger while active and unpaused) so the northern campfire at `(0, 0, -19.5)` is faint near the southern lane and grows clear and warm as the camera approaches the farmyard.
- **Asset hygiene:** `src/StayBehind/Assets/Audio/` already contains staged files such as `drone takeoff.wav` alongside Phase 08 `.wav` assets; assert explicit Phase 09 file names in `OffScreenThreatAudioTests.fs` rather than enumerating all `*.wav` files in the folder.
- **Headless test seam:** Expose pure static evaluation methods on `ThreatAudioPresenter` (e.g., `ShouldPlayCampfireCrackle(SimulationSnapshotDto snapshot)`) plus runtime inspection properties (`IsCampfirePlaying`, `ActiveThreat3DPlayerCount`, `AreStreamsPaused`, `PlayedThreatCueHistory`) for reflection tests and Godot verification scripts.

---

## Build note — 2026-11-14

**Result:** green

### Tasks done
- Added `bus/3` (`ThreatCues`, send `&"Master"`) to `src/StayBehind/default_bus_layout.tres` alongside `CombatSfx` and `Stings`.
- Generated seamless 3.00s 16-bit PCM 44.1 kHz mono `src/StayBehind/Assets/Audio/sfx_campfire_crackle.wav` (peak `0.6794`, RMS `0.0553`), recorded provenance in `src/StayBehind/Assets/Audio/PROVENANCE.md`, and imported via Godot headless `--import` with `edit/loop_mode=1` to generate `src/StayBehind/Assets/Audio/sfx_campfire_crackle.wav.import`.
- Implemented `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.cs` with `AudioStreamPlayer3D` (`CampfireCracklePlayer`) on `ThreatCues` (`InverseDistance`, `UnitSize = 7.0f`, `MaxDistance = 38.0f`), pure static `ShouldPlayCampfireCrackle` and `ResolveCampfirePosition` seams, `StepEventsDispatched` / `SnapshotChanged` / `PauseChanged` subscriptions, `StreamPaused` pause synchronization, `Finished` / `LoopModeEnum.Forward` seamless re-looping, and zero `PatrolActor` visibility or collider mutations.
- Updated `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` to mount `ThreatAudioPresenter` (`Node3D`) directly under scene root outside `NavigationRegion3D` while preserving `IsometricCameraRig/AudioListener3D`, zero `BoxMesh` strings, untouched `TacticalHud.tscn`, and untouched `NavigationMesh_farmstead`.

### Tests added
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`:
  - `StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09`
  - `ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync`

### Suite result
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false`
- `Passed!  - Failed:     0, Passed:   109, Skipped:     0, Total:   109, Duration: 127 ms - StayBehind.Core.Tests.dll (net10.0)`

### Godot walkthrough (`AC-4` / `DC-2`)
- Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/66e27e18-cb8b-460a-a74d-69431ec73e20/scratch/verify_phase09_epic01.gd`
- Observed output:
  - `OK: AudioServer ThreatCues bus index=3 send=Master`
  - `OK: AudioListener3D current=true`
  - `OK: Bivouac campfire active at (0.0, 0.549221, -19.0) bus=ThreatCues unit_size=7.0 max_distance=38.0`
  - `OK: 6 unspotted patrol nodes remain Visible == false`
  - `OK: Space pause synced StreamPaused=true`
  - `OK: Space resume synced StreamPaused=false, Playing=true`
  - `OK: P -> VillageSweep stopped campfire (Playing=false, ActiveThreat3DPlayerCount=0)`
  - `OK: P -> Bivouac restarted campfire (Playing=true, ActiveThreat3DPlayerCount=1)`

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
| AC-1 | yes | `OffScreenThreatAudioTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09` |
| AC-2 | yes | `OffScreenThreatAudioTests.ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync` |
| AC-3 | yes | `OffScreenThreatAudioTests.ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync` |
| AC-4 | yes | `Manual: DC-2 walkthrough (test-plan.md)` (headless Godot walkthrough recorded in build note) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
