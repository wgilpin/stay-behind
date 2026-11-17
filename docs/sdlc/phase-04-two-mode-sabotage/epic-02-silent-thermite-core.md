# Epic 02 — Silent thermite core

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** A soldier burns interior equipment silently with thermite, a patrol that sees it reacts, and wrecked generators and vehicles slow the QRF.
**Done criteria covered:** DC-4, DC-5, DC-6

## Behaviour

Selecting thermite and targeting an interior fixture within 3 m starts an 8 s burn that ends in `DestroyedSilent` with no blast, no alarm, and no QRF. A patrol member who has line of sight to a burning or wrecked fixture goes to investigate and starts the delayed QRF radio call. Destroying a generator or patrol vehicle lengthens the QRF countdown and wave arrival by 50 %. Burning the relay rack marks the relay sabotaged.

## Acceptance criteria

- **AC-1** — Given a living soldier with `ThermiteCharges = 1` within 3 m of an `Intact` `InteriorThermiteTarget`, when `UseKitItemAt(actor, "thermite", target)` runs, then the charge is spent, the fixture is `BurningThermite 8`, and a `ThermiteStarted` event is emitted. After 8 s of steps it is `DestroyedSilent`, and a silent `FixtureDestroyed` event is emitted with no `QrfTriggered` and no `ShotFired`.
- **AC-2** — Given zero charges, a dead soldier, a target beyond 3 m, or an `ExteriorPe8Target`, when `thermite` is sent, then nothing changes. `isPositionedKitKey "thermite"` is true.
- **AC-3** — Given a burning fixture and a patrol member with a `HasLineOfSight = true` sightline to it, when a step runs, then that member is `Investigating` toward the fixture and the delayed QRF radio call starts via the corpse-discovery path.
- **AC-4** — Given the same patrol with `HasLineOfSight = false`, or a live smoke cloud across the segment, when steps run, then the patrol posture and QRF state are unchanged.
- **AC-5** — Given a destroyed fixture with id containing `generator` or `vehicle`, when a QRF countdown later starts, then its duration and wave arrival time are 1.5× the normal value. A destroyed relay rack sets `IsRelayRigged` with no QRF.

## Tests

- `SabotageThermiteTests.UseKitItemAt_thermite_burns_interior_fixture_8s_to_DestroyedSilent_with_no_loud_event` — AC-1.
- `SabotageThermiteTests.Thermite_plant_rejects_exterior_out_of_range_zero_count_and_dead` — AC-2.
- `SabotageThermiteTests.Patrol_with_los_to_burning_fixture_investigates_and_starts_radio_qrf` — AC-3.
- `SabotageThermiteTests.No_los_or_smoke_masked_los_leaves_patrol_unaware` — AC-4.
- `SabotageThermiteTests.Destroyed_generator_or_vehicle_extends_qrf_countdown_and_wave_arrival_by_50_percent` — AC-5.

## Files

- Change `src/StayBehind.Core/SabotageFixtures.fs` (epic 01): thermite plant, burn tick, spotted check, `qrfDurationScale`.
- Change `src/StayBehind.Core/Loadout.fs`: `isThermiteKitKey`, extend `isPositionedKitKey`.
- Change `src/StayBehind.Core/Sabotage.fs`: `ThermiteBurnSeconds = 8`, `QrfDegradeFactor = 1.5`, `relay-rack-thermite`, `isQrfInfrastructureId`.
- Change `src/StayBehind.Core/Simulation.fs` (591): at most a few lines to pass the QRF scale; stay under 600.
- Change `src/StayBehind.Core/QrfWave.fs` (591): one scale multiply on the countdown duration. Net growth under 5 lines.
- Change `src/StayBehind.Core/SimulationPatrolAlert.fs` (641, over cap): do not edit. Reuse its corpse-discovery helper through `SabotageFixtures.fs`. If that needs an edit, add a cohesive split first.
- Add `tests/StayBehind.Core.Tests/SabotageThermiteTests.fs` and register it in the test `.fsproj`.

## Out of scope

Raid fold, HUD, scenes. Dogs, cameras, floodlights (later slices).

## Notes

- Epic 01 added `Sabotage.fs` constants and `Pe8Armed` / `FixtureDestroyed` events and the `ThermiteStarted = 27` enum value. Reuse them.
- Generator and vehicle identification uses the fixture id (`generator`, `vehicle` substrings), because `TacticalFixtureKind` stays 4 values. The scene epic must name ids to match.
- Use `SensorSnapshot.Sightlines` keyed by actor/node ids. Fixture ids resolve like loot node ids in `AmbushOrdnance.resolvePosition`. Extend that resolver via `SabotageFixtures.fs`, not by editing it, unless the change is a one-line fallback.
- Smoke already masks sightlines before the step (`AmbushOrdnance.maskSightlines`), so AC-4 needs no smoke code.
