# Epic 03 — Comms Relay Rigging, Immediate QRF, and Operation Victory

**Phase:** 05 Roadside Pharmacy and Comms Relay Finale
**Goal:** Wire `LootNodeKind.CommsRelay` (`relay-comms`), timed `RiggingRelay` (`OrderInteract`) with immediate `QRF` countdown trigger, `TacticalHud` relay status, and `OperationVictory` + `OperationVictoryBanner` upon bergen extraction.
**Done criteria covered:** DC-3, DC-4, DC-5, DC-6, DC-7

## Behaviour

After this epic, the Slice 2A 5–7 day operation has a complete win/loss arc. Inside `RoadsideRelay.tscn`'s northern fenced compound sits the `CommsRelay` interactable (`relay-comms`). Until the squad holds at least `1` `DemoParts` and `1` `RelayCodes` (staged from hideout `Supplies` at raid launch or scavenged during the raid), `relay-comms` displays `[LOCKED: NEED DEMO + CODES]` and ignores rigging attempts. Once prerequisites are met, right-clicking `relay-comms` sends a soldier to rig demolition charges over a `4.0s` `RiggingRelay` bar (`RIGGING` on `TacticalHud`); completing the rig marks `IsRelayRigged = true`, immediately triggers the `QRF` countdown even on a silent ghost raid, and extracting at cached bergens before `QRF` reaches `0:00` wins the operation (`OPERATION COMPLETE — RELAY DESTROYED`).

## Acceptance criteria

- **AC-1** — Given `Domain.fs`, `Logistics.fs`, and `Simulation.fs`, `RoadsideRelay` raids include `relay-comms` (`LootNodeKind.CommsRelay`, `SearchDurationSeconds = 4.0f`) inside the fenced compound (`<= 0.6m` XZ from `NavigationMesh_roadside_relay`); `Simulation.canRigRelay` is `true` iff `not state.IsRelayRigged` and combined `(staged hideout + in-raid carried/cached)` stores satisfy `DemolitionParts >= 1` and `RelayCodes >= 1`; `OrderInteract(actorId, NodeId "relay-comms")` is ignored when `canRigRelay = false`, and when `true` moves the soldier within `DefaultInteractRadius` (`2.2m`) and ticks `SoldierInteraction.RiggingRelay(nodeId, remaining, 4.0f)` while cancelling cleanly (`IsRelayRigged = false`) on movement, stance change, attack, bergen/extract/retreat order, or `ActorDamaged` (`damage > 0`).
- **AC-2** — Given `RiggingRelay` reaching `0.0f` during `Simulation.step`, `SimulationState.IsRelayRigged` becomes `true`, `ActiveOrder` returns to `Hold` with `ActiveInteraction = None`, `SimEvent.RelayRigged(actorId, nodeId)` (`SimEventKind.RelayRigged`) is emitted, and when `EnableQrfTimer = true`: if `QrfRemainingSeconds = None`, `QrfRemainingSeconds` immediately initializes to `Some state.QrfTriggerDurationSeconds` (emitting `SimEvent.QrfTriggered`), whereas if `QrfRemainingSeconds = Some r` is already counting down, `r` continues decrementing without resetting upward.
- **AC-3** — Given `Operation.resolveRaid`, when `raid.IsRelayRigged = true` and `raid.Outcome = Victory(extracted, lost)` with at least `1` living extracted soldier (`not allDead`), `OperationState.Outcome` transitions to `OperationVictory` (even when `op.Day = op.MaxDays`, consuming `1` `DemolitionParts` and `1` `RelayCodes`); whereas `RetreatedMapEdge`, `ScatteredByQrf`, or `Defeat` when `raid.IsRelayRigged = true` does NOT transition to `OperationVictory` (leaving `IsRelayRigged` unfulfilled for future raids if days and survivors remain).
- **AC-4** — Given `LootInteractablePresenter.cs`, `CommandController.cs`, `TacticalHud.tscn`, and `TacticalHud.cs`, `LootInteractablePresenter` renders `LootNodeKind.CommsRelay` on layer 32 (`Interactables`) without `BoxMesh` (`[LOCKED: NEED DEMO+CODES]` vs. `[RIG CHARGES]` vs. `[RIGGED — EXTRACT!]`), `CommandController` right-click enqueues `PlayerCommandDto.Interact` (`PlayerCommandKind` remains `14` cases), and `TacticalHud` renders `RelayObjectiveLabel` (`mouse_filter = 2`) plus `RIGGING` progress on `SelectedSearchLabel`/`SelectedSearchBar`.
- **AC-5** — Given `HideoutScreen.tscn` and `HideoutScreenController.cs`, `OperationOutcomeKind.Victory` reveals `OperationVictoryBanner` (`OPERATION COMPLETE — RELAY DESTROYED`) with a working `VictoryNewOperationButton` (`StartNewOperation`), disables raid/rest actions until reset, and preserves all Phase 01–04 `HideoutScreen` and `TacticalHud` contracts.

## Tests

- `CommsRelayFinaleTests.OrderInteract_on_CommsRelay_requires_DemoParts_and_RelayCodes_ticks_RiggingRelay_and_cancels_on_interrupts` — proves `AC-1`.
- `CommsRelayFinaleTests.Completing_RiggingRelay_marks_IsRelayRigged_and_immediately_starts_Qrf_countdown_from_covert` — proves `AC-2`.
- `CommsRelayFinaleTests.Extracting_at_bergens_with_rigged_relay_awards_OperationVictory_even_on_final_day_while_retreat_or_scatter_does_not` — proves `AC-3`.
- `CommsRelayFinaleTests.LootInteractablePresenter_CommandController_and_TacticalHud_present_CommsRelay_without_BoxMesh_or_new_PlayerCommandKind` — proves `AC-4` and `DC-7`.
- `CommsRelayFinaleTests.HideoutScreen_displays_OperationVictoryBanner_and_resets_via_StartNewOperation` — proves `AC-5`.
- `CommsRelayFinaleTests.Full_operation_scavenge_Farmstead_and_RoadsideRelay_rig_relay_and_extract_before_Qrf_victory_roundtrip` — proves end-to-end `DC-3`, `DC-4`, `DC-5`, and `DC-6` simulation seam.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Logistics.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/CommsRelayFinaleTests.fs`

## Out of scope

Spawned QRF combat waves, multiple demolition objectives, or campaign save-file persistence (explicitly out of scope for Slice 2A).

## Notes

- Reuse `PlayerCommandDto.Interact(actorId, "relay-comms")` rather than adding a 15th `PlayerCommandKind` enum value so `AmbienceAndUiSfxTests` (`Assert.Equal(14, allCommandKinds.Length)`) stays untouched.
- Every non-button node added to `TacticalHud.tscn` (`RelayObjectiveLabel`) MUST explicitly set `mouse_filter = 2`, and `VictoryNewOperationButton` on `HideoutScreen.tscn` uses `mouse_filter = 0`.
- Check `OperationVictory` BEFORE checking `nextDay > op.MaxDays` in `Operation.resolveRaid` so rigging the relay and extracting at bergens on Day `7 / 7` wins the operation cleanly!
