# Epic 02 — Corpse Discovery LOS, Missed Check-Ins & Radio Confirmation

**Phase:** 02 Three-Tier Acoustics, Armour & Corpse Discovery
**Goal:** Add undiscovered corpse LOS detection, `40.0s` missed-check-in alert windows, a `6.0s` witness radio-confirmation gate before `QrfTriggered`, mixed campaign patrol armour seeding, and `Interop` DTO/event projections.
**Done criteria covered:** DC-4, DC-5

## Behaviour

Silent sentry eliminations (`SubsonicSilent` or `MeleeSilent`, plus unalerted `SuppressedSupersonic` kills) spawn a `Corpse` `LootNode` marked `IsCorpseDiscovered = false` with `CheckInRemainingSeconds = Some 40.0f`, whereas loud kills spawn corpses already discovered (`IsCorpseDiscovered = true`, `CheckInRemainingSeconds = None`). Each tick, `SimulationPatrolAlert` checks whether any living, non-escaped patrol member has forward or peripheral vision-cone LOS to an undiscovered corpse via `(patrolId, ActorId corpseNode.Id)` in `SensorSnapshot.Sightlines` within `effectiveSightRange`, and counts down `CheckInRemainingSeconds`. When a corpse is spotted or its check-in expires, `CorpseDiscovered` or `CheckInMissed` emits, nearby/garrison patrols enter `PatrolPosture.Investigating` sweeping around the corpse/post anchor without learning the squad's current coordinates (`KnownThreatPosition = None`), and a `6.0s` `SiteRadioConfirmRemainingSeconds` countdown begins—emitting `QrfTriggered` only if at least one alerted witness remains alive and un-escaped when the `6.0s` radio call completes. Campaign raid hydration (`Operation.beginRaid` / `beginRaidWithMap`) seeds mixed patrol armour (`IsArmoured = false` perimeter lookouts/campfire warmers vs. `IsArmoured = true` rifle regulars and QRF waves) and projects all new stealth fields through `Interop`.

## Acceptance criteria

- **AC-1** — Given an isolated sentry eliminated silently (`SubsonicSilent` or `MeleeSilent`), when inspecting `LootNodes` and `LootNodeSnapshotDto`, then `corpse-<id>` starts with `IsCorpseDiscovered = false` and `CheckInRemainingSeconds = 40.0f`, whereas a sentry killed by `LoudUnsuppressed` fire or a frag grenade starts with `IsCorpseDiscovered = true` and `CheckInRemainingSeconds = 0.0f` (`None`).
- **AC-2** — Given an undiscovered corpse and a living patrolmate, when `(patrolId, ActorId corpseId)` has `HasLineOfSight = true` inside the patrolmate's forward or peripheral vision cone (`<= effectiveSightRange`), then `IsCorpseDiscovered` flips to `true`, `SimEvent.CorpseDiscovered` emits, the patrolmate transitions to `PatrolPosture.Investigating` targeting the corpse position with `KnownThreatPosition = None` (squad coordinates remain unknown), and corpses behind the patrol's blind rear arc (`> 2.5m`) or with `HasLineOfSight = false` stay undiscovered.
- **AC-3** — Given an undiscovered corpse out of sight, when `40.0s` elapses without visual discovery, then `CheckInMissed` emits, garrison patrols enter `Investigating` toward the fallen sentry's `PostAnchor` (`KnownThreatPosition = None`), and a `6.0s` radio-confirmation window begins: if a living alerted witness survives `6.0s`, `QrfTriggered` starts the QRF countdown, whereas eliminating all living alerted witnesses within the `6.0s` window cancels the radio call and keeps `QrfWaveState = Dormant`.
- **AC-4** — Given a campaign raid started via `Operation.beginRaid` or `Operation.beginRaidWithMap` (and a spawned QRF wave), when inspecting `SimulationSnapshotDto`, then garrison patrols contain both `IsArmoured = false` lookouts/campfire warmers and `IsArmoured = true` regulars, all QRF wave members have `IsArmoured = true`, and `PatrolMemberSnapshotDto`, `LootNodeSnapshotDto`, `SimulationSnapshotDto`, and `SimEventDto` accurately project `IsArmoured`, `Investigating`, `IsCorpseDiscovered`, `CheckInRemainingSeconds`, `SiteRadioConfirmRemainingSeconds`, and `AcousticTier`.

## Tests

- `CorpseDiscoveryTests.Silent_kills_create_undiscovered_corpses_with_cone_LOS_check_in_expiry_and_cancellable_radio_window` — proves AC-1, AC-2, and AC-3 (silent vs. loud corpse creation, cone-gated corpse LOS, `40.0s` check-in expiry, `KnownThreatPosition = None`, and `6.0s` witness-cancellable radio QRF confirmation).
- `CorpseDiscoveryTests.BeginRaid_seeds_mixed_patrol_armour_and_Interop_projects_Investigating_armour_and_corpse_timers` — proves AC-4 (campaign mixed `IsArmoured` seeding, QRF `IsArmoured = true`, and full DTO/event mapping).

## Files

- `src/StayBehind.Core/Domain.fs` (`LootNode.IsCorpseDiscovered` / `CheckInRemainingSeconds`, `SimulationState.SiteRadioConfirmRemainingSeconds`, `SimEvent.CorpseDiscovered` / `CheckInMissed`)
- `src/StayBehind.Core/Logistics.fs` (`createCorpseLootNodeForMember` silent vs. loud helper)
- `src/StayBehind.Core/Acoustics.fs` (corpse check-in constants, default patrol armour classification)
- `src/StayBehind.Core/SimulationPatrolAlert.fs` (corpse cone-LOS check, check-in timer step, witness radio window)
- `src/StayBehind.Core/QrfWave.fs` (`IsArmoured = true` on spawned QRF members + witness radio confirmation trigger)
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/OperationRaidFold.fs` (delegate mixed `IsArmoured` patrol assignment to `Acoustics.fs` so `OperationRaidFold.fs` stays `< 750` lines)
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `tests/StayBehind.Core.Tests/CorpseDiscoveryTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)

## Out of scope

- Live Jolt physics raycasts for `(patrol.Id, corpseNode.Id)` in `SpatialSensorService.Sightlines.cs`, `CombatAudioPresenter` weapon audio cues, tracer suppression, and HUD/world badges (Epic 03).
- Explicit per-anchor armour metadata on POI `.tscn` chunks (Phase 03).

## Notes

- Keep `OperationRaidFold.fs` (`711L`) strictly `< 750` lines by putting patrol armour classification (`Acoustics.assignDefaultCampaignPatrolArmour`) inside `Acoustics.fs` and calling it in 1–2 lines from `OperationRaidFold.fs`.
- Direct visual contact with a squadmate (`Awareness >= 1.0` / `Posture = Engaging`) must still trigger `QrfTriggered` immediately with zero `6.0s` delay so `QrfScatterTests` (`AC-2b`) and `QrfWaveSpawningTests` stay 100% unchanged; the `6.0s` `SiteRadioConfirmRemainingSeconds` window applies specifically to indirect site-alert triggers (`CorpseDiscovered` / `CheckInMissed` while `Posture = Investigating` and `Awareness < 1.0`).
