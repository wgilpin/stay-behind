# Phase 02 — Three-Tier Acoustics, Armour & Corpse Discovery

**Goal:** Split `SimulationPatrol.fs`, `SimulationSoldiers.fs`, and `Simulation.fs` (`< 750` lines) and replace map-wide gunshot alerts with three-tier weapon acoustics, `IsArmoured` regulars vs. unarmoured lookouts, and corpse-discovery / missed-check-in alert windows.

## Scope

- Pure F# file splits in `StayBehind.Core` (`SimulationInteractions.fs` extracted from `SimulationSoldiers.fs`, `SimulationPatrolAlert.fs` extracted from `SimulationPatrol.fs`, and step-stage extraction from `Simulation.fs`) so every `.fs` and `.cs` file stays strictly `< 750` lines.
- Pure F# `Acoustics.fs` (`AcousticTier`, active-weapon range/ammo/damage profiles across `Unsuppressed556`, `Suppressed556`, `Suppressed22Lr`, `Ru545`, `Sidearm9mm`, and `DaggerFs`, body-armour `.22 LR` deflection, three-tier acoustic propagation, `PatrolPosture.Investigating`, corpse-LOS discovery, missed-check-in timers, and `6.0s` witness radio-confirmation window in `QrfWave.fs`).
- `OperationRaidFold.fs`, `SimulationPresets.fs`, and `Interop*` wiring for mixed patrol armour (`IsArmoured`), `PatrolPostureKind.Investigating`, corpse discovery / check-in DTO fields, and stealth `SimEventKind`s.
- `SpatialSensorService.Sightlines.cs` (`75m` `.22 LR` sightline envelope + `(patrol.Id, corpseNode.Id)` undiscovered-corpse LOS raycasts), `CombatAudioPresenter.cs` weapon-tier cues, `ActorPresenter` tracer masking + armour/investigation/corpse badges, and `TacticalHud` stealth status formatting.

## Done criteria

- **DC-1** — Every `.fs` file in `StayBehind.Core` and `.cs` file in `StayBehind/Scripts` stays strictly `< 750` lines after extracting `SimulationInteractions.fs` and `SimulationPatrolAlert.fs` (and trimming `Simulation.fs`), `StayBehind.Core` retains zero `GodotSharp` references, and all existing Slice 1, 2A, 2B, and Phase 01 suites remain green.
- **DC-2** — Active weapon slots enforce distinct range, ammo-pool, and armour rules: `Unsuppressed556`, `Suppressed556`, and `Ru545` engage up to `22m` consuming `AmmoRounds`; `Suppressed22Lr` engages up to `75m` consuming `Ammo22LrRounds` and kills unarmoured sentries (`IsArmoured = false`, `100` damage) in one hit while dealing `5` chip damage and immediately alerting armoured regulars (`IsArmoured = true`); `Sidearm9mm` engages up to `12m` consuming `Ammo9mmRounds` (`100` damage vs. unalerted sentries, `35` in open combat); and `DaggerFs` stalks into `<= 2.2m` consuming zero ammo for a `100`-damage takedown.
- **DC-3** — Attacks propagate across three acoustic tiers instead of unconditional map-wide shock: `LoudUnsuppressed` (`Unsuppressed556`, `Ru545`, frag grenades, patrol rifles) alerts patrols map-wide to `Engaging` and triggers QRF immediately; `SuppressedSupersonic` (`Suppressed556`) does not trigger QRF from the shot alone and puts unalerted patrols within `32m` into `Investigating` (`Awareness < 1.0`) around a `±12m` masked origin (escalating to `Engaging` + QRF on visual LOS or surviving-target impact); and `SubsonicSilent` (`.22 LR`, `9mm`, `<= 4.0m` hearing radius) and `MeleeSilent` (`DaggerFs`, `<= 1.5m` hearing radius) eliminate isolated unarmoured sentries without alerting distant mates, triggering premature `FallingBack`, or starting QRF.
- **DC-4** — Silent kills spawn undiscovered `Corpse` nodes (`IsCorpseDiscovered = false`) with a `40.0s` missed-check-in countdown (`CheckInRemainingSeconds`): when a living patrolmate gains forward/peripheral cone LOS to an undiscovered corpse within effective sight range—or when `CheckInRemainingSeconds` reaches `0.0s`—patrols enter `Investigating` around the corpse/post anchor without learning the squad's coordinates, starting a `6.0s` radio-confirmation window that triggers `QrfTriggered` unless all alerted witnesses are eliminated before it expires.
- **DC-5** — Campaign raid hydration (`Operation.beginRaid` / `beginRaidWithMap`) seeds mixed patrol armour (`IsArmoured = false` perimeter lookouts/campfire warmers alongside `IsArmoured = true` rifle regulars and QRF waves) and projects `PatrolPostureKind.Investigating`, `PatrolMemberSnapshotDto.IsArmoured`, `LootNodeSnapshotDto.IsCorpseDiscovered` / `CheckInRemainingSeconds`, active-weapon `AcousticTier`, and corpse/check-in events through `Interop`.
- **DC-6** — `SpatialSensorService.Sightlines.cs` widens soldier-patrol sightline sampling to `75m` when a soldier carries/equips `Suppressed22Lr` and samples `(patrol.Id, corpseNode.Id)` sightlines for undiscovered corpses; `CombatAudioPresenter.ResolveShotFiredCueKeys` resolves distinct cues for unsuppressed (`sfx_rifle_uk`), suppressed `5.56mm`, subsonic `.22 LR`/`9mm`, and F-S dagger attacks with zero ambiguous reflection overloads (keeping `AmbienceAndUiAudioPresenter*.cs` at `3` files and `ThreatAudioPresenter*.cs` at `2` files); `ActorPresenter` suppresses bright bullet tracers on subsonic/melee attacks; and `ActorPresenter` / `TacticalHud` format patrol armour/investigation and corpse check-in indicators cleanly.

