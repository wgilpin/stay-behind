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

---

## Build note — 2026-11-23

**Result:** green

### Tasks done

- Added `src/StayBehind.Core/InteropSabotageGraphDtos.fs` (`147L`, `< 400L`) defining `SabotageNodeKindDto`, `SabotageNodeStatusDto`, `SabotageGateKindDto`, `SabotageNodeDto`, `SabotageEdgeDto`, `SabotageGraphSnapshotDto` (`NightsRemaining = max 0 (OperationalClockTotalNights - NightsElapsed)` and `SabotageGraphSnapshotDto.Empty` for `Parish = None`), and `InteropSabotageGraphMapping.toSabotageGraphSnapshotDto`; registered in `StayBehind.Core.fsproj` and exposed via `InteropOperation.GetSabotageGraphSnapshot` and `Interop.GetSabotageGraphSnapshot`.
- Added trailing `isHeadworksVulnerable: bool` constructor parameter and `IsHeadworksVulnerable` property to `SimulationSnapshotDto` (`InteropSimulationSnapshotDto.fs`, `522L < 600L`) while preserving all legacy constructor overloads (forwarding `false`), and wired `state.ParishModifiers.IsHeadworksVulnerable` in `InteropSnapshotMapping.fs`.
- Added `HeadworksGateBlocked(string actorId, string nodeId)` signal and `SimEventKind.HeadworksGateBlocked` dispatch in `SimulationHost.cs` (keeping `CurrentRoe` and `CanExtract` inside `SimulationHost.cs`) and `IsHeadworksVulnerable` in `SimulationHost.Queries.cs`, plus `GetSabotageGraphStateForTest` in `OperationSession.Parish.cs` for headless GDScript verification.
- Implemented `TacticalHud.FormatHeadworksObjectiveText`, `TacticalHud.IsHeadworksDestroyed`, `TacticalHud.FormatHeadworksGateBlockedText`, `OnHeadworksGateBlocked`, `TickHeadworksGateBlockedNotice`, `IsHeadworksGateBlockedNoticeVisible`, and `HeadworksGateBlockedText` in `TacticalHud.KitBarSabotage.cs`, wired signal subscription and tick countdown in `TacticalHud.cs` and `TacticalHud.BannersAndWiring.cs`, updated `UpdateRelayObjectiveStatus` in `TacticalHud.Panels.cs`, and routed Parish `FormatParishObjectiveText`, `FormatRelayObjectiveText`, and `FormatSquadExtractionStatusText` in `TacticalHud.Formatting.cs` (`HEADWORKS SEALED — OPEN A VECTOR`, `HEADWORKS VULNERABLE — PLANT CHARGE`, `HEADWORKS: PE8 ARMED Xs — EXTRACT!`, `HEADWORKS: THERMITE BURNING — EXTRACT!`, and `HEADWORKS DESTROYED — EXTRACT!`) without modifying `.tscn` scenes or introducing `BoxMesh`.
- Updated `HideoutScreenController.Parish.cs` (`113L`) so `IsParishSabotageComplete` requires Headworks destruction (`IsGarrisonHqSabotaged || Outcome == OperationOutcomeKind.Victory`), `FormatParishVictoryBannerText` returns `"SECTOR SECURED — BUNKER HEADWORKS DESTROYED"`, `FormatParishStatusText` includes `NIGHTS LEFT: {nightsRemaining}`, and added `FormatParishGraphStatusText`.
- Updated `ParishHideoutAndHudBridgeTests.fs` and `ParishFinaleEndToEndTests.fs` for the 7-night clock, Night 1 `HeadworksGateBlocked` HUD feedback, Night 1 vector opening -> Night 2 vulnerable Headworks demolition, `"HEADWORKS DESTROYED — EXTRACT!"`, and `"SECTOR SECURED — BUNKER HEADWORKS DESTROYED"`, while leaving all `Parish = None` legacy assertions intact.

### Tests added

- `tests/StayBehind.Core.Tests/SabotageGraphInteropAndHudTests.fs`:
  - `Interop_GetSabotageGraphSnapshot_SimulationHost_and_TacticalHud_surface_gate_and_Headworks_status`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   400, Skipped:     0, Total:   400, Duration: 1 m 5 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Added `TickHeadworksGateBlockedNotice((float)delta)` in `TacticalHud.BannersAndWiring.cs`, `HeadworksGateBlocked` subscription in `TacticalHud.cs`, `FormatParishObjectiveText`/`FormatRelayObjectiveText`/`FormatSquadExtractionStatusText` delegation in `TacticalHud.Formatting.cs`, and `GetSabotageGraphStateForTest()` in `OperationSession.Parish.cs` so live `TacticalHud` gate-blocked feedback expires cleanly and headless GDScript tests can verify graph state via `Variant` dictionaries without calling DTO-returning C# methods.

### Follow-ups

- Implement per-POI alert-hardening (`ParishAlertHardening`) and runtime world mutations (`ParishSceneAssembler.Mutations.cs`) in Phase 02.
- Implement `CorkboardLayoutModel`, `ObCorkboardControl`, `HideoutScreenController.Corkboard.cs`, and `SetVhfLureArmed` in Phase 03.

### Tooling / Invariant candidates

- None.


---

## Review — 2026-11-23

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `SabotageGraphInteropAndHudTests.Interop_GetSabotageGraphSnapshot_SimulationHost_and_TacticalHud_surface_gate_and_Headworks_status` |
| AC-2 | yes | `SabotageGraphInteropAndHudTests.Interop_GetSabotageGraphSnapshot_SimulationHost_and_TacticalHud_surface_gate_and_Headworks_status`, `ParishHideoutAndHudBridgeTests.Interop_HideoutViewModel_and_TacticalHud_surface_GarrisonReserve_sabotage_and_completion_prompts` |
| AC-3 | yes | `SabotageGraphInteropAndHudTests.Interop_GetSabotageGraphSnapshot_SimulationHost_and_TacticalHud_surface_gate_and_Headworks_status`, `ParishFinaleEndToEndTests.Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines`, `ParishFinaleEndToEndTests.Hideout_and_Hud_scenes_bind_parish_banners_preserve_mouse_filter_zero_BoxMesh_and_enforce_600_line_cap` |

### Drift

None.

### Findings

None.

### Follow-ups

None.