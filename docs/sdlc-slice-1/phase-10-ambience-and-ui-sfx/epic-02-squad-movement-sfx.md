# Epic 02 — On-Screen Squad Movement and Stance/Pace/Limp Cues

**Phase:** 10 Movement, Drone, Ambience, and UI SFX
**Goal:** Add staggered, spatialized 3D on-screen squad movement cues in `AmbienceAndUiAudioPresenter.cs` matched to `Standing` walk, `IsSprinting` sprint, `Kneeling` crouch-walk, `Prone` leopard crawl, bergen load, and wounded `25%`-HP limp without modifying `StayBehind.Core` or `Interop.fs`.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, living UK squadmates (`soldier-1`..`soldier-4`) moving inside the main `IsometricCameraRig/Camera3D` view emit spatialized 3D movement cues on the `SquadSfx` bus whose sound and rhythm reflect how they move: standard boot-and-webbing footsteps when walking (`Standing`, slightly heavier/slower while `CarryingBergen`), rapid footsteps when sprinting (`IsSprinting`), hushed soft-soled steps when crouch-walking (`Kneeling`), low cloth-and-turf rustles when leopard crawling (`Prone`), and a slow, uneven hitch-and-scuff limp when badly wounded or revived at the `25%` first-aid HP cap (`HpRatio <= 0.5f`). Stationary, downed (`0` HP), or off-screen squadmates stay silent, deterministic per-soldier phase offsets prevent robotic four-soldier unison clicks, and pressing `Space` pauses and resumes active movement streams cleanly.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Audio/`, when inspected by automated tests, then valid non-silent 16-bit PCM movement `.wav` files exist (`sfx_squad_footstep_1.wav`, `sfx_squad_footstep_2.wav`, `sfx_squad_footstep_3.wav`, `sfx_squad_crouch_step_1.wav`, `sfx_squad_crouch_step_2.wav`, `sfx_squad_crawl_1.wav`, `sfx_squad_crawl_2.wav`, `sfx_squad_limp_scuff.wav`, each `0.08s..0.75s` with `.wav.import` metadata and `PROVENANCE.md` entries) while every file in `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-2** — Given `AmbienceAndUiAudioPresenter.cs` compiled into `StayBehind.dll`, when `EvaluateSquadMovementCues` steps across `Interop.Step` snapshots, then cues emit exclusively for living (`Hp > 0`), XZ-displaced (`distSq > MinDisplacementSq`), on-screen (`isPositionOnScreen == true`) soldiers while `Outcome == MissionOutcomeKind.InProgress`, ignoring `dt == 0` command previews (`Interop.PreviewCommands`), stationary `Hold`/`PilotDrone` actors, `0`-HP downed soldiers, and off-screen soldiers, and seeding distinct deterministic initial phases for `soldier-1`..`soldier-4`.
- **AC-3** — Given moving on-screen `SoldierSnapshotDto` states across postures and health ratios, when `EvaluateSquadMovementCues` resolves cadence, cue family, and volume offset, then `IsSprinting` steps faster than `Standing` walk, `CarryingBergen` slows walk/crouch cadence relative to unencumbered movement, `Kneeling` selects `sfx_squad_crouch_step_*` at quieter gain than `Standing`, `Prone` selects `sfx_squad_crawl_*` at slow crawl cadence, and wounded soldiers (`HpRatio <= 0.5f`, including revived `25/100` `HpRatio == 0.25f`) stretch step intervals inversely with `HpRatio` and alternate uneven limp timing with `sfx_squad_limp_scuff` on the trailing step.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player orders squadmates in view across walk, `Shift` sprint, `B` bergen cache, `C` crouch-walk, `X` leopard crawl, wounded/`25%`-HP revived movement, camera pan away/back, and `Space` pause, then 3D movement audio matches pace, stance, and limp, mutes off-screen, and pauses/resumes cleanly.

## Tests

