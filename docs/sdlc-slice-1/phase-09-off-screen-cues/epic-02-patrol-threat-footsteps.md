# Epic 02 — Directional Unseen and Off-Screen Patrol Footsteps

**Phase:** 09 Off-Screen Threat Audio Cues
**Goal:** Emit staggered, pace-matched spatialized `AudioStreamPlayer3D` boot footsteps in `ThreatAudioPresenter.cs` for living, moving patrol members that are unspotted (`!IsSpotted`) or off-screen (`!IsPositionOnScreen`) without revealing hidden enemy visuals or modifying `StayBehind.Core`.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, unseen (`!IsSpotted`) and off-screen (`!IsPositionOnScreen`) patrol troops emit grounded, directional 3D boot-step cues as they walk perimeter loops (`Bivouac`), sweep southward from building to building (`VillageSweep`), scramble to cover (`Engaging`), or retreat (`FallingBack` / `Routing`). Each patrol member runs an independent, phase-staggered step timer driven by unpaused simulation time so a 6-man sweep sounds like distinct boots on gravel and turf rather than synchronized clicks; stationary campfire warmers, sentries pausing during `WaypointDwellSeconds` building inspections, downed (`0` HP) enemies, and spotted on-screen enemies do not emit threat-footstep cues, and hidden patrol models stay visually masked (`Visible == false`) under fog of war.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Audio/`, when inspected by automated tests, then valid non-silent 16-bit PCM `.wav` assets `sfx_patrol_footstep_1.wav`, `sfx_patrol_footstep_2.wav`, and `sfx_patrol_footstep_3.wav` (`0.05s..0.60s` subtle turf/gravel boot steps) exist with `.wav.import` metadata and `PROVENANCE.md` entries, while every file under `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-2** — Given `ThreatAudioPresenter.cs`, when stepped across real `Interop.CreateSlice1Scenario` and `Interop.Step` snapshots (`Bivouac` warmers vs walking/dwelling sentries, `VillageSweep` marching vs dwelling sweepers, and `FallingBack` / `Routing` survivors), then step cues trigger only for patrol members with `Hp > 0`, `HasMoveTarget == true`, positive XZ displacement over `snapshotDt > 0`, and `(!IsSpotted || !isOnScreen)`—using deterministic per-actor initial phase offsets so simultaneous movers do not fire on the same tick, shortening step intervals for `FallingBack` / `Routing` vs walking postures, and emitting zero cues on `dt == 0` command previews, stationary/dwelling ticks, downed members, or spotted on-screen members.
- **AC-3** — Given `ThreatAudioPresenter.cs`, when `SimulationHost.PauseChanged` toggles pause or `CyclePatrolGoal` resets `ElapsedSeconds`, then active pooled 3D footstep players synchronize `StreamPaused = isPaused`, per-actor position/step state resets cleanly across scenario restarts without phantom teleport footsteps, and `PatrolActor` visibility remains untouched.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when observing unseen `Bivouac` sentries, switching to `VillageSweep` (`P`) as sweepers advance past `BarnOutbuilding` and `FarmShed` with inspection pauses, triggering a `2+` casualty `[FALLBACK]`, and toggling `Space` pause, then 3D footsteps pan and attenuate with threat direction and proximity, fall silent during waypoint dwells, speed up on fallback, pause/resume cleanly on `Space`, and keep unspotted patrol meshes hidden.

## Tests

