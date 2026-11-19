# Epic 02 — Parish Hideout Intel, Lethal Compromise Warning & HUD Bridge

**Phase:** 04 Garrison Reserve Attrition, Sabotage Multipliers & OB Destruction
**Goal:** Project `ParishStatusSnapshotDto` and `RemainingGarrisonReserve` via `Interop` (preserving constructor overloads), add `HideoutScreenController.Parish.cs` for garrison/sabotage status, lethal `100%` OB warnings, and outcome banners, and surface `0`-troop clear prompts on `TacticalHud`.
**Done criteria covered:** DC-4, DC-5

## Behaviour

`Interop` projects `ParishStatusSnapshotDto` (`GarrisonReserve`, `IsRelaySabotaged`, `IsFuelSabotaged`, `IsGarrisonHqSabotaged`, `IsObDestroyed`, `DidSquadEscapeObDestruction`, `DiscoveredOccupationCount`) onto `OperationSnapshotDto` and `RemainingGarrisonReserve` onto `SimulationSnapshotDto` while keeping all existing `[<Struct>]` constructor overloads intact. On `HideoutScreen` (`HideoutScreenController.Parish.cs`), parish mode replaces `DEMO PARTS / RELAY CODES` with live garrison and sabotage status (`GARRISON: 28 TROOPS` when `HasRadioPatrolIntel` or strength band otherwise, plus `[COMMS: INTACT/CUT | FUEL: INTACT/BURNED | HQ: INTACT/DESTROYED]`), disables `CanRelocate`, warns `OB DESTROYED — ALL KIA!` when planned overnight tasks project `>= 100%` compromise, and formats distinct end-of-operation banners (`SECTOR LIBERATED — GARRISON BROKEN`, `OB DESTROYED — ALL HANDS LOST`, `SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)`). In-raid, `TacticalHud` displays `"GARRISON ELIMINATED — EXTRACT AT HATCH"` once `RemainingGarrisonReserve = 0` and zero living enemies remain on the parish map.

## Acceptance criteria

- **AC-1** — Given `OperationSnapshotDto` and `SimulationSnapshotDto`, when constructed via their new trailing parish status overloads or any pre-existing constructor arity, then all fields populate accurately (`ParishStatus`, `RemainingGarrisonReserve`) without breaking existing Slice 1–2D callers, and every modified `.fs` and `.cs` file stays strictly below `600` lines.
- **AC-2** — Given `HideoutScreenController.BuildDayPlanViewModel` on a parish snapshot (`IsParishOperation = true`), when `HasRadioPatrolIntel = true` vs. `false` and Comms/Fuel/HQ flags vary, then `DemolitionStatusText` / parish status text formats garrison strength plus `[COMMS / FUEL / HQ]` sabotage tags (never `DEMO PARTS`), `CanRelocate = false`, and `ExpectedQrfSeconds` reflects `+35s` (`60s`) once `IsRelaySabotaged = true`.
- **AC-3** — Given `HideoutScreenController.BuildDayPlanViewModel` on an active parish snapshot where planned tasks push `ProjectedCompromise >= 100`, then `SignaturePreviewText` contains `"OB DESTROYED — ALL KIA!"` (whereas legacy non-parish snapshots still show `" - BUG-OUT!"`), and terminal parish snapshots format `VictoryBannerText = "SECTOR LIBERATED — GARRISON BROKEN"` on `Victory`, `DefeatBannerText = "OB DESTROYED — ALL HANDS LOST"` when wiped overnight (`IsObDestroyed && !DidSquadEscapeObDestruction`), and `DefeatBannerText = "SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)"` when blown after extraction (`IsObDestroyed && DidSquadEscapeObDestruction`).
- **AC-4** — Given `TacticalHud` formatting on an active parish `SimulationSnapshotDto` (`SiteId == "parish_sector"`), when `RemainingGarrisonReserve == 0` and zero `Hp > 0` enemies remain on the map while `Outcome == MissionOutcomeKind.InProgress`, then objective/status formatting surfaces `"GARRISON ELIMINATED — EXTRACT AT HATCH"`.

## Tests

- `ParishHideoutAndHudBridgeTests.Interop_projects_ParishStatusSnapshotDto_and_RemainingGarrisonReserve_preserving_legacy_overloads_under_600_lines` — verifies trailing constructor overloads, `ExpectedQrfSeconds` (`25s → 60s`), `DidSquadEscapeObDestruction`, and `< 600L` file limits (`AC-1`, `AC-2`).
- `ParishHideoutAndHudBridgeTests.Interop_HideoutViewModel_and_TacticalHud_surface_GarrisonReserve_sabotage_tags_lethal_OB_warning_and_outcome_banners` — verifies `HideoutViewModel` parish garrison/sabotage formatting, `CanRelocate == false`, `OB DESTROYED — ALL KIA!` preview warning, distinct `SECTOR LIBERATED` / `OB DESTROYED` banners, legacy non-parish preservation, and `TacticalHud` `0`-troop extraction prompt (`AC-2`, `AC-3`, `AC-4`).

## Files

- `src/StayBehind.Core/InteropParishDtos.fs` (add `[<Struct>] ParishStatusSnapshotDto`), `src/StayBehind.Core/InteropOperationDtos.fs` (`< 590L`), `src/StayBehind.Core/InteropOperation.fs`, `src/StayBehind.Core/InteropSimulationSnapshotDto.fs` (`< 595L`), `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Parish.cs` (new `partial`, `< 240L`), `src/StayBehind/Scripts/Presentation/HideoutScreenController.Formatting.cs` (`< 490L`), `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs` (`HideoutViewModel` banner text properties + binding)
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs` (`< 520L`)
- `tests/StayBehind.Core.Tests/ParishHideoutAndHudBridgeTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Headless Godot `HideoutScreen.tscn` + `RaidHost.tscn` live scene walkthrough verification (Epic 03).

## Notes

- Keep `InteropOperationDtos.fs` (`545L`) and `InteropSimulationSnapshotDto.fs` (`584L`) strictly `< 600` lines — if `InteropSimulationSnapshotDto.fs` approaches `600` lines when adding the trailing `RemainingGarrisonReserve` overload, trim/consolidate constructor forwarding lines or move helper structs into `InteropParishDtos.fs`!
- Never reference `"ChangeSceneToFile"`, `"FarmsteadScenePath"`, `"RoadsideRelayScenePath"`, or `"res://Scenes/"` in any `HideoutScreenController*.cs` file (`HideoutScreenTests.ISS_12`).
