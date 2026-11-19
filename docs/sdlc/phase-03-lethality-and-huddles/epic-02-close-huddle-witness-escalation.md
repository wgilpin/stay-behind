# Epic 02 — Close-Huddle & Cone-LOS Witness Escalation

**Phase:** 03 Local Unseen First-Shot Lethality & Close-Huddle Protection
**Goal:** Snap any living patrol mate within `5.5m` XZ or with active unobstructed cone LOS to a shot/dropping comrade straight to `Awareness = 1.0` (`SeekingRadioCover`) without leaking an unseen shooter's position, and wire living patrol-mate cone sightline sampling in `SpatialSensorService.Sightlines.cs`.
**Done criteria covered:** DC-3, DC-4, DC-5, DC-6

## Behaviour

Tight 2–3 man sentry huddles can no longer be solo-plinked one by one with subsonic rifles or melee: when a comrade is hit or drops within `5.5m`, or inside another guard's active vision cone with unobstructed LOS, every surviving witness snaps straight to `Awareness = 1.0` (`Engaging`) and enters `SeekingRadioCover` on the same tick (anchoring on the comrade's position unless they actually see the shooter). Coordinating a simultaneous multi-operator sync-shot drops the entire huddle on the same tick with zero surviving witnesses and QRF still `Dormant`, while isolated sentries more than `5.5m` away and facing away or behind cover stay unalerted.

## Acceptance criteria

- **AC-1** — Given two sentries `patrol-1` and `patrol-2` standing `<= 5.5m` apart (e.g. `4.5m`, facing away from both each other and the shooter), when a single operator hits or downs `patrol-1` with a subsonic (`.22 LR` / `9mm`) or melee (`DaggerFs`) attack, then `patrol-2` snaps immediately on the same tick to `Awareness = 1.0`, `Posture = Engaging`, `AlarmPhase = SeekingRadioCover` (when `EnableQrfTimer` and QRF is `Dormant`), with `KnownThreatPosition` anchored at `patrol-1`'s position rather than the unseen shooter's position.
- **AC-2** — Given `patrol-2` is `> 5.5m` away from `patrol-1` (e.g. `12m`) and facing `patrol-1` inside its active forward/peripheral vision cone with unobstructed `(patrol-2, patrol-1)` LOS (`HasLineOfSight = true`), when `patrol-1` is hit or downed by an unseen shot, then `patrol-2` snaps immediately to `Awareness = 1.0` (`Posture = Engaging`, `SeekingRadioCover`); if `(patrol-2, patrol-1)` LOS is blocked (`HasLineOfSight = false`) or `patrol-2` is facing away (blind arc), then `patrol-2` stays `Patrolling` (`Awareness = 0.0`).
- **AC-3** — Given two sentries huddled `3.0m` apart and two unseen operators issuing simultaneous `Attack` orders on the same tick (sync-shot), when `Interop.Step` runs, then both sentries are downed on the same tick with zero surviving witnesses and QRF remains `Dormant`.
- **AC-4** — Given a `SimulationSnapshotDto` with living and downed/escaped patrol members, when `SpatialSensorService.SelectLivingPatrolMateSightlinePairs(snapshot)` is called via reflection on `StayBehind.dll`, then it returns only living non-escaped `(observer, comrade)` pairs (`observer.Id != comrade.Id`) where the comrade is within `EffectiveSightRange` and inside the observer's active vision cone (`AiVision.isTargetInPatrolVisionCone`), and `SpatialSensorService.Sightlines.cs` raycasts those pairs against `TerrainLayer | ObstacleLayer` in `SampleSightlines`.
- **AC-5** — Given all Phase 03 changes are in place, when file-size and Godot-free checks run, then `SimulationAmbush.fs < 400` lines, `SimulationPatrolAlert.fs < 400` lines, `SimulationSoldiers.fs < 600` lines, `Simulation.fs < 600` lines, `SpatialSensorService.Sightlines.cs < 600` lines, and `StayBehind.Core` has zero `Godot` references.

## Tests

