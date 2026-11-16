# Epic 01 — Broken-Patrol Off-Map Runners

**Phase:** 03 Patrol Runners, Parish Alert, and QRF Scatter
**Goal:** Add broken-patrol off-map runner AI (`EnablePatrolRunners`, `RunningOffMap` → `PatrolRetreatExit` → `EscapedOffMap` / `RunnerEscaped`), runner interception vs. escape, and 3D/HUD runner presentation while preserving Slice 1 last-man-fighting tests.
**Done criteria covered:** DC-1, DC-2, DC-7

## Behaviour

After this epic, during campaign raids (`EnablePatrolRunners = true`), Russian patrols no longer fight robotically to the last man when shattered. Once casualties break active patrol strength (`>= 1` casualty and either `<= 1` active survivor left or `>= 70%` of `InitialPatrolCount` downed/escaped), remaining alerted survivors break from cover, hold fire, and sprint (`RunningOffMap`) along the navmesh toward `PatrolRetreatExit` (`Vec3(0.0f, 0.0f, -26.0f)` on `FarmsteadSlice1`). The squad can still gun down fleeing runners on the way out (spawning their corpse loot as normal); any runner who reaches `DefaultRunnerEscapeRadius` (`2.0m`) of `PatrolRetreatExit` alive transitions to `EscapedOffMap`, disappears from the 3D field without dropping a corpse, appends to `EscapedRunnerIds`, and emits `RunnerEscaped`.

## Acceptance criteria

- **AC-1** — Given a `SimulationState` with `EnablePatrolRunners = true` and `InitialPatrolCount >= 2`, when patrol casualties reduce active (`Hp > 0 && Posture <> EscapedOffMap`) patrol count to `<= 1` or total casualties/escapes reach `>= 70%` of `InitialPatrolCount`, any remaining living alerted patrol member (`Awareness >= 1.0` or `Posture` in `Engaging | FallingBack`) enters `Posture = RunningOffMap`, clears `Cover`, sets `Stance = Standing` and `MoveTarget = Some PatrolRetreatExit`, holds fire, and moves at `RunnerSpeedMultiplier` (`1.30x` `BaseMoveSpeed`).
- **AC-2** — Given a `RunningOffMap` patrol member with `Hp > 0` before reaching `DefaultRunnerEscapeRadius` (`2.0m`) of `PatrolRetreatExit`, squad autonomous fire and `OrderAttackTarget` continue targeting them; reducing their `Hp` to `0` emits `ActorDowned`, spawns their `Corpse` `LootNode` at their position, and emits zero `RunnerEscaped` event.
- **AC-3** — Given a `RunningOffMap` patrol member with `Hp > 0` who enters `DefaultRunnerEscapeRadius` (`2.0m`) of `PatrolRetreatExit`, `Simulation.step` transitions them to `Posture = EscapedOffMap` (non-targetable by squad fire and excluded from sightline spotting), appends their `ActorId` once to `SimulationState.EscapedRunnerIds`, emits `SimEvent.RunnerEscaped(patrolId, position)`, spawns no corpse `LootNode`, and sets `IsPatrolRouted = true` (`PatrolRouted` emitted once) as soon as zero active (`Hp > 0 && Posture <> EscapedOffMap`) patrol members remain.
- **AC-4** — Given `SpatialSensorService.cs`, `FogOfWarRenderer.cs` / `ActorPresenter.cs`, and `TacticalHud.cs`, `TryResolvePatrolNavTarget` steers `PatrolPostureKind.RunningOffMap` to `snapshot.PatrolRetreatExit`, `ActorPresenter` plays sprint locomotion with suffix `" [RUNNER!]"` for `RunningOffMap` and hides/disables collider for `EscapedOffMap`, and `TacticalHud.FormatPatrolStatusText` surfaces `[RUNNER FLEEING]` while any runner is fleeing and `[ESCAPED: N]` when `EscapedRunnerIds.Length > 0`.
- **AC-5** — Given legacy Slice 1 constructors (`CreatePatrolAiScenario`, `CreateCombatScenario`, `CreateSurvivalScenario`, and `DefaultSlice1Config`), `EnablePatrolRunners` defaults to `false` so `4/6` and `5/6` patrol casualties continue fighting in `PatrolPostureKind.Engaging` until `100%` wipe.

## Tests

