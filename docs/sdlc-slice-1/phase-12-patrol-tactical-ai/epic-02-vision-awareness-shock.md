# Epic 02 — Directional Vision Cones, Gradual Awareness, and Contact Shock

**Phase:** 12 Patrol Goals, Awareness, and Fallback AI
**Goal:** Give Russian patrol members `Facing`-based directional vision cones, gradual `Awareness` (`0.0..1.0`) buildup and decay, and RNG-staggered gunshot contact-shock delays toward rough gunshot origins.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, patrol members detect squadmates through directional vision cones aligned to each enemy's `Facing` vector rather than instant `360°` omniscient sight. Squadmates in the primary forward cone (`cosAngle >= 0.35`) are detected out to `effectiveSoldierDetectionRange` with distance-scaled gradual `Awareness` (`0.0..1.0`) buildup (near-instant when standing upright at close range `<= 10m` dead-ahead, `~0.8s–2.5s` at mid/long range or stealth stances), squadmates in the peripheral cone (`-0.25 <= cosAngle < 0.35`) have reduced detection range (`0.55x`) and slower awareness gain (`0.45x`), and squadmates behind a patrol member's rear blind arc (`cosAngle < -0.25`) remain unseen outside a `2.5m` close-proximity radius; `Awareness` decays smoothly toward `0.0` when line of sight is broken before reaching `1.0`. When the squad opens fire from ambush while patrol members are unalerted (`Awareness < 1.0`), all living patrol members alert (`Awareness = 1.0`), record a deterministic RNG-jittered rough gunshot origin (`KnownThreatPosition`), and suffer RNG-staggered contact shock (`ShockRemainingSeconds` in `~0.6s..1.6s`, plus extra flinch if hit), ducking/turning toward the rough gunshot origin and holding return fire until each individual's shock timer expires.

## Acceptance criteria

- **AC-1** — Given a patrol member on a tactical goal (`Bivouac` or `VillageSweep`) with known `Facing`, when a living soldier has unobstructed LOS in the rear blind arc (`cosAngle < -0.25`) at `> 2.5m`, then `Awareness` stays `0.0` and the patrol remains `Patrolling`; when in the peripheral cone (`-0.25 <= cosAngle < 0.35`), detection range scales by `0.55x` and awareness gain slows relative to an identical soldier in the primary forward cone (`cosAngle >= 0.35`).
- **AC-2** — Given an unalerted patrol member observing a soldier inside its vision cone at mid/long range, when stepped across partial exposure ticks and then hidden behind cover before `Awareness` reaches `1.0`, then `Awareness` rises above `0.0` without triggering `Engaging` or gunfire and decays back toward `0.0` once LOS breaks; when exposure continues until `Awareness >= 1.0`, the patrol member transitions to `Engaging`, sets `KnownThreatPosition`, and alerts nearby patrol mates.
- **AC-3** — Given unalerted patrol members (`Patrolling`, `Awareness < 1.0`) when a squadmate fires a shot (`ShotFired`), then living patrol members transition to alerted combat state with `Awareness = 1.0`, receive deterministic RNG-staggered `ShockRemainingSeconds > 0.0` (`~0.6s..1.6s`, longer if hit directly) and a rough jittered `KnownThreatPosition` near the shooter, orient `Facing` toward `KnownThreatPosition`, fire zero return shots while `ShockRemainingSeconds > 0.0`, and resume firing individually as each member's shock expires.
- **AC-4** — Given `SpatialSensorService`, `ActorPresenter`, and `SquadRoe` compromised checks (`Ai.isSquadCompromised`), when patrol members build awareness or enter contact shock, then `WeaponsTight` holds squad fire while patrol `Awareness < 1.0` and `Posture = Patrolling`, `SpatialSensorService` matches directional/awareness engagement parity without premature pursuit lock, and `ActorPresenter` reflects shocked/alerted facing and posture cleanly while legacy `WaypointPatrol` tests remain green.

## Tests

