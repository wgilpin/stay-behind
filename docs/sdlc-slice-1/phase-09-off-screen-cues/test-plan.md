# Test plan — Phase 09 Off-Screen Threat Audio Cues

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `OffScreenThreatAudioTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09` and `OffScreenThreatAudioTests.ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind` (starts in `PATROL [BIVOUAC]`). 2. Pan `IsometricCameraRig` north toward the farmyard while keeping the squad in the southern sunken lane so bivouac patrol troops remain unspotted (`Visible == false`), then pan left/right (west/east) around `(0, 0, -19.5)`; confirm the warm 3D campfire crackle swells with proximity and pans right/left across stereo while unspotted enemies stay invisible. 3. Press `Space` and confirm campfire crackle pauses immediately (`StreamPaused = true`), then press `Space` again and confirm playback resumes smoothly. 4. Press `P` to switch to `PATROL [SWEEP]` (`HasCampfire == false`) and confirm campfire crackle stops immediately; press `P` again (`PATROL [BIVOUAC]`) and confirm it resumes. | manual |
| DC-3 | `OffScreenThreatAudioTests.ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind`, press `P` to enter `PATROL [SWEEP]`, and pan the camera to the central stone wall / `FarmShed` sector while keeping squadmates south so sweeping patrol members remain unspotted (`Visible == false`). 2. Listen as the 6 patrol members march south; confirm staggered directional boot footsteps approach from the north with left/right stereo panning, fall silent for individual sweepers while they pause at `BarnOutbuilding` / `FarmShed` inspection waypoints, and never reveal unspotted enemy models. 3. Press `Space` while footsteps are audible and confirm streams pause and resume cleanly without emitting extra steps while paused or when clicking orders. 4. Engage the patrol, down two enemies to trigger `[FALLBACK]`, pan slightly south so retreating survivors move off-screen/into fog, and confirm faster fallback footstep cadence fades northward. | manual |
| DC-5 | `OffScreenThreatAudioTests.ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind`, cache bergens (`B`) or keep bergens on, press `V` to cycle weather to `Fog` (or `Snow`), and advance squadmates into patrol engagement range; also test in `Clear` weather by engaging the patrol and panning the camera south/east away from active patrol shooters. 2. Confirm that whenever an unspotted (`!IsSpotted`) or off-screen (`!IsPositionOnScreen`) patrol shooter fires, a directional, distance-attenuated 3D distant rifle report plays from the shooter's bearing while inbound hit/miss impact cues still play at the targeted squadmate and unspotted shooters stay visually masked. 3. Pan the camera directly over a spotted (`IsSpotted`) firing patrol member and confirm `ThreatAudioPresenter` does not double-stack an off-screen distant gunshot cue. 4. Press `Space` mid-exchange to confirm clean pause/resume, then eliminate all `6/6` patrol members and extract (`E`) to complete a full Slice 1 run with campfire crackle, unseen footsteps, and distant gunfire active together. | manual |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
dotnet test tests/StayBehind.Core.Tests
```

For manual desktop verification of the Godot 4.7.2 shell:

```sh
godot --path src/StayBehind
```

## Test data

Headless automated tests in `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs` inspect repository files and compiled assemblies directly without launching Godot: SHA-256 digests of all 9 files in `src/StayBehind.Core/` against the post-Phase-12 baseline and zero `GodotSharp` assembly references; binary RIFF/WAVE PCM16 header parsing, duration bounds, and non-silent RMS/peak waveform checks on named Phase 09 `.wav` files (`sfx_campfire_crackle.wav`, `sfx_patrol_footstep_1.wav`..`sfx_patrol_footstep_3.wav`, `sfx_patrol_distant_fire.wav`, `sfx_patrol_distant_fire_2.wav`) plus `.wav.import` and `PROVENANCE.md` checks; `default_bus_layout.tres` (`ThreatCues` bus) and `FarmsteadSlice1.tscn` inspection (`ThreatAudioPresenter` outside `NavigationRegion3D`, `AudioListener3D` preserved, zero `BoxMesh` additions, untouched `NavigationMesh_farmstead`, zero `PatrolActor` visibility mutations); and reflection-driven verification of `ThreatAudioPresenter` pure state/event-to-cue helpers against real `Interop.CreateSlice1Scenario` and `Interop.Step` snapshots and `SimEventDto[]` batches (`Bivouac` vs `VillageSweep` campfire state, unseen/off-screen moving vs dwelling/downed/on-screen-spotted patrol footstep stepping, and unspotted/off-screen vs spotted-on-screen `ShotFired` distant gunfire routing).
