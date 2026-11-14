# Epic 04 — Two-Hit Durability, Casualty Fallback, and Full-Wipe Extraction

**Phase:** 12 Patrol Goals, Awareness, and Fallback AI
**Goal:** Upgrade Slice 1 patrol durability to `60 HP` (two rifle hits), trigger a one-time `2+` casualty fallback-and-regroup to deeper farmstead cover, and require `100%` patrol elimination (`6/6`) to unlock extraction.
**Done criteria covered:** DC-7, DC-8

## Behaviour

After this epic, Slice 1 firefights demand sustained tactical follow-through from opening ambush to final clearance. Each Russian patrol member spawns with `PatrolHp = 60` against `WeaponDamage = 35` squad rifles, surviving a first hit wounded at `25 HP` (with `HpRatio`-scaled movement and injured/wounded reaction) and going down on the second hit. When the patrol suffers `2+` downed casualties while survivors remain (`2..5` downed of `6`), the patrol triggers a one-time tactical `Fallback` (`PatrolPostureKind.FallingBack`): living survivors break contact at `1.25x` fallback speed toward deeper northern farmstead rally positions behind `FarmShed` and `BarnOutbuilding` (`Z ~ -14.5..-20.5`), then transition to `Regrouped` (`Engaging` from deeper cover/kneeling overwatch) once survivors arrive or the bounded `FallbackMaxSeconds` (`8.0s`) window elapses—never oscillating in an infinite retreat loop. The old `>50%` (`4/6`) off-map rout rule is retired: extraction orders (`OrderExtract`, `OrderExtractSquad`) remain locked while any patrol member lives, and unlock (`IsPatrolRouted = true`, `SimEvent.PatrolRouted`, `PATROL ELIMINATED`, `EXTRACT [E / RMB]`) only when every patrol member (`100%`, `6/6`) is eliminated leaving no witnesses.

## Acceptance criteria

- **AC-1** — Given `DefaultSlice1Config()` and `CreateSlice1ConfigForGoal(VillageSweep)`, when a scenario is created and a patrol member is hit once by a `35`-damage squad rifle shot, then initial `PatrolHp` is `60`, the first hit leaves the enemy alive at `25 HP` without emitting `ActorDowned`, and a second `35`-damage hit reduces `Hp` to `0` and emits `ActorDowned`.
- **AC-2** — Given a patrol of `>= 3` members in Slice 1 when `downedPatrolCount` reaches `>= 2` with at least one survivor alive and `PatrolFallbackState = NotTriggered`, then `PatrolFallbackState` enters `FallingBack`, living survivors switch to `PatrolPostureKind.FallingBack` (`1.25x` move speed, holding fire while sprinting to assigned deeper northern farmstead rally points that project `<= 0.6m` onto `NavigationMesh_farmstead`), and once survivors arrive within `1.5m` of rally points or `8.0s` elapses, `PatrolFallbackState` transitions permanently to `Regrouped` and survivors resume `Engaging` from cover.
- **AC-3** — Given a 6-member patrol with `CachedAt` bergens, when `4/6` or `5/6` patrol members are downed (`> 50%` but `< 100%`), then `IsPatrolRouted` remains `false`, `SimEvent.PatrolRouted` is not emitted, survivors keep fighting (falling back/regrouping rather than routing off-map), and `OrderExtract` / `OrderExtractSquad` are rejected; when the final `6/6` patrol member is downed (`downedPatrolCount = InitialPatrolCount`), `IsPatrolRouted` becomes `true`, `SimEvent.PatrolRouted` fires once, and `OrderExtractSquad` rallies living squadmates to `CachedAt` for `Victory(extracted, lost)`.
- **AC-4** — Given `TacticalHud`, `ActorPresenter`, and `CombatAudioPresenter` in `src/StayBehind`, when patrol members enter `FallingBack` or reach `6/6` eliminated, then spotted retreating enemies show ` [FALLBACK]` with sprint locomotion, `PatrolStatusLabel` displays `[FALLBACK]` during retreat and `[CLEARED]` once `6/6` are down, `PatrolRoutedBanner` displays `PATROL ELIMINATED`, `BergenStashActor` switches to `EXTRACT [E / RMB]`, and `CombatAudioPresenter` continues playing `sting_patrol_routed` on `SimEventKind.PatrolRouted`.

## Tests

- `PatrolFallbackWipeTests.Slice1_patrol_spawns_with_two_hit_60_HP_durability_against_35_damage_squad_rifles` — proves `PatrolHp = 60` across Slice 1 configs and exact two-hit (`60 -> 25 -> 0 HP`) kill progression (`AC-1`).
- `PatrolFallbackWipeTests.Two_or_more_casualties_trigger_one_time_Fallback_to_deeper_farmstead_before_Regrouped_combat` — proves `2+` casualty fallback trigger, `1.25x` sprint retreat to navmesh-valid northern farmstead rally points, arrival/`8.0s` transition to `Regrouped`, resumed cover fire, and non-retriggering invariant (`AC-2`).
- `PatrolFallbackWipeTests.Extraction_remains_locked_at_four_and_five_kills_and_unlocks_only_on_full_patrol_wipe` — proves extraction rejection and continued enemy combat at `4/6` and `5/6` casualties, single `PatrolRouted` emission at `6/6` (`100%`), and full-wipe `Victory(extracted, lost)` (`AC-3`).
- Updated assertions in `PatrolAiRoutTests.fs` and `Slice1ScenarioTests.fs` plus HUD/presenter checks in `PatrolFallbackWipeTests` — proves `[FALLBACK]` / `[CLEARED]` / `PATROL ELIMINATED` HUD strings, `CombatSfxTests` sting compatibility, and full end-to-end Slice 1 loop completion (`AC-3`, `AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PatrolFallbackWipeTests.fs`
- `tests/StayBehind.Core.Tests/PatrolAiRoutTests.fs`
- `tests/StayBehind.Core.Tests/Slice1ScenarioTests.fs`

## Out of scope

Post-fight runner escape consequences on regional hideout/district suspicion (Slice 2) and off-screen/ambience/UI audio cues (Phases 09–10).

## Notes

- Keep the existing `IsPatrolRouted` property name and `SimEvent.PatrolRouted` / `SimEventKind.PatrolRouted` union/enum values wired to the new `100%` patrol-cleared condition (`downedPatrolCount = state.InitialPatrolCount`) so `SimulationHost.IsPatrolRouted`, `CommandController` (`E` / RMB extract gate), `ExtractionVictoryTests.fs`, `LeopardCrawlTests.fs`, and `CombatSfxTests.fs` (`2/2` patrol wipe -> `sting_patrol_routed`) continue working seamlessly without breaking C#/F# binary contracts.
- Update `PatrolAiRoutTests.Exceeding_fifty_percent_patrol_casualties_transitions_survivors_to_Routing_and_halts_patrol_fire` and `Slice1ScenarioTests` (`PatrolHp = 35` and `4/6` target list) to assert the Phase 12 `PatrolHp = 60` and `100%` (`6/6`) full-wipe rules.
- Validate all northern farmstead `Fallback` rally coordinates against `NavigationMesh_farmstead` (`<= 0.6m` XZ) and obstacle/cover clearance just like `DefaultSlice1Config()` waypoints.
