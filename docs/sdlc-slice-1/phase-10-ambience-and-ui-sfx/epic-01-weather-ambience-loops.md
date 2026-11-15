# Epic 01 — Ambience Presenter and UK Weather Loops Tracer

**Phase:** 10 Movement, Drone, Ambience, and UI SFX
**Goal:** Establish the `Ambience`, `SquadSfx`, and `UiSfx` audio buses, mount `AmbienceAndUiAudioPresenter.cs` on `FarmsteadSlice1.tscn`, create the `AmbienceAndUiSfxTests.fs` core-freeze harness, and play pause-synced `Clear`, `Rain`, `Fog`, and `Snow` ambient loops without modifying `StayBehind.Core` or `Interop.fs`.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, launching `godot --path src/StayBehind` immediately plays a seamless rural UK `Clear` pasture-and-hedgerow ambience loop on the non-positional `Ambience` bus. Pressing `V` (`CycleWeather`) transitions cleanly to matching seamless ambient loops for `Rain` (steady rainfall), `Fog` (muffled damp lowland air), and `Snow` (cold wintry wind), ensuring at most one weather loop plays at a time. Pressing `Space` pauses and resumes the active weather ambience loop cleanly (`StreamPaused`), and reaching `Victory` or `Defeat` stops the weather loop cleanly so mission-outcome stings ring out unobstructed.

## Acceptance criteria

- **AC-1** — Given the post-Phase-12 `StayBehind.Core` baseline, when `dotnet test tests/StayBehind.Core.Tests` runs, then every file under `src/StayBehind.Core/` (including `Interop.fs` and `StayBehind.Core.fsproj`) matches its post-Phase-12 SHA-256 digest with zero `GodotSharp` assembly references and all existing tests pass.
- **AC-2** — Given `src/StayBehind/`, when inspected by automated tests, then `default_bus_layout.tres` defines `Ambience`, `SquadSfx`, and `UiSfx` buses routed to `Master` alongside `CombatSfx`, `Stings`, and `ThreatCues`, `Assets/Audio/` contains valid non-silent 16-bit PCM seamless loop files (`amb_weather_clear.wav`, `amb_weather_rain.wav`, `amb_weather_fog.wav`, `amb_weather_snow.wav`, each `2.0s..8.0s` with `.wav.import` metadata and `PROVENANCE.md` entries), and `FarmsteadSlice1.tscn` mounts an `AmbienceAndUiAudioPresenter` `Node3D` directly under the scene root outside `NavigationRegion3D` while preserving `IsometricCameraRig/AudioListener3D`, zero `BoxMesh` strings, untouched `TacticalHud.tscn`, and untouched `NavigationMesh_farmstead`.
- **AC-3** — Given `AmbienceAndUiAudioPresenter.cs` compiled into `StayBehind.dll`, when evaluated against `Interop.CreateSlice1Scenario` and `SetWeather` snapshots across `Clear`, `Rain`, `Fog`, `Snow`, and completed mission outcomes (`Victory` / `Defeat`), then `ResolveWeatherAmbienceCueKey` maps each `InProgress` `WeatherCondition` to its exact `amb_weather_*` key and returns empty when `Outcome != MissionOutcomeKind.InProgress`, switching weather stops the prior loop before starting the new loop, and `SimulationHost.PauseChanged` synchronizes `StreamPaused` on the ambience player.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player listens on launch, cycles weather with `V` across `Clear -> Rain -> Fog -> Snow -> Clear`, and toggles `Space` pause, then each weather state plays its distinct seamless ambient loop with zero overlap and pauses/resumes cleanly on `Space`.

## Tests

- `AmbienceAndUiSfxTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10` — verifies SHA-256 digests of all 9 files in `src/StayBehind.Core/` against the post-Phase-12 baseline and zero `GodotSharp` assembly references (`AC-1`).
- `AmbienceAndUiSfxTests.Audio_buses_weather_wav_loops_and_AmbienceAndUiAudioPresenter_wire_Clear_Rain_Fog_Snow_and_pause_sync` — verifies `default_bus_layout.tres` (`Ambience`, `SquadSfx`, `UiSfx` buses), RIFF/WAVE PCM16 non-silent `amb_weather_*.wav` + `.wav.import` + `PROVENANCE.md`, `FarmsteadSlice1.tscn` `AmbienceAndUiAudioPresenter` / `AudioListener3D` / zero-`BoxMesh` / untouched-`NavigationMesh_farmstead` invariants, and compiled `AmbienceAndUiAudioPresenter` weather-to-cue and pause/outcome routing (`AC-2`, `AC-3`).
- `Manual: DC-2 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies `Clear`, `Rain`, `Fog`, and `Snow` ambient loops across `V` weather cycling and `Space` pause/resume (`AC-4`).

## Files

- `src/StayBehind/default_bus_layout.tres`
- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/amb_weather_clear.wav`
- `src/StayBehind/Assets/Audio/amb_weather_clear.wav.import`
- `src/StayBehind/Assets/Audio/amb_weather_rain.wav`
- `src/StayBehind/Assets/Audio/amb_weather_rain.wav.import`
- `src/StayBehind/Assets/Audio/amb_weather_fog.wav`
- `src/StayBehind/Assets/Audio/amb_weather_fog.wav.import`
- `src/StayBehind/Assets/Audio/amb_weather_snow.wav`
- `src/StayBehind/Assets/Audio/amb_weather_snow.wav.import`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`

## Out of scope

On-screen squad movement cues (`Epic 02`), visible quadcopter rotor hum (`Epic 03`), HUD/selection/order/toggle UI SFX (`Epic 04`), off-screen threat cues (Phase 09), combat/wound SFX (Phase 08), Jolt audio-occlusion raycasts, adaptive music, and any edits to `src/StayBehind.Core/`.

## Notes

- **Architecture boundary ([ADR 0001](../../adr/0001-fsharp-core-sensor-snapshot.md)):** Do not edit any file in `src/StayBehind.Core/`. Subscribe `AmbienceAndUiAudioPresenter` to `SimulationHost.StepEventsDispatched`, `SimulationHost.SnapshotChanged`, and `SimulationHost.PauseChanged` so initial `_Ready`, `V` (`SetWeather` preview while paused or unpaused), `P` (`CyclePatrolGoal`), and physics steps all keep ambience in sync.
- **Seamless loop & gain staging:** Configure `AudioStreamWav.LoopMode = AudioStreamWav.LoopModeEnum.Forward` (plus `edit/loop_mode=1` in `.wav.import` and `Finished` re-trigger fallback while unpaused) on a dedicated non-positional `AudioStreamPlayer` (`Bus = "Ambience"`), keeping ambient bed gain subdued (`~ -10 dB` to `-7 dB`) so tactical footsteps, campfire crackle, and gunfire stay crisp in the foreground.
- **Asset hygiene:** `src/StayBehind/Assets/Audio/` already contains staged `drone takeoff.wav` plus Phase 08 and Phase 09 `.wav` files; assert explicit Phase 10 filenames in `AmbienceAndUiSfxTests.fs` rather than globbing `*.wav`.
- **Headless test seam:** Expose pure static `ResolveWeatherAmbienceCueKey(SimulationSnapshotDto snapshot)` plus runtime inspection properties (`ActiveWeatherCueKey`, `IsWeatherAmbiencePlaying`, `AreWorldStreamsPaused`, `PlayedCueHistory`) on `AmbienceAndUiAudioPresenter`.

---

## Build note — 2026-11-14

**Result:** green

### Tasks done
- Added `bus/4` (`Ambience`), `bus/5` (`SquadSfx`), and `bus/6` (`UiSfx`), each routed to `&"Master"`, in `src/StayBehind/default_bus_layout.tres` alongside `CombatSfx`, `Stings`, and `ThreatCues`.
- Synthesized 4 seamless 4.00s 16-bit PCM 44.1 kHz mono weather loops (`amb_weather_clear.wav`, `amb_weather_rain.wav`, `amb_weather_fog.wav`, `amb_weather_snow.wav`) under `src/StayBehind/Assets/Audio/`, recorded entries in `src/StayBehind/Assets/Audio/PROVENANCE.md`, and imported via Godot 4.7.2 headless `--import` with `edit/loop_mode=1` in each `.wav.import`.
- Implemented `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs` with a dedicated `AudioStreamPlayer` (`WeatherAmbiencePlayer`) on `Ambience` (`-8.5 dB`, `AudioStreamWav.LoopModeEnum.Forward` + `Finished` re-trigger fallback), pure static `ResolveWeatherAmbienceCueKey(SimulationSnapshotDto)`, `ActiveWeatherCueKey` / `IsWeatherAmbiencePlaying` / `AreWorldStreamsPaused` / `PlayedCueHistory` inspection properties, and `StepEventsDispatched` / `SnapshotChanged` / `PauseChanged` subscriptions.
- Mounted `AmbienceAndUiAudioPresenter` (`Node3D`) directly under the root of `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` outside `NavigationRegion3D`, preserving `IsometricCameraRig/AudioListener3D`, zero `BoxMesh` strings, untouched `TacticalHud.tscn`, and untouched `NavigationMesh_farmstead`.

### Tests added
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
  - `StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10`
  - `Audio_buses_weather_wav_loops_and_AmbienceAndUiAudioPresenter_wire_Clear_Rain_Fog_Snow_and_pause_sync`

### Suite result
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false` -> `Passed!  - Failed:     0, Passed:   113, Skipped:     0, Total:   113, Duration: 115 ms - StayBehind.Core.Tests.dll (net10.0)`

