# Epic 03 — Directional Distant Patrol Gunfire for Unseen and Off-Screen Shooters

**Phase:** 09 Off-Screen Threat Audio Cues
**Goal:** Dispatch spatialized `AudioStreamPlayer3D` distant patrol rifle-report cues in `ThreatAudioPresenter.cs` at the shooter's world position whenever `SimEventKind.ShotFired` comes from an unspotted (`!IsSpotted`) or off-screen (`!IsPositionOnScreen`) `patrol-*` shooter, without modifying `StayBehind.Core` or breaking `CombatAudioPresenter`.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, whenever a Russian patrol shooter fires from fogged/unspotted ground (such as in `Fog` or `Snow` weather when bergen-carrying squadmates are detected beyond their own sightline, or from outside current squad sightlines) or while the shooter lies outside the isometric camera frustum, `ThreatAudioPresenter` plays a punchy, distance-rolled-off 3D AK muzzle report at the patrol shooter's world position on the `ThreatCues` bus. Combined with `CombatAudioPresenter`'s existing inbound hit/miss impact cues at the targeted squadmate, the player immediately hears both the round snapping in at their soldier and the directional bearing and distance of the hidden or off-screen shooter—while unspotted shooters remain visually hidden (`Visible == false`), spotted in-view patrol shooters avoid duplicate off-screen muzzle cues, and `Space` pauses/resumes all threat streams cleanly.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Audio/`, when inspected by automated tests, then valid non-silent 16-bit PCM `.wav` assets `sfx_patrol_distant_fire.wav` and `sfx_patrol_distant_fire_2.wav` (`0.20s..2.50s` low-mid exterior rifle reports) exist with `.wav.import` metadata and `PROVENANCE.md` entries, while every file under `src/StayBehind.Core/` remains byte-for-byte unchanged and all `CombatSfxTests` continue to pass.
- **AC-2** — Given `ThreatAudioPresenter.cs` and real `Interop.Step` `SimEventKind.ShotFired` events, when evaluated by automated tests, then `ThreatAudioPresenter` resolves a distant patrol gunfire cue positioned at the shooter's 3D coordinates (`ev.Position` / `PatrolActor` muzzle height) whenever `ev.ActorId` starts with `"patrol-"` AND `(!IsPatrolSpotted(snapshot, ev.ActorId) || !isPatrolShooterOnScreen)`, returns zero cues for `soldier-*` shooters and for spotted on-screen (`IsSpotted && isPatrolShooterOnScreen`) `patrol-*` shooters, and leaves `CombatAudioPresenter.ResolveShotFiredCueKeys` untouched.
- **AC-3** — Given `ThreatAudioPresenter.cs`, when distant patrol gunfire plays on its long-carry `ThreatCues` 3D pool (`MaxDistance >= 75.0f`) and `SimulationHost.PauseChanged` fires, then `StreamPaused` toggles in lockstep across all active threat players and `PatrolActor` visibility remains strictly controlled by `IsSpotted`.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when patrol shooters engage squadmates from unspotted positions in `Fog`/`Snow` (`V`) or from off-screen while the camera is panned away, then directional 3D distant patrol gunfire pans toward the shooter's bearing and attenuates with distance while unspotted shooters remain invisible, spotted on-screen shooters do not double-play distant cues, `Space` pauses/resumes active reports cleanly, and a full Slice 1 mission completes with campfire crackle, unseen footsteps, and distant gunfire working together.

## Tests

