# Epic 01 — PE8 ghost timer core

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** A soldier plants delay-fuzed PE8 on the relay mast fixture, the 60 s ghost timer runs without any alarm, and the legacy instant-QRF relay rig is gone.
**Done criteria covered:** DC-1, DC-2, DC-3

## Behaviour

Selecting a PE8 charge and targeting an exterior fixture within 3 m arms it silently. The fixture counts down in the simulation. If the squad is still in the raid at 0 s the fixture blasts and the QRF countdown starts. Arming the relay mast marks the relay as sabotaged (`IsRelayRigged`) and no longer starts QRF. The old `Interact` relay rig with demolition parts and relay codes is removed.

## Acceptance criteria

- **AC-1** — Given a living soldier with `DelayPe8Charges = 1` within 3 m of an `Intact` `ExteriorPe8Target`, when `UseKitItemAt(actor, "pe8", target)` runs, then `DelayPe8Charges = 0`, the fixture state is `DelayArmed 60`, a `Pe8Armed` event is emitted, and no QRF countdown or alert starts.
- **AC-2** — Given zero charges, a target beyond 3 m, a dead soldier, an `InteriorThermiteTarget`, or a fixture already `DelayArmed`, when `pe8` is sent, then state and charges are unchanged. `PlayerCommandKind` still has exactly 16 cases and `isPositionedKitKey "pe8"` is true.
- **AC-3** — Given an armed fixture at 60 s, when 60 s of steps pass with the squad in the raid, then the fixture is `DestroyedBlast`, a `FixtureDestroyed` (blast) event is emitted, and `QrfTriggered` fires in that step.
- **AC-4** — Given `relay-mast-pe8` is armed, when the next step runs, then `IsRelayRigged` is true and no `QrfTriggered` event occurs because of the arming. Given `Interact` on `relay-comms`, then it no longer sets `IsRelayRigged`.
- **AC-5** — Given the full suite, when it runs, then the finale and QRF tests that used the old rig assert the new flow and pass.

## Tests

- `SabotagePe8Tests.UseKitItemAt_pe8_arms_exterior_fixture_for_60s_without_alert_or_qrf` — AC-1.
- `SabotagePe8Tests.Pe8_plant_rejects_out_of_range_zero_count_dead_interior_and_already_armed_and_keeps_16_command_kinds` — AC-2.
- `SabotagePe8Tests.Armed_pe8_counts_down_then_blasts_and_starts_qrf_if_squad_still_in_raid` — AC-3.
- `SabotagePe8Tests.Arming_relay_mast_sets_IsRelayRigged_without_QrfTriggered_and_Interact_on_relay_no_longer_rigs` — AC-4.
- Updated: `CommsRelayFinaleTests`, `GrenadesAndFinaleTests`, `StitchedRuralRoutesTests`, `CorridorQrfVerificationTests`, `BreachSensorsAndHudTests` — AC-5.

## Files

- Add `src/StayBehind.Core/SabotageFixtures.fs` (compile after `AmbushClaymores.fs`, before `SimulationCommands.fs` in `StayBehind.Core.fsproj`): plant, tick, blast.
- Change `src/StayBehind.Core/Loadout.fs`: `isPe8KitKey`, extend `isPositionedKitKey`.
- Change `src/StayBehind.Core/Domain.fs` (533): `SimEvent` cases `Pe8Armed`, `FixtureDestroyed`; keep growth small.
- Change `src/StayBehind.Core/Sabotage.fs`: constants (`Pe8DelaySeconds = 60`, `PlantRangeMeters = 3`, fixture ids `relay-mast-pe8`).
- Change `src/StayBehind.Core/Simulation.fs` (591): call `SabotageFixtures.step` next to `AmbushClaymores.step`, and derive `IsRelayRigged`. Stay under 600; extract if not.
- Change `src/StayBehind.Core/QrfWave.fs` (591): treat `FixtureDestroyed` blast like `ClaymoreDetonated`, drop `relayRiggedThisStep`. Net lines must not grow.
- Change `src/StayBehind.Core/SimulationInteractions.fs`: remove the `RiggingRelay` branch. Do not edit `SimulationCommands.fs` beyond deleting `canRigRelayFrom` users (net shrink only); if that is not possible, add a split step first.
- Change `src/StayBehind.Core/InteropSnapshotMapping.fs` (611): split step first. Move `toTacticalFixtureSnapshotDto` and the Phase 04 event mapping into new `src/StayBehind.Core/InteropFixtureMapping.fs` (compile before `InteropSnapshotMapping.fs`), so the file ends under 600.
- Change `src/StayBehind.Core/InteropSimulationDtos.fs` (633): split step first. Move `SimEventKind`, `TacticalFixtureStateKind`, `TacticalFixtureAnchorDto`, `TacticalFixtureSnapshotDto`, `SimEventDto` into new `src/StayBehind.Core/InteropEventDtos.fs` (compile before `InteropSimulationDtos.fs`; same namespace). Append `Pe8Armed = 26`, `ThermiteStarted = 27`, `FixtureDestroyed = 28` there. Verify first that `ClaymoreDetonated = 25` is the last value.
- Add `tests/StayBehind.Core.Tests/SabotagePe8Tests.fs` and register it in the test `.fsproj`.

