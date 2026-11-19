# Epic 02 — Pre-War Town Fog Split & Occupation LOS Recce Gating

**Phase:** 02 Pre-War Town Fog, Occupation Recce & Field Stashes
**Goal:** Split `FogOfWarRenderer*.cs` strictly below `600` lines, fix `ISS-17` in `OperationSession.cs`, pre-fill `_exploredGrid = 1.0f` on parish maps, and gate occupation props, containers/stashes, and tactical fixtures behind live LOS and persistent `DiscoveredOccupationIds`.
**Done criteria covered:** DC-4, DC-5

## Behaviour

`FogOfWarRenderer.cs` (`703L`) and `FogOfWarRenderer.StaticBake.cs` (`604L`) are split into `< 600`-line `partial` files while keeping every existing source-scanned token intact, and `OperationSession.cs` drops direct `Microsoft.FSharp.Core` `OptionModule` calls (`ISS-17`). When configured for a parish sortie (`ConfigureParishPreExploredFog(true)`), `FogOfWarRenderer` initializes `_exploredGrid` to `1.0f` across the entire `180m × 240m` map so pre-war town geography renders in dimmed fog from frame `0` while legacy maps stay unexplored (`0.0f`). `OccupationVisibilityController` and `LootInteractablePresenter` keep parish `metadata/occupation_id` props, containers/stashes, and tactical fixtures hidden (`Visible = false`) until their `(X, Z)` enters live visibility (`IsVisibleAt`) or `DiscoveredOccupationIds`, syncing newly spotted IDs into `SimulationHost` so discovered installations stay visible across days.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scripts/Presentation/FogOfWarRenderer*.cs` and `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`, when line counts and source text are checked, then every `FogOfWarRenderer*.cs` file is `< 600` lines, all `ShadersAtmosphereTests` / `LeopardCrawlTests` / `CrouchWalkPresentationTests` / `PatrolRunnersTests` tokens remain in `FogOfWarRenderer.cs`, and `OperationSession.cs` contains zero `Microsoft.FSharp.Core` or `OptionModule` references (`ISS-17`).
- **AC-2** — Given `FogOfWarRenderer`, when `ConfigureMapBounds` runs with parish pre-explored mode enabled (`ConfigureParishPreExploredFog(true)`), then `GetExploredAt(x, z)` returns `1.0f` and `GetVisibilityAt(x, z)` returns `0.0f` across unobserved cells before any observer moves; when parish pre-explored mode is `false` (default), `GetExploredAt(x, z)` returns `0.0f` until observed.
- **AC-3** — Given parish mode on `OccupationVisibilityController` and `LootInteractablePresenter`, when an occupation prop, container/field-stash, or tactical fixture has not been observed (`!isLiveVisible && !discoveredIds.Contains(id)`), then its visual (and interactable collider/label) resolves to hidden (`ShouldRevealParishOccupationItem == false`), whereas corpses (`LootNodeKind.Corpse`) follow live LOS and non-parish legacy raids continue displaying containers/fixtures unchanged.
- **AC-4** — Given live visibility reaching an undiscovered occupation prop, container, or fixture on Day 1, when `SimulationHost` / `OccupationVisibilityController` records the spotted ID and `CompleteCampaignRaid` resolves the sortie into `OperationSessionCoordinator`, then Day 2 starts with that ID already in `DiscoveredOccupationIds` (`ShouldRevealParishOccupationItem == true` even when `isLiveVisible == false`).

## Tests

- `PrewarFogAndRecceTests.FogOfWarRenderer_partials_stay_under_600_lines_fix_ISS17_and_prefill_parish_explored_grid_preserving_legacy_fog` — verifies `< 600L` across all `FogOfWarRenderer*.cs` files, `ISS-17` removal in `OperationSession.cs`, and `1.0f` parish vs. `0.0f` legacy `_exploredGrid` initialization (`AC-1`, `AC-2`).
- `PrewarFogAndRecceTests.OccupationVisibility_and_LootInteractablePresenter_hide_undiscovered_parish_nodes_until_live_LOS_and_persist_across_days` — verifies pure `ShouldRevealParishOccupationItem` / `LootInteractablePresenter` gating for occupation props, containers, field stashes, fixtures, and corpses in parish vs. legacy mode, plus Day 1 → Day 2 `DiscoveredOccupationIds` persistence through `SimulationHost` / `OperationSessionCoordinator` (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs` (`< 560L`), `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs` (`< 580L`), `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.Parish.cs` (new `partial`, `< 220L`)
- `src/StayBehind/Scripts/Presentation/OccupationVisibilityController.cs` (new, `< 280L`)
- `src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs` (gate parish containers/stashes/fixtures on live visibility or `DiscoveredOccupationIds`, keeping `< 550L`)
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` (fix `ISS-17` via `Interop.TryGetParishBlueprint`), `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` / `SimulationHost.Queries.cs` (sync `RecordDiscoveredOccupationIds`)
- `docs/sdlc/issues.md` (mark `ISS-17` fixed)
- `tests/StayBehind.Core.Tests/PrewarFogAndRecceTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Authoring `ScavengeCottageChunk.tscn`, tagging `.tscn` chunk nodes with `metadata/occupation_id`, or running headless Godot verification (Epic 03).

