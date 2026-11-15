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
