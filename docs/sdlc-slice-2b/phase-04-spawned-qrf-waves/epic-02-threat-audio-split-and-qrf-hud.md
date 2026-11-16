# Epic 02 — `ThreatAudioPresenter` Split & QRF Wave HUD / Audio Wiring

**Phase:** 04 Spawned QRF Combat Waves
**Goal:** Split `ThreatAudioPresenter.cs` (`< 750` lines) and wire `SimEventKind.QrfWaveSpawned` + `WaveActive` status across `SimulationHost`, 3D `ThreatCues` arrival audio, and `TacticalHud`.
**Done criteria covered:** DC-4, DC-7

## Behaviour

After this epic, `ThreatAudioPresenter.cs` (`803` lines) is split into focused `< 750`-line `partial` files while keeping every `OffScreenThreatAudioTests` source-scan token and nested type intact. When `SimEventKind.QrfWaveSpawned` fires, `SimulationHost` emits `QrfWaveSpawned(waveIndex, spawnedCount, entryPosition)`, `ThreatAudioPresenter` plays a spatial 3D QRF arrival threat cue at `entryPosition` on the `ThreatCues` bus (while automatically tracking unseen QRF sprint/walk footsteps and distant gunfire), and `TacticalHud` updates both `QrfStatusLabel` (`QRF: WAVE 1 [NEXT MM:SS]`) and `QrfCountdownBanner` (`QRF WAVE 1 DEPLOYED — BREAK CONTACT TO WOODS!`) so the player has unmistakable tactical feedback that hunters are on the map.

## Acceptance criteria

- **AC-1** — Given all `ThreatAudioPresenter*.cs` files under `src/StayBehind/Scripts/Presentation/`, when line counts and `OffScreenThreatAudioTests` run, then every `ThreatAudioPresenter*.cs` file is strictly `< 750` lines with zero `.Visible =` or `BoxMesh` occurrences and 100% of existing campfire, footstep, and distant-gunfire reflection/source assertions green.
- **AC-2** — Given a `SimEventDto` with `Kind = SimEventKind.QrfWaveSpawned` at `entryPosition`, when `SimulationHost` and `ThreatAudioPresenter` process the step events, then `SimulationHost` emits `QrfWaveSpawned(waveIndex, spawnedCount, Vector3)` and `ThreatAudioPresenter` resolves and plays a spatial 3D threat cue on the `ThreatCues` bus at `entryPosition` (recording it in `PlayedThreatCueHistory` and pausing/resuming cleanly with `PauseChanged`), while `ResolveFootstepIntervalSeconds` uses sprint cadence (`FootstepSprintIntervalSeconds`) for closing QRF pursuers when appropriate or standard movement tracking.
- **AC-3** — Given a `SimulationSnapshotDto` in `WaveActive` (`IsQrfWaveActive = true`, `QrfWaveCount = 1` or `2`, `QrfRemainingSeconds = 42.0f`), when `TacticalHud.FormatQrfStatusText`, `ShouldShowQrfCountdownBanner`, and `FormatQrfCountdownHeaderText` evaluate the snapshot, then `FormatQrfStatusText` returns `"QRF: WAVE 1 [NEXT 00:42]"`, `ShouldShowQrfCountdownBanner` remains `true` while `InProgress`, and `FormatQrfCountdownHeaderText` returns `"QRF WAVE 1 DEPLOYED — BREAK CONTACT TO WOODS!"` (preserving `"QRF INBOUND — EXTRACT NOW"` / `"QRF IMMINENT — EXTRACT NOW!"` during initial `Countdown`).
- **AC-4** — Given all modified C# files (`SimulationHost.cs`, `ThreatAudioPresenter*.cs`, `TacticalHud*.cs`), when line counts and the full `StayBehind.Core.Tests` suite run, then every touched `.cs` file remains `< 750` lines with zero ambiguous reflection overloads.

## Tests

- `ThreatAudioAndQrfHudTests.ThreatAudioPresenter_partial_files_stay_under_750_lines_and_emit_QrfWaveSpawned_3D_cues_while_preserving_OffScreenThreatAudio_contracts` — proves `AC-1` and `AC-2`.
- `ThreatAudioAndQrfHudTests.SimulationHost_and_TacticalHud_surface_QrfWaveSpawned_signal_and_WaveActive_break_contact_banner` — proves `AC-2`, `AC-3`, and `AC-4`.

## Files

- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.cs`
- `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.FootstepsAndGunfire.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.BannersAndWiring.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/ThreatAudioAndQrfHudTests.fs`

## Out of scope

Editing `TacticalHud.tscn`, authoring new `.wav` files if reusing existing procedural/imported threat streams (`sfx_patrol_distant_fire` / `sfx_patrol_footstep_*`), `AmbienceAndUiAudioPresenter.cs` splitting (`Phase 05`), and `HedgerowLaneChunk.tscn` anchor additions (`Epic 03`).

## Notes

- **Preserve exact scanned tokens in `ThreatAudioPresenter.cs` (`OffScreenThreatAudioTests.fs`):** Keep in `ThreatAudioPresenter.cs` itself: `StepEventsDispatched`, `SnapshotChanged`, `PauseChanged`, `StreamPaused`, `AudioStreamPlayer3D`, `ThreatCues`, `InverseDistance`, `IsCampfirePlaying`, `ActiveThreat3DPlayerCount`, `AreStreamsPaused`, `PlayedThreatCueHistory`, `ShouldPlayCampfireCrackle`, `ResolveCampfirePosition`, `FootstepUnitSize`, `FootstepMaxDistance`, `FootstepWalkIntervalSeconds`, `FootstepSprintIntervalSeconds`, `EvaluatePatrolFootsteps`, `PatrolFootstepTrackerState`, `PatrolFootstepCue`, `ComputeInitialFootstepPhase`, `ResolveFootstepIntervalSeconds`, `sfx_patrol_footstep_1`, `sfx_patrol_footstep_2`, `sfx_patrol_footstep_3`, `DistantGunfireUnitSize`, `DistantGunfireMaxDistance`, `DistantGunfireHeightOffsetY`, `ResolveDistantPatrolShotCueKeys`, `ResolveThreatShooterWorldPosition`, `ActiveDistantGunfire3DPlayerCount`, `DistantGunfirePlayers`, `sfx_patrol_distant_fire`, `sfx_patrol_distant_fire_2`, and `SimEventKind.ShotFired`—and never write `.Visible =` in any `ThreatAudioPresenter*.cs` file. Move pool initialization, playback node management, and QRF arrival cue helpers into `ThreatAudioPresenter.FootstepsAndGunfire.cs` so both files sit comfortably `< 750` lines.
- **No ambiguous reflection overloads (`AGENTS.md`):** Do not add second overloads to `ShouldPlayCampfireCrackle`, `ResolveCampfirePosition`, `ResolveFootstepIntervalSeconds`, `ComputeInitialFootstepPhase`, `EvaluatePatrolFootsteps`, `ResolveDistantPatrolShotCueKeys`, or `ResolveThreatShooterWorldPosition`; give new QRF cue helpers distinct method names (e.g. `ResolveQrfWaveArrivalCue`).

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Split `ThreatAudioPresenter.cs` (`803` lines) into `ThreatAudioPresenter.cs` (`555` lines) and `ThreatAudioPresenter.FootstepsAndGunfire.cs` (`368` lines), keeping all `OffScreenThreatAudioTests` scanned tokens, nested types, `.Visible =` absence, and `BoxMesh` absence intact.
- Wired `SimulationHost.QrfWaveSpawned(int waveIndex, int spawnedCount, Vector3 entryPosition)` for `SimEventKind.QrfWaveSpawned`, added `ThreatAudioPresenter.ResolveQrfWaveArrivalCue` + spatial 3D `ThreatCues` arrival pool playback/pause sync (`_qrfArrivalPool`, `PlayedThreatCueHistory`, `StreamPaused`), and added `ResolvePatrolMemberFootstepIntervalSeconds` so closing QRF pursuers emit sprint-cadence footsteps (`FootstepSprintIntervalSeconds`) without overloading `ResolveFootstepIntervalSeconds(PatrolPostureKind)`.
- Updated `TacticalHud.Formatting.cs`, `TacticalHud.cs`, `TacticalHud.BannersAndWiring.cs`, and `TacticalHud.Panels.cs` so `WaveActive` renders `"QRF: WAVE <N> [NEXT MM:SS]"` on `QrfStatusLabel`, keeps `ShouldShowQrfCountdownBanner` visible while `InProgress` with `"QRF WAVE <N> DEPLOYED — BREAK CONTACT TO WOODS!"`, and flashes/pulses the banner on `SimulationHost.QrfWaveSpawned`.

### Tests added

- `tests/StayBehind.Core.Tests/ThreatAudioAndQrfHudTests.fs`:
  - `ThreatAudioPresenter_partial_files_stay_under_750_lines_and_emit_QrfWaveSpawned_3D_cues_while_preserving_OffScreenThreatAudio_contracts`
  - `SimulationHost_and_TacticalHud_surface_QrfWaveSpawned_signal_and_WaveActive_break_contact_banner`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Summary: `Passed!  - Failed:     0, Passed:   234, Skipped:     0, Total:   234, Duration: 276 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Edited `src/StayBehind/Scripts/Presentation/TacticalHud.cs` (`_isQrfWaveActive` field and `QrfWaveSpawned` signal hookup) and `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs` (critical red style during `_isQrfWaveActive`) in addition to `TacticalHud.Formatting.cs` and `TacticalHud.BannersAndWiring.cs` so `WaveActive` connects end-to-end to the Godot signal and urgent banner pulse; all files stay `< 750` lines.

### Follow-ups

- None.

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ThreatAudioAndQrfHudTests.ThreatAudioPresenter_partial_files_stay_under_750_lines_and_emit_QrfWaveSpawned_3D_cues_while_preserving_OffScreenThreatAudio_contracts` |
| AC-2 | yes | `ThreatAudioAndQrfHudTests.ThreatAudioPresenter_partial_files_stay_under_750_lines_and_emit_QrfWaveSpawned_3D_cues_while_preserving_OffScreenThreatAudio_contracts` and `ThreatAudioAndQrfHudTests.SimulationHost_and_TacticalHud_surface_QrfWaveSpawned_signal_and_WaveActive_break_contact_banner` |
| AC-3 | yes | `ThreatAudioAndQrfHudTests.SimulationHost_and_TacticalHud_surface_QrfWaveSpawned_signal_and_WaveActive_break_contact_banner` |
| AC-4 | yes | `ThreatAudioAndQrfHudTests.ThreatAudioPresenter_partial_files_stay_under_750_lines_and_emit_QrfWaveSpawned_3D_cues_while_preserving_OffScreenThreatAudio_contracts` and `ThreatAudioAndQrfHudTests.SimulationHost_and_TacticalHud_surface_QrfWaveSpawned_signal_and_WaveActive_break_contact_banner` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
