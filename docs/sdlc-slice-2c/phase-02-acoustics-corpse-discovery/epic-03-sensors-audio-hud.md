# Epic 03 — `.22 LR` & Corpse Sightlines, Suppressed Audio/Tracers & Stealth HUD

**Phase:** 02 Three-Tier Acoustics, Armour & Corpse Discovery
**Goal:** Wire `75m` `.22 LR` and undiscovered-corpse Jolt sightlines in `SpatialSensorService.Sightlines.cs`, weapon-tier audio cues in `CombatAudioPresenter.cs`, subsonic/dagger tracer suppression in `ActorPresenter`, and armour/investigation/check-in indicators in `ActorPresenter` and `TacticalHud`.
**Done criteria covered:** DC-6

## Behaviour

In live 3D raids, `SpatialSensorService.Sightlines.cs` widens `ComputePairSightlineEnvelope` to `75.0f` (weather-scaled) whenever a soldier carries or equips `PrimaryWeaponKind.Suppressed22Lr`, and samples `(patrol.Id, corpseNode.Id)` Jolt raycasts against `TerrainLayer | ObstacleLayer` for every living non-escaped patrol and undiscovered `Corpse` node within `EffectiveSightRange` so walls and hedgerows genuinely hide bodies until a sentry has a clear sightline. `CombatAudioPresenter` distinguishes outbound weapon shots without overloading `ResolveShotFiredCueKeys`—playing `"sfx_rifle_uk"` for unsuppressed `5.56mm`/`5.45mm` rifles while resolving distinct procedural/loaded cues for `Suppressed556` cracks, subsonic `.22 LR`/`9mm` shots, F-S dagger strikes, and corpse/check-in site alerts. `ActorPresenter` suppresses bright bullet tracers on `SubsonicSilent` and `MeleeSilent` attacks and displays patrol `[ARMOUR]` / `[INVESTIGATING]` and undiscovered-corpse check-in countdown tags, mirrored in `TacticalHud`'s patrol/QRF status readout.

## Acceptance criteria

- **AC-1** — Given a `SimulationSnapshotDto` where `soldier-2` has `PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr` and `soldier-4` has `PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556`, when `SpatialSensorService.ComputePairSightlineEnvelope` and undiscovered-corpse sightline filtering run, then `soldier-2`'s envelope reaches `>= 75.0f` in clear weather (exceeding `soldier-4`'s `30m–43m` envelope) and undiscovered `Corpse` nodes within `EffectiveSightRange` are selected for `(patrol.Id, corpseNode.Id)` raycasting while discovered corpses and containers are skipped.
- **AC-2** — Given `ShotFired` events from soldiers wielding `Unsuppressed556`, `Suppressed556`, `Suppressed22Lr`, `Sidearm9mm`, and `DaggerFs`, when `CombatAudioPresenter.ResolveShotFiredCueKeys(snapshot, ev, isPatrolShooterOnScreen)` is invoked via reflection (`GetMethod("ResolveShotFiredCueKeys", Public | Static)` with no parameter types), then unsuppressed rifles return `["sfx_rifle_uk"]` (preserving `CombatSfxTests`), `Suppressed556`, subsonic `.22 LR`/`9mm`, and `DaggerFs` each resolve distinct covert cue keys backed by valid loaded/procedural `AudioStream`s, `AmbienceAndUiAudioPresenter*.cs` remains `3` files, and `ThreatAudioPresenter*.cs` remains `2` files.
- **AC-3** — Given `ShotFired` events across all acoustic tiers and snapshots containing `IsArmoured` / `Investigating` patrols, undiscovered corpses with `CheckInRemainingSeconds`, and an active `SiteRadioConfirmRemainingSeconds` window, when `ActorPresenter` and `TacticalHud` formatting/tracer helpers run, then bright bullet tracers are suppressed for `SubsonicSilent` and `MeleeSilent` attacks (while preserved for supersonic rifles), actor/corpse labels show `[ARMOUR]`, `[INVESTIGATING]`, and check-in countdowns, `TacticalHud` surfaces active check-in / radio-confirm status, every `.cs` file stays `< 750` lines with zero `BoxMesh`, and headless Godot loads `RaidHost.tscn`, `FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`, and `TacticalHud.tscn` cleanly.

