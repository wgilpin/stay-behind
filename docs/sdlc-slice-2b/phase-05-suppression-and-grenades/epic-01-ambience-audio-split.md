# Epic 01 — Split `AmbienceAndUiAudioPresenter` & Enforce Repo-Wide `< 750` Ceiling

**Phase:** 05 Suppression & Grenades
**Goal:** Split `AmbienceAndUiAudioPresenter.cs` (`1,440` lines) below `750` lines via `partial` files and enforce the repo-wide `< 750`-line source ceiling.
**Done criteria covered:** DC-1, DC-7

## Behaviour

After this epic, `AmbienceAndUiAudioPresenter.cs` (`1,440` lines)—the last remaining `> 750`-line source file in the repository—is cleanly split into three `< 750`-line `partial` files (`AmbienceAndUiAudioPresenter.cs`, `AmbienceAndUiAudioPresenter.SquadMovement.cs`, and `AmbienceAndUiAudioPresenter.DroneAndUi.cs`) while preserving every `.tscn` script path, nested type, reflection method, and source-text scan assertion in `AmbienceAndUiSfxTests`. An automated repo-wide guard asserts that every `.fs` file in `src/StayBehind.Core/` and every `.cs` file in `src/StayBehind/Scripts/` sits strictly below `750` lines.

## Acceptance criteria

- **AC-1** — Given all `AmbienceAndUiAudioPresenter*.cs` files under `src/StayBehind/Scripts/Presentation/`, when line counts and `AmbienceAndUiSfxTests` run, then every `AmbienceAndUiAudioPresenter*.cs` file is strictly `< 750` lines and 100% of weather ambience, 3D squad movement, 3D drone rotor, and UI SFX tests pass unchanged.
- **AC-2** — Given every `.fs` file in `src/StayBehind.Core/` and every `.cs` file recursively under `src/StayBehind/Scripts/`, when `AmbienceAudioSplitTests` scans the repository, then zero `.fs` or `.cs` source files reach `>= 750` lines.
- **AC-3** — Given compiled `StayBehind.dll` and all `.tscn` scenes, when the full `StayBehind.Core.Tests` suite runs, then zero `AmbiguousMatchException` errors or `BoxMesh` regressions occur and `PlayerCommandKind` remains at `14` cases (prior to `Epic 03`).

## Tests

- `AmbienceAudioSplitTests.AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts` — proves `AC-1`, `AC-2`, and `AC-3`.

## Files

- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.SquadMovement.cs`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.DroneAndUi.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/AmbienceAudioSplitTests.fs`

## Out of scope

Adding `Suppression.fs` (`Epic 02`), adding `Grenades.fs` or `PlayerCommandKind.ThrowGrenade` (`Epic 03`), and editing `.tscn` scenes.

## Notes

- **Preserve exact scanned methods, nested types, and tokens in `AmbienceAndUiAudioPresenter.cs` (`AmbienceAndUiSfxTests.fs`):**
  - Keep in `AmbienceAndUiAudioPresenter.cs` itself: `public override void _Ready()` body (calling `ResolveWeatherAmbienceVolumeDb(`), `private void StartWeatherPlayback(` body (calling `ResolveWeatherAmbienceVolumeDb(`), `WeatherAmbienceVolumeDb = -8.5f`, `RainWeatherAmbienceVolumeDb = -14.5f`, `ResolveWeatherAmbienceVolumeDb`, `StepEventsDispatched`, `SnapshotChanged`, `PauseChanged`, `StreamPaused`, `AudioStreamPlayer`, `Ambience`, `LoopModeEnum.Forward`, `ActiveWeatherCueKey`, `IsWeatherAmbiencePlaying`, `SquadSfx`, `AudioStreamPlayer3D`, `InverseDistance`, `SquadMovementUnitSize`, `SquadMovementMaxDistance`, `SquadMovementPoolSize`, `ActiveSquadMovement3DPlayerCount`, `SquadMovementPlayers`, `SquadMovementTrackerState`, `SquadMovementCue`, `EvaluateSquadMovementCues`, `ComputeInitialMovementPhase`, `ResolveSquadMovementIntervalSeconds`, `ResolveSquadMovementVolumeDb`, all 8 `sfx_squad_*` cue strings, `DroneAltitude`, `IsPositionInFrustum`, `sfx_drone_rotor_loop`, `sfx_drone_takeoff`, `sfx_drone_land`, `DroneAudioTrackerState`, `DroneAudioEvaluation`, `EvaluateDroneAudioState`, `DroneRotorPlayer`, `DroneTransitionPlayer`, `IsDroneRotorPlaying`, `UiSfxBusName`, `UiPoolSize`, `UiSfxPlayers`, all 7 `sfx_ui_*` cue strings, `ResolveCommandUiCueKey`, `ResolveSelectionUiCueKey`, `ResolvePauseUiCueKey`, `CommandEnqueued`, `SelectionChanged`, and `StreamPaused = false`.
  - Move the heavy playback/pool initialization, stream loading, per-frame 3D node positioning, and helper implementations into `.SquadMovement.cs` and `.DroneAndUi.cs` so all three files sit around `450–600` lines (`< 750`).

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `tests/StayBehind.Core.Tests/AmbienceAudioSplitTests.fs` (and registered it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`) verifying all `AmbienceAndUiAudioPresenter*.cs` partial files, every `.fs` file in `src/StayBehind.Core/` and `.cs` file recursively under `src/StayBehind/Scripts/` stay strictly `< 750` lines, `.tscn` bindings and zero-`BoxMesh` invariants hold, `PlayerCommandKind` stays at `14` cases, and all `StayBehind.dll` reflection contracts resolve with zero `AmbiguousMatchException` errors.
- Split `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs` (`1,440` lines) into `AmbienceAndUiAudioPresenter.cs` (`593` lines), `AmbienceAndUiAudioPresenter.SquadMovement.cs` (`421` lines), and `AmbienceAndUiAudioPresenter.DroneAndUi.cs` (`466` lines), extracting a shared `CreateSquadBusPlayer3D` helper while keeping all `AmbienceAndUiSfxTests` scanned tokens, `_Ready`/`StartWeatherPlayback` bodies, public static signatures, nested types, and zero ambiguous overloads intact.

### Tests added

- `tests/StayBehind.Core.Tests/AmbienceAudioSplitTests.fs`:
  - `AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Summary: `Passed!  - Failed:     0, Passed:   237, Skipped:     0, Total:   237, Duration: 297 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept thin 1-line `public static` forwarding entry points in `AmbienceAndUiAudioPresenter.cs` delegating to `*Core` private helpers in `.SquadMovement.cs` and `.DroneAndUi.cs`, and co-located `SquadMovementTrackerState`/`SquadMovementCue` in `.SquadMovement.cs` and `DroneAudioTrackerState`/`DroneAudioEvaluation` in `.DroneAndUi.cs`, so all `AmbienceAndUiSfxTests.fs` source-text token checks pass without duplicating logic or adding ambiguous reflection overloads while keeping all three files within `421–593` lines.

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
| AC-1 | yes | `AmbienceAudioSplitTests.AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts` + `AmbienceAndUiSfxTests` |
| AC-2 | yes | `AmbienceAudioSplitTests.AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts` |
| AC-3 | yes | `AmbienceAudioSplitTests.AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
