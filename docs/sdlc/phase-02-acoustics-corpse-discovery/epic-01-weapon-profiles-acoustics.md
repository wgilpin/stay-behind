# Epic 01 — Core Splits, Weapon Profiles, Armour & Three-Tier Acoustics

**Phase:** 02 Three-Tier Acoustics, Armour & Corpse Discovery
**Goal:** Split `SimulationSoldiers.fs`, `SimulationPatrol.fs`, and `Simulation.fs` well below `750` lines, add `Acoustics.fs` weapon/armour rules across all active weapon slots, and replace unconditional map-wide gunshot alerts with three-tier acoustic propagation (`LoudUnsuppressed`, `SuppressedSupersonic`, `SubsonicSilent` / `MeleeSilent`).
**Done criteria covered:** DC-1, DC-2, DC-3

## Behaviour

`SimulationSoldiers.fs` (`702L`), `SimulationPatrol.fs` (`723L`), and `Simulation.fs` (`706L`) extract cohesive internal modules (`SimulationInteractions.fs` and `SimulationPatrolAlert.fs`) so every source file has comfortable headroom under `750` lines. Firing and `AttackTarget` movement now honour each soldier's `ActiveWeaponSlot` and `PrimaryWeaponKind`: `5.56mm`/`5.45mm` rifles engage at `22m` using `AmmoRounds`; `Suppressed22Lr` engages up to `75m` (weather-scaled) using `Ammo22LrRounds`, killing unarmoured sentries (`IsArmoured = false`, `100` damage) in one hit while deflecting off body-armoured regulars (`IsArmoured = true`, `5` damage + immediate target alert); `Sidearm9mm` engages up to `12m` using `Ammo9mmRounds` (`100` damage vs. unalerted targets, `35` vs. alerted targets); and `DaggerFs` stalks into `<= 2.2m` using zero ammo for a `100`-damage silent takedown. Acoustic propagation replaces map-wide shot shock: `LoudUnsuppressed` alerts map-wide and starts QRF immediately; `SuppressedSupersonic` (`Suppressed556`) puts unalerted patrols within `32m` into `PatrolPosture.Investigating` (`Awareness = 0.65`, moving to inspect a `±12m` masked origin) without triggering QRF until visual LOS or surviving-hit confirmation; and `SubsonicSilent` (`<= 4.0m`) / `MeleeSilent` (`<= 1.5m`) leave distant patrols unalerted without prematurely triggering `PatrolFallbackState.FallingBack`.

## Acceptance criteria