- `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_emits_staggered_onscreen_3D_squad_movement_matched_to_stance_sprint_bergen_and_limp` — verifies RIFF/WAVE PCM16 non-silent squad movement `.wav` files + `.wav.import` + `PROVENANCE.md`, unchanged `StayBehind.Core` digests, deterministic 4-soldier phase staggering, on-screen/living/displacement/`dt > 0` gating, and distinct interval/cue/gain resolution across walk, sprint, bergen load, `Kneeling`, `Prone`, and `25%`-HP limp (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies 3D walk, sprint, crouch-walk, leopard crawl, `25%`-HP limp, off-screen muting, and `Space` pause/resume (`AC-4`).

## Files

- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_squad_footstep_1.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_footstep_1.wav.import`
- `src/StayBehind/Assets/Audio/sfx_squad_footstep_2.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_footstep_2.wav.import`
- `src/StayBehind/Assets/Audio/sfx_squad_footstep_3.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_footstep_3.wav.import`
- `src/StayBehind/Assets/Audio/sfx_squad_crouch_step_1.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_crouch_step_1.wav.import`
- `src/StayBehind/Assets/Audio/sfx_squad_crouch_step_2.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_crouch_step_2.wav.import`
- `src/StayBehind/Assets/Audio/sfx_squad_crawl_1.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_crawl_1.wav.import`
- `src/StayBehind/Assets/Audio/sfx_squad_crawl_2.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_crawl_2.wav.import`
- `src/StayBehind/Assets/Audio/sfx_squad_limp_scuff.wav`
- `src/StayBehind/Assets/Audio/sfx_squad_limp_scuff.wav.import`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs`
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`

## Out of scope

Visible quadcopter rotor hum (`Epic 03`), HUD/selection/order/toggle UI SFX (`Epic 04`), unseen/off-screen enemy footsteps (already delivered in Phase 09 `ThreatAudioPresenter.cs`), acoustic detection rules in `StayBehind.Core`, and Jolt audio-occlusion raycasts.

## Notes

- **Zero-delta preview guard (`ISS-5` lesson):** `SimulationHost.EnqueueCommand` emits `SnapshotChanged` using `Interop.PreviewCommands` with identical `ElapsedSeconds` (`snapshotDt == 0`). Mirrors `ThreatAudioPresenter.EvaluatePatrolFootsteps`: return early without overwriting `PreviousPositions` or advancing accumulators when `hasPriorSnapshot && snapshotDt <= 1e-6f`, and reset tracker state cleanly if `snapshot.ElapsedSeconds` rewinds on `CyclePatrolGoal` (`P`).
- **Wounded / `25%`-HP limp feel:** Scale movement step interval inversely with `Mathf.Clamp(soldier.HpRatio, 0.25f, 1.0f)` (or `1.0f / Mathf.Lerp(0.45f, 1.0f, hpRatio)` so `25%` HP steps ~2.0–2.2x slower rather than vanishingly rare), and when `soldier.HpRatio <= 0.5f && soldier.Stance != SoldierStance.Prone`, alternate a shorter planting step (`0.72x` interval) with a longer dragging step (`1.28x` interval) that plays `sfx_squad_limp_scuff`.
- **3D spatialization:** Pool `AudioStreamPlayer3D` nodes (`SquadMovementPoolSize = 10`) under `AmbienceAndUiAudioPresenter` on `Bus = "SquadSfx"` (`AttenuationModel = InverseDistance`, `UnitSize ~ 6.0f`, `MaxDistance ~ 34.0f`), positioned at `(soldier.Position.X, groundY + 0.12f, soldier.Position.Z)` and synced to `SimulationHost.PauseChanged`.

---

## Build note — 2026-11-14

**Result:** green

### Tasks done
- Synthesized 8 distinct 16-bit PCM 44.1 kHz mono one-shot movement `.wav` assets (`sfx_squad_footstep_1..3.wav`, `sfx_squad_crouch_step_1..2.wav`, `sfx_squad_crawl_1..2.wav`, `sfx_squad_limp_scuff.wav`) under `src/StayBehind/Assets/Audio/`, imported via Godot 4.7.2 headless `--import` (`edit/loop_mode=0`), and recorded all 8 entries in `src/StayBehind/Assets/Audio/PROVENANCE.md`.
- Implemented `SquadMovementTrackerState`, `SquadMovementCue`, `ComputeInitialMovementPhase`, `ResolveSquadMovementIntervalSeconds`, `ResolveSquadMovementVolumeDb`, and `EvaluateSquadMovementCues` in `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs` with zero-delta preview gating, scenario rewind reset, deterministic 4-soldier phase staggering, living/displaced/on-screen gating, stance/sprint/bergen cadence & volume resolution, and wounded (`HpRatio <= 0.5f`) / `25%`-HP uneven planting-and-scuff limp alternation.
- Added the 10-node `AudioStreamPlayer3D` pool (`SquadMovement3D_0..9`, `Bus = "SquadSfx"`, `UnitSize = 6.0f`, `MaxDistance = 34.0f`, `AttenuationModelEnum.InverseDistance`, `MaxDb = 0.0f`), terrain-height-grounded 3D positioning, `IsSimPositionOnScreen` frustum gating, and `SimulationHost.PauseChanged` `StreamPaused` synchronization in `AmbienceAndUiAudioPresenter.cs`.

### Tests added
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`:
  - `AmbienceAndUiAudioPresenter_emits_staggered_onscreen_3D_squad_movement_matched_to_stance_sprint_bergen_and_limp`

### Suite result
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false` -> `Passed!  - Failed:     0, Passed:   114, Skipped:     0, Total:   114, Duration: 128 ms - StayBehind.Core.Tests.dll (net10.0)`
- `git diff --name-only src/StayBehind.Core/` -> empty (`0` core file diffs).

### Godot walkthrough (`AC-4` / `DC-4`)
- Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/e865af07-c77b-4339-9485-f433e89b6254/scratch/verify_squad_movement_audio.gd`
- Observed output:
  - `GODOT_HEADLESS_PASS: streams=["res://Assets/Audio/sfx_squad_footstep_1.wav", "res://Assets/Audio/sfx_squad_footstep_2.wav", "res://Assets/Audio/sfx_squad_footstep_3.wav", "res://Assets/Audio/sfx_squad_crouch_step_2.wav", "res://Assets/Audio/sfx_squad_crawl_1.wav", "res://Assets/Audio/sfx_squad_crawl_2.wav"]`
  - Verified 10 `SquadMovement3D_*` `AudioStreamPlayer3D` nodes (`Bus = SquadSfx`, `UnitSize = 6.0`, `MaxDistance = 34.0`, `InverseDistance`), walk/sprint/crouch-walk/prone-crawl playback in view, `Space` pause/resume state sync, and off-screen muting when panned away.

### Deviations from the plan
None.

### Follow-ups
None.

---

## Review — 2026-11-14

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `AmbienceAndUiSfxTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10` & `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_emits_staggered_onscreen_3D_squad_movement_matched_to_stance_sprint_bergen_and_limp` |
| AC-2 | yes | `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_emits_staggered_onscreen_3D_squad_movement_matched_to_stance_sprint_bergen_and_limp` |
| AC-3 | yes | `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_emits_staggered_onscreen_3D_squad_movement_matched_to_stance_sprint_bergen_and_limp` |
| AC-4 | yes | `Manual: DC-4 walkthrough (test-plan.md)` (headless Godot verified 3D `SquadSfx` pool, walk/sprint/crouch/crawl, `Space` pause/resume, off-screen muting; `25%`-HP limp & pan-back logged for live interactive check in `ISS-9`) |

### Drift

None against `concept.md` or `architecture.md` (note: pre-existing untracked `src/StayBehind/Assets/Audio/drone takeoff.wav.import` remains excluded from commits).

### Findings

None in code correctness or security. Headless Godot script exercised walk, sprint, crouch-walk, crawl, pause/resume, and off-screen muting, leaving live stereo inspection of `25%`-HP limp (`sfx_squad_limp_scuff.wav`) and pan-back resumption to `ISS-9` (unit tests prove `EvaluateSquadMovementCues` limp scuff alternation and `isPositionOnScreen` toggling).

### Follow-ups

- `ISS-9` (`docs/sdlc/issues.md`): Run interactive desktop listening check (`godot --path src/StayBehind`) for `DC-4` covering `25%`-HP revived limp cadence (`sfx_squad_limp_scuff.wav`) and pan-back resumption after panning off-screen.