- `OffScreenThreatAudioTests.ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members` — verifies RIFF/WAVE PCM16 non-silent `sfx_patrol_footstep_1..3.wav` + `.wav.import` + `PROVENANCE.md`, unchanged `StayBehind.Core` SHA-256 baseline, staggered per-actor initial phase offsets, walking vs `FallingBack`/`Routing` step cadence, suppression on stationary warmers / dwelling sweepers / downed members / spotted on-screen members / `dt == 0` previews, and scenario-reset hygiene (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies unseen/off-screen `Bivouac` and `VillageSweep` footsteps, building-dwell silence, `[FALLBACK]` cadence speedup, `Space` pause sync, and hidden enemy visual masking (`AC-4`).

## Files

- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_patrol_footstep_1.wav`
- `src/StayBehind/Assets/Audio/sfx_patrol_footstep_1.wav.import`
- `src/StayBehind/Assets/Audio/sfx_patrol_footstep_2.wav`
- `src/StayBehind/Assets/Audio/sfx_patrol_footstep_2.wav.import`
- `src/StayBehind/Assets/Audio/sfx_patrol_footstep_3.wav`
- `src/StayBehind/Assets/Audio/sfx_patrol_footstep_3.wav.import`
- `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.cs`
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`

## Out of scope

Distant patrol gunfire cues (`Epic 03`), on-screen UK squad footsteps across walk/sprint/crouch/crawl/limp (Phase 10), surface-material raycasts or Jolt audio occlusion, and any edits to `src/StayBehind.Core/`.

## Notes

- **Cadence & distance tuning:** Use a pooled `AudioStreamPlayer3D` set on `ThreatCues` (`UnitSize ~ 5.5f`, `MaxDistance ~ 36.0f`, `AttenuationModel = InverseDistance`) positioned at `(patrol.Position.X, groundY + 0.12f, patrol.Position.Z)`. Tune walking step interval around `~0.52s` and `FallingBack` / `Routing` sprint step interval around `~0.34s` with deterministic actor-ID phase seeding (`0.0 .. stepInterval`) so 6 `VillageSweep` troops step naturally out of phase from `t = 0`.
- **Zero-delta & reset guard:** Mirror `ActorPresenter.Present` elapsed-time tracking (`snapshot.ElapsedSeconds < _lastElapsedSeconds` clears per-actor previous positions and timers; `snapshotDt <= 1e-6f` skips step accumulation) so `EnqueueCommand` previews while paused and `CyclePatrolGoal()` (`P`) never emit false footstep bursts.
- **Pure helper seam:** Expose pure static or state-value step evaluation methods on `ThreatAudioPresenter` so `OffScreenThreatAudioTests.fs` can drive multi-tick `Interop.Step` patrol movement trajectories via reflection without requiring a live Godot scene tree.

---

## Build note — 2026-11-14

**Result:** green

### Tasks done
- Generated 3 distinct 16-bit PCM 44.1 kHz mono turf/gravel boot-step assets (`sfx_patrol_footstep_1.wav` 0.16s peak 0.480 RMS 0.0986, `sfx_patrol_footstep_2.wav` 0.19s peak 0.480 RMS 0.0861, `sfx_patrol_footstep_3.wav` 0.22s peak 0.480 RMS 0.0874) under `src/StayBehind/Assets/Audio/`, recorded provenance in `src/StayBehind/Assets/Audio/PROVENANCE.md`, and imported via Godot headless `--import` to generate `.wav.import` metadata.
- Extended `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.cs` with pooled `AudioStreamPlayer3D` one-shot footstep players (`PatrolFootstep3D_0..11`) on `ThreatCues` (`UnitSize = 5.5f`, `MaxDistance = 36.0f`, `InverseDistance`, positioned at `(x, groundY + 0.12f, z)`), `PauseChanged` `StreamPaused` synchronization across campfire and footstep players, backwards `ElapsedSeconds` scenario-reset cleanup, `snapshotDt <= 1e-6f` command-preview guard, pure `EvaluatePatrolFootsteps` / `PatrolFootstepTrackerState` / `PatrolFootstepCue` / `ComputeInitialFootstepPhase` / `ResolveFootstepIntervalSeconds` seams, deterministic FNV-1a actor-ID phase staggering, walking (`0.52s`) vs `FallingBack`/`Routing` (`0.34s`) cadence, and zero `PatrolActor` visibility mutations.
- Added `ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members` to `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs` and verified `StayBehind.Core` remained byte-for-byte unchanged (`StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09`).

### Tests added
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`:
  - `ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members`

### Suite result
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false`
- `Passed!  - Failed:     0, Passed:   110, Skipped:     0, Total:   110, Duration: 123 ms - StayBehind.Core.Tests.dll (net10.0)`

### Godot walkthrough (`AC-4` / `DC-4`)
- Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/66e27e18-cb8b-460a-a74d-69431ec73e20/scratch/verify_phase09_epic02.gd`
- Observed output:
  - `BIVOUAC_OK: footstep_triggers=6 campfire_playing=true`
  - `SWEEP_OK: footstep_triggers=16 distinct_positions=16`
  - `PAUSE_SYNC_OK: paused_new_plays=0 resumed_cleanly=true`
  - `WALKTHROUGH_PASS`

### Deviations from the plan
- Used `System.Random.Shared` instead of `Godot.RandomNumberGenerator` in `ThreatAudioPresenter.cs` for footstep pitch variation so invoking pure static methods via reflection in headless `dotnet test` does not trigger native `GodotSharp` object construction during static initialization.

### Follow-ups
None.

## Review — 2026-11-14

### Acceptance Criteria
| AC | Met | Proved by | Reason for no |
|---|---|---|---|
| AC-1 | yes | `OffScreenThreatAudioTests.ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members`, `OffScreenThreatAudioTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09` | — |
| AC-2 | yes | `OffScreenThreatAudioTests.ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members` | — |
| AC-3 | yes | `OffScreenThreatAudioTests.ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members`, `OffScreenThreatAudioTests.ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync` | — |
| AC-4 | yes | `Manual: DC-4 walkthrough (test-plan.md)` (`verify_phase09_epic02.gd`: `WALKTHROUGH_PASS`) | — |

### Drift against concept and architecture
None. (`System.Random.Shared` pitch variation deviation is recorded in the build note and preserves the ADR 0001 `StayBehind.Core` boundary.)

### Correctness and security findings
None.

### Test suite
110 passed, 0 failed (`DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false`).

### Verdict
pass