- `PatrolAwarenessShockTests.Directional_vision_cones_detect_in_front_reduce_peripheral_range_and_blind_rear_approaches` — proves forward, peripheral (`0.55x` range), rear blind-arc (`> 2.5m` undetected), and `<= 2.5m` close-proximity detection rules (`AC-1`).
- `PatrolAwarenessShockTests.Gradual_awareness_accumulates_under_exposure_decays_when_hidden_and_alerts_at_threshold` — proves gradual `0.0 -> 1.0` buildup, decay on broken LOS without false engagement, and `Engaging` transition at `1.0` (`AC-2`).
- `PatrolAwarenessShockTests.Ambush_gunfire_triggers_RNG_staggered_contact_shock_and_turns_patrol_toward_rough_gunshot_origin` — proves deterministic staggered `ShockRemainingSeconds` across patrol members, jittered `KnownThreatPosition` facing, suppressed return fire during shock, and staggered recovery fire (`AC-3`).
- `PatrolAwarenessShockTests.SpatialSensorService_and_ActorPresenter_sync_patrol_facing_and_awareness_state` — proves `WeaponsTight` uncompromised silence below `1.0` awareness, `SpatialSensorService` cone/awareness parity, and `MovementNavigationRegressionTests` / `SquadRoeTests` compatibility (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PatrolAwarenessShockTests.fs`
- `tests/StayBehind.Core.Tests/MovementNavigationRegressionTests.fs`

## Out of scope

`SensorSnapshot.NearbyCover` cover-scramble movement (Epic 03) and `60 HP` two-hit durability, `2+` casualty fallback-and-regroup, and `100%` full-wipe extraction (Epic 04).

## Notes

- Keep legacy `PatrolGoalKind.WaypointPatrol` (`CreatePatrolAiScenario`, `CreateSurvivalScenario`, `CreateCombatScenario`, and struct-default custom `Slice1ScenarioConfigDto` test fixtures with `PatrolGoal = WaypointPatrol`) using immediate cone-free spotting unless tactical awareness is active (`Bivouac`, `VillageSweep`, or explicit config flag) so Phase 02–11 unit tests (`PatrolAiRoutTests.fs`, `SquadRoeTests.fs`, `CombatSfxTests.fs`) pass without changing their intent.
- Update `MovementNavigationRegressionTests.Patrol_sensor_seam_prevents_Engaging_to_Patrolling_velocity_dropout_and_obstacle_shadow_oscillation` if `DefaultSlice1Config()` (`Bivouac`) requires awareness buildup at `30m`, seeding or stepping `patrol-5` to `Awareness = 1.0` before testing the `1/60s` LOS-drop navigation transition.
- Expose `Awareness`, `ShockRemainingSeconds`, `HasKnownThreat`, and `KnownThreatPosition` on `PatrolMemberSnapshotDto` so Epic 03 `SpatialSensorService.SampleNearbyCover` can align candidate cover slots directly against `KnownThreatPosition`.


---

## Build note — 2026-11-14

**Result:** green

### Tasks done

- Added `Awareness`, `ShockRemainingSeconds`, and `KnownThreatPosition` to `PatrolMemberState` in `src/StayBehind.Core/Domain.fs` and initialized them in `Simulation.createScenario`.
- Exposed `Awareness`, `ShockRemainingSeconds`, `HasKnownThreat`, and `KnownThreatPosition` on `PatrolMemberSnapshotDto` in `src/StayBehind.Core/Interop.fs` (`Interop.ToSnapshot`).
- Implemented directional vision cone geometry (`ForwardConeCosThreshold = 0.35f`, `PeripheralConeCosThreshold = -0.25f`, `PeripheralRangeMultiplier = 0.55f`, `RearCloseProximityRadius = 2.5f`), distance/stance/cone-scaled awareness gain and decay (`AwarenessDecayPerSecond = 0.35f`), mate alerting (`MateAlertRadius = 14.0f`), and goal-aware `isSquadCompromisedForGoal` in `src/StayBehind.Core/Ai.fs`.
- Wired gradual awareness buildup/decay, mate alerting, deterministic RNG-staggered ambush contact shock (`0.60s..1.60s` + `0.45s` hit flinch) with jittered `KnownThreatPosition` (`1.5m..4.5m` clamped within `0.45x` shooter distance), ducking/facing toward `KnownThreatPosition`, and suppressed return fire during shock in `src/StayBehind.Core/Simulation.fs` (preserving immediate cone-free spotting for legacy `PatrolGoalKind.WaypointPatrol`).
- Synced `SpatialSensorService.cs` (`IsPatrolDetectingSoldier`, awareness/engagement guards on `_patrolPursuitExpiries` pursuit lock and `SampleNavSteers`, and shock movement hold) and `ActorPresenter.cs` (`FormatPatrolStatusSuffix`, shocked facing override, and `KnownThreatPosition` threat orientation).
- Updated `MovementNavigationRegressionTests.Patrol_sensor_seam_prevents_Engaging_to_Patrolling_velocity_dropout_and_obstacle_shadow_oscillation` to seed `patrol-5` at `Awareness = 1.0f` facing `soldier-4`, and set `PatrolGoal = PatrolGoalKind.WaypointPatrol` on legacy Phase 04/11 stance/crawl test fixtures (`SoldierStanceTests.fs`, `LeopardCrawlTests.fs`) that copied `DefaultSlice1Config()`.

### Tests added

- `tests/StayBehind.Core.Tests/PatrolAwarenessShockTests.fs`:
  - `PatrolAwarenessShockTests.Directional_vision_cones_detect_in_front_reduce_peripheral_range_and_blind_rear_approaches`
  - `PatrolAwarenessShockTests.Gradual_awareness_accumulates_under_exposure_decays_when_hidden_and_alerts_at_threshold`
  - `PatrolAwarenessShockTests.Ambush_gunfire_triggers_RNG_staggered_contact_shock_and_turns_patrol_toward_rough_gunshot_origin`
  - `PatrolAwarenessShockTests.SpatialSensorService_and_ActorPresenter_sync_patrol_facing_and_awareness_state`

### Suite result

`/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln && /usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests`
`Passed!  - Failed:     0, Passed:    98, Skipped:     0, Total:    98, Duration: 88 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Updated `SoldierStanceTests.createStanceScenario` and `LeopardCrawlTests.createCrawlScenario` / `countPatrolHits` (Phase 04/11 stance detection-range and prone-cover tests that copy `Interop.DefaultSlice1Config()`) to explicitly specify `PatrolGoal = PatrolGoalKind.WaypointPatrol`, because Epic 01 changed `DefaultSlice1Config()` to `Bivouac` and those legacy tests assert immediate 0.25s/0.30s spotting at 24m or in stealth stances without changing any test assertions.

### Follow-ups

- None.

## Review — 2026-11-14

**Verdict:** pass

### Pass 1 — Conformance
- AC-1: `PatrolAwarenessShockTests.Directional_vision_cones_detect_in_front_reduce_peripheral_range_and_blind_rear_approaches` — verified (`Forward`, `0.55x` `Peripheral`, `> 2.5m` rear blind arc, `<= 2.5m` close proximity).
- AC-2: `PatrolAwarenessShockTests.Gradual_awareness_accumulates_under_exposure_decays_when_hidden_and_alerts_at_threshold` — verified (partial buildup without premature fire, decay on broken LOS, `1.0` alert transition and mate alert radius).
- AC-3: `PatrolAwarenessShockTests.Ambush_gunfire_triggers_RNG_staggered_contact_shock_and_turns_patrol_toward_rough_gunshot_origin` — verified (deterministic RNG-staggered shock + hit flinch, jittered `KnownThreatPosition` facing, suppressed return fire while shocked, staggered recovery).
- AC-4: `PatrolAwarenessShockTests.SpatialSensorService_and_ActorPresenter_sync_patrol_facing_and_awareness_state` (+ legacy test goal preservation in `SoldierStanceTests.fs`, `LeopardCrawlTests.fs`, `MovementNavigationRegressionTests.fs`) — verified (`WeaponsTight` silence below `1.0`, `SpatialSensorService.IsPatrolDetectingSoldier`, `ActorPresenter.FormatPatrolStatusSuffix` / facing guards).
- Suite: `Passed!  - Failed:     0, Passed:    98, Skipped:     0, Total:    98, Duration: 154 ms - StayBehind.Core.Tests.dll (net10.0)`

### Pass 2 — Drift
None. `StayBehind.Core` stays pure F# using `DeterministicRng`, DTOs stay snapshot-driven and backwards-compatible, and no Epic 03/04 mechanics were added.

### Pass 3 — Correctness & Security
None. `classifyVisionCone` guards zero-length vectors, `List.take newEventCount` isolates same-tick squad `ShotFired` events cleanly, shock timers cool monotonically before fire/move evaluation, and `ActorPresenter.ApplyActorStateVisuals` pairs `CrouchRigOffsetY` with `preferExplicitFacing` when shocked.

### Follow-ups
None.
