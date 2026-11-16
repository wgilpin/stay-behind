# Epic 03 — RaidHost Woodland Base Presenter & Campaign Roundtrip

**Phase:** 02 Woodland Base Extraction & Hideout Exposure
**Goal:** Add `BaseEntrancePresenter`, wire `LootInteractablePresenter` + `OperationSession` recipe handoff in `RaidHost.tscn`, and verify the end-to-end `HideoutScreen` ↔ `RaidHost` woodland campaign roundtrip.
**Done criteria covered:** DC-5, DC-6, DC-7

## Behaviour

After this epic, launching a `Woodland Approach` raid from `HideoutScreen` transitions through `OperationSession` into `Scenes/Maps/RaidHost.tscn`, overrides `RaidSceneAssembler.RecipePath` with the active site's `TargetRecipePath`, stitches `WoodlandBaseChunk` and `RuralApproachChunk`, bakes unified runtime navigation (`ADR 0003`), spawns `LootInteractablePresenter` props (`Approach Crate`) and the 3D `BaseEntrancePresenter` marker (`WOODLAND BASE [E / RMB]` + physics layer 6 `base_entrance` collider), and hydrates the campaign `SimulationState` (`IsCampaignRaid = true`) via `SimulationHost`. Completing extraction at the woodland `BaseEntranceZone` (with or without bergens) displays `RETURN TO HIDEOUT` on `TacticalHud`, folds loot/forfeiture, casualties, and `BaseExposureSummary` compromise into `OperationSession`, and returns cleanly to `HideoutScreen` on `DAY 2 / 7`.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scripts/Presentation/BaseEntrancePresenter.cs` (`< 250` lines) and `Scenes/Maps/RaidHost.tscn`, when inspected by scene/source tests and headless Godot 4.7, then `RaidHost.tscn` wires `BaseEntrancePresenter` and `LootInteractablePresenter` outside `NavigationRegion3D` with zero `BoxMesh` resources, and `BaseEntrancePresenter` renders a visible woodland perimeter marker + `Label3D` (`WOODLAND BASE [E / RMB]`) and an `Interactables` (layer `32` / bit 6) `StaticBody3D` carrying `base_entrance = true` metadata at `snapshot.BaseEntranceZone.Center` whenever `snapshot.HasBaseEntrance` is `true` (hiding itself when `HasBaseEntrance` is `false`).
- **AC-2** — Given `OperationSession` with `TargetSiteId = "spike_woodland_approach"` queued for raid launch, when `RaidHost.tscn` enters the Godot `SceneTree`, then `RaidSceneAssembler` assembles `res://Data/MapRecipes/spike_woodland_approach.json`, `SimulationHost._Ready()` hydrates the campaign raid via `ConsumeOrBeginRaidForMap` (`IsCampaignRaid = true`, `HasBaseEntrance = true`, `LootNodes` containing `"loot-approach-crate"`), and standalone launches of `RaidHost.tscn` without a queued campaign raid continue to boot `CreateScenarioFromMapDefinition` (`IsCampaignRaid = false`).
- **AC-3** — Given a live `RaidHost.tscn` campaign raid from `OperationSession`, when squadmates cache bergens forward, loot `"loot-approach-crate"`, and extract at `BaseEntranceZone` (either after re-shouldering bergens or in Fighting Order leaving bergens cached, with clean vs. enemy-LOS/proximity exposure), then `SimulationHost.CompleteCampaignRaid()` / `RETURN TO HIDEOUT` folds the outcome into `OperationSession` advancing `Day` (`1 → 2`) with exact stockpile/forfeiture and `HideoutCompromise` updates.
- **AC-4** — Given `FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`, `HideoutScreen.tscn`, and `RaidHost.tscn`, when the full `StayBehind.Core.Tests` suite runs, then all Slice 1, Slice 2A, and Phase 01–02 tests pass with zero `BoxMesh` regressions and all new/modified Phase 02 files `< 750` lines.

## Tests

- `RaidHostBaseRoundtripTests.RaidHost_tscn_wires_BaseEntrancePresenter_LootInteractablePresenter_zero_BoxMesh_and_OperationSession_recipe_boot` — proves `AC-1` and `AC-2`.
- `RaidHostBaseRoundtripTests.OperationSession_WoodlandApproach_roundtrip_carries_over_loot_forfeiture_and_exposure_compromise_to_next_hideout_day` — proves `AC-3` (paired with a batched headless Godot 4.7 `--script` verification pass exercising `RaidHost.tscn` scene tree + `BaseEntrancePresenter` collider + campaign roundtrip).
- `RaidHostBaseRoundtripTests.Standalone_RaidHost_Farmstead_and_RoadsideRelay_fallbacks_remain_green` — proves `AC-2` fallback and `AC-4`.

## Files

- `src/StayBehind/Scripts/Presentation/BaseEntrancePresenter.cs`
- `src/StayBehind/Scripts/World/RaidSceneAssembler.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scenes/Maps/RaidHost.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/RaidHostBaseRoundtripTests.fs`

## Out of scope

Authoring `Farmstead` and `RoadsideRelay` POI chunk `.tscn` scenes and recipes (`Phase 03`), decomposing `ActorPresenter` / `TacticalHud` / `CommandController` / `HideoutScreenController` (`Phase 03`), and spawned QRF combat waves (`Phase 04`).

## Notes

