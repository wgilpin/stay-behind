# Epic 01 — De-Monolith Presenter & Input Controllers (`< 750` Lines)

**Phase:** 03 Stitched Rural Routes
**Goal:** Decompose `ActorPresenter.cs`, `CommandController.cs`, `TacticalHud.cs`, and `HideoutScreenController.cs` below `750` lines via `partial` files while preserving all test/reflection/scene contracts.
**Done criteria covered:** DC-1, DC-7

## Behaviour

After this epic, the four oversized C# UI/input/actor scripts (`ActorPresenter.cs` `1,646` lines, `CommandController.cs` `1,247` lines, `TacticalHud.cs` `917` lines, and `HideoutScreenController.cs` `764` lines) are cleanly partitioned into focused `< 750`-line `partial` files by responsibility—without changing any `.tscn` primary script binding, breaking any source-text scan assertion in `StayBehind.Core.Tests`, or introducing ambiguous reflection overloads.

## Acceptance criteria

- **AC-1** — Given all `ActorPresenter*.cs` files under `src/StayBehind/Scripts/Presentation/`, when line counts and existing actor/rig/tracer/corpse/campfire tests run, then every `ActorPresenter*.cs` file is strictly `< 750` lines and all existing `ActorPresenter` reflection and source-scan assertions pass unchanged.
- **AC-2** — Given all `CommandController*.cs` files under `src/StayBehind/Scripts/Input/`, when line counts and existing input/raycast/ROE/stance/scavenging tests run, then every `CommandController*.cs` file is strictly `< 750` lines and all existing `CommandController` reflection and source-scan assertions pass unchanged.
- **AC-3** — Given all `TacticalHud*.cs` and `HideoutScreenController*.cs` files under `src/StayBehind/Scripts/Presentation/`, when line counts and existing HUD/hideout/scene-routing tests run, then every `TacticalHud*.cs` and `HideoutScreenController*.cs` file is strictly `< 750` lines with zero `ChangeSceneToFile`, `res://Scenes/`, or `BoxMesh` occurrences in either family.
- **AC-4** — Given the full `StayBehind.Core.Tests` suite and compiled `StayBehind.dll`, when `dotnet test` runs, then zero `AmbiguousMatchException` errors occur and `PlayerCommandKind` stays at `14` cases.

## Tests

- `PresenterInputSplitTests.ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts` — proves `AC-1`, `AC-2`, `AC-3`, and `AC-4` alongside the existing 55+ test suites.

## Files

- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.PatrolAndProps.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.RigAndTracers.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Input/CommandController.RaycastAndSelection.cs`
- `src/StayBehind/Scripts/Input/CommandController.Extraction.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.BannersAndWiring.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Bindings.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Formatting.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/PresenterInputSplitTests.fs`

## Out of scope

`ThreatAudioPresenter.cs` (`Phase 04`), `AmbienceAndUiAudioPresenter.cs` (`Phase 05`), `BuildingOcclusionController` / `FogOfWarRenderer` multi-chunk changes (`Epic 02`), and `.tscn` chunk authoring (`Epic 03`).

## Notes

- **Preserve exact scanned methods/tokens in primary `.cs` files (`AGENTS.md`):**
  - Keep in `ActorPresenter.cs`: `public override void _Process(double delta)` body (`_activeTracers`, `ComputeTracerSegment`, `GlobalPosition`, `QueueFree()`), `private void SpawnShotTracer` body (`new CylinderMesh`, `TracerRadius`, `ComputeTracerSegment`, `ComputeTracerDuration`, `ShadowCastingSetting.Off`), `CharacterRig`, `AnimationTree`, `parameters/playback`, `"idle"`, `"move"`, `parameters/crawl/crawl_speed_scale/scale`, ` [KNEEL]`, ` [PRONE]`, `PatrolPostureKind.FallingBack`, `PatrolPostureKind.RunningOffMap`, `PatrolPostureKind.EscapedOffMap`, `EXTRACT [E / RMB]`, `snapshot.CanExtract`, `FormatPatrolStatusSuffix`, `patrol.ShockRemainingSeconds`, `patrol.KnownThreatPosition`, `BivouacCampfire`, `PresentCampfire`, `GetCampfireNode`, `patrol.HasMoveTarget`, `patrol.Stance`, `patrol.Facing`, `_lastPresentedElapsedSeconds`, `_actorMovingStates`, `_moveStateHoldTimers`, and `PatrolDownedTorsoColor`.
  - Keep in `CommandController.cs`: `public bool HandleSetSquadRoe(` body, `MapGetClosestPointToSegment`, `LeftClickCollisionMask`, `allowCutawayBuildingInteriorEntry`, `toggle_prone`, `CtrlPressed`, `MetaPressed`, `AltPressed`, `set_roe_hold`, `set_roe_tight`, `set_roe_free`, `Key.Key1`, `Key.Key2`, `Key.Key3`, `Key.R`, `HandleRetreatSquad`, `PlayerCommandDto.RetreatSquad()`, `loot_node_id`, `PlayerCommandDto.Interact`, and `HandleRetrieveBergens`.
  - Keep in `TacticalHud.cs`: `RoeHoldButton`, `RoeTightButton`, `RoeFreeButton`, `ROE: HOLD`, `ROE: TIGHT`, `ROE: FREE`, `BIVOUAC`, `SWEEP`, `QrfTriggered`, `SquadScatteredByQrf`, `SquadRetreatedMapEdge`, `CompleteCampaignRaid`, `ReturnToHideout`, ` [KNEEL]`, `STANCE: KNEEL`, ` [PRONE]`, and `STANCE: PRONE`.
  - Keep in `HideoutScreenController.cs`: `.LaunchRaid()`, and never introduce `ChangeSceneToFile`, `FarmsteadScenePath`, `RoadsideRelayScenePath`, or `res://Scenes/` into any `HideoutScreenController*.cs` file (`HideoutScreenTests` asserts `DoesNotContain`).

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Split `ActorPresenter.cs` (1,646 → 735 lines) into `ActorPresenter.cs`, `ActorPresenter.PatrolAndProps.cs` (453 lines), and `ActorPresenter.RigAndTracers.cs` (544 lines), keeping all scanned tokens and regex-matched methods (`_Process`, `SpawnShotTracer`, `PresentBergenStash`, `FormatBergenStashText`, `FormatPatrolStatusSuffix`, `PreparePatrolDownedTorsoTarget`, `BindBoneAttachment`, `CharacterRig`) in `ActorPresenter.cs`.
- Split `CommandController.cs` (1,247 → 666 lines) across `CommandController.cs`, `CommandController.RaycastAndSelection.cs` (519 lines), and `CommandController.Extraction.cs` (106 lines), extracting `IsActionOrKeyPressed` to deduplicate `_UnhandledInput` action/key checks and `TryResolveLootNodeRightClick` while keeping all scanned tokens and regex-matched methods (`HandleSetSquadRoe`, `HandleExtractSquad`, `HandleRetreatSquad`, `HandleRetrieveBergens`, `HandleCyclePatrolGoal`, `bergen_cache` right-click block) in `CommandController.cs`.
- Split `TacticalHud.cs` (917 → 563 lines) across `TacticalHud.cs`, `TacticalHud.BannersAndWiring.cs` (377 lines), `TacticalHud.Panels.cs` (381 lines), and `TacticalHud.Formatting.cs` (335 lines) with zero `ChangeSceneToFile`, `res://Scenes/`, or `BoxMesh`.
- Split `HideoutScreenController.cs` (764 → 405 lines) across `HideoutScreenController.cs`, `HideoutScreenController.Bindings.cs` (385 lines), and `HideoutScreenController.Formatting.cs` (380 lines), preserving `.LaunchRaid()` in `HideoutScreenController.cs` with zero `ChangeSceneToFile`, `res://Scenes/`, `FarmsteadScenePath`, `RoadsideRelayScenePath`, or `BoxMesh`.
- Added `PresenterInputSplitTests.fs` and registered it in `StayBehind.Core.Tests.fsproj`, verifying `< 750` line counts, forbidden token absence, `.tscn` script bindings, `PlayerCommandKind = 14`, and `StayBehind.dll` reflection without `AmbiguousMatchException`.

### Tests added

- `tests/StayBehind.Core.Tests/PresenterInputSplitTests.fs`: `ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln` (`Build succeeded. 0 Warning(s), 0 Error(s)`) and `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → `Passed!  - Failed:     0, Passed:   222, Skipped:     0, Total:   222, Duration: 270 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Placed `CanTriggerRetreatSquad` and `HandleCacheBergens` into the existing `CommandController.Extraction.cs` alongside `CanTriggerRetreatSquadForSnapshot`, `TryResolveBaseEntranceRightClick`, and `TryResolveBergenCacheRightClick` to keep extraction/cache commands cohesive and bring `CommandController.cs` to 666 lines.
- Extracted `TryResolveLootNodeRightClick` in `CommandController.cs` (called from `CommandController.RaycastAndSelection.cs`) and `BindBoneAttachment` + `CharacterRigNodeName` in `ActorPresenter.cs` (used by `ActorPresenter.RigAndTracers.cs`) so existing source-scan assertions in `ScavengingLogisticsTests` and `RiggedSoldiersGearTests` stay green without touching existing tests.

### Follow-ups

None.

### Tooling / Invariant candidates

None

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `PresenterInputSplitTests.ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts` |
| AC-2 | yes | `PresenterInputSplitTests.ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts` |
| AC-3 | yes | `PresenterInputSplitTests.ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts` |
| AC-4 | yes | `PresenterInputSplitTests.ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
