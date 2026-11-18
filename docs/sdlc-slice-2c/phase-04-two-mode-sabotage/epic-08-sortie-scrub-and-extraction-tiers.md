# Epic 08 — Sortie Scrub Confirmation, Same-Day Return & Extraction Tiers

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** Preserve open woodland extraction while gating untouched immediate turnarounds behind a `"Confirm scrub sortie"` prompt that returns to the same Hideout day (`ISS-15`), and split extraction banners and stings across scrubbed sorties, tactical withdrawals, and completed missions.

## Behaviour

When the squad is inside the woodland `BaseEntranceZone` with an untouched sortie (zero containers looted, zero sabotage/breach actions, zero ordnance/shots fired, zero squad wounds/casualties, zero patrol casualties/alerts/QRF/runners) and the player presses `E` or right-clicks the woodland hatch, extraction does not fire immediately. Instead, `TacticalHud` displays a `"CONFIRM SCRUB SORTIE?"` confirmation bar (`SCRUB SORTIE` / `CANCEL`; `Esc` cancels). Confirming scrubs the sortie: surviving squadmates descend into the woodland hatch, `TacticalHud` displays a neutral grey/amber `SORTIE SCRUBBED — RETURNED TO HIDEOUT` banner with no victory sting, and clicking `RETURN TO HIDEOUT` restores the Hideout on the **same `Day`** (`op.Day` unchanged, preserving pre-raid readiness, supplies, armoury, drone charge, and radio intel). Extracting after scavenging supplies, breaching, or engaging patrols without rigging the primary comms relay displays an understated `WITHDRAWN TO HIDEOUT` banner (with haul/exposure summary and no victory brass sting) and advances `op.Day + 1`; extracting with `IsRelayRigged = true` (or in a standalone non-campaign `AllowOpenExtraction = false` patrol-rout scenario) displays bright green `MISSION COMPLETE — EXTRACTED` and plays `sting_mission_victory.wav`.

## Acceptance criteria

- **AC-1** — Given a pure-F# `SimulationState`, when `SortieResolution` classifies extraction state, then `IsUntouchedSortie` is `true` at campaign raid start (all living squadmates at starting HP, zero loot collected/cached, zero breach/sabotage state changes, zero shots/ordnance spent, zero patrol casualties/awareness/QRF/escaped runners) and turns `false` as soon as any loot, breach, sabotage, weapon/ordnance use, wound, patrol casualty, or QRF/alert occurs; extraction outcome tier resolves to `SortieExtractionTier.SortieScrubbed` (`0`), `WithdrawnToHideout` (`1`), or `MissionComplete` (`2` when `IsRelayRigged = true` or `AllowOpenExtraction = false` with `IsPatrolRouted = true`), keeping `PlayerCommandKind` at `16` cases.
- **AC-2** — Given an active `OperationState` on `Day = N` (with active radio intel, readiness, supplies, armoury, and drone charge) and a raid scrubbed via confirmed `"sortie:scrub"` extraction (`IsSortieScrubbed = true`), when `Operation.resolveRaid` (and `OperationSessionCoordinator` / `ReturnToHideout`) resolves the raid, then `op.Day` remains `N` (does not advance to `N + 1` and cannot trigger `MaxDays` defeat or clear-weather free-day time travel) and pre-raid readiness, radio intel, supplies, armoury, and drone charge are preserved intact, while non-scrubbed extractions continue advancing `op.Day` to `N + 1`.
- **AC-3** — Given a campaign raid with `HasBaseEntrance = true`, `CanExtract = true`, and all living squadmates inside `BaseEntranceZone` while `IsUntouchedSortie = true`, when the player presses `E` or right-clicks `base_entrance`, then `CommandController` opens the `"CONFIRM SCRUB SORTIE?"` prompt on `TacticalHud` instead of immediately extracting; clicking `CANCEL` (or pressing `Esc`) dismisses the prompt with the raid still `InProgress`, while clicking `SCRUB SORTIE` (or confirming) dispatches `"sortie:scrub"` (`UseKitItem`), runs the hatch descent sequence, and transitions to `Victory` with `SortieExtractionTier.SortieScrubbed`. When `IsUntouchedSortie = false`, pressing `E` or right-clicking `base_entrance` extracts immediately with no confirmation prompt.
- **AC-4** — Given `SquadExtracted` (`MissionOutcomeKind.Victory`), when `TacticalHud` and `CombatAudioPresenter` present the outcome, then `SortieScrubbed` shows neutral `SORTIE SCRUBBED — RETURNED TO HIDEOUT` with no `sting_mission_victory` 2D sting, `WithdrawnToHideout` shows `WITHDRAWN TO HIDEOUT` (with extracted/lost/haul/exposure summary) and no `sting_mission_victory` sting, and `MissionComplete` shows green `MISSION COMPLETE — EXTRACTED` and plays `sting_mission_victory` on the `Stings` bus, with zero `BoxMesh` in `TacticalHud.tscn` and proper `mouse_filter` (`0` on buttons, `2` on non-button controls).

## Tests

- `SortieScrubAndExtractionTiersTests.SortieResolution_detects_untouched_sortie_and_classifies_Scrubbed_Withdrawn_and_MissionComplete_tiers` — AC-1.
- `SortieScrubAndExtractionTiersTests.Confirmed_sortie_scrub_resolves_back_to_same_Hideout_day_preserving_intel_readiness_and_stocks` — AC-2.
- `SortieScrubAndExtractionTiersTests.CommandController_and_TacticalHud_gate_untouched_hatch_exit_behind_Confirm_Scrub_Sortie_prompt` — AC-3.
- `SortieScrubAndExtractionTiersTests.TacticalHud_and_CombatAudioPresenter_split_banners_and_gate_victory_sting_by_extraction_tier` — AC-4.
- Existing `RaidRoundtripTests`, `RaidHostBaseRoundtripTests`, `HideoutHatchTests`, `CombatSfxTests`, `SabotageResolutionTests`, and full `StayBehind.Core.Tests` suite remain green.

## Files

- Add `src/StayBehind.Core/SortieResolution.fs` and register it in `src/StayBehind.Core/StayBehind.Core.fsproj` (after `SimulationPresets.fs`).
- Update `src/StayBehind.Core/Domain.fs`, `src/StayBehind.Core/SimulationPresets.fs`, `src/StayBehind.Core/SimulationSquadCommands.fs` (handling `"sortie:scrub"` via `UseKitItem` without adding a 17th `PlayerCommandKind`), `src/StayBehind.Core/OperationRaidFold.fs`, and `src/StayBehind.Core/OperationRaidResolution.fs`.
- Update `src/StayBehind.Core/InteropSimulationDtos.fs`, `src/StayBehind.Core/InteropEventDtos.fs` / `src/StayBehind.Core/InteropStepMapping.fs`, and `src/StayBehind.Core/InteropSnapshotMapping.fs` (trailing constructor overload on `SimulationSnapshotDto` preserving existing arities).
- Add `src/StayBehind/Scripts/Input/CommandController.ScrubSortie.cs` and update `src/StayBehind/Scripts/Input/CommandController.cs` and `src/StayBehind/Scripts/Input/CommandController.GroupOrders.cs` (keeping every `CommandController*.cs` file `< 600` lines).
- Update `src/StayBehind/Scenes/Ui/TacticalHud.tscn`, `src/StayBehind/Scripts/Presentation/TacticalHud.cs`, `src/StayBehind/Scripts/Presentation/TacticalHud.NodePaths.cs`, `src/StayBehind/Scripts/Presentation/TacticalHud.BannersAndWiring.cs`, `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs`, and `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs` (plus a small `TacticalHud.ScrubSortie.cs` partial if needed to stay under 400–600 lines).
- Update `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs` (extracting a partial if needed so `CombatAudioPresenter.cs` stays `< 600` lines while preserving `CombatSfxTests` source-scan tokens in `CombatAudioPresenter.cs`).
- Add `tests/StayBehind.Core.Tests/SortieScrubAndExtractionTiersTests.fs` and register it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

## Out of scope

- Changing map-edge emergency retreat (`RetreatedMapEdge`) or QRF scatter (`ScatteredByQrf`) rules, which remain emergency off-map exits advancing `op.Day + 1`.
- Locking the woodland hatch behind mandatory combat or loot objectives.
- Adding a 17th `PlayerCommandKind` enum value.

