# Epic 03 — Hideout Corkboard Control, VHF Toggle & Headless Verification

**Phase:** 03 OB Corkboard UI & VHF QRF Lure
**Goal:** Render `ObCorkboardControl` via custom `_Draw()`, mount it with the **Arm VHF QRF Lure** toggle in `HideoutScreenController.Corkboard.cs`, and verify the live `HideoutScreen` flow in headless Godot.
**Done criteria covered:** DC-5, DC-6

## Behaviour

Between nights in a parish campaign, `HideoutScreen` presents an editor-free OB Corkboard panel drawn directly from `CorkboardLayoutModel` (4-column cards, solid `AND` vs. dashed `OR` yarn, coloured brass pins, sector hardening badges, operational countdown banner, and hover/click intel notes with POI sector highlighting) alongside the one-shot **Arm VHF QRF Lure** toggle button. Legacy non-parish campaigns hide the corkboard cleanly, and headless Godot verification proves the live UI mounts, selects cards, toggles the lure into `OperationSession`, and refreshes after a sortie fold.

## Acceptance criteria

- **AC-1** — Given `ObCorkboardControl` receiving a `SabotageGraphSnapshotDto`, when it lays out and draws via `_Draw()`, then it renders the 4 tier column headers, operational countdown banner, solid `AND` and dashed `OR` yarn segments, card surfaces with distinct brass pin colours (`Rumoured`, `Verified`, `Prepared`, `Burned`), sector hardening badges, POI sector highlight outlines, and hover/selection state via `_GuiInput` (emitting a selection/hover update for the intel note bar) with zero `BoxMesh` usage.
- **AC-2** — Given `HideoutScreenController` initialized on a parish operation (`IsParishOperation = true`), when `ApplySnapshot` runs, then the programmatically mounted OB Corkboard panel and **Arm VHF QRF Lure** button are visible and reflect the current `SabotageGraphSnapshotDto`; given a legacy non-parish operation (`IsParishOperation = false`), then the corkboard panel and VHF lure toggle are hidden.
- **AC-3** — Given the **Arm VHF QRF Lure** button in `HideoutScreen`, when `VhfLureAvailable = false && !VhfLureConsumed` it is disabled with `VHF QRF LURE: LOCKED (NEEDS RADIO INTEL)`; when `VhfLureAvailable = true && !VhfLureArmedForNextSortie` it is enabled with `ARM VHF QRF LURE`; when `VhfLureArmedForNextSortie = true` it is enabled/toggled with `VHF QRF LURE: ARMED (NEXT SORTIE)`; and when `VhfLureConsumed = true` it is disabled with `VHF QRF LURE: EXPENDED`. Pressing the button invokes `OperationSession.SetVhfLureArmed(!armed)` and refreshes the UI via `OperationChanged`.
- **AC-4** — Given a live headless Godot `SceneTree` run loading `res://Scenes/UI/HideoutScreen.tscn` with a seeded parish operation, when the scene attaches and `_Ready()` completes (via `call_deferred`), then the corkboard mounts with non-empty card layouts, programmatically selecting a card updates the intel note label and highlighted POI sector cards, unlocking and pressing the **Arm VHF QRF Lure** button sets `vhf_lure_armed = true` in `OperationSession`, and folding a raid updates the board and marks `vhf_lure_consumed = true` (`VHF QRF LURE: EXPENDED`).
- **AC-5** — Given all Phase 03 C# files (`CorkboardLayoutModel.cs`, `ObCorkboardControl.cs`, `HideoutScreenController.Corkboard.cs`), then each file is `< 400` lines, contains zero `BoxMesh` references, `HideoutScreenController*.cs` preserves existing `ParishHideoutAndHudBridgeTests` invariants (no `ChangeSceneToFile` / `res://Scenes/`), and `PlayerCommandKind` remains at `16` cases.

## Tests

- `ParishCorkboardUiTests.Hideout_corkboard_and_VHF_toggle_mount_for_parish_campaigns_and_hide_for_legacy_operations` — proves AC-2, AC-3 button state formatting/wiring, and AC-5 source invariants via `StayBehindAssemblyContext` and file checks.
- `ParishCorkboardUiTests.Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold` — proves AC-1, AC-2, AC-3, and AC-4 in a single batched headless Godot `--script` `SceneTree` pass (`HOME=/tmp/godot_home`, async stdout/stderr + timeout kill).

## Files

- `src/StayBehind/Scripts/Presentation/ObCorkboardControl.cs` — custom `_Draw()` `Control` rendering cards, `AND`/`OR` yarn, brass pins, hardening badges, countdown header, and handling mouse hover/click via `_GuiInput`.
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Corkboard.cs` — partial class programmatically mounting the OB Corkboard panel, intel note bar, and **Arm VHF QRF Lure** button inside `HideoutScreen` without hand-editing `HideoutScreen.tscn`, wiring `OperationSession.SetVhfLureArmed`, and exposing `Variant`-returning `*ForTest` helpers for headless verification.
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs` — minimal 1–2 line hooks in `_Ready()` / `ApplySnapshot(...)` calling `InitializeCorkboardUi()` and `RefreshCorkboardUi(snapshot)`.
- `tests/StayBehind.Core.Tests/ParishCorkboardUiTests.fs` — new xUnit suite (reflection + source scans + headless Godot `--script` pass) registered in `StayBehind.Core.Tests.fsproj`.