## Out of scope

Thermite, spotted rule, QRF degradation (epic 02). Fold resolution (epic 03). HUD and C# (epic 04). Scenes (epic 05).

## Notes

- `IsRelayRigged` keeps its name in state and DTOs. It now means "relay sabotaged": mast PE8 armed or blasted, or relay rack silently destroyed (set in epic 02).
- Keep `canRigRelay` on the DTO. It is true when a living soldier carries a PE8 and the mast is `Intact`. Epic 02 widens it for thermite. The old demolition-parts and relay-code requirement is dropped for rigging.
- The `pe8` key rides `UseKitItemAt`, per the `Positioned kit keys` rule in `AGENTS.md`. `ClaymoreAim.toKitCommand` must still reject suffixed `pe8` keys.
- Add every new `SimEvent` case to all pattern matches (`TreatWarningsAsErrors`).
- Presenter and reflection source scans forbid the text `BoxMesh`. Not touched here.


## Build note — 2026-11-17

### Tasks done

1. Split `InteropSimulationDtos.fs` (633 → 565): moved `SimEventKind`, `TacticalFixtureStateKind`, `TacticalFixtureAnchorDto`, `TacticalFixtureSnapshotDto`, `SimEventDto` into new `InteropEventDtos.fs`. `ClaymoreDetonated = 25` was last; appended `Pe8Armed = 26`, `ThermiteStarted = 27`, `FixtureDestroyed = 28`.
2. Split `InteropSnapshotMapping.fs` (611 → 593): `toTacticalFixtureSnapshotDto` and the sabotage event mapping (`toSabotageEventDto`) now live in new `InteropFixtureMapping.fs`.
3. `Domain.fs`: `Pe8Armed(actorId, fixtureId, position)` and `FixtureDestroyed(fixtureId, position, isBlast)` events. `Loadout.isPe8KitKey` plus `isPositionedKitKey` extension. `Sabotage.fs`: `Pe8DelaySeconds`, `PlantRangeMeters`, `RelayMastPe8FixtureId`.
4. New `SabotageFixtures.fs` (after `AmbushClaymores.fs`): `step` (tick armed fixtures, then plant), `canRigRelay`, mast-sabotaged derivation of `IsRelayRigged`. Called in `Simulation.step` after `AmbushClaymores.step`.
5. QrfWave: `FixtureDestroyed(_, _, true)` is a loud trigger like `ClaymoreDetonated`; removed the `wasRelayRiggedBefore` parameter and `relayRiggedThisStep`.
6. Removed the old rig: the `RiggingRelay` branch in `SimulationInteractions`, the `CommsRelay` branch in `SimulationCommands.applyStandardCommand`, `canRigRelayFrom`, `countSupplyAvailable`, and the `stagedDemoParts`/`stagedRelayCodes`/`isRelayRigged`/`cachedLoot` parameters threaded to them. `SimulationSoldiers` no longer steers to the relay node.

### Tests added