- `LocalAmbushAndHuddleTests.Close_huddle_mate_within_5_5m_snaps_to_Awareness_1_and_SeekingRadioCover_without_leaking_unseen_shooter` — proves AC-1 (subsonic `.22 LR`, `9mm`, and `DaggerFs` hits/kills within `5.5m` snap surviving mate to `Awareness = 1.0`, `SeekingRadioCover`, and `KnownThreatPosition = comradePos`).
- `LocalAmbushAndHuddleTests.Cone_LOS_witness_beyond_5_5m_escalates_while_facing_away_occluded_and_sync_volley_leave_no_alerted_witness` — proves AC-2 and AC-3 (active cone LOS at `12m` escalates; occluded LOS or facing away at `12m` stays `Patrolling`; same-step 2-operator sync-shot on a `3m` huddle leaves QRF `Dormant`).
- `LocalAmbushAndHuddleTests.SpatialSensorService_selects_and_raycasts_living_patrol_mate_cone_sightline_pairs` — proves AC-4 via `StayBehindAssemblyContext` reflection on `StayBehind.dll` and source check on `SpatialSensorService.Sightlines.cs`.
- `LocalAmbushAndHuddleTests.Phase03_ambush_and_sensor_files_respect_line_caps_and_zero_Godot_refs` — proves AC-5.
- `AmbushLethalityAndAlertTests` (updated) — updates Part 1a/1b close-cluster subsonic/melee spacing (`> 5.5m` between patrol-1 and patrol-2, outside vision cone) so isolated subsonic/melee chain kills remain tested alongside close-huddle escalation.

## Files

