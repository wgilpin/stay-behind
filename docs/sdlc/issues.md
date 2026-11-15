# Issues — Stay-Behind UK (Slice 2A)

One line per issue, newest last. Status is `open`, `scheduled`, `fixed`,
or `dropped`. This file records issues. It never records stage status.

## ISS-10 — Update 3D bergen stash prompt in ActorPresenter.PresentBergenStash to check snapshot.CanExtract instead of snapshot.IsPatrolRouted.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Found during `epic-01-open-bergen-extraction` review: `src/StayBehind/Scripts/Presentation/ActorPresenter.cs#L701` still checks `snapshot.IsPatrolRouted`, so the 3D stash label displays `BERGENS [CACHED]` instead of `EXTRACT [E / RMB]` during open extraction while `TacticalHud` shows `BERGEN: CACHED [EXTRACT READY]`.

## ISS-11 — Replace raw F# DU comparison in OperationSessionCoordinator.QueueRaid with OperationOutcomeKind.Active.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Found during `epic-02-operation-hideout-screen` review: `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` compares `_operationState.Outcome != OperationOutcome.OperationActive` directly in C# instead of checking `CurrentSnapshot.Outcome != OperationOutcomeKind.Active` through the `Interop.fs` façade (ADR 0001).

## ISS-12 — Route HideoutScreen-to-raid scene transitions through OperationSession instead of HideoutScreenController.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Found during `epic-02-operation-hideout-screen` review: `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs` hardcodes `FarmsteadScenePath` and calls `GetTree().ChangeSceneToFile` directly rather than delegating scene switching to `OperationSession` as sketched in `docs/sdlc/architecture.md`.

## ISS-13 — Run manual Godot desktop walkthrough (DC-6) for HideoutScreen to FarmsteadSlice1 roundtrip.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Logged from `epic-03-raid-roundtrip-flow`: run `godot --path src/StayBehind` to visually verify `HideoutScreen` -> `LAUNCH RAID` -> `B` + `E` open extraction -> `RETURN TO HIDEOUT` -> `DAY 2 / 7` and wounded/`KIA` carryover in Godot 4.7.2.

## ISS-14 — Preserve uncarried overflow bundles in CachedBergenLoot when retrieving a bergen cache with fewer soldiers in range.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Logged from `epic-01-timed-scavenging-bergens`: `Logistics.retrieveOrDepositAtCache` (`src/StayBehind.Core/Logistics.fs` lines 115–131) clears `CachedBergenLoot` even when fewer soldiers are in range than cached loot slots require; preserve uncarried overflow bundles in `CachedBergenLoot` (or retain `CachedAt`).

## ISS-15 — Allow right-click ground move fallthrough on emptied loot colliders before visual despawn.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Logged from `epic-01-timed-scavenging-bergens`: `CommandController.cs` (lines 686–696) returns `false` when right-clicking an already-emptied `loot_node_id` collider before visual despawn instead of falling through to a normal ground move order.

## ISS-16 — Update architecture doc for Phase 02 scavenging, bergen cache, and SoldierState ammo fields.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Logged from `epic-01-timed-scavenging-bergens` and `epic-03-calibre-ammo-scarcity`: update `docs/sdlc/architecture.md` (lines 77–78) to reflect `SimulationState.CachedBergenLoot`, `Searching(nodeId, remainingSeconds, totalSeconds)`, and single `SoldierState.AmmoRounds: int` (replacing `LoadedRounds` / `SpareMags`).

## ISS-17 — Run manual Godot desktop walkthrough (DC-7) for multi-raid scavenge, retreat, and 5.45mm armoury swap.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Logged from `epic-04-hideout-armoury-stockpile`: run `godot --path src/StayBehind` to visually verify `HideoutScreen` stockpile readout, multi-raid scavenge/retreat carryover, and 5.45mm rifle assignment in Godot 4.7.2.

## ISS-18 — Run manual Godot desktop walkthrough (DC-6) for runners, Parish Alert scaling, and QRF 0:00 scatter.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Logged from `epic-03-parish-alert-escalation`: run `godot --path src/StayBehind` to visually verify `QRF: COVERT` ghost extraction, loud-contact `QRF: MM:SS` countdown, broken-patrol runner escape spiking `PARISH ALERT` and `HIDEOUT COMPROMISE`, scaled patrols on Raid 2, and `QRF = 0:00` Fighting-Order scatter.

## ISS-19 — Update docs/sdlc/architecture.md for Phase 05 site loot intel and comms relay state fields.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Found during `epic-02-site-loot-and-demolition-prep` and `epic-03-comms-relay-rigging-finale` reviews: `docs/sdlc/architecture.md` line 75 still lists forecasted `Weather` and patrol strength inside `SiteIntelState` rather than `OperationState` (`Weather` global, patrol strength derived from `ParishAlert` + `TargetSite`), and `## Data` omits Phase 05 fields (`StagedDemolitionParts`, `StagedRelayCodes`, `IsRelayRigged`, `LootNodeKind.CommsRelay`, `RiggingRelay`).

## ISS-20 — Run manual Godot desktop walkthrough (DC-6) for RoadsideRelay pharmacy, comms relay rigging, and operation victory.

**Raised:** 2026-11-15
**Status:** open
**Lands in:** unplanned

Logged from Phase 05 (`test-plan.md` DC-6): run `godot --path src/StayBehind` to visually verify multi-site `Farmstead` -> `RoadsideRelay.tscn` raids, pharmacy cutaway roof hide/restore, `4.0s` `RIGGING` completion triggering `QRF: MM:SS` from covert, bergen extraction before `0:00`, and `OPERATION COMPLETE — RELAY DESTROYED` with `NEW OPERATION` reset.
