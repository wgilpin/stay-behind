# Epic 01 — Smoke Sightline Tracer

**Phase:** 05 Visual Smoke & Claymore Ambush Ordnance
**Goal:** Carry one smoke grenade from a kit-bar click through `UseKitItemAt` into an F# `ActiveSmokeCloud` that masks sightlines, and clear the C# pursuit hold through the cloud.
**Done criteria covered:** DC-1, DC-2, DC-3, DC-7 (smoke part)

## Behaviour

A player selects a soldier carrying smoke, clicks `SMOKE xN` on the kit bar, and clicks a world point within `16m`. The soldier holds and throws. After `1.0s` a `5.5m` cloud exists for `14s`. While it exists, no sightline crossing it gives LOS, so patrols stop spotting and shooting through it, the drone cannot spot through it, corpses behind it stay undiscovered, and woodland `BaseExposure` drops. Patrols that were holding pursuit on a soldier behind the cloud lose the hold. The cloud has no visuals until epic 04; the effect is visible through patrol behaviour and HUD exposure.

## Acceptance criteria

- **AC-1** — Given a living soldier with `Loadout.SmokeGrenades = 1`, when `UseKitItemAt(actorId, "smoke", target)` arrives with `target` `10m` away, then the soldier's order becomes Hold, `SmokeThrown` is emitted, `SmokeGrenades = 0`, no cloud exists before `1.0s`, an `ActiveSmokeCloud` with radius `5.5` centred on `target` exists after `1.0s`, and after a further `14s` `SmokeDissipated` is emitted and the cloud is removed.
- **AC-2** — Given a soldier with `SmokeGrenades = 0`, or a target `16.1m` away, or a dead thrower, when `UseKitItemAt(..., "smoke", ...)` arrives, then state is unchanged and no event is emitted, and `Enum.GetValues<PlayerCommandKind>` still has `16` values.
- **AC-3** — Given an active cloud and a `SensorSnapshot` where soldier↔patrol, `drone`↔patrol, patrol↔corpse-node, and `BaseExposure` pairs report LOS across the cloud (plus one pair alongside it), when `Simulation.step` runs, then every crossing pair is treated as no-LOS by combat, detection, drone spotting, corpse discovery, and `BaseExposure`, the alongside pair keeps LOS, and after dissipation the crossing pairs regain LOS.
- **AC-4** — Given a campaign raid in which a soldier throws their only smoke grenade, when the raid folds back to the Hideout, then that soldier's persistent `Loadout.SmokeGrenades` is `0`.
- **AC-5** — Given a `SimulationSnapshotDto` carrying an `ActiveSmokeCloudDto` between a patrol and a soldier with a live pursuit expiry, when `SpatialSensorService` resolves patrol sightlines with no raw LOS, then the hold is removed and LOS is not granted, and a pair not crossing the cloud keeps its hold.
- **AC-6** — Given a selected soldier with smoke, when the `SMOKE` kit button is pressed, then smoke world-targeting starts with a `16m` range (out-of-range slash cursor), a left-click in range produces `PlayerCommandDto.UseKitItemAt(actorId, "smoke", point)`, and right-click or `Esc` cancels without a command.

## Tests

- `SmokeSightlineTests.UseKitItemAt_smoke_throws_within_16m_spawns_5_5m_cloud_after_fuse_and_dissipates_after_14s` — AC-1.
- `SmokeSightlineTests.Smoke_throw_rejects_out_of_range_zero_count_and_dead_and_keeps_16_command_kinds` — AC-2.
- `SmokeSightlineTests.Active_cloud_masks_soldier_patrol_drone_corpse_and_base_exposure_sightlines_until_dissipated` — AC-3.
- `SmokeSightlineTests.Patrol_does_not_spot_soldier_through_smoke` — AC-3 (end-to-end through `Simulation.step`).
- `SmokeSightlineTests.Smoke_decrement_persists_through_raid_fold` — AC-4.
- `SmokeSightlineTests.Snapshot_exposes_smoke_clouds_and_SpatialSensorService_drops_pursuit_hold_through_smoke` — AC-5 (reflection on `StayBehind.dll`).
- `SmokeSightlineTests.Kit_bar_smoke_button_enters_16m_targeting_and_dispatches_UseKitItemAt` — AC-6 (reflection on static `Resolve*` helpers and the `.tscn` button node).

## Files

- `src/StayBehind.Core/AmbushOrdnance.fs` (new; add to `StayBehind.Core.fsproj` after `Grenades.fs`): smoke constants, `tryThrowSmoke`, `stepSmokeClouds`, `segmentCrossesCloud`, `maskSightlines`.
- `src/StayBehind.Core/Domain.fs`: `ActiveSmokeCloud`, `SimulationState.ActiveSmokeClouds` / `NextSmokeCloudId`, `SimEvent.SmokeThrown` / `SmokeDissipated`, and a positioned kit command (for example `UseKitItemAt of ActorId * string * Vec3`).
- `src/StayBehind.Core/Loadout.fs`: a kit-key parser that recognises `smoke` alongside `weapon:*` and leaves room for Phase 04 keys.
- `src/StayBehind.Core/Simulation.fs`: apply `AmbushOrdnance.maskSightlines` to `input.Sensors` once at the top of the step; step clouds.
- `src/StayBehind.Core/SimulationCommands.fs` (618): route the new command to `AmbushOrdnance` with a one-line match. Split it first if the change pushes it further over 600.
- `src/StayBehind.Core/InteropOrdnanceDtos.fs` (new): `ActiveSmokeCloudDto`. `InteropSimulationDtos.fs`: `UseKitItemAt` factory and `SimEventKind.SmokeThrown = 22`, `SmokeDissipated = 23`. `InteropSnapshotMapping.fs`, `InteropSimulationSnapshotDto.fs`: map the command, events, and the cloud array (new overload).
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs`: smoke check inside the pursuit-hold branch.
- `src/StayBehind/Scripts/Presentation/TacticalHud.KitBar.cs`, `src/StayBehind/Scenes/Ui/TacticalHud.tscn`: `KitSmokeButton`.
- `src/StayBehind/Scripts/Input/CommandController.KitActions.cs`, `CommandController.Grenades.cs`: a targeting kind (`Frag` / `Smoke`) with per-kind range and dispatch.
- `tests/StayBehind.Core.Tests/SmokeSightlineTests.fs` (new; add to the `.fsproj`).

## Out of scope

- Smoke and Claymore visuals and audio (epic 04).
- Claymores (epics 02 and 03).

## Notes

- Mask on the XZ plane: a pair is blocked when the segment between its two positions comes within `Radius` of the cloud centre. Resolve positions from `SimulationState` soldiers, patrol members, the `drone` observer (`SimulationPresets.DroneObserverId`), and corpse `LootNodes`. Unknown ids stay unmasked.
- Mirror `Grenades.fs` (`MaxThrowRangeMeters = 16`, `tryThrow`, `stepActiveGrenades`) and how frag throws are wired in `SimulationCommands.applyCommand` (L572-576). The fold tuple there may need widening for clouds.
- Decrement `soldier.Loadout.SmokeGrenades` (not `soldier.Grenades`, which is frag-only). `OperationRaidFold.fs` L555 already keeps survivor loadouts.
- `PlayerCommandKind` must stay `16`; 11 test sites assert it.
- `CONTEXT.md` still says `PlayerCommandKind = 15`. Correct it to `16` while here.