## Not in this phase

- Quiet fence/door breaching (`BoltCutters` / `PryBar`) and runtime navmesh re-baking on `Farmstead` / `RoadsideRelay` POI chunks (Phase 03).
- Delay-fuzed PE8 ghost timers and silent thermite equipment burns (Phase 04).
- Visual break-contact smoke grenades and emplaced Claymore mines (Phase 05).
- Guard dogs, CCTV cameras, shootable floodlights, and thermal optics (Slice 5).

## Epics

- `epic-01-weapon-profiles-acoustics.md` — Split `SimulationSoldiers.fs`, `SimulationPatrol.fs`, and `Simulation.fs` (`< 750` lines), add `Acoustics.fs`, active-weapon range/ammo/armour combat rules, and three-tier acoustic propagation (`Investigating` vs. `Engaging` + QRF).
- `epic-02-corpse-checkin-windows.md` — Add undiscovered corpse LOS detection, `40.0s` missed-check-in timers, `6.0s` witness radio-confirmation QRF gating, mixed campaign patrol armour seeding, and `Interop` DTO/event projections.
- `epic-03-sensors-audio-hud.md` — Wire `75m` `.22 LR` and undiscovered-corpse sightlines in `SpatialSensorService.Sightlines.cs`, weapon-tier audio cues in `CombatAudioPresenter.cs`, subsonic/dagger tracer suppression, and armour/investigation/check-in HUD formatting.

## Risks

- **Near-cap files (`OperationRaidFold.fs` at `711L`, `ActorPresenter.cs` at `738L`):** Keep `OperationRaidFold.fs` edits minimal by placing patrol-armour helpers in `Acoustics.fs`, and place any new C# actor visual/badge helpers in `ActorPresenter.PatrolAndProps.cs` (`477L`) or `ActorPresenter.RigAndTracers.cs` (`544L`) rather than `ActorPresenter.cs`.
- **Legacy Slice 1/2A/2B combat & QRF test regressions:** Standalone scenarios (`CreateCombatScenario`, `CreateSlice1Scenario`) default soldiers to `Unsuppressed556` (`LoudUnsuppressed`), preserving instant map-wide shock and immediate `QrfTriggered` on the first unsuppressed shot (`QrfScatterTests`). Gating `fallbackTriggeredNow` on living patrol alertness prevents 2 silent sentry kills from telepathically alerting unalerted guards while keeping loud firefight fallback identical.