## Notes

- Keep `PlayerCommandKind` strictly at `16` cases (`0..15`); route confirmed sortie scrub through `PlayerCommandDto.UseKitItem(actorId, "sortie:scrub")` so all 10 command-count suites remain green.
- Synthetic unit tests that set `{ raid0 with Outcome = Victory(allLiving, []) }` directly keep `IsSortieScrubbed = false` and continue advancing `op.Day + 1` in `Operation.resolveRaid`, preserving all existing campaign roundtrip assertions.
- In `CombatSfxTests.fs`, `CombatAudioPresenter.cs` is scanned by exact path for `"BergensCached"`, `"PatrolRouted"`, `"SquadExtracted"`, `"SquadDefeated"`, `"Active2DPlayerCount"`, `"Play2DCue"`, and `"TryResolveActionOrStingCue"`, and standalone Slice 1 (`AllowOpenExtraction = false`, `PatrolRouted = true`) expects `TryResolveActionOrStingCue` on `SquadExtracted` to return `"sting_mission_victory"` (`MissionComplete` tier).
- Every non-button `Control` added to `TacticalHud.tscn` must set `mouse_filter = 2` (`Ignore`), interactive `SCRUB SORTIE` / `CANCEL` buttons must set `mouse_filter = 0` (`Stop`) with visible `StyleBoxFlat` overrides, and zero `BoxMesh` may appear anywhere.

---

## Build note — 2026-11-18

**Result:** green

### Tasks done

- Added `SortieExtractionTier` (`SortieScrubbed = 0 | WithdrawnToHideout = 1 | MissionComplete = 2`) and starting/activity state fields (`StartingSoldierHp`, `StartingDroneBattery`, `HasSortieActivity`, `IsSortieScrubbed`) to `Domain.fs`, `SimulationPresets.fs`, and `OperationRaidFold.fs`, plus `SortieResolution.fs` (`isUntouchedSortie`, `canScrubSortie`, `classifyExtractionTier`, `applyScrubCommand` handling `"sortie:scrub"` via `UseKitItem` with `PlayerCommandKind` preserved at `16`, and `finalizeStepActivity` wired in `Simulation.fs`).
- Exposed `IsUntouchedSortie`, `CanScrubSortie`, `IsSortieScrubbed`, and `ExtractionTier` on `SimulationSnapshotDto` (`InteropSimulationSnapshotDto.fs`, `InteropSnapshotMapping.fs`, keeping older constructor arities intact) and encoded `MissionComplete` sting eligibility on `SimEventKind.SquadExtracted` in `InteropStepMapping.fs`.
- Updated `OperationRaidFold.resolveRaid` (and shared `SortieResolution.isPrimarySabotageComplete` in `OperationRaidResolution.fs`) so confirmed untouched sortie scrubs (`IsSortieScrubbed = true`) resolve back onto the **same `op.Day`** (`Day` unchanged, preserving pre-raid readiness, radio intel, drone charge, spare batteries, supplies, and armoury) while non-scrubbed extractions continue advancing `op.Day + 1`.
- Added `CommandController.ScrubSortie.cs` and wired `CommandController.cs` (`594` lines `<= 600`), `CommandController.RaycastAndSelection.cs`, and `CommandController.GroupOrders.cs`, plus `ScrubSortieBanner` (`CONFIRM SCRUB SORTIE?`, `SCRUB SORTIE`, `CANCEL`) in `TacticalHud.tscn` and `TacticalHud.ScrubSortie.cs` / `TacticalHud.cs` / `TacticalHud.BannersAndWiring.cs` so pressing `E` or right-clicking `base_entrance` on an untouched woodland sortie opens the confirmation prompt (`Esc` / `CANCEL` dismisses; `SCRUB SORTIE` dispatches `"sortie:scrub"`).
- Split extraction banner titles, summaries (`SAME DAY` vs `HAUL: N`), and panel/label styling across `SORTIE SCRUBBED — RETURNED TO HIDEOUT`, `WITHDRAWN TO HIDEOUT`, and `MISSION COMPLETE — EXTRACTED` (`TacticalHud.ScrubSortie.cs`, `TacticalHud.Formatting.cs`, `TacticalHud.Panels.cs`), and gated `sting_mission_victory` in `CombatAudioPresenter.cs` (`564` lines `<= 600`, moving spatial helpers to `CombatAudioPresenter.CovertCues.cs`) to `MissionComplete` only.