## Notes

- **Critical `FogOfWarRenderer.cs` regex-scan invariants (`ShadersAtmosphereTests`, `LeopardCrawlTests`, `CrouchWalkPresentationTests`, `PatrolRunnersTests`):** Keep `public void Apply(`, `public override void _Process(`, `private void UpdateFogTexture(`, `private bool EnsureStaticOcclusionBaked(`, `HasGridLos(`, `ImageTexture`, `EffectiveSightRange`, `ReconRadius`, `DroneFlightMode.Grounded`, `PhysicsRayQueryParameters3D`, `TerrainLayer`, `ObstacleLayer`, `MaterialOverlay`, `SetShaderParameter`, `member.IsSpotted`, `SelectionBody/CollisionShape3D`, `GetVisibilityAt`, `GetExploredAt`, `SoldierStance.Standing`, `GetSightlineEyeHeight`, `prev.Stance != s.Stance`, `ObserverMoveEpsilonSq`, `_coverMaxY`, `HeightMapShape3D`, and `PatrolPostureKind.EscapedOffMap` inside `FogOfWarRenderer.cs`! Move `EnsureFogMaterialInstance`, `BindFogOverlays` / `ApplyOverlayRecursive`, `RecordSignature`, `ComputeRadialFalloff`, and parish `_exploredGrid` helpers into `FogOfWarRenderer.Parish.cs` (leaving a thin `MaterialOverlay` / `SetShaderParameter` reference in `FogOfWarRenderer.cs`).
- Expose pure static helper methods on `OccupationVisibilityController` (`ShouldRevealParishOccupationItem(bool isParishMode, bool isLiveVisible, bool isAlreadyDiscovered)`) so reflection tests prove visibility rules without native Godot nodes.

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Split `FogOfWarRenderer` into `FogOfWarRenderer.cs` (`538` lines), `FogOfWarRenderer.StaticBake.cs` (`560` lines), and `FogOfWarRenderer.Parish.cs` (`213` lines) while preserving every `ShadersAtmosphereTests` / `LeopardCrawlTests` / `CrouchWalkPresentationTests` / `PatrolRunnersTests` / `DynamicMapBoundsTests` source-scanned token in `FogOfWarRenderer.cs`.
- Extracted `FogGridBufferState` in `FogOfWarRenderer.Parish.cs` with `ConfigureParishPreExploredFog(bool enabled)` (`1.0f` pre-filled `_exploredGrid` and green pixel channel for parish sorties vs. `0.0f` legacy default) and wired `ParishSceneAssembler` to enable it before `ConfigureMapBounds`.
- Fixed `ISS-17` in `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` by removing `Microsoft.FSharp.Core` / `OptionModule.IsSome` and using `Interop.TryGetParishBlueprint(_operationState, out _)`, and marked `ISS-17` fixed in `docs/sdlc/issues.md`.
- Created `src/StayBehind/Scripts/Presentation/OccupationVisibilityController.cs` (`207` lines) with `ShouldRevealParishOccupationItem`, `BuildDiscoveredSet`, `CollectNewlyDiscoveredOccupationIds`, and live `metadata/occupation_id` prop gating + `SimulationHost.RecordDiscoveredOccupationIds` syncing.
- Updated `src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs` (`515` lines) with `ShouldDisplayLootNodeInParish` / `ShouldDisplayTacticalFixtureInParish` and parish LOS / `DiscoveredOccupationIds` gating in `Present` / `PresentTacticalFixtures` (corpses follow live LOS; legacy raids unchanged).
- Added `IsParishRaid`, `TryRecordDiscoveredOccupationIds`, and `RecordDiscoveredOccupationIds` on `SimulationHost` (`SimulationHost.cs` / `SimulationHost.Queries.cs`).

