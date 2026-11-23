# Epic 01 — Stationary Bivouac Post Discipline

**Phase:** 01 Stationary Bivouac Posts, Narrow Cones & Ground Concealment
**Goal:** Extract `SimulationPatrolTuning.fs` from `SimulationPresets.fs` and keep all unalerted `Bivouac` POI sentries stationary at their posts while leaving `VillageSweep` and `WaypointPatrol` routes moving.
**Done criteria covered:** DC-1, DC-6

## Behaviour

When a scenario or Parish sortie runs under `PatrolGoalKind.Bivouac` (`ParishAlert < 40`), both campfire warmers (`patrol-1..3`, facing the fire) and outer POI post sentries (`patrol-4..6`, Roadside Relay guards, and Russian Garrison sentries, facing outward along their initial post direction) hold stationary at their `PostAnchor` (`MoveTarget = None`) instead of pacing waypoint loops. Outer lookouts keep `IsCampfireWarmer = false` so campaign armour assignment and Parish planner contracts remain unchanged. If an unalerted `Bivouac` sentry walks away to investigate a noise and finishes investigating without finding a threat, he walks back to `PostAnchor` and holds still again; `VillageSweep` (`ParishAlert >= 40`) and `WaypointPatrol` continue walking and dwelling across their waypoint loops.

## Acceptance criteria

- **AC-1** — Given a `PatrolGoalKind.Bivouac` scenario (`CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac)` and a Day-1 Parish sortie with `ParishAlert < 40`), when initialized and stepped for `10.0s` with zero squad contact, then every patrol member keeps `HasMoveTarget = false`, `Position` within `0.01m` of `PostAnchor`, campfire warmers keep `IsCampfireWarmer = true` facing the fire, and outer sentries keep `IsCampfireWarmer = false` facing their initial post direction.
- **AC-2** — Given a `PatrolGoalKind.Bivouac` outer sentry (`patrol-4`) lured `8m` away from `PostAnchor` into `Posture = Investigating`, when `InvestigateTarget` expires with zero threat spotted and nav steering points back to `PostAnchor`, then the sentry walks back to `PostAnchor` and holds stationary (`HasMoveTarget = false`) instead of resuming waypoint cycling.
- **AC-3** — Given `PatrolGoalKind.VillageSweep` (or `ParishAlert >= 40` on a Parish sortie) and `PatrolGoalKind.WaypointPatrol`, when stepped with nav steering along waypoints, then sentries advance across their waypoint loops and emit staggered off-screen walking footsteps while `Bivouac` sentries emit zero off-screen walking footsteps.
- **AC-4** — Given the extracted `SimulationPatrolTuning.fs` module, when inspecting `src/StayBehind.Core/`, then `SimulationPatrolTuning.fs` is `< 400` lines, `SimulationPresets.fs` and `SimulationPatrolModes.fs` are `< 600` lines, and no `.fs` file references `Godot` or `GodotSharp`.

## Tests

- `PatrolGoalsTests.Bivouac_holds_campfire_warmers_and_outer_sentries_stationary_at_posts_while_VillageSweep_walks_loops` — proves AC-1 and AC-3 (replaces legacy `patrol-4..6` `movedDist > 2.0f` assertion in `PatrolGoalsTests.fs`).
- `PatrolGoalsTests.Bivouac_outer_sentry_returns_to_PostAnchor_after_investigation_and_holds_stationary` — proves AC-2.
- `PatrolGoalsTests.Parish_low_alert_Bivouac_holds_all_POI_sentries_stationary_while_high_alert_VillageSweep_moves` — proves AC-1 and AC-3 across Farmstead, Roadside Relay, and Russian Garrison Parish spawns while preserving `IsCampfireWarmer` lookout flags.
- `OffScreenThreatAudioTests` (updated `Bivouac` vs. `VillageSweep` footstep assertions) — proves AC-1 and AC-3 for C# off-screen footstep tracking; plus line-cap check proving AC-4.

## Files

- `src/StayBehind.Core/SimulationPatrolTuning.fs` (new, extracted after `SimulationPresets.fs`)
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/SimulationPatrolModes.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs`
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`

## Out of scope

- Vision cone angles, awareness buildup rates, corpse sight range, and corpse check-in timers (Epic 02).
- Multi-stage physical corpse inspection and radio calls (Phase 02).

## Notes

