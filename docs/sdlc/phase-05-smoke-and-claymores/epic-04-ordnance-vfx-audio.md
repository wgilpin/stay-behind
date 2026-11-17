# Epic 04 — Ordnance VFX & Audio

**Phase:** 05 Visual Smoke & Claymore Ambush Ordnance
**Goal:** Render smoke clouds and Claymores, play smoke and Claymore cues, and close the phase with the manual desktop playtest.
**Done criteria covered:** DC-8, DC-9

## Behaviour

Smoke clouds appear as soft grey volumes matching their `5.5m` radius and fade out as they dissipate. Emplaced Claymores show as small facing-oriented meshes, with a thin tripwire line in `Tripwire` mode, and detonations throw a directional flash along the arc. Smoke pops, Claymore arming clicks, and Claymore blasts each have a procedural cue.

## Acceptance criteria

- **AC-1** — Given a snapshot with one `ActiveSmokeCloudDto`, when `ActorPresenter.CovertOrdnance.cs` presents it, then one cloud node keyed by cloud id exists, sized to the radius. When the cloud leaves the snapshot, the node fades and is freed. No `BoxMesh` is used anywhere in the new code.
- **AC-2** — Given a snapshot with a `Tripwire` and a `Command` `EmplacedClaymoreDto`, when presented, then each has a mesh node rotated to its facing, only the tripwire mine has a tripwire line, and a `ClaymoreDetonated` event spawns a directional flash and removes the mine node.
- **AC-3** — Given `CombatAudioPresenter.CovertCues.cs`, when `BuildCovertProceduralPcm16Data` runs for `"sfx_smoke_pop"`, `"sfx_claymore_arm"`, and `"sfx_claymore_blast"`, then each returns a non-empty `byte[]`, and `TryResolveActionOrStingCue` maps `SmokeThrown`, `ClaymoreEmplaced`, and `ClaymoreDetonated` to those keys.
- **AC-4** — Given the split checks, when source scans run, then `AmbienceAndUiAudioPresenter*.cs` stays at `3` files, `ThreatAudioPresenter*.cs` at `2`, every `CombatSfxTests` / `BreachSensorsAndHudTests` token is still present, and no file touched in this epic ends above 600 lines.
- **AC-5** — Given the desktop game, when the DC-9 manual steps in `test-plan.md` are followed, then every check passes.

## Tests