- `SabotagePe8Tests.fs`: `UseKitItemAt_pe8_arms_exterior_fixture_for_60s_without_alert_or_qrf`, `Pe8_plant_rejects_out_of_range_zero_count_dead_interior_and_already_armed_and_keeps_16_command_kinds`, `Armed_pe8_counts_down_then_blasts_and_starts_qrf_if_squad_still_in_raid`, `Arming_relay_mast_sets_IsRelayRigged_without_QrfTriggered_and_Interact_on_relay_no_longer_rigs`.
- Updated: `CommsRelayFinaleTests` (two rig tests replaced by `RoadsideRelay_raid_seeds_relay_comms_but_no_longer_offers_a_demo_and_codes_rig` and `Arming_pe8_on_relay_mast_rigs_relay_without_qrf_until_the_blast`; helper, reflection and full-operation tests use PE8), `StitchedRuralRoutesTests`, `CorridorQrfVerificationTests`. `GrenadesAndFinaleTests` and `BreachSensorsAndHudTests` needed no change.

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln` (0 warnings, 0 errors), then `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`: Passed 292, Failed 0, Skipped 0 (was 288).

### Deviations from the plan

- The mast fixture is not in any map yet (scenes are epic 05), so tests inject `relay-mast-pe8` via `Sabotage.createInitialFixture`.
- `RiggingRelay` stays in `Domain.fs` and `InteropSnapshotMapping` (still used by `SuppressionAndPinningTests` and the `IsRigging` DTO flag); nothing creates it now.
- `IsRelayRigged` is sticky (`state.IsRelayRigged || mast armed/blasted`), so tests that set it directly still work.
- Target pick: nearest `Intact` `ExteriorPe8Target` within 2 m of the clicked point (`TargetSnapRadiusMeters`), then the 3 m soldier range check. The plant tick does not shorten the fuse.
- Planting orders the soldier to `Hold` like a claymore emplace.
- `Simulation.canRigRelay` now delegates to `SabotageFixtures.canRigRelay` (any living soldier with PE8 and the mast `Intact`).
- C# is untouched: relay labels still say "NEED DEMO+CODES"/"RIG CHARGES" (epic 04). `SimulationCommands.fs` shrank 620 → 531.

### Follow-ups

- Epic 04 must change the relay label, objective text and `CanInteractWithLootNode` to the PE8 flow.
- `OperationRaidFold` still consumes demolition parts and relay codes on victory (epic 03).
- `InteropSnapshotMapping.fs` (593), `QrfWave.fs` (589), `Simulation.fs` (585) sit just under the cap; `OperationRaidFold.fs` (714), `SimulationPatrol.fs` (639) and `SimulationPatrolAlert.fs` (641) remain over it.

### Tooling / Invariant candidates

- New `SimEvent` cases need a mapping in `InteropSnapshotMapping.Step`; sabotage ones route through `InteropFixtureMapping.toSabotageEventDto`.
- Kit key `pe8` rides `UseKitItemAt` via `Loadout.isPositionedKitKey` (no suffix); `SabotageFixtures.step` runs after `AmbushClaymores.step` in `Simulation.step`.

## Review

Verdict: pass with follow-ups (reviewed 2026-11-17)

| AC | Met | Test |
|---|---|---|
| AC-1 | yes | SabotagePe8Tests.UseKitItemAt_pe8_arms_exterior_fixture_for_60s_without_alert_or_qrf |
| AC-2 | yes | SabotagePe8Tests.Pe8_plant_rejects_out_of_range_zero_count_dead_interior_and_already_armed_and_keeps_16_command_kinds |
| AC-3 | yes | SabotagePe8Tests.Armed_pe8_counts_down_then_blasts_and_starts_qrf_if_squad_still_in_raid |
| AC-4 | yes | SabotagePe8Tests.Arming_relay_mast_sets_IsRelayRigged_without_QrfTriggered_and_Interact_on_relay_no_longer_rigs |
| AC-5 | yes | CommsRelayFinaleTests PE8 tests; updated StitchedRuralRoutesTests and CorridorQrfVerificationTests |

Suite: Passed 292, Failed 0, Skipped 0.

Drift: None against architecture.md and concept.md.

Follow-ups:
1. No map has relay-mast-pe8 until epic 05, so relay victory is unreachable in real play until then. This is a known interim state.
2. The epic Notes say ClaymoreAim must reject suffixed pe8 keys. In fact `pe8@x,z` becomes a harmless no-op UseKitItemAimed. Reword the note or add a test.
3. QrfWave.resolveContactHint steers the QRF to the CommsRelay node, not the mast blast position, when IsRelayRigged is true and there is no other hint.
4. C# HUD still shows "NEED DEMO+CODES" and "RIG CHARGES" (epic 04). OperationRaidFold still consumes demolition parts and relay codes on victory (epic 03).
