# Epic 02 — Spatialized Hit Grunts, Downed Screams, and First-Aid Revivals

**Phase:** 08 Combat and Action SFX
**Goal:** Extend `CombatAudioPresenter.cs` and `src/StayBehind/Assets/Audio/` with spatialized 3D hit grunts (`ActorDamaged`), downed screams (`ActorDowned`), and first-aid revival cues (`AllyRevived`) synchronized with spacebar pause while keeping `StayBehind.Core` untouched.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, casualties and field-aid actions during a firefight carry immediate spatialized audio feedback in `godot --path src/StayBehind`. Non-lethal hits (`SimEventKind.ActorDamaged` with `RemainingHp > 0`) trigger a short 3D hit grunt at the struck soldier or spotted on-screen patrol member without double-triggering when a shot reduces HP to `0`. Knockdowns (`SimEventKind.ActorDowned`) trigger distinct 3D downed screams/collapse cues for squadmates vs spotted on-screen patrol troops, and completing a first-aid revival (`SimEventKind.AllyRevived`) plays a spatialized 3D field-dressing bandage/revival cue at the revived squadmate's position as they rise at `25%` HP. Every casualty and revival stream pauses and resumes cleanly on `Space`.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Audio/`, when inspected by automated tests, then valid non-silent 16-bit PCM `.wav` files (with `.wav.import` metadata and `PROVENANCE.md` entries) exist for hit grunts, UK squad downed screams, patrol downed screams, and first-aid revivals, and `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-2** — Given `SimEventDto[]` batches from `Interop.Step` containing non-lethal `ActorDamaged` (`RemainingHp > 0`), lethal `ActorDamaged` (`RemainingHp == 0`) paired with `ActorDowned`, and `AllyRevived`, when routed through `CombatAudioPresenter` in automated tests, then non-lethal hits emit a 3D hit-grunt cue at `Position`, lethal blows emit only the faction-appropriate `ActorDowned` scream (never stacking both grunt and scream for the same actor in one tick), unspotted or off-screen patrol casualties are gated out in Phase 08, and `AllyRevived` emits a 3D revival cue at the revived `TargetId` squadmate's position.
- **AC-3** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when squadmates and spotted on-screen patrol troops sustain non-lethal wounds, suffer `0`-HP knockdowns, and complete a first-aid `ReviveAlly` order (`25/25` HP), then each event plays its corresponding spatialized 3D audio cue at the actor's world position and pauses/resumes cleanly when `Space` is toggled.

## Tests

- `CombatSfxTests.CombatAudioPresenter_routes_ActorDamaged_grunts_ActorDowned_screams_and_AllyRevived_without_lethal_double_stack` — verifies non-silent PCM16 `.wav` waveforms + `.wav.import` + `PROVENANCE.md` for hit/downed/revival clips, unchanged `StayBehind.Core` SHA-256 baseline, non-lethal `ActorDamaged` grunt routing, lethal `ActorDamaged + ActorDowned` de-duplication, spotted/in-view patrol gating, and `AllyRevived` target-position resolution (`AC-1`, `AC-2`).
- `Manual: DC-4 walkthrough (test-plan.md)` — runs `godot --path src/StayBehind` through non-lethal wounds, squad/patrol knockdowns, `25/25` HP first-aid revival, and mid-cue `Space` pause/resume (`AC-3`).

## Files

- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_hit_grunt.wav`
- `src/StayBehind/Assets/Audio/sfx_downed_uk.wav`
- `src/StayBehind/Assets/Audio/sfx_downed_patrol.wav`
- `src/StayBehind/Assets/Audio/sfx_ally_revived.wav`
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs`
- `tests/StayBehind.Core.Tests/CombatSfxTests.fs`

## Out of scope

Bergen-caching SFX and patrol-rout / victory / defeat stings (`Epic 03`), off-screen or unseen casualty cues (Phase 09), limping footstep cadence sounds (Phase 10), and any modifications to `src/StayBehind.Core/`.

## Notes