- Keep `SimulationPresets.tunePatrolForGoal` (and `Simulation.tunePatrolForGoal`) delegating to `SimulationPatrolTuning.tunePatrolForGoal` so existing callers compile unchanged.
- In `SimulationPresets.createScenario`, patrol spawns initialize `Facing` from `List.tryHead spawn.Waypoints` before `tunePatrolForGoal` runs—preserve that outward `Facing` on non-campfire `Bivouac` sentries while clearing `MoveTarget = None` so stationary lookouts still face outward along their sector rather than defaulting to `(0, 0, 1)`.
- In `SimulationPatrolModes.stepWaypointPatrol`, when `state.PatrolGoal = PatrolGoalKind.Bivouac`, walk back to `memberState.PostAnchor` only if `distance > state.ArrivalRadius` (e.g., returning from an investigation), and once within `ArrivalRadius` hold stationary (`MoveTarget = None`, `DwellRemainingSeconds = 0.0f`).

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Extracted `SimulationPatrolTuning.fs` (`81` lines) from `SimulationPresets.fs` (`564` lines) with `SimulationPresets.tunePatrolForGoal` and `Simulation.tunePatrolForGoal` delegating to `SimulationPatrolTuning.tunePatrolForGoal`, holding all `Bivouac` campfire warmers (`IsCampfireWarmer = true`, facing campfire) and outer sentries (`IsCampfireWarmer = false`, preserving outward `Facing`) stationary (`MoveTarget = None`, `DwellRemainingSeconds = 0.0f`).
- Updated `SimulationPatrolModes.fs` (`382` lines) so `stepWaypointPatrol` routes `PatrolGoalKind.Bivouac` sentries through `stepBivouacPostSentry` (returning to `PostAnchor` only if beyond `ArrivalRadius` after an investigation, restoring outward post facing on arrival, and otherwise holding stationary with `MoveTarget = None`), and `stepInvestigating` sets `MoveTarget = None` if already within `ArrivalRadius` of `PostAnchor` on expiry.
- Updated `Bivouac` footstep and patrol-movement tests and added AC-1/AC-2/AC-3/AC-4 coverage across `PatrolGoalsTests.fs`, `OffScreenThreatAudioTests.fs`, and `MovementNavigationRegressionTests.fs`.

### Tests added

- `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs`: `Bivouac_holds_campfire_warmers_and_outer_sentries_stationary_at_posts_while_VillageSweep_walks_loops` (replaced legacy `Bivouac_seeds_campfire_warmers_facing_fire_and_perimeter_sentries_with_scan_dwells`)
- `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs`: `Bivouac_outer_sentry_returns_to_PostAnchor_after_investigation_and_holds_stationary`
- `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs`: `Parish_low_alert_Bivouac_holds_all_POI_sentries_stationary_while_high_alert_VillageSweep_moves`
- `tests/StayBehind.Core.Tests/PatrolGoalsTests.fs`: `Phase01_Epic01_core_modules_respect_line_caps_and_zero_Godot_dependency`
- `tests/StayBehind.Core.Tests/OffScreenThreatAudioTests.fs`: updated `ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members` (`Bivouac` zero footsteps + `WaypointPatrol` staggered footsteps)
- `tests/StayBehind.Core.Tests/MovementNavigationRegressionTests.fs`: updated `Patrol_sensor_seam_prevents_Engaging_to_Patrolling_velocity_dropout_and_obstacle_shadow_oscillation` to use `PatrolGoalKind.VillageSweep`

### Suite result

`/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   368, Skipped:     0, Total:   368, Duration: 8 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Placed `SimulationPatrolTuning.fs` immediately before `SimulationPresets.fs` in `src/StayBehind.Core/StayBehind.Core.fsproj` instead of after `SimulationPresets.fs` because F# top-down compilation requires `SimulationPatrolTuning` to precede `SimulationPresets` for `SimulationPresets.tunePatrolForGoal` and `SimulationPresets.createFromMapDefinition` to delegate to it.
- Switched `MovementNavigationRegressionTests.Patrol_sensor_seam_prevents_Engaging_to_Patrolling_velocity_dropout_and_obstacle_shadow_oscillation` from `Interop.DefaultSlice1Config()` (`Bivouac`, whose sentries are now stationary) to `Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)` so the `Engaging -> Patrolling` waypoint-steering continuity check exercises a patrolling unit with active waypoints.

### Follow-ups

None.

### Tooling / Invariant candidates

None.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `PatrolGoalsTests.Bivouac_holds_campfire_warmers_and_outer_sentries_stationary_at_posts_while_VillageSweep_walks_loops`; `PatrolGoalsTests.Parish_low_alert_Bivouac_holds_all_POI_sentries_stationary_while_high_alert_VillageSweep_moves` |
| AC-2 | yes | `PatrolGoalsTests.Bivouac_outer_sentry_returns_to_PostAnchor_after_investigation_and_holds_stationary` |
| AC-3 | yes | `PatrolGoalsTests.Bivouac_holds_campfire_warmers_and_outer_sentries_stationary_at_posts_while_VillageSweep_walks_loops`; `PatrolGoalsTests.Parish_low_alert_Bivouac_holds_all_POI_sentries_stationary_while_high_alert_VillageSweep_moves`; `OffScreenThreatAudioTests.ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members` |
| AC-4 | yes | `PatrolGoalsTests.Phase01_Epic01_core_modules_respect_line_caps_and_zero_Godot_dependency` |

### Drift

- `docs/sdlc/architecture.md` line 113 (`SimulationPatrolTuning.fs` right after `SimulationPresets.fs`) vs. `src/StayBehind.Core/StayBehind.Core.fsproj:25-26` (`SimulationPatrolTuning.fs` immediately before `SimulationPresets.fs`): `doc out of date` — F# top-down compilation requires `SimulationPatrolTuning` to precede `SimulationPresets` so `SimulationPresets.tunePatrolForGoal` can delegate to it.

### Findings

None.

### Follow-ups

None.
