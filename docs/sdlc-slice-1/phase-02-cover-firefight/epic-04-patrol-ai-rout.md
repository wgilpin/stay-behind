# Epic 04 — Russian Patrol Firefight AI and >50% Casualty Rout

**Phase:** 02 Sightlines, Cover, and Firefight
**Goal:** Add Russian patrol waypoint navigation, cover-aware return fire against spotted squadmates, `Defeat` on squad wipe, and the >50% casualty `Routing` retreat with HUD status banners.
**Done criteria covered:** DC-8, DC-9

## Behaviour

After this epic, the six-person Russian patrol actively walks waypoints on `FarmsteadSlice1`, engages spotted stay-behind soldiers using the same deterministic cover and sightline rules, and can down squadmates (`SQUAD WIPED` / `Defeat` if all four reach `0` HP). Inflicting strictly more than 50% casualties on the patrol (4 of 6 downed at `0` HP) immediately breaks the patrol: every surviving patrol member transitions to `Routing`, stops firing, flees along `NavigationRegion3D` toward the map exit, and displays `PATROL ROUTED` on `TacticalHud`.

## Acceptance criteria

- **AC-1** — Given an unrouted patrol seeded with patrol waypoints and zero spotted squad soldiers in patrol `Sightlines`, when `Interop.Step` runs with `NavSteer` vectors, then living patrol members advance between waypoints in `Patrolling` posture without firing.
- **AC-2** — Given an unrouted living patrol member with `HasLineOfSight = true` to at least one living squad soldier within sight range, when `Interop.Step` runs, then the patrol member enters `Engaging` posture, snaps to `AdjacentCover` when within weapon range (or advances along `NavSteer` into weapon range), and fires deterministically on cooldown at the nearest spotted living squad soldier.
- **AC-3** — Given patrol return fire that reduces the last remaining living squad soldier to `0` HP so all four squadmates are at `0` HP, when `Interop.Step` finishes that tick, then `SimulationState.Outcome` transitions from `InProgress` to `Defeat` and `SquadDefeated` is emitted once.
- **AC-4** — Given a 6-member Russian patrol, when 3 members are downed (`50%`), survivors remain unrouted; on the exact tick a 4th member reaches `0` HP (`>50%`), every surviving (`Hp > 0`) patrol member transitions to `Routing`, `PatrolRouted` is emitted once, routing patrol members cease all weapon fire even if squadmates have LOS, and survivors advance along `NavSteer` toward the configured map retreat exit.
- **AC-5** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when engaging the 6-member Russian patrol, then `Spacebar` pauses and resumes both squad and patrol actions cleanly, patrol actors walk waypoints and return fire with tracers, and downing 4 patrol members drives survivors toward the map edge while `TacticalHud` displays `PATROL ROUTED` (or `SQUAD WIPED` if all four squadmates hit `0` HP).

## Tests

- `PatrolAiRoutTests.Unrouted_patrol_walks_waypoints_then_engages_spotted_squad_with_cover_fire` — verifies `Patrolling` waypoint movement when unspotted and `Engaging` cover-snap + deterministic fire once a living squadmate is spotted (`AC-1`, `AC-2`).
- `PatrolAiRoutTests.All_four_soldiers_downed_sets_Outcome_to_Defeat` — verifies transition to `MissionOutcome.Defeat` and single `SquadDefeated` event when all four squadmates hit `0` HP (`AC-3`).
- `PatrolAiRoutTests.Exceeding_fifty_percent_patrol_casualties_transitions_survivors_to_Routing_and_halts_patrol_fire` — verifies `3/6` stays active while `4/6` (`downed * 2 > initialCount`) triggers `Routing`, emits `PatrolRouted`, silences patrol weapons, and steers survivors toward the retreat point (`AC-4`).
- `Manual: DC-9 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies two-sided firefight, `Spacebar` pause freeze across squad and patrol, visible patrol retreat, and `PATROL ROUTED` / `SQUAD WIPED` HUD banners (`AC-5`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PatrolAiRoutTests.fs`

## Out of scope

Bergen extraction rally after patrol rout (`Victory(extracted, lost)` belongs to Phase 03 once bergens exist — Phase 02 tracks `IsPatrolRouted` / `PatrolRouted` while keeping `MissionOutcome` `InProgress` until extraction in Phase 03, or `Defeat` on squad wipe), morale/pinning/suppression beyond the >50% casualty rule, and enemy drones/EW.

## Notes

