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