## Tests

- `StealthSensorsAndAudioTests.SpatialSensorService_expands_22lr_envelope_to_75m_and_filters_undiscovered_corpse_sightlines` — proves AC-1 (`ComputePairSightlineEnvelope` for `.22 LR` vs. `5.56mm`, weather scaling, and undiscovered-corpse pair selection).
- `StealthSensorsAndAudioTests.CombatAudioPresenter_resolves_distinct_acoustic_tier_cues_without_overloads_or_partial_count_drift` — proves AC-2 (single `ResolveShotFiredCueKeys` reflection lookup, `"sfx_rifle_uk"` backwards compatibility, distinct suppressed/subsonic/dagger/corpse cues, `3`/`2` partial-file invariants).
- `StealthSensorsAndAudioTests.ActorPresenter_and_TacticalHud_suppress_silent_tracers_and_format_armour_investigating_and_checkin_status` — proves AC-3 (tracer gating, patrol `[ARMOUR]`/`[INVESTIGATING]` + corpse check-in labels, `TacticalHud` stealth status text, `< 750` lines, zero `BoxMesh`, plus headless Godot `--script` scene/import check).

## Files

- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs`
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.RigAndTracers.cs` (tracer gating + patrol status suffix; do **not** bloat `ActorPresenter.cs` at `738L`)
- `src/StayBehind/Scripts/Presentation/ActorPresenter.PatrolAndProps.cs` (or `LootInteractablePresenter.cs` for undiscovered corpse check-in label)
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs`
- `tests/StayBehind.Core.Tests/StealthSensorsAndAudioTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)

## Out of scope

- Quiet fence/door breaching and POI chunk `.tscn` upgrades (Phase 03).
- Timed PE8 / silent thermite VFX and audio (Phase 04).
- Visual smoke clouds and Claymore directional cones (Phase 05).

## Notes

- **Never overload `CombatAudioPresenter.ResolveShotFiredCueKeys`:** `CombatSfxTests.fs:207` and `OffScreenThreatAudioTests.fs:699` call `presenterType.GetMethod("ResolveShotFiredCueKeys", BindingFlags.Public | BindingFlags.Static)` without parameter types, which throws `AmbiguousMatchException` if overloaded (`AGENTS.md`). Inspect `snapshot.Soldiers` (matching `ev.ActorId`) inside the existing 3-parameter `ResolveShotFiredCueKeys(SimulationSnapshotDto, SimEventDto, bool)`.
- **Procedural vs. `.wav` streams:** Synthesizing lightweight PCM `AudioStreamWav` buffers in code (or importing `.wav` files via `Godot --headless --path src/StayBehind --import` per `AGENTS.md`) ensures `_streams` contains every new cue key during headless checks without missing-resource errors.
- **File-size & partial invariants:** Do not add lines to `ActorPresenter.cs` (`738L`); put helper methods on `ActorPresenter.RigAndTracers.cs` (`544L`) or `ActorPresenter.PatrolAndProps.cs` (`477L`). Do not add new `AmbienceAndUiAudioPresenter*.cs` (`3` files) or `ThreatAudioPresenter*.cs` (`2` files) partials.

---

## Build note — 2026-11-17

**Result:** green

### Tasks done