- Independent of `Epic 03` once `Epic 02` is complete: autonomous stationary squad fire from `Epic 02` is already sufficient to fight and rout the patrol even without manual `AttackTarget` orders.
- Exact rout threshold from `docs/sdlc/architecture.md`: casualties **exceed** 50% of initial patrol strength (`downedCount * 2 > initialPatrolCount`, so 4 of 6 or 3 of 4, never 3 of 6).
- `SpatialSensorService.cs` should sample `NavSteer` for moving patrol actors (`Patrolling` toward current waypoint, `Engaging` when closing into weapon range, and `Routing` toward the patrol retreat exit coordinate near the north map boundary).
- Keep `TacticalHud.tscn` status banners (`PAUSED`, `PATROL ROUTED`, `SQUAD WIPED`) set to `MouseFilter = Ignore` so HUD banners never swallow terrain or actor clicks in `CommandController.cs`.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `Domain.fs` with `PatrolPosture` (`Patrolling | Engaging | Routing`), patrol waypoint/posture/cooldown fields on `PatrolMemberState`, `InitialPatrolCount` / `PatrolRetreatExit` / `IsPatrolRouted` on `SimulationState`, `PatrolRouted` and `SquadDefeated` `SimEvent` cases, and `Waypoints` / `PatrolRetreatExit` on spawn/scenario configs.
- Added `Ai.selectNearestVisibleSoldierTarget` in `Ai.fs` to pick the nearest living squad soldier with `HasLineOfSight` within `MaxSightRange`.
- Implemented patrol waypoint progression (`advanceTowardDestination` shared with soldier `MoveTo`), `Engaging` pursuit / cover-snap / cooldown-gated deterministic return fire, single-emission `Defeat` + `SquadDefeated` when all squadmates reach `0` HP, and the strict `> 50%` patrol casualty rout (`downedCount * 2 > initialPatrolCount`) in `Simulation.fs` that transitions living survivors to `Routing`, emits `PatrolRouted` once, silences patrol weapons on the rout tick and thereafter, and retreats survivors toward `PatrolRetreatExit`.
- Extended `Interop.fs` with `PatrolPostureKind`, `MissionOutcomeKind`, `PatrolAiSpawnDto`, `PatrolAiScenarioConfigDto`, `DefaultPatrolAiConfig`, `CreatePatrolAiScenario`, `SimEventKind.PatrolRouted` / `SquadDefeated`, and snapshot properties while preserving backwards compatibility for all existing Phase 01/02 DTOs.
- Updated `SpatialSensorService.cs` to emit directional `(patrolId, soldierId)` sightlines (computing soldier cover from the patrol observer's perspective) and `NavigationServer3D` `NavSteer` vectors for `Patrolling`, `Engaging`, and `Routing` patrol actors.
- Updated `SimulationHost.cs` (seeded with `DefaultPatrolAiConfig`, added `PatrolRouted` / `SquadDefeated` signals and inspector helpers), `ActorPresenter.cs` (`[ROUTING]` label suffix), `TacticalHud.tscn`, and `TacticalHud.cs` (`PATROL ROUTED` and `SQUAD WIPED` banners stacked with `PAUSED`, all with `mouse_filter = 2`).

### Tests added

- `tests/StayBehind.Core.Tests/PatrolAiRoutTests.fs`: `Unrouted_patrol_walks_waypoints_then_engages_spotted_squad_with_cover_fire`
- `tests/StayBehind.Core.Tests/PatrolAiRoutTests.fs`: `All_four_soldiers_downed_sets_Outcome_to_Defeat`
- `tests/StayBehind.Core.Tests/PatrolAiRoutTests.fs`: `Exceeding_fifty_percent_patrol_casualties_transitions_survivors_to_Routing_and_halts_patrol_fire`

### Suite result

- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`: `Passed!  - Failed:     0, Passed:    28, Skipped:     0, Total:    28, Duration: 21 ms - StayBehind.Core.Tests.dll (net10.0)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/1ed520ab-4ccf-49ea-9941-80f71fc1b28e/scratch/verify_dc9.gd`: `VERIFY_DC9 PASSED: patrol waypoints, return fire + tracers, Spacebar freeze, >50% rout + retreat + PATROL ROUTED banner, and squad wipe + SQUAD WIPED banner verified.`

### Deviations from the plan

- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` required no edits because its existing baked `NavigationMesh_farmstead` already covers the patrol waypoint routes and the north retreat exit `(0, 0, -26)`.

### Follow-ups

- None (bergen caching and `Victory(extracted, lost)` after patrol rout belong to Phase 03).

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `PatrolAiRoutTests.Unrouted_patrol_walks_waypoints_then_engages_spotted_squad_with_cover_fire` |
| AC-2 | yes | `PatrolAiRoutTests.Unrouted_patrol_walks_waypoints_then_engages_spotted_squad_with_cover_fire` |
| AC-3 | yes | `PatrolAiRoutTests.All_four_soldiers_downed_sets_Outcome_to_Defeat` |
| AC-4 | yes | `PatrolAiRoutTests.Exceeding_fifty_percent_patrol_casualties_transitions_survivors_to_Routing_and_halts_patrol_fire` |
| AC-5 | yes | `Manual: DC-9 walkthrough (test-plan.md)` (`verify_dc9.gd` passed) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