### Tests added

- `tests/StayBehind.Core.Tests/SortieScrubAndExtractionTiersTests.fs` (`StayBehind.Core.Tests.fsproj`):
  - `SortieResolution_detects_untouched_sortie_and_classifies_Scrubbed_Withdrawn_and_MissionComplete_tiers` (AC-1)
  - `Confirmed_sortie_scrub_resolves_back_to_same_Hideout_day_preserving_intel_readiness_and_stocks` (AC-2)
  - `CommandController_and_TacticalHud_gate_untouched_hatch_exit_behind_Confirm_Scrub_Sortie_prompt` (AC-3)
  - `TacticalHud_and_CombatAudioPresenter_split_banners_and_gate_victory_sting_by_extraction_tier` (AC-4)
- Headless Godot 4.7.2 verification script (`/Users/will/.gemini/antigravity/brain/4ca414be-98ec-401d-91da-7c50187661e4/scratch/verify_epic08_sortie_scrub.gd`) exercising `RaidHost.tscn` + `HideoutScreen.tscn` roundtrip.

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   324, Skipped:     0, Total:   324, Duration: 472 ms - StayBehind.Core.Tests.dll (net10.0)`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/4ca414be-98ec-401d-91da-7c50187661e4/scratch/verify_epic08_sortie_scrub.gd` -> `EPIC08_HEADLESS_OK: banner='SORTIE SCRUBBED — RETURNED TO HIDEOUT' summary='EXTRACTED: 4 | LOST: 0 | SAME DAY | EXPOSURE: CLEAN (+0%)' hideout='DAY 1 / 7'` (exit code 0)

### Deviations from the plan

- Kept `TacticalHud.NodePaths.cs` and `InteropEventDtos.fs` unchanged by placing the new scrub-banner `[Export] NodePath` properties directly in `TacticalHud.ScrubSortie.cs` and carrying `MissionComplete` sting eligibility on `SimEventDto.Hit` (and tier index in `TargetPosition.X`) for `SimEventKind.SquadExtracted`, preserving full struct compatibility.

### Follow-ups

- Commit or generate Godot `.uid` sidecars via a Godot editor/import pass when landing if desired.

### Tooling / Invariant candidates

- Pass `-p:EnableSourceControlManagerQueries=false` to `dotnet build` / `dotnet test` when `/Users/will/.gitignore_global` has restricted permissions so MSBuild's `Microsoft.Build.Tasks.Git.GetUntrackedFiles` task does not fail with `MSB4018`.
- `CommandController.cs` is scanned directly by exact path in tests for `"MapGetClosestPointToSegment"`, `"CtrlPressed"`, `"PlayerCommandDto.Interact"`, `"HandleExtractSquad"`, `"HandleRetrieveBergens"`, and `"HandleCyclePatrolGoal"` — keep those methods in `CommandController.cs` when splitting helpers into partials.

---

## Review — 2026-11-18

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `SortieScrubAndExtractionTiersTests.SortieResolution_detects_untouched_sortie_and_classifies_Scrubbed_Withdrawn_and_MissionComplete_tiers` |
| AC-2 | yes | `SortieScrubAndExtractionTiersTests.Confirmed_sortie_scrub_resolves_back_to_same_Hideout_day_preserving_intel_readiness_and_stocks` (plus headless `verify_epic08_sortie_scrub.gd`) |
| AC-3 | yes | `SortieScrubAndExtractionTiersTests.CommandController_and_TacticalHud_gate_untouched_hatch_exit_behind_Confirm_Scrub_Sortie_prompt` (plus headless `verify_epic08_sortie_scrub.gd`) |
| AC-4 | yes | `SortieScrubAndExtractionTiersTests.TacticalHud_and_CombatAudioPresenter_split_banners_and_gate_victory_sting_by_extraction_tier` (plus headless `verify_epic08_sortie_scrub.gd`) |

### Drift

None.

### Findings

None.