- Widened `SpatialSensorService.ComputePairSightlineEnvelope` in `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs` to `75.0f * Weather.sightMultiplier(snapshot.Weather)` for `PrimaryWeaponKind.Suppressed22Lr`, added `SelectUndiscoveredCorpseSightlinePairs`, and sampled `(patrol.Id, corpseNode.Id)` Jolt raycasts against `TerrainLayer | ObstacleLayer`.
- Updated `CombatAudioPresenter.ResolveShotFiredCueKeys` in `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs` without overloading to return distinct cues for `Suppressed556`, `Suppressed22Lr`, `Sidearm9mm`, and `DaggerFs` while preserving `"sfx_rifle_uk"` for unsuppressed `5.56mm`/`5.45mm`, routed `CorpseDiscovered` / `CheckInMissed` alerts via `TryResolveActionOrStingCue`, and synthesized valid PCM16 `AudioStreamWav` buffers (`BuildCovertProceduralPcm16Data` + `HasLoadedCueStream`).
- Added `ActorPresenter.ShouldSpawnShotTracer` in `src/StayBehind/Scripts/Presentation/ActorPresenter.RigAndTracers.cs` to suppress bright bullet tracers on `SubsonicSilent` and `MeleeSilent` attacks, updated `ActorPresenter.PatrolAndProps.cs` / `ActorPresenter.cs` (`FormatPatrolStatusSuffixCore`, `FormatPatrolNodeStatusSuffix`) and `LootInteractablePresenter.cs` to surface `[ARMOUR]`, `[INVESTIGATING]`, and undiscovered-corpse `[CHK Ns]` tags, and updated `TacticalHud.Formatting.cs` / `TacticalHud.Panels.cs` / `TacticalHud.BannersAndWiring.cs` to display patrol investigation/armour/check-in and `QRF: RADIO CONFIRM Ns` readouts.

### Tests added

- `tests/StayBehind.Core.Tests/StealthSensorsAndAudioTests.fs`:
  - `SpatialSensorService_expands_22lr_envelope_to_75m_and_filters_undiscovered_corpse_sightlines`
  - `CombatAudioPresenter_resolves_distinct_acoustic_tier_cues_without_overloads_or_partial_count_drift`
  - `ActorPresenter_and_TacticalHud_suppress_silent_tracers_and_format_armour_investigating_and_checkin_status`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → `Passed!  - Failed:     0, Passed:   258, Skipped:     0, Total:   258, Duration: 318 ms - StayBehind.Core.Tests.dll (net10.0)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/263cfe53-ca70-4042-8af6-4c7cc6f985b8/scratch/verify_epic03.gd` → `VERIFY_EPIC03_OK: scenes=4 cues=7` (exit code 0; `RaidHost.tscn`, `FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`, `TacticalHud.tscn` loaded and all 7 cue streams verified).

### Deviations from the plan

- Synthesized procedural PCM16 cue buffers via pure managed `CombatAudioPresenter.BuildCovertProceduralPcm16Data` (wrapped into `AudioStreamWav` inside `LoadStreams()`) so xUnit reflection tests verify non-silent audio buffers without instantiating native Godot `AudioStreamWav` objects outside the Godot runtime.
- Replaced the body of `FormatPatrolStatusSuffix` in `ActorPresenter.cs` with a 1-line delegation to `FormatPatrolStatusSuffixCore` in `ActorPresenter.PatrolAndProps.cs` and kept the `ShouldSpawnShotTracer` / `FormatPatrolNodeStatusSuffix` calls inline in `ActorPresenter.cs`, shrinking `ActorPresenter.cs` from `738` to `710` lines while preserving `ShotTracerTests` and `PatrolAwarenessShockTests` source scans.
- `test-plan.md` summarized DC-6 under a single combined test name, whereas the epic spec defined three distinct tests (one per AC) in `StealthSensorsAndAudioTests.fs`.

### Follow-ups

None.

### Tooling / Invariant candidates

- Keep procedural audio synthesis helpers returning managed `byte[]` PCM buffers rather than `Godot.AudioStreamWav` so `StayBehind.Core.Tests` reflection suites can validate cue generation without crashing on uninitialized native Godot objects.

---

## Review — 2026-11-17

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `StealthSensorsAndAudioTests.SpatialSensorService_expands_22lr_envelope_to_75m_and_filters_undiscovered_corpse_sightlines` |
| AC-2 | yes | `StealthSensorsAndAudioTests.CombatAudioPresenter_resolves_distinct_acoustic_tier_cues_without_overloads_or_partial_count_drift` |
| AC-3 | yes | `StealthSensorsAndAudioTests.ActorPresenter_and_TacticalHud_suppress_silent_tracers_and_format_armour_investigating_and_checkin_status` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