- **AC-1** — Given the refactored `StayBehind.Core` compilation order, when inspecting every `.fs` file in `src/StayBehind.Core/` and `.cs` file in `src/StayBehind/Scripts/`, then all files are `< 750` lines, `StayBehind.Core` contains zero `"Godot"`/`"GodotSharp"` tokens, and all existing Slice 1, 2A, 2B, and Phase 01 tests pass unchanged.
- **AC-2** — Given soldiers equipped with `Suppressed22Lr` (`Ammo22LrRounds > 0`), `Sidearm9mm` (`Ammo9mmRounds > 0`), and `DaggerFs` (`0` ammo), when ordered `AttackTarget` against `IsArmoured = false` vs. `IsArmoured = true` patrol members, then `.22 LR` engages at `60m` (`<= 75m`) dealing `100` damage to an unarmoured sentry (`Ammo22LrRounds - 1`) and only `5` damage (plus `Awareness = 1.0` / `Engaging`) to an armoured regular, `Sidearm9mm` closes to `<= 12m` (`Ammo9mmRounds - 1`) to silently dispatch an unalerted sentry, and `DaggerFs` closes from `8m` to `<= 2.2m` using zero ammo to down its target.
- **AC-3** — Given a patrol spread across near (`18m`) and far (`55m`) posts with `EnableQrfTimer = true`, when a soldier fires `Unsuppressed556` vs. `Suppressed556` (clean kill out of others' LOS), then `Unsuppressed556` immediately sets both near and far patrols to `Awareness = 1.0` / `Engaging` and emits `QrfTriggered`, whereas `Suppressed556` leaves the `55m` patrol `Patrolling` (`Awareness = 0.0`), puts the `18m` (`<= 32m`) patrol into `PatrolPosture.Investigating` moving toward a `±12m` masked origin with `Awareness < 1.0`, and keeps `QrfWaveState = Dormant`.
- **AC-4** — Given a 4-member garrison patrol (`InitialPatrolCount = 4`) where two isolated unarmoured sentries (`> 15m` from mates) are eliminated silently via `.22 LR`, `Sidearm9mm`, or `DaggerFs`, when `Simulation.step` advances, then the remaining two unalerted patrol members stay `Patrolling` (`Awareness = 0.0`), `PatrolFallbackState` remains `NotTriggered` (no telepathic fallback), and `QrfWaveState` remains `Dormant`.

## Tests

- `WeaponAcousticsTests.Core_and_script_files_stay_under_750_lines_after_simulation_splits` — proves AC-1 (`SimulationInteractions.fs`, `SimulationPatrolAlert.fs`, `Acoustics.fs` exist, `< 750` lines across all `.fs`/`.cs`, zero `"Godot"` in `StayBehind.Core`).
- `WeaponAcousticsTests.ActiveWeaponSlot_profiles_enforce_range_ammo_consumption_dagger_stalk_and_22lr_armour_deflection` — proves AC-2 (`75m` `.22 LR` unarmoured 1-shot kill vs. `5`-damage armoured deflection + alert, `12m` `Sidearm9mm` ammo/kill, `2.2m` `DaggerFs` stalk + zero-ammo takedown).
- `WeaponAcousticsTests.AcousticTiers_distinguish_loud_QRF_suppressed_masked_investigation_and_silent_kills_without_premature_fallback` — proves AC-3 and AC-4 (`LoudUnsuppressed` map-wide QRF, `SuppressedSupersonic` `32m` `±12m` `Investigating` with `Dormant` QRF, silent kills at `> 4m` keeping mates `Patrolling` and `FallbackState = NotTriggered`).

## Files

- `src/StayBehind.Core/Acoustics.fs` (new; added to `StayBehind.Core.fsproj` after `Combat.fs`)
- `src/StayBehind.Core/SimulationInteractions.fs` (new; extracted from `SimulationSoldiers.fs`)
- `src/StayBehind.Core/SimulationPatrolAlert.fs` (new; extracted from `SimulationPatrol.fs`)
- `src/StayBehind.Core/Domain.fs` (`AcousticTier`, `PatrolPosture.Investigating`, `PatrolMemberState.IsArmoured` / `PostAnchor` / `InvestigateTarget`)
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Ai.fs`
- `src/StayBehind.Core/SimulationSoldiers.fs`
- `src/StayBehind.Core/SimulationPatrol.fs`
- `src/StayBehind.Core/QrfWave.fs`
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/InteropSimulationDtos.fs` (add `PatrolPostureKind.Investigating = 6` so `InteropSnapshotMapping` stays exhaustive)
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/WeaponAcousticsTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)

## Out of scope

- Corpse LOS discovery, `40.0s` missed-check-in timers, `6.0s` witness radio confirmation, and campaign `OperationRaidFold` armour seeding (Epic 02).
- C# `SpatialSensorService` `75m` / corpse raycasts, `CombatAudioPresenter` weapon cues, tracer masking, and HUD stealth indicators (Epic 03).

## Notes

- Standalone Slice 1 / legacy `CreateCombatScenario` and `CreateSlice1Scenario` default soldiers to `Unsuppressed556` (`LoudUnsuppressed`) and `PatrolMemberState.IsArmoured = false`, so every existing combat, shock, fallback, runner, and QRF test behaves identically to Slice 2B.
- For `.22 LR` effective range in `StayBehind.Core`: compute soldier engagement range per weapon (`Acoustics.effectiveWeaponRange state.WeaponRange state.Weather soldier`), using `75.0f * Weather.sightRangeMultiplier state.Weather` for `Suppressed22Lr` (so `.22 LR`'s magnified scope is not clamped to `state.MaxSightRange = 30m` when a sightline sample exists in `Sensors.Sightlines`!), `12.0f` for `Sidearm9mm`, `2.2f` for `DaggerFs`, and `min state.WeaponRange effectiveSightRange` for `5.56mm`/`5.45mm` rifles. Also allow `isPatrolMemberSpotted` to spot targets within a `.22 LR` carrier's `75m` optic envelope when `HasLineOfSight = true`.
- Gate `fallbackTriggeredNow` in `Simulation.fs` on at least one living garrison patrol member having `Awareness >= 1.0f || Posture = Engaging || Posture = Investigating` so silent kills out of sight/earshot do not telepathically trigger `FallingBack`.
- In `QrfWave.fs`, trigger immediate shot-based QRF only on `LoudUnsuppressed` shots (`GrenadeDetonated`, patrol rifle fire, or soldier `Unsuppressed556` / `Ru545` shots), not on `SuppressedSupersonic`, `SubsonicSilent`, or `MeleeSilent` attacks.
