# Epic 03 — Hideout-to-Raid Roundtrip Flow

**Phase:** 01 Campaign Loop and Open Extraction Tracer
**Goal:** Connect `HideoutScreen` `LAUNCH RAID` ↔ `FarmsteadSlice1` ↔ `TacticalHud` `RETURN TO HIDEOUT` with persistent roster carryover and standalone `FarmsteadSlice1` fallback.
**Done criteria covered:** DC-6, DC-7

## Behaviour

After this epic, clicking `LAUNCH RAID` on `HideoutScreen` queues a campaign raid in `OperationSession` and loads `FarmsteadSlice1.tscn` with only living squadmates spawned at their persistent `Hp`, `RevivedCap`, and `Readiness` and `AllowOpenExtraction = true`. Upon extracting at cached bergens (or suffering a squad wipe), `TacticalHud` shows a `RETURN TO HIDEOUT` button on the outcome banner that folds the raid result into `OperationState` and returns to `HideoutScreen` on `DAY N+1 / 7` (or `OPERATION FAILED`). Opening `FarmsteadSlice1.tscn` directly without a queued raid continues to boot standalone Slice 1.

## Acceptance criteria

- **AC-1** — Given an active `OperationSession` on `Day = 1` with one wounded soldier (`Hp = 60`), one previously revived soldier (`Hp = 25`, `RevivedCap = 25`), one `KIA` soldier (`IsDead = true`), and one full-health soldier (`100/100`), when `LaunchRaid()` queues a raid and `SimulationHost._Ready()` initializes `FarmsteadSlice1`, then exactly the 3 living soldiers spawn with their exact `Hp` and `RevivedCap` values, `AllowOpenExtraction = true`, and `HasDrone` active only if the drone operator (`soldier-1`) is among the living deployed soldiers.
- **AC-2** — Given a campaign raid in progress (`IsCampaignRaid = true`), when `SimulationState.Outcome` transitions to `Victory(extracted, lost)` or `Defeat`, then `TacticalHud` displays an interactive `RETURN TO HIDEOUT` button inside the visible outcome banner (`MissionCompleteBanner` or `SquadWipedBanner`) while keeping `mouse_filter = Ignore` on non-button HUD containers during active play.
- **AC-3** — Given a finished campaign raid on `FarmsteadSlice1`, when `RETURN TO HIDEOUT` is pressed, then `OperationSession` resolves the raid via `Interop.ResolveRaid`, advances `Day` by `1` (recording `Hp`, `25%` `RevivedCap`, remaining `FirstAidKits`, and `KIA` status for any unrevived `0`-HP casualties, or `OperationDefeat` on wipe/day limit), and switches the scene back to `HideoutScreen.tscn`.
- **AC-4** — Given `FarmsteadSlice1.tscn` loaded directly in the editor or a headless Slice 1 script when `OperationSession` has no queued raid (`HasPendingRaid = false`), when `SimulationHost._Ready()` runs, then it boots `Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())` (`AllowOpenExtraction = false`, 4 soldiers at `100/100` HP) and hides `RETURN TO HIDEOUT`.

## Tests

- `RaidRoundtripTests.OperationSession_roundtrip_folds_open_extraction_and_wipe_outcomes_into_next_hideout_day` — proves `AC-1`, `AC-2` (`TacticalHud.tscn` button wiring + `mouse_filter` preservation), and `AC-3`.
- `RaidRoundtripTests.Standalone_FarmsteadSlice1_without_queued_session_falls_back_to_DefaultSlice1Config` — proves `AC-4` (including `soldier-1` `KIA` drone-operator absence edge case).
- `Manual: DC-6 walkthrough (test-plan.md)` — runs `godot --path src/StayBehind` through `HideoutScreen` → `LAUNCH RAID` → `B` + `E` zero-kill open extraction → `RETURN TO HIDEOUT` → `DAY 2 / 7` and verifies wounded/`KIA` carryover across a second raid (`AC-1`, `AC-2`, `AC-3`).

## Files

- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/RaidRoundtripTests.fs`

## Out of scope

Loot containers and corpse searching (`Phase 02`), `5.56mm` / `5.45mm` ammo depletion (`Phase 02`), map-edge retreats (`Phase 02`), patrol runners and QRF scatter (`Phase 03`), stove/charger/medical/radio hideout prep (`Phase 04`), and `RoadsideRelay.tscn` (`Phase 05`).

## Notes

- Check existing HUD tests in `tests/StayBehind.Core.Tests/` (such as `SquadRoeTests.fs` and `RuralEnvironmentTests.fs`) that inspect `TacticalHud.tscn` controls and `mouse_filter` values: keep `ReturnToHideoutButton` visibly hidden while `Outcome == InProgress` and whitelist/scope its `mouse_filter = Stop` cleanly alongside the ROE buttons so zero Slice 1 HUD tests fail.
- Handle the edge case where `soldier-1` (default drone operator) is `KIA`: `Operation.beginRaid` must either pass `DroneOperatorId = None` or reassign only if alive (passing `None` when `soldier-1` is dead is simplest and matches `Simulation.createScenario`, which already binds `DroneOperatorId` through `Map.tryFind opId soldiers`).

---

## Build note — 2026-11-15

**Result:** green

### Tasks done

- Added `OperationSessionCoordinator(OperationState)` constructor and `OperationSession.Coordinator` property in `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`.
- Added `SimulationHost.IsCampaignRaid`, `SimulationHost.RaidBootSelection`, `SimulationHost.ResolveBootScenario`, `SimulationHost.CompleteCampaignRaid`, and `SimulationHost.TryCompleteCampaignRaid`, wired `SimulationHost._Ready()` to boot queued campaign raids or fall back to `Interop.DefaultSlice1Config()`, and guarded `SimulationHost.CyclePatrolGoal()` during campaign raids.
- Added `HideoutScreenController.HideoutScenePath` in `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`.
- Added `ReturnToHideoutButton` (under `MissionCompleteBanner/MarginContainer/BannerContent`) and `DefeatReturnToHideoutButton` (under `SquadWipedBanner/MarginContainer/BannerContent`) to `src/StayBehind/Scenes/Ui/TacticalHud.tscn` with `visible = false`, `mouse_filter = 0`, and `focus_mode = 0` while keeping `mouse_filter = 2` on all non-button controls.
- Wired `TacticalHud.cs` (`ShouldShowReturnToHideoutButton`, `IsReturnToHideoutVisible`, `ReturnToHideout`, `UpdateReturnToHideoutButtons`) to show `RETURN TO HIDEOUT` on campaign raid `Victory` or `Defeat`, resolve the raid via `SimulationHost.CompleteCampaignRaid()`, and transition back to `HideoutScreen.tscn`.
- Registered and implemented `tests/StayBehind.Core.Tests/RaidRoundtripTests.fs`.

### Tests added

- `tests/StayBehind.Core.Tests/RaidRoundtripTests.fs`:
  - `OperationSession_roundtrip_folds_open_extraction_and_wipe_outcomes_into_next_hideout_day`
  - `Standalone_FarmsteadSlice1_without_queued_session_falls_back_to_DefaultSlice1Config`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:   126, Skipped:     0, Total:   126, Duration: 128 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- `src/StayBehind.Core/Operation.fs` and `src/StayBehind.Core/Interop.fs` required no modifications because `Operation.beginRaid`, `Operation.resolveRaid`, their `Interop` wrappers, and the `soldier-1` `KIA` `DroneOperatorId = None` edge case were already implemented in Epics 01–02.
- Added separate `ReturnToHideoutButton` (`MissionCompleteBanner`) and `DefeatReturnToHideoutButton` (`SquadWipedBanner`) button nodes in `TacticalHud.tscn` (both labeled `RETURN TO HIDEOUT` and wired to `ReturnToHideout()`) instead of dynamically reparenting a single button across banners.

### Follow-ups

- Manual desktop walkthrough (`DC-6` in `test-plan.md`) via `godot --path src/StayBehind` to visually verify the full scene transition loop in Godot 4.7.2.

---

## Review — 2026-11-15

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RaidRoundtripTests.OperationSession_roundtrip_folds_open_extraction_and_wipe_outcomes_into_next_hideout_day` (and `RaidRoundtripTests.Standalone_FarmsteadSlice1_without_queued_session_falls_back_to_DefaultSlice1Config` for `soldier-1` `KIA` `HasDrone = false`) |
| AC-2 | yes | `RaidRoundtripTests.OperationSession_roundtrip_folds_open_extraction_and_wipe_outcomes_into_next_hideout_day` |
| AC-3 | yes | `RaidRoundtripTests.OperationSession_roundtrip_folds_open_extraction_and_wipe_outcomes_into_next_hideout_day` |
| AC-4 | yes | `RaidRoundtripTests.Standalone_FarmsteadSlice1_without_queued_session_falls_back_to_DefaultSlice1Config` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