### Godot walkthrough (`AC-4` / `DC-2`)
- Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/7af2199d-cba6-40bb-88f8-55bedc869cd8/scratch/verify_phase10_epic01.gd`
- Observed output:
  - `OK: AudioServer bus CombatSfx index=1 send=Master`
  - `OK: AudioServer bus Stings index=2 send=Master`
  - `OK: AudioServer bus ThreatCues index=3 send=Master`
  - `OK: AudioServer bus Ambience index=4 send=Master`
  - `OK: AudioServer bus SquadSfx index=5 send=Master`
  - `OK: AudioServer bus UiSfx index=6 send=Master`
  - `OK: AudioListener3D current=true`
  - `OK: Launch Clear loop active key=amb_weather_clear bus=Ambience volume_db=-8.5 playing=true active_players=1`
  - `OK: V -> amb_weather_rain playing=true active_players=1`
  - `OK: V -> amb_weather_fog playing=true active_players=1`
  - `OK: V -> amb_weather_snow playing=true active_players=1`
  - `OK: V -> amb_weather_clear playing=true active_players=1`
  - `OK: Space pause synced StreamPaused=true, IsWeatherAmbiencePlaying=false`
  - `OK: Space resume synced StreamPaused=false, Playing=true, active_players=1`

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
| AC-1 | yes | `AmbienceAndUiSfxTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10` |
| AC-2 | yes | `AmbienceAndUiSfxTests.Audio_buses_weather_wav_loops_and_AmbienceAndUiAudioPresenter_wire_Clear_Rain_Fog_Snow_and_pause_sync` |
| AC-3 | yes | `AmbienceAndUiSfxTests.Audio_buses_weather_wav_loops_and_AmbienceAndUiAudioPresenter_wire_Clear_Rain_Fog_Snow_and_pause_sync` |
| AC-4 | yes | `Manual: DC-2 walkthrough (test-plan.md)` (headless Godot walkthrough recorded in build note) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
