# Epic 03 — Parish Campaign Finale Scene Bindings & Headless E2E Verification

**Phase:** 04 Garrison Reserve Attrition, Sabotage Multipliers & OB Destruction
**Goal:** Bind parish status and outcome banner labels on `HideoutScreen.tscn` and `TacticalHud.tscn`, and run batched headless Godot `4.7.2` end-to-end verification of the full Slice 2D parish sabotage, attrition, `0`-troop victory, and `100%` OB destruction loop.
**Done criteria covered:** DC-5, DC-6

## Behaviour

`HideoutScreen.tscn` and `HideoutScreenController.Bindings.cs` apply dynamic `VictoryBannerText` (`SECTOR LIBERATED — GARRISON BROKEN` in parish mode vs. legacy victory text) and `DefeatBannerText` (`OB DESTROYED — ALL HANDS LOST` vs. `SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)` vs. legacy defeat text), disable the relocate button in parish mode, and display live garrison/sabotage intel and lethal `100%` OB-compromise warnings while keeping all non-button controls on `mouse_filter = 2` and zero `BoxMesh`. A single batched headless Godot `4.7.2` `--script` drives `OperationSession`, `HideoutScreen.tscn`, and `RaidHost.tscn` end-to-end across a multi-day parish tour—proving Day-1 `28`-troop boot, Comms/Fuel/HQ sabotage QRF degradation, `0`-troop `SECTOR LIBERATED` extraction victory, and both overnight and hot-extraction `100%` OB destruction banners.

## Acceptance criteria

- **AC-1** — Given `HideoutScreen.tscn`, `HideoutScreenController.Bindings.cs`, and `TacticalHud.tscn`, when scene and source files are inspected, then dynamic victory/defeat banner labels bind cleanly, all non-button HUD controls keep `mouse_filter = 2` (`Ignore`), zero `"BoxMesh"` strings appear, and every `.fs` and `.cs` file in `src/` stays strictly below `600` lines.
- **AC-2** — Given `HideoutScreen.tscn` and `RaidHost.tscn` driven in headless Godot `4.7.2-stable` .NET via `OperationSession`, when a parish campaign boots on `DAY 1 / 14` (`GarrisonReserve = 28`), sabotages `roadside_relay_poi:relay-mast-pe8` + `russian_garrison_poi:garrison-fuel-depot`, extracts, and launches the next sortie, then `HideoutScreen` displays `QRF: ~60s` with cut-comms/burned-fuel tags and `RaidHost` spawns a `4`-man slowed QRF wave (`60s` countdown) from `GarrisonQrfAnchor`.
- **AC-3** — Given that headless Godot parish campaign, when `russian_garrison_poi:garrison-hq-dump` is rigged with `DelayPe8` (or remaining troops are eliminated so post-fold `GarrisonReserve == 0`) and the squad extracts down the woodland hatch back to `HideoutScreen.tscn`, then `OperationSession.IsOperationActive == false`, `VictoryBanner` is visible displaying `"SECTOR LIBERATED — GARRISON BROKEN"`, and `TacticalHud` surfaces `"GARRISON ELIMINATED — EXTRACT AT HATCH"` whenever `0` enemies remain in-raid.
- **AC-4** — Given `HideoutScreen.tscn` in headless Godot on a high-compromise (`90%`) parish operation, when cooking/radio toggles preview `>= 100%`, then the signature preview label displays `"OB DESTROYED — ALL KIA!"`; committing the overnight plan displays `"OB DESTROYED — ALL HANDS LOST"` with `0` living soldiers, whereas resolving a hot-spotted extraction at `100%` compromise displays `"SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)"` with surviving roster rows intact and stockpiles zeroed.

## Tests

- `ParishFinaleEndToEndTests.Hideout_and_Hud_scenes_bind_parish_banners_preserve_mouse_filter_zero_BoxMesh_and_enforce_600_line_cap` — verifies `HideoutScreen` / `TacticalHud` banner bindings, `mouse_filter = 2` invariant, zero `BoxMesh`, and repo-wide `< 600L` cap on all Slice 2D touched files (`AC-1`).
- `ParishFinaleEndToEndTests.Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines` — runs one batched headless Godot `4.7.2` `--script` (`HOME=/tmp/godot_home`, outside sandbox) verifying Day-1 `14`-day parish UI, Comms/Fuel QRF degradation (`60s`, `4`-man wave), HQ `-10` collapse → `0`-troop `"SECTOR LIBERATED — GARRISON BROKEN"` victory, in-raid `"GARRISON ELIMINATED — EXTRACT AT HATCH"` HUD text, and both overnight-KIA and squad-escaped `100%` OB destruction banners (`AC-2`, `AC-3`, `AC-4`).

## Files

- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Bindings.cs` (`< 430L`, bind dynamic `VictoryBannerText` / `DefeatBannerText` labels)
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn` (only if banner label paths need adjustment; preserve zero `BoxMesh`)
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` / `SimulationHost.Queries.cs` (Variant-returning GDScript test helpers if needed for headless campaign staging, keeping `< 500L`)
- `tests/StayBehind.Core.Tests/ParishFinaleEndToEndTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Post–Slice 2D regional 1:50,000 OS multi-district map (Slice 3), grey-man towns/recruitment (Slice 4), and night/thermal optics (Slice 5).

## Notes

- **Headless GDScript ↔ C# Interop (`AGENTS.md`):** GDScript `--script` checks cannot call C# methods returning non-`Variant` F# DTOs; drive `HideoutScreen` / `OperationSession` via button `pressed` signals and `Variant`-returning properties/methods (`bool`, `int`, `float`, `string`, `Godot.Collections.Dictionary`), and defer UI assertions via `call_deferred` after `get_root().add_child(...)` so `_Ready()` runs first!
- **Headless patrol staging (`AGENTS.md`):** Use `SimulationHost.StageOperatorForCombatTest` (`Interop.StageOperatorKeepPatrol`) rather than `StageOperatorForBreachTest` whenever verifying live patrol / QRF wave behaviour.

## Build note — 2026-11-19

- **Tasks done:**
  - Verified `HideoutScreen.tscn`, `HideoutScreenController.Bindings.cs`, and `TacticalHud.tscn` parish victory/defeat banner bindings, `mouse_filter = 2` on all non-button Controls, and zero `BoxMesh` usage (`AC-1`).
  - Updated `HideoutScreenController.Formatting.FormatSitePressureText` so Parish mode keeps `QRF: ~Ns` visible on `SitePressureLabel` even before Radio Transmit re-confirms patrol count/HP (`AC-2`).
  - Split `SimulationPatrol.fs` (`645L` → `SimulationPatrolModes.fs` + `SimulationPatrol.fs`), `BuildingOcclusionController.cs` (`710L` → `BuildingOcclusionController.Raycasting.cs` + `BuildingOcclusionController.cs`), and `SpatialSensorService.cs` (`725L` → `SpatialSensorService.Navigation.cs` + `SpatialSensorService.cs`) so every `.fs` and `.cs` file in `src/` stays strictly `< 600` lines while preserving all exact-path reflection/source scans (`AC-1`).
  - Added `Variant`-returning GDScript E2E helpers in `OperationSession.cs` / `OperationSession.Parish.cs`, `SimulationHost.Queries.cs`, and `Interop.fs` (`StartParishOperationForTest`, `SetHideoutCompromiseForTest`, `GetParishStateForTest`, `EnqueueUseKitItemAtForTest`, `StagePatrolMemberForTest`, `EliminateRemainingEnemyForceForTest`).
  - Added `tests/StayBehind.Core.Tests/ParishFinaleEndToEndTests.fs` (registered in `StayBehind.Core.Tests.fsproj`) running a batched headless Godot `4.7.2` `--script` across `HideoutScreen.tscn` and `RaidHost.tscn` (`AC-2`, `AC-3`, `AC-4`).
- **Tests added:** `2` (`ParishFinaleEndToEndTests.Hideout_and_Hud_scenes_bind_parish_banners_preserve_mouse_filter_zero_BoxMesh_and_enforce_600_line_cap`, `ParishFinaleEndToEndTests.Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines`).
- **Suite result:** `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → `Passed!  - Failed:     0, Passed:   358, Skipped:     0, Total:   358, Duration: 9 s`.
- **Deviations from plan:** Added `OperationSession.Parish.cs`, `SimulationPatrolModes.fs`, `BuildingOcclusionController.Raycasting.cs`, and `SpatialSensorService.Navigation.cs` so every `.fs` and `.cs` file in `src/` satisfies `< 600` lines; `HideoutScreen.tscn` needed no edits because Epic 02's label/banner bindings already matched.

### Tooling / Invariant candidates

- **Parish `SitePressureLabel` QRF visibility:** When `IsParishOperation` is true and `HasRadioPatrolIntel` resets between days, keep `QRF: ~Ns` appended after `PATROL: UNCONFIRMED [USE RADIO TRANSMIT]` in `HideoutScreenController.Formatting.FormatSitePressureText` so Comms-sabotage QRF delays remain visible without breaking legacy `HideoutMedicalRadioTests`.
- **Headless GDScript `SceneTree` early-fail safety:** Always validate C# helper availability or avoid uncaught GDScript runtime errors before `quit(1)` in `--script` `SceneTree` verifications, otherwise Godot stays open in its main loop until `WaitForExit` times out.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishFinaleEndToEndTests.Hideout_and_Hud_scenes_bind_parish_banners_preserve_mouse_filter_zero_BoxMesh_and_enforce_600_line_cap` |
| AC-2 | yes | `ParishFinaleEndToEndTests.Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines` |
| AC-3 | yes | `ParishFinaleEndToEndTests.Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines` |
| AC-4 | yes | `ParishFinaleEndToEndTests.Headless_Hideout_and_RaidHost_complete_parish_sabotage_attrition_victory_and_OB_destruction_flows_under_600_lines` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