### Tests added

- `tests/StayBehind.Core.Tests/PrewarFogAndRecceTests.fs`:
  - `PrewarFogAndRecceTests.FogOfWarRenderer_partials_stay_under_600_lines_fix_ISS17_and_prefill_parish_explored_grid_preserving_legacy_fog`
  - `PrewarFogAndRecceTests.OccupationVisibility_and_LootInteractablePresenter_hide_undiscovered_parish_nodes_until_live_LOS_and_persist_across_days`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` → `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → `Passed! - Failed: 0, Passed: 340, Skipped: 0, Total: 340, Duration: 3 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Extracted the pure C# buffer/query core of `FogOfWarRenderer` into `FogGridBufferState` inside `FogOfWarRenderer.Parish.cs` (rather than instantiating the `Godot.Node`-derived `FogOfWarRenderer` directly) so `StayBehindAssemblyContext` xUnit reflection tests can execute `ConfigureParishPreExploredFog`, `ConfigureMapBounds`, `GetExploredAt`, and `GetVisibilityAt` without native Godot engine initialization, while `FogOfWarRenderer` delegates directly to `_gridState`.
- Added distinct `ShouldDisplayLootNodeInParish` / `ShouldDisplayTacticalFixtureInParish` helpers on `LootInteractablePresenter` (keeping `ShouldDisplayLootNode` and `ShouldDisplayTacticalFixture` un-overloaded) to preserve `Type.GetMethod(name, flags)` reflection invariants.
- Moved `EvaluateCellVisibility`, `CommitFogTexturePixels`, `DidDroneVisibilityChange`, and `ObserverSignature` alongside `ApplyOverlayRecursive`, `ComputeRadialFalloff`, and `RecordSignature` into `FogOfWarRenderer.Parish.cs` (leaving `AssignMaterialOverlay` and `Duplicate(` in `FogOfWarRenderer.cs`) so all three `FogOfWarRenderer*.cs` files stay below the `## Files` line targets (`< 560` / `< 580` / `< 220`) while keeping every source-scanned token in `FogOfWarRenderer.cs`.

### Follow-ups

- Wire `<node name="OccupationVisibilityController">` into `RaidHost.tscn` and tag `.tscn` occupation props with `metadata/occupation_id` in Epic 03 (`epic-03-scavenge-cottage-scenes`).

### Tooling / Invariant candidates

- Pure C# `Godot.Node` backing-state classes (like `FogGridBufferState`) let `StayBehindAssemblyContext` reflection tests exercise stateful Godot node logic (`ConfigureMapBounds`, `GetExploredAt`) without invoking `Godot.Node` native constructors.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `PrewarFogAndRecceTests.FogOfWarRenderer_partials_stay_under_600_lines_fix_ISS17_and_prefill_parish_explored_grid_preserving_legacy_fog` |
| AC-2 | yes | `PrewarFogAndRecceTests.FogOfWarRenderer_partials_stay_under_600_lines_fix_ISS17_and_prefill_parish_explored_grid_preserving_legacy_fog` |
| AC-3 | yes | `PrewarFogAndRecceTests.OccupationVisibility_and_LootInteractablePresenter_hide_undiscovered_parish_nodes_until_live_LOS_and_persist_across_days` |
| AC-4 | yes | `PrewarFogAndRecceTests.OccupationVisibility_and_LootInteractablePresenter_hide_undiscovered_parish_nodes_until_live_LOS_and_persist_across_days` |

### Drift

None.

### Findings

None. Every `FogOfWarRenderer*.cs` partial is below `600` lines (`538L` / `560L` / `213L`), all 25 source-scanned tokens stay intact in `FogOfWarRenderer.cs`, `OperationSession.cs` removes `Microsoft.FSharp.Core` / `OptionModule` (`ISS-17`), and all 340 tests pass.

### Follow-ups

None.