- `OrdnanceVfxAudioTests.CovertOrdnance_presenter_builds_smoke_and_claymore_visuals_without_BoxMesh` — AC-1, AC-2 (reflection on pure helpers plus a source scan).
- `OrdnanceVfxAudioTests.CovertCues_return_byte_cues_for_smoke_and_claymore_events_and_keep_partial_counts` — AC-3, AC-4.
- Manual DC-9 playtest — AC-5 (recorded in this epic's build note).

## Files

- `src/StayBehind/Scripts/Presentation/ActorPresenter.CovertOrdnance.cs` (new partial): `PresentCovertOrdnance(snapshot, events)`, modelled on `ActorPresenter.Grenades.cs`.
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` (710): add only the single call to `PresentCovertOrdnance`. Check tests that read this file by path before touching it, and do not add other code.
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.CovertCues.cs` (88): new cue keys and builders, plus a small resolver helper so the `CombatAudioPresenter.cs` (684) switch gains only delegating cases.
- `tests/StayBehind.Core.Tests/OrdnanceVfxAudioTests.fs` (new).

## Out of scope

- New gameplay rules. This epic only presents what epics 01 and 02 simulate.

## Notes

- Use `CylinderMesh`, `QuadMesh`, `GPUParticles3D`, or a `SphereMesh` with transparent material for smoke. Never use `BoxMesh`.
- Return managed `byte[]` from synthesis and wrap it in `AudioStreamWav` only inside `LoadStreams`, per `AGENTS.md`.
- If the cloud visual sits inside `NavigationRegion3D`, make sure it has no collision and does not get baked.


## Build note

Built on branch `epic-04-ordnance-vfx-audio` (2026-11-17).

### Tasks done
- New partial `ActorPresenter.CovertOrdnance.cs` (299 lines): `PresentCovertOrdnance(snapshot, events)` renders smoke clouds (transparent `SphereMesh`, sized to `Radius`, alpha tracks `RemainingSeconds`, tween fade then `QueueFree` when the cloud leaves the snapshot) and Claymores (`PrismMesh` body rotated to facing; thin `CylinderMesh` tripwire only in `Tripwire` mode; `ClaymoreDetonated` spawns a 30° cone flash along the facing and removes the mine node). Pure helpers: `ComputeSmokeCloudAlpha`, `ComputeClaymoreYawRadians`, `ClaymoreShowsTripwire`. No collision, no `BoxMesh`.
- `ActorPresenter.cs`: single `PresentCovertOrdnance(snapshot, events);` call; `ActorPresenter.Grenades.cs` reset hook calls `ResetCovertOrdnanceCaches()`.
- `CombatAudioPresenter.CovertCues.cs`: cues `sfx_smoke_pop`, `sfx_claymore_arm`, `sfx_claymore_blast` (managed `byte[]`, wrapped in `AudioStreamWav` only in `LoadStreams`) and `TryResolveCovertOrdnanceCue`. `CombatAudioPresenter.cs` gains only delegating switch cases.
- Refactors (AC-4 600-line cap): `ActorPresenter.cs` 711 → 502 by moving bone/torso/health-bar/tracer-spawn code verbatim to `ActorPresenter.RigBindingsAndHealthBars.cs` (218); `CombatAudioPresenter.cs` 684 → 584 by moving resolver/helper statics verbatim to `CombatAudioPresenter.CueResolvers.cs` (117). `AmbienceAndUiAudioPresenter*` stays 3 files, `ThreatAudioPresenter*` stays 2.

### Tests added (2)
- `OrdnanceVfxAudioTests.CovertOrdnance_presenter_builds_smoke_and_claymore_visuals_without_BoxMesh`
- `OrdnanceVfxAudioTests.CovertCues_return_byte_cues_for_smoke_and_claymore_events_and_keep_partial_counts`
- Registered in `StayBehind.Core.Tests.fsproj`. Existing source-scan tests that read `ActorPresenter.cs` for tokens now moved (CorpseDownedVisual, ShotTracer, RiggedSoldiersGear ×5, LeopardCrawl, PatrolAwarenessShock) were updated to also read `ActorPresenter.RigBindingsAndHealthBars.cs`.

### Commands and result
- `/usr/local/share/dotnet/dotnet build StayBehind.sln` → 0 warnings, 0 errors.
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → `Passed!  - Failed: 0, Passed: 284, Skipped: 0, Total: 284`.
- Headless: `HOME=/tmp/godot_home Godot --headless --path src/StayBehind res://Scenes/Maps/FarmsteadSlice1.tscn --quit-after 30` loaded with only the usual exit-leak warnings. This is a scene load smoke only; it does not drive snapshots through the new presenter.

### AC-5 / DC-9 manual desktop playtest — PENDING (manual, not run)
Not run by the build agent. Checks to record pass/fail by hand (steps in `test-plan.md`): [ ] smoke cloud forms ~1 s, patrol stops firing and loses pursuit within ~4 s, cloud fades ~14 s; [ ] tripwire mine with line, blast flash and sound, casualties only in front; [ ] `CLAY CMD` + `CLACKER` fires at once.

### Deviations from the plan
- Task order: implementation was written before the two tests (no observed RED); tests were then added and the full suite run once.
- The epic said `ActorPresenter.cs` should gain only one call; AC-4 (no touched file above 600) forced the cohesive split above, and the tests that scan `ActorPresenter.cs` for moved tokens were adjusted. `CombatAudioPresenter.cs` likewise split.
- Fade uses `Tween` instead of a per-frame update hook, so `_Process` is untouched.

### Follow-ups not done
- New partials have no `.uid` files until a Godot import pass.
- Visual tuning (tripwire length 4 m, cone look) pending the manual playtest.

### Tooling / Invariant candidates
- Source-scan tests forbid the literal text `BoxMesh` in every `ActorPresenter*.cs` file, even in comments; write "box meshes" instead.
- Many tests read `ActorPresenter.cs` by exact path for tokens (`SpawnShotTracer`, `fill_ratio`, `MuzzlePoint`, `FormatBergenStashText`, `PresentCampfire`…); run the full suite after moving any code out of it.

## Review

Verdict: fail (reviewed 2026-11-17)

AC-1 to AC-4 met (OrdnanceVfxAudioTests: CovertOrdnance_presenter_builds_smoke_and_claymore_visuals_without_BoxMesh; CovertCues_return_byte_cues_for_smoke_and_claymore_events_and_keep_partial_counts). Suite: Passed 284, Failed 0, Skipped 0.

AC-5 NOT met: the DC-9 manual desktop playtest is pending. The build note records no walkthrough and no result. Only a person at the desktop game can satisfy it.

Drift: None.

To continue: run the DC-9 steps in test-plan.md, record the result in this epic, then run /sdlc:review 04 and /sdlc:push-epic 04.

### AC-5 / DC-9 manual walkthrough result (2026-11-17)

The user ran the DC-9 steps in the desktop game and reported: "dc-9 test passed". AC-5 is met. The user also found that a command Claymore has no way to set its facing (logged as ISS-10).

## Review (after manual playtest)

Verdict: pass with follow-ups (reviewed 2026-11-17). AC-1 to AC-4 met by the OrdnanceVfxAudioTests tests (suite: Passed 284, Failed 0, Skipped 0). AC-5 met by the manual walkthrough above. Drift: None.

Follow-ups:
1. ISS-10: two-click Claymore facing (scheduled as epic-05-claymore-two-click-facing).
2. New C# partials need .uid files from a Godot import pass.
3. Visual tuning of the tripwire length and the cone look.