- `PatrolRunnersTests.Broken_campaign_patrol_breaks_cover_sprints_toward_PatrolRetreatExit_and_can_be_eliminated_for_corpse_loot` — proves `AC-1` and `AC-2`.
- `PatrolRunnersTests.Survivor_crossing_PatrolRetreatExit_emits_RunnerEscaped_hides_without_corpse_and_marks_patrol_routed` — proves `AC-3`.
- `PatrolRunnersTests.ActorPresenter_SpatialSensorService_and_TacticalHud_surface_RunningOffMap_and_hide_EscapedOffMap` — proves `AC-4`.
- `PatrolRunnersTests.Legacy_Slice1_scenarios_keep_EnablePatrolRunners_false_preserving_last_survivor_combat` — proves `AC-5` (`DC-7`) alongside `PatrolAiRoutTests` and `PatrolFallbackWipeTests`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PatrolRunnersTests.fs`

## Out of scope

QRF countdown timer and `0:00` scatter (`Epic 02`), and `ParishAlert` / `HideoutCompromise` persistence and patrol scaling (`Epic 03`).

## Notes

- Exclude `EscapedOffMap` patrol members from `SpatialSensorService.SampleNearbyCover`, `Ai.selectNearestSpottedPatrolTarget`, `Ai.tryGetEngageableTarget`, and `ActorPresenter` visibility so escaped runners cleanly leave tactical play without mutating `InitialPatrolCount`.
- Keep all existing `SimulationSnapshotDto` constructor overloads in `Interop.fs` chaining cleanly so earlier Slice 1 and Phase 01–02 tests compile unchanged.
- Never write `"GodotSharp"` or `"open Godot"` anywhere in `src/StayBehind.Core/*.fs` (even in comments).

## Build note — 2026-11-15

- Tasks done:
  - Added `RunningOffMap` and `EscapedOffMap` to `Domain.PatrolPosture`, `RunnerEscaped` to `Domain.SimEvent`, `EnablePatrolRunners` to `Domain.ScenarioConfig` / `Domain.SimulationState` / `Interop.Slice1ScenarioConfigDto` / `Interop.SimulationSnapshotDto`, and `EscapedRunnerIds` to `Domain.SimulationState` / `Interop.SimulationSnapshotDto`.
  - Added `Ai.RunnerSpeedMultiplier` (`1.30f`) and excluded `EscapedOffMap` patrol members from `Ai.tryGetEngageableTarget`, `Ai.selectNearestSpottedPatrolTargetWhere`, and `Ai.isSquadCompromisedForGoal`.
  - Added `Simulation.DefaultRunnerEscapeRadius` (`2.0f`), implemented runner break trigger (`EnablePatrolRunners = true`, `InitialPatrolCount >= 2`, `>= 1` downed, and `active <= 1` or `>= 70%` broken), `RunningOffMap` sprint toward `PatrolRetreatExit`, targetability until reaching escape radius, `EscapedOffMap` transition, `RunnerEscaped` event, `EscapedRunnerIds` tracking, and `PatrolRouted` once zero active patrol remain, while keeping legacy Slice 1 constructors with `EnablePatrolRunners = false` and enabling runners in `Operation.beginRaid`.
  - Updated `SpatialSensorService.cs` (`TryResolvePatrolNavTarget`, `SampleNavSteers`, `SampleNearbyCover`, `SampleSightlines`, `SampleAdjacentCover`, `TryGetLivingPatrolPosition`), `ActorPresenter.cs` (`Present`, `FormatPatrolStatusSuffix`, `ResolveNearestSpottedPatrolPos`, `UpdateFocusReticles`), `FogOfWarRenderer.cs` (`ApplyPatrolVisibility`), and `TacticalHud.cs` (`FormatPatrolStatusText`).
- Tests added:
  - 4 tests in `tests/StayBehind.Core.Tests/PatrolRunnersTests.fs` covering AC-1 through AC-5: `Last standing patrol survivor or 70pct casualties enters RunningOffMap toward exit`, `Squad still targets and downs a fleeing runner before escape with no RunnerEscaped event`, `Runner reaching PatrolRetreatExit transitions to EscapedOffMap emits RunnerEscaped and routes patrol when no active patrol remain`, and `Legacy Slice 1 scenarios keep EnablePatrolRunners false and C# sensors/HUD handle runners cleanly`.
- Suite result:
  - `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> Build succeeded (0 Warning(s), 0 Error(s)).
  - `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` -> Passed: 145, Failed: 0, Skipped: 0, Total: 145.
- Deviations: None.
- Follow-ups: None.

---

## Review — 2026-11-15

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `PatrolRunnersTests.Broken_campaign_patrol_breaks_cover_sprints_toward_PatrolRetreatExit_and_can_be_eliminated_for_corpse_loot` |
| AC-2 | yes | `PatrolRunnersTests.Broken_campaign_patrol_breaks_cover_sprints_toward_PatrolRetreatExit_and_can_be_eliminated_for_corpse_loot` |
| AC-3 | yes | `PatrolRunnersTests.Survivor_crossing_PatrolRetreatExit_emits_RunnerEscaped_hides_without_corpse_and_marks_patrol_routed` |
| AC-4 | yes | `PatrolRunnersTests.ActorPresenter_SpatialSensorService_and_TacticalHud_surface_RunningOffMap_and_hide_EscapedOffMap` |
| AC-5 | yes | `PatrolRunnersTests.Legacy_Slice1_scenarios_keep_EnablePatrolRunners_false_preserving_last_survivor_combat` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
