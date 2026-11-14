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