## Out of scope

- Hand-authored `.tscn` corkboard layout edits in `HideoutScreen.tscn`.
- Dormant staged charges and multi-night covert prep survival rules (Phase 04).

## Notes

- Keep `HideoutScreenController.cs` (`414L`), `.Bindings.cs` (`402L`), and `.Formatting.cs` (`479L`) from growing; put all corkboard construction, styling, event handling, and test helpers in `HideoutScreenController.Corkboard.cs` and `ObCorkboardControl.cs` (`< 400L` each).
- Follow `AGENTS.md` headless Godot rules:
  - Attach instantiated `HideoutScreen.tscn` in `_initialize()` and defer assertions with `call_deferred` so C# `_Ready()` executes first.
  - Drive C# UI/session state from GDScript via button `pressed` signals or `Variant`-returning methods (`Godot.Collections.Dictionary`, `string`, `bool`, `int`) — never call C# methods returning F# types or custom DTOs from GDScript.
  - Read `StandardOutput.ReadToEndAsync()` and `StandardError.ReadToEndAsync()` before `WaitForExit(timeoutMs)` with `Kill(true)` on timeout.
  - Run headless Godot outside the sandbox (`HOME=/tmp/godot_home`) so .NET C# scripts execute.
- Avoid eager static Godot native initializers on presenters loaded via `StayBehindAssemblyContext` (`AGENTS.md`).

---

## Build note — 2026-11-24

**Result:** green

### Tasks done

- Implemented `src/StayBehind/Scripts/Presentation/ObCorkboardControl.cs` (`296` lines, zero `BoxMesh`, zero eager static Godot native initializers, zero overloaded public methods) rendering the corkboard backdrop, operational countdown banner, 4 tier column headers, `SolidAnd` and `DashedOr` yarn connectors, card surfaces with distinct brass pin colours (`Rumoured`, `Verified`, `Prepared`, `Burned`), sector hardening badges, POI sector highlight outlines, and pointer hover/click handling via `_GuiInput`.
- Implemented `src/StayBehind/Scripts/Presentation/HideoutScreenController.Corkboard.cs` (`296` lines) programmatically mounting `CorkboardPanel`, `ObCorkboardControl`, `CorkboardIntelNoteLabel`, and the **Arm VHF QRF Lure** toggle (`ArmVhfLureButton`) inside `HideoutScreen` without editing `HideoutScreen.tscn`, wiring `OperationSession.SetVhfLureArmed(!armed)`, hiding the panel/toggle on legacy non-parish campaigns, and exposing `Variant`-returning `*ForTest` helpers (`GetCorkboardUiSummaryForTest`, `SelectCorkboardCardForTest`, `GetArmVhfLureButtonForTest`).
- Added minimal `InitializeCorkboardUi()` and `RefreshCorkboardUi(snapshot)` hooks in `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs` (`416` lines).
- Added `StartLegacyOperationForTest()` and `FoldParishRaidCollectingNodeForTest(string leverageNodeId)` in `src/StayBehind/Scripts/CoreBridge/OperationSession.Parish.cs` (`334` lines) so headless `HideoutScreen` tests can drive real F# `Interop.BeginRaidWithMap` / `Interop.Step` / `ResolveRaid` sortie folds.
- Added `tests/StayBehind.Core.Tests/ParishCorkboardUiTests.fs` and registered it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

### Tests added

- `tests/StayBehind.Core.Tests/ParishCorkboardUiTests.fs`:
  - `Hideout_corkboard_and_VHF_toggle_mount_for_parish_campaigns_and_hide_for_legacy_operations`
  - `Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- `Passed!  - Failed:     0, Passed:   415, Skipped:     0, Total:   415, Duration: 18 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Added two `*ForTest` helpers (`StartLegacyOperationForTest`, `FoldParishRaidCollectingNodeForTest`) to `src/StayBehind/Scripts/CoreBridge/OperationSession.Parish.cs` so the headless `HideoutScreen.tscn` `SceneTree` verification can toggle legacy/parish mode and fold real F# sorties without instantiating a 3D `RaidHost.tscn` scene.

### Follow-ups

- None.

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-24

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishCorkboardUiTests.Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold` |
| AC-2 | yes | `ParishCorkboardUiTests.Hideout_corkboard_and_VHF_toggle_mount_for_parish_campaigns_and_hide_for_legacy_operations`, `ParishCorkboardUiTests.Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold` |
| AC-3 | yes | `ParishCorkboardUiTests.Hideout_corkboard_and_VHF_toggle_mount_for_parish_campaigns_and_hide_for_legacy_operations`, `ParishCorkboardUiTests.Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold` |
| AC-4 | yes | `ParishCorkboardUiTests.Headless_HideoutScreen_mounts_corkboard_selects_card_toggles_VHF_lure_and_refreshes_after_fold` |
| AC-5 | yes | `ParishCorkboardUiTests.Hideout_corkboard_and_VHF_toggle_mount_for_parish_campaigns_and_hide_for_legacy_operations` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