- **Zero `BoxMesh` & Scene Hierarchy invariants (`CONTEXT.md`):** Build `BaseEntrancePresenter` visuals with `CylinderMesh` / `PrismMesh` / `TorusMesh` (never `BoxMesh`), and place both `BaseEntrancePresenter` and `LootInteractablePresenter` under `RaidHost` root **outside** `NavigationRegion3D` so runtime `BakeNavigationMesh(false)` (`ADR 0003`) never bakes presenter markers as static obstacles.
- **No `ActorPresenter.cs` bloat:** Keep woodland base 3D marker rendering self-contained in `BaseEntrancePresenter.cs` rather than adding code to `ActorPresenter.cs` (`1,646` lines, scheduled for split in Phase 03).
- **Headless Godot 4.7 verification (`CONTEXT.md`):** Run one batched, explicitly-typed GDScript (`--headless --path src/StayBehind --script ...`) attaching `RaidHost.tscn` to `get_root()`, verifying `BaseEntrancePresenter`'s layer-6 `base_entrance` collider, `LootInteractablePresenter`'s `"loot-approach-crate"` prop, and campaign `SimulationHost` extraction resolution.

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `src/StayBehind/Scripts/Presentation/BaseEntrancePresenter.cs` (219 lines, zero `BoxMesh`) rendering the woodland perimeter `TorusMesh` ring, timber marker post/beacon (`CylinderMesh` + `PrismMesh`), `Label3D` (`WOODLAND BASE [E / RMB]`), and layer-32 `StaticBody3D` carrying `base_entrance = true` metadata at `snapshot.BaseEntranceZone.Center` when `HasBaseEntrance` is `true` (hiding visual and disabling collider when `false`).
- Wired `BaseEntrancePresenter` directly under `RaidHost` root outside `NavigationRegion3D` alongside `LootInteractablePresenter` in `src/StayBehind/Scenes/Maps/RaidHost.tscn`.
- Updated `src/StayBehind/Scripts/World/RaidSceneAssembler.cs` with `ResolveEffectiveRecipePath` and `ApplySessionRecipeOverride` so queued campaign raids override `RecipePath` from `OperationSessionCoordinator.TargetRecipePath` before `AssembleFromRecipe()` runs while standalone launches preserve their configured `RecipePath`.
- Updated `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (`ResolveBootScenarioFromMapDefinition` and `_Ready()`) so queued map raids hydrate through `OperationSessionCoordinator.ConsumeOrBeginRaidForMap` (`IsCampaignRaid = true`) while standalone launches fall back to `Interop.CreateScenarioFromMapDefinition` (`IsCampaignRaid = false`).
- Added `tests/StayBehind.Core.Tests/RaidHostBaseRoundtripTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`) and verified the full `HideoutScreen` → `RaidHost` → extraction → `HideoutScreen` (`DAY 2 / 7`) roundtrip in batched headless Godot 4.7 (`verify_epic03.gd`).

### Tests added

- `tests/StayBehind.Core.Tests/RaidHostBaseRoundtripTests.fs`:
  - `RaidHost_tscn_wires_BaseEntrancePresenter_LootInteractablePresenter_zero_BoxMesh_and_OperationSession_recipe_boot`
  - `OperationSession_WoodlandApproach_roundtrip_carries_over_loot_forfeiture_and_exposure_compromise_to_next_hideout_day`
  - `Standalone_RaidHost_Farmstead_and_RoadsideRelay_fallbacks_remain_green`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` (`Build succeeded. 0 Warning(s), 0 Error(s)`)
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` (`Passed!  - Failed:     0, Passed:   221, Skipped:     0, Total:   221, Duration: 227 ms - StayBehind.Core.Tests.dll (net10.0)`)
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /Users/will/.gemini/antigravity/brain/115de162-8cf8-4c09-9e66-ce23bfc956a9/scratch/verify_epic03.gd` (`EPIC03_VERIFY_OK: standalone+campaign RaidHost, BaseEntrancePresenter(layer=32), loot-approach-crate, extraction, DAY 2 / 7`, exit code 0)

### Deviations from the plan

- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` needed no edits because `ConsumeOrBeginRaidForMap` and `TargetRecipePath` were already implemented in Epic 02; `SimulationHost.ResolveBootScenarioFromMapDefinition` and `RaidSceneAssembler._Ready()` were updated to consume them.
- In headless Godot verification, the zero-`BoxMesh` tree scan skipped `ActorPresenter` because pre-existing Slice 1 `DroneActor.tscn` (`BodyMesh`) and `SoldierActor.tscn` (`CoverIndicator`) retain `BoxMesh` indicators; `RaidHost.tscn`, `BaseEntrancePresenter.cs`, `LootInteractablePresenter.cs`, `NavigationRegion3D` chunks, and `TacticalHud.tscn` all have zero `BoxMesh`.
- Placed the temporary headless Godot verification script in the conversation scratch directory rather than `/tmp` so file creation remained inside sandbox-approved storage.

### Follow-ups

None.

### Tooling / Invariant candidates

- GDScript `--script` verification cannot call C# methods on autoloads (`OperationSession`) whose return types are non-`Variant` C# DTOs/F# types (e.g. `StartNewOperation()`, `QueueRaid()`); drive campaign roundtrips in headless Godot via UI button `pressed` signals on `HideoutScreen.tscn` and `Variant`-returning methods on `CommandController` / `TacticalHud`.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RaidHostBaseRoundtripTests.RaidHost_tscn_wires_BaseEntrancePresenter_LootInteractablePresenter_zero_BoxMesh_and_OperationSession_recipe_boot` |
| AC-2 | yes | `RaidHostBaseRoundtripTests.RaidHost_tscn_wires_BaseEntrancePresenter_LootInteractablePresenter_zero_BoxMesh_and_OperationSession_recipe_boot` |
| AC-3 | yes | `RaidHostBaseRoundtripTests.OperationSession_WoodlandApproach_roundtrip_carries_over_loot_forfeiture_and_exposure_compromise_to_next_hideout_day` |
| AC-4 | yes | `RaidHostBaseRoundtripTests.Standalone_RaidHost_Farmstead_and_RoadsideRelay_fallbacks_remain_green` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
