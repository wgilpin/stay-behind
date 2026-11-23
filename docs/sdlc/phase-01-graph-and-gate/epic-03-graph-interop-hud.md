# Epic 03 — Graph Snapshot Interop & Headworks Gate HUD Feedback

**Phase:** 01 Causal Graph & Headworks Gate
**Goal:** Expose `SabotageGraphSnapshotDto` and Headworks gate state through `Interop`, `SimulationHost`, `TacticalHud`, and `HideoutScreenController` without `.tscn` edits or `BoxMesh` regressions.
**Done criteria covered:** DC-6

## Behaviour

`InteropSabotageGraphDtos.fs` and `Interop.fs` expose `GetSabotageGraphSnapshot(op)` returning the full graph nodes, edges, `NightsRemaining`, `IsHeadworksVulnerable`, and `IsHeadworksDestroyed`, while `SimulationSnapshotDto` adds `IsHeadworksVulnerable` as a trailing constructor argument with all legacy constructor overloads preserved. During a tactical raid, `SimulationHost` forwards `HeadworksGateBlocked` when a player attempts to charge a sealed Headworks, `TacticalHud` surfaces a clear gate-blocked prompt and displays Headworks readiness (`HEADWORKS SEALED — OPEN A VECTOR` vs. `HEADWORKS VULNERABLE — PLANT CHARGE` vs. `HEADWORKS DESTROYED — EXTRACT!`), and `HideoutScreenController.Parish.cs` updates parish completion and victory banner text to reflect Headworks destruction and countdown nights remaining.

## Acceptance criteria

- **AC-1** — Given a parish `OperationState`, when `Interop.GetSabotageGraphSnapshot(op)` is called, then it returns a `SabotageGraphSnapshotDto` with all generated nodes, edges, `NightsRemaining = max 0 (7 - NightsElapsed)`, `IsHeadworksVulnerable`, and `IsHeadworksDestroyed` (and returns an empty safe snapshot when `op.Parish` is `None`).
- **AC-2** — Given a parish `SimulationState`, when `Interop.ToSnapshot(state)` is called, then `SimulationSnapshotDto.IsHeadworksVulnerable` reflects `state.ParishModifiers.IsHeadworksVulnerable`, every legacy `SimulationSnapshotDto` constructor overload remains usable, and `TacticalHud.FormatHeadworksObjectiveText` (and `HideoutScreenController.IsParishSabotageComplete` / `FormatParishVictoryBannerText`) accurately reflect sealed, vulnerable, and destroyed Headworks states.
- **AC-3** — Given `SimulationHost` and `TacticalHud`, when `HeadworksGateBlocked` fires in `Interop.Step`, then `SimulationHost` emits `HeadworksGateBlocked` and `TacticalHud` surfaces gate-blocked feedback without modifying `.tscn` scenes or introducing `BoxMesh` anywhere, and the full headless `ParishFinaleEndToEndTests` campaign check passes.

## Tests

- `SabotageGraphInteropAndHudTests.Interop_GetSabotageGraphSnapshot_SimulationHost_and_TacticalHud_surface_gate_and_Headworks_status` — proves AC-1, AC-2, and AC-3 (via `StayBehindAssemblyContext` reflection + `Interop` assertions).
- `ParishFinaleEndToEndTests` — updated for 7-night clock (`DAY 1 / 7`), Night 1 vector opening -> Night 2 vulnerable Headworks demolition, and Headworks victory banner (`SECTOR SECURED — BUNKER HEADWORKS DESTROYED`).

## Files

- `src/StayBehind.Core/InteropSabotageGraphDtos.fs` (new, `< 400L`)
- `src/StayBehind.Core/InteropSimulationSnapshotDto.fs` (trailing ctor overload only; keep under `600L`)
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind.Core/InteropOperation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.Queries.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.KitBarSabotage.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Parish.cs`
- `tests/StayBehind.Core.Tests/SabotageGraphInteropAndHudTests.fs` (new)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/ParishHideoutAndHudBridgeTests.fs` (update Headworks victory expectation if needed)
- `tests/StayBehind.Core.Tests/ParishFinaleEndToEndTests.fs` (update Night 1 -> Night 2 Headworks vector unlock & victory banner expectations)

## Out of scope

- Visual OB Corkboard panel (`CorkboardLayoutModel`, `ObCorkboardControl`, `HideoutScreenController.Corkboard.cs`) — Phase 03.
- Pre-sortie VHF QRF lure toggle — Phase 03.

## Notes

- Keep `SimulationHost.cs` `CurrentRoe` and `CanExtract` untouched (`AGENTS.md`).
- Keep `PlayerCommandKind = 16` unchanged (`CONTEXT.md`).
- In `ParishFinaleEndToEndTests.fs`, Night 1 rigs `roadside_relay_poi:relay-mast-pe8` and `russian_garrison_poi:garrison-fuel-depot`. Ensure the seeded sabotage graph's non-burnable Direct Breach fallback vector (or seed-77 vector) can be opened by those Night 1 sabotage actions (or have the headless test script also collect the required POI leverage pickup if needed) so Night 2 legitimately unlocks and destroys `garrison-hq-dump`!
- Avoid `new Godot.*` static initializers on C# presenters loaded via `StayBehindAssemblyContext` (`AGENTS.md`).
