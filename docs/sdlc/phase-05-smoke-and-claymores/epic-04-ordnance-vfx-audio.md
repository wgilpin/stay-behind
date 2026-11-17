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