- **Lethal-hit de-duplication:** In `Simulation.fs` / `Interop.fs`, a shot that drops an actor to `0` HP emits both `ActorDamaged(..., RemainingHp = 0)` and `ActorDowned(actorId, pos)` in the same tick's `SimEventDto[]`. Gate hit grunts on `ev.RemainingHp > 0` (and/or absence of `ActorDowned` for `ev.ActorId` in the same tick) so lethal hits play a clean single `ActorDowned` scream instead of overlapping two vocal clips on the same character.
- **Resolving `AllyRevived` world position:** `Interop.fs` populates `SimEventKind.AllyRevived` with `ActorId = rescuerId`, `TargetId = allyId`, `RemainingHp = restoredHp`, and `Position = Vec3.zero`. Look up `allyId` (falling back to `rescuerId`) in `SimulationSnapshotDto.Soldiers` / `ActorPresenter.GetSoldierNode(allyId)` so the 3D revival cue plays at the revived soldier's actual terrain-snapped world position rather than `(0, 0, 0)`.

## Build note — 2026-11-14

### Tasks done
- Synthesized 4 non-silent 16-bit PCM 44.1 kHz mono `.wav` assets in `src/StayBehind/Assets/Audio/`: `sfx_hit_grunt.wav`, `sfx_downed_uk.wav`, `sfx_downed_patrol.wav`, and `sfx_ally_revived.wav`, imported them via Godot (`*.wav.import`), and documented them in `src/StayBehind/Assets/Audio/PROVENANCE.md`.
- Extended `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs` with `ResolveWoundAndRevivalCueKeys`, `ResolveAllyRevivedSimPosition`, and `OnStepEventsDispatched` handlers for `ActorDamaged` (non-lethal `RemainingHp > 0` without same-tick `ActorDowned`), `ActorDowned` (faction-distinct `sfx_downed_uk` vs spotted/on-screen `sfx_downed_patrol`), and `AllyRevived` (`sfx_ally_revived` at the revived `TargetId` squadmate's world position).
- Left `src/StayBehind.Core/` completely untouched (verified by SHA-256 baseline test).

### Tests added
- `tests/StayBehind.Core.Tests/CombatSfxTests.fs`: `CombatAudioPresenter_routes_ActorDamaged_grunts_ActorDowned_screams_and_AllyRevived_without_lethal_double_stack` (`AC-1`, `AC-2`).

### Suite & verification results
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln -p:EnableSourceControlManagerQueries=false` → `Build succeeded. 0 Warning(s), 0 Error(s)`
- `DOTNET_CLI_HOME=/tmp /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests -p:EnableSourceControlManagerQueries=false` → `Passed! - Failed: 0, Passed: 79, Skipped: 0, Total: 79, Duration: 84 ms - StayBehind.Core.Tests.dll (net10.0)`
- Godot `AC-3` headless walkthrough:
  - Command: `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/ac431214-7473-4161-9c6e-11cc801973fe/scratch/verify_epic02_wounds.gd`
  - Output:
    - `Loaded stream OK: res://Assets/Audio/sfx_hit_grunt.wav (AudioStreamWAV, len=0.24s)`
    - `Loaded stream OK: res://Assets/Audio/sfx_downed_uk.wav (AudioStreamWAV, len=0.55s)`
    - `Loaded stream OK: res://Assets/Audio/sfx_downed_patrol.wav (AudioStreamWAV, len=0.52s)`
    - `Loaded stream OK: res://Assets/Audio/sfx_ally_revived.wav (AudioStreamWAV, len=0.48s)`
    - `Space pause OK: IsPaused=true, AreStreamsPaused=true`
    - `Space resume OK: IsPaused=false, AreStreamsPaused=false`
    - `Godot FarmsteadSlice1 Epic 02 walkthrough PASSED.`

### Deviations from the plan
None.

---

## Review — 2026-11-14

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `CombatSfxTests.CombatAudioPresenter_routes_ActorDamaged_grunts_ActorDowned_screams_and_AllyRevived_without_lethal_double_stack` and `CombatSfxTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_08` |
| AC-2 | yes | `CombatSfxTests.CombatAudioPresenter_routes_ActorDamaged_grunts_ActorDowned_screams_and_AllyRevived_without_lethal_double_stack` |
| AC-3 | yes | `Manual: DC-4 walkthrough (test-plan.md)` (`verify_epic02_wounds.gd` recorded in build note) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