- `src/StayBehind.Core/SimulationAmbush.fs` (add `CloseHuddleWitnessRadiusMeters = 5.5f` and `applyCloseHuddleWitnessEscalation`)
- `src/StayBehind.Core/Simulation.fs` (call `SimulationAmbush.applyCloseHuddleWitnessEscalation` after `applyAcousticEvents` and before `prepareAlarmPhases`)
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs` (add `PatrolMateSightlinePair`, `SelectLivingPatrolMateSightlinePairs`, and mate raycasting in `SampleSightlines`)
- `tests/StayBehind.Core.Tests/LocalAmbushAndHuddleTests.fs` (add AC-1..AC-5 tests)
- `tests/StayBehind.Core.Tests/AmbushLethalityAndAlertTests.fs` (update superseded `0.5m` / `0.2m` close-cluster chain test spacing)

## Out of scope

- Changing `Ai.MateAlertRadius` (`14.0f`) used for loud gunfire contact shock and completed corpse discovery mate alerts.
- Adding new `PatrolAlarmPhase` cases or audio cues (reuses Phase 02's `SeekingRadioCover` → `TransmittingRadio` → `"sfx_radio_call"` pipeline automatically).
- Editing `.tscn` scenes or patrol spawn coordinates.

## Notes

- Call `applyCloseHuddleWitnessEscalation` only for shots where `hit = true` (a missed shot that doesn't strike or drop a comrade should not trigger a close-huddle drop witness, though loud gunfire is still handled by `applyAmbushContactShock` and suppressed crack by `applyNonLoudAcousticEvents`).
- Because `SimulationRadioAlarm.prepareAlarmPhases` runs right after `prepareRunnersAndFallback` in `Simulation.fs`, any living non-QRF patrol member whose `Awareness` is set to `1.0f` and `Posture = Engaging` with `AlarmPhase = NoAlarm` is automatically transitioned into `SeekingRadioCover` on the same tick when `EnableQrfTimer && QrfWaveState = Dormant`.
- When determining `KnownThreatPosition` for a close-huddle/cone-LOS witness: check `AiVision.canPatrolMemberSeeSoldier` against the shooter first; only use `shooterPos` if the witness actually sees the shooter, otherwise use `targetPos` (the struck comrade's position) so unseen snipers are never telepathically revealed.
- Keep `SelectLivingPatrolMateSightlinePairs` pure (taking only `SimulationSnapshotDto`, using `AiVision.isTargetInPatrolVisionCone`) so `StayBehindAssemblyContext` reflection tests can invoke it without a live Godot `SceneTree`.

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Added `CloseHuddleWitnessRadiusMeters = 5.5f` and `applyCloseHuddleWitnessEscalation` to `src/StayBehind.Core/SimulationAmbush.fs`: any living non-routing/non-engaging patrol mate (`Awareness < 1.0f`) within `5.5m` XZ or with unobstructed cone LOS (`HasLineOfSight = true` and `AiVision.isTargetInPatrolVisionCone`) to a hit/downed comrade snaps immediately to `Awareness = 1.0f`, `Posture = Engaging`, anchoring `KnownThreatPosition` to the shooter only when `AiVision.canPatrolMemberSeeSoldier` is true and otherwise to the struck comrade's position.
- Wired `SimulationAmbush.applyCloseHuddleWitnessEscalation` in `src/StayBehind.Core/Simulation.fs` right after `applyAcousticEvents` and before `prepareRunnersAndFallback` / `prepareAlarmPhases` (feeding `SeekingRadioCover` on the same tick when `EnableQrfTimer && QrfWaveState = Dormant`).
- Added `PatrolMateSightlinePair`, `SelectLivingPatrolMateSightlinePairs(SimulationSnapshotDto)`, and eye-to-eye `TerrainLayer | ObstacleLayer` raycasting in `SampleSightlines` in `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs`.
- Added AC-1..AC-5 tests in `tests/StayBehind.Core.Tests/LocalAmbushAndHuddleTests.fs` (including `StayBehindAssemblyContext` reflection against `StayBehind.dll` and line-cap verification for `SpatialSensorService.Sightlines.cs`).
- Updated superseded close-cluster spacing in `tests/StayBehind.Core.Tests/AmbushLethalityAndAlertTests.fs` (Part 1a/1b `> 5.5m` mate separation) and separated pre-kill comrade positions outside the `5.5m` huddle witness radius in three legacy Phase 02 corpse-discovery test setups (`CorpseDiscoveryTests.fs` and `RadioAlarmChainTests.fs`).

### Tests added

- `tests/StayBehind.Core.Tests/LocalAmbushAndHuddleTests.fs`:
  - `Close_huddle_mate_within_5_5m_snaps_to_Awareness_1_and_SeekingRadioCover_without_leaking_unseen_shooter`
  - `Cone_LOS_witness_beyond_5_5m_escalates_while_facing_away_occluded_and_sync_volley_leave_no_alerted_witness`
  - `SpatialSensorService_selects_and_raycasts_living_patrol_mate_cone_sightline_pairs`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   387, Skipped:     0, Total:   387, Duration: 10 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Also updated three Phase 02 corpse-discovery test setups (`tests/StayBehind.Core.Tests/CorpseDiscoveryTests.fs` lines 173 & 362 and `tests/StayBehind.Core.Tests/RadioAlarmChainTests.fs` line 69) whose fixtures had placed `patrol-1` within `5.0m` (`<= 5.5m`) of `patrol-2` when silently killed, which now triggers `5.5m` close-huddle witness escalation before corpse inspection can occur.
- `LocalAmbushAndHuddleTests.Close_huddle_mate_within_5_5m_snaps_to_Awareness_1_and_SeekingRadioCover_without_leaking_unseen_shooter` places the seen shooter at `28.0m` (`23.5m` from `patrol-2`, beyond `Combat.DefaultWeaponRange = 22.0f` and within `EffectiveSightRange = 28.0f`) so `patrol-2` demonstrates `IsSeekingRadioCover = true` with `KnownThreatPosition = shooterPos` without immediately firing a loud patrol shot that starts QRF `Countdown` and clears `SeekingRadioCover`.

### Follow-ups

- None.

### Tooling / Invariant candidates

- **Pre-kill spacing for corpse-discovery tests:** Tests asserting later undiscovered-corpse discovery (`CorpseDiscoveryTests`, `RadioAlarmChainTests`) must kill `patrol-1` outside `5.5m` XZ and outside living mates' unobstructed vision cones (or reposition `corpse-patrol-1` afterward), because live `<= 5.5m` or cone-visible kills escalate witnesses straight to `Awareness = 1.0` (`SeekingRadioCover`).

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `LocalAmbushAndHuddleTests.Close_huddle_mate_within_5_5m_snaps_to_Awareness_1_and_SeekingRadioCover_without_leaking_unseen_shooter` |
| AC-2 | yes | `LocalAmbushAndHuddleTests.Cone_LOS_witness_beyond_5_5m_escalates_while_facing_away_occluded_and_sync_volley_leave_no_alerted_witness` |
| AC-3 | yes | `LocalAmbushAndHuddleTests.Cone_LOS_witness_beyond_5_5m_escalates_while_facing_away_occluded_and_sync_volley_leave_no_alerted_witness` |
| AC-4 | yes | `LocalAmbushAndHuddleTests.SpatialSensorService_selects_and_raycasts_living_patrol_mate_cone_sightline_pairs` |
| AC-5 | yes | `LocalAmbushAndHuddleTests.Phase03_ambush_and_sensor_files_respect_line_caps_and_zero_Godot_refs` |

### Drift

None.

### Findings

- `src/StayBehind.Core/Simulation.fs` is at `598` lines (`< 600` cap, passes AC-5); future additions to `Simulation.fs` will require extracting a helper first.

### Follow-ups

None.