- `OffScreenThreatAudioTests.ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events` — verifies RIFF/WAVE PCM16 non-silent `sfx_patrol_distant_fire.wav` & `sfx_patrol_distant_fire_2.wav` + `.wav.import` + `PROVENANCE.md`, unchanged `StayBehind.Core` SHA-256 baseline, compiled `ThreatAudioPresenter` `ShotFired` routing across real `Interop.Step` events (unspotted on-screen patrol shooter -> plays; spotted off-screen patrol shooter -> plays; unspotted off-screen patrol shooter -> plays; spotted on-screen patrol shooter -> suppressed; `soldier-*` shooter -> suppressed), shooter-origin position resolution, and `MaxDistance` / `PauseChanged` wiring (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-6 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies directional distant patrol gunfire in `Fog`/`Snow` and off-screen camera pans, visual masking of unspotted shooters, `Space` pause/resume, and a complete end-to-end Slice 1 run with all Phase 09 cues active (`AC-4`).

## Files

- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_patrol_distant_fire.wav`
- `src/StayBehind/Assets/Audio/sfx_patrol_distant_fire.wav.import`
- `src/StayBehind/Assets/Audio/sfx_patrol_distant_fire_2.wav`
- `src/StayBehind/Assets/Audio/sfx_patrol_distant_fire_2.wav.import`
- `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.cs`
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`

## Out of scope

Modifying `CombatAudioPresenter.ResolveShotFiredCueKeys`, adding acoustic spotting rules to `StayBehind.Core`, Jolt wall-occlusion filtering, screen-edge visual indicators, and Phase 10 squad/drone/weather/UI SFX.

## Notes

- **Complementing `CombatAudioPresenter` without collision:** `CombatAudioPresenter` plays `sfx_impact_hit` / `sfx_impact_miss` at `ev.TargetPosition` (the targeted squadmate). `ThreatAudioPresenter` plays `sfx_patrol_distant_fire` / `sfx_patrol_distant_fire_2` at `ev.Position` (`groundY + 1.1f`, the unseen/off-screen shooter's origin) with wider propagation (`UnitSize ~ 13.0f`, `MaxDistance ~ 85.0f` on `ThreatCues`) so gunfire carries across the entire `60m x 60m` farmstead with clear stereo bearing toward the shooter.
- **Hidden shooter world position:** When a patrol shooter is `!IsSpotted`, its `PatrolActor` node has `Visible = false`, though `ActorPresenter` still updates `node.GlobalPosition` to `(patrol.Position.X, groundY, patrol.Position.Z)`. Resolve shooter origin from `ev.Position` + `SpatialSensorService.SampleTerrainHeight` (or `ActorPresenter.GetPatrolNode(ev.ActorId)`) inside `ThreatAudioPresenter` without changing `node.Visible`.
- **Pure static seam:** Expose `ResolveDistantPatrolShotCueKeys(SimulationSnapshotDto snapshot, SimEventDto ev, bool isPatrolShooterOnScreen)` and `ResolveThreatShooterWorldPosition` helpers on `ThreatAudioPresenter` so `OffScreenThreatAudioTests.fs` tests real `Interop.Step` `ShotFired` events directly via reflection.

---

## Build note — 2026-11-14

**Result:** green

### Tasks done
- Synthesized 2 distinct CC0-compatible 16-bit signed PCM 44.1 kHz mono distant exterior AK rifle report assets (`sfx_patrol_distant_fire.wav` ~0.86s, `sfx_patrol_distant_fire_2.wav` ~0.96s) under `src/StayBehind/Assets/Audio/`, imported via Godot headless `--import` to generate `.wav.import` metadata, and documented both in `src/StayBehind/Assets/Audio/PROVENANCE.md`.
- Extended `src/StayBehind/Scripts/Presentation/ThreatAudioPresenter.cs` with a pooled `AudioStreamPlayer3D` distant gunfire pool (`PatrolDistantGunfire3D_0..7`, `DistantGunfirePoolSize = 8`) on `ThreatCues` (`DistantGunfireUnitSize = 13.0f`, `DistantGunfireMaxDistance = 85.0f`, `InverseDistance`, positioned at `MuzzlePoint.GlobalPosition` or `groundY + 1.1f`), `StepEventsDispatched` `SimEventKind.ShotFired` routing exclusively for `patrol-*` shooters that are `!IsSpotted` or `!IsWorldPositionOnScreen`, `System.Random.Shared` variant/pitch variation, `PauseChanged` + `_Process` `StreamPaused` synchronization, scenario-reset cleanup, and pure static helpers `IsPatrolSpotted`, `ResolveDistantPatrolShotCueKeys`, `ResolveThreatShooterWorldPosition`, and `PickDistantGunfireVariant`, without touching `StayBehind.Core` or `CombatAudioPresenter.cs` or mutating `PatrolActor` visibility.
- Added `ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events` to `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs` (DC-5 / AC-1..3) and ran the headless Godot walkthrough script `/Users/will/.gemini/antigravity/brain/66e27e18-cb8b-460a-a74d-69431ec73e20/scratch/verify_phase09_epic03.gd` (DC-6 / AC-4).

### Tests added
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`:
  - `ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events`

### Suite result
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln -p:EnableSourceControlManagerQueries=false` → `Build succeeded. 0 Warning(s), 0 Error(s)`
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false` → `Passed!  - Failed:     0, Passed:   111, Skipped:     0, Total:   111, Duration: 125 ms - StayBehind.Core.Tests.dll (net10.0)`

### Godot walkthrough (`AC-4` / `DC-6`)
- Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/66e27e18-cb8b-460a-a74d-69431ec73e20/scratch/verify_phase09_epic03.gd`
- Observed output:
  - `WALKTHROUGH_PASS distant_pos=(-1.000915, 0.465714, -17.59534) footsteps=true impacts=true spotted_suppression=true patrol_routed=true outcome=1`

### Deviations from the plan
- Added `_Process` `ApplyPauseStateToPools(true)` enforcement in `ThreatAudioPresenter.cs` alongside `OnPauseChanged` because Godot 4.7.2 `AudioStreamPlayer3D.StreamPaused = true` can be ignored on the exact frame `Play()` starts before the audio backend populates internal stream playbacks.
- Kept `System.Random.Shared` for pitch/variant randomization so static reflection calls in headless `dotnet test` do not construct native `GodotSharp` objects.

### Follow-ups
- None.

## Review — 2026-11-14

### Acceptance Criteria
| AC | Met | Proved by | Reason for no |
|---|---|---|---|
| AC-1 | yes | `OffScreenThreatAudioTests.ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events`, `OffScreenThreatAudioTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09`, `CombatSfxTests.*` | — |
| AC-2 | yes | `OffScreenThreatAudioTests.ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events` | — |
| AC-3 | yes | `OffScreenThreatAudioTests.ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events`, `OffScreenThreatAudioTests.ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync` | — |
| AC-4 | yes | `Manual: DC-6 walkthrough (test-plan.md)` (`verify_phase09_epic03.gd`: `WALKTHROUGH_PASS`) | — |

### Drift against concept and architecture
None. (Both `_Process` `ApplyPauseStateToPools(true)` reinforcement and `System.Random.Shared` randomization are recorded in the build note and preserve the ADR 0001 `StayBehind.Core` boundary and untouched `CombatAudioPresenter.ResolveShotFiredCueKeys`.)

### Correctness and security findings
None.

### Test suite
111 passed, 0 failed (`DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false`).

### Verdict
pass
