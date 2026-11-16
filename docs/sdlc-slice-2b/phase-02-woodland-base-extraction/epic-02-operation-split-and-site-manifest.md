# Epic 02 — Operation De-Monolithing, SiteManifest & Exposure Folding

**Phase:** 02 Woodland Base Extraction & Hideout Exposure
**Goal:** Split `Operation.fs` (`< 750` lines), add `SiteManifest` (`"farmstead"`, `"roadside-relay"`, `"spike_woodland_approach"`), `Operation.beginRaidWithMap`, `BaseExposureSummary` compromise folding, and `OperationSessionCoordinator` recipe routing.
**Done criteria covered:** DC-3, DC-4, DC-7

## Behaviour

After this epic, `Operation.fs` (`837` lines) is decomposed into cohesive `< 750`-line pure-F# modules (`SiteManifest.fs`, `OperationRaidFold.fs`, `OperationHideout.fs`, and `Operation.fs`). `SiteManifest` provides scene-independent metadata for `"farmstead"`, `"roadside-relay"`, and `"spike_woodland_approach"` (`Woodland Approach`, `1/1` `"loot-approach-crate"` container, `RecipePath = "res://Data/MapRecipes/spike_woodland_approach.json"`, `ScenePath = "res://Scenes/Maps/RaidHost.tscn"`), allowing `HideoutScreen` to cycle and preview all three sites with zero 3D scenes loaded while preserving `RaidSiteKind` shims and Slice 2A `CycleTargetSite()` ordering. `Operation.beginRaidWithMap` hydrates persistent squad state and `SiteIntel` containers onto any `RaidMapDefinition`, and `Operation.resolveRaid` folds `BaseExposureSummary.CompromiseDelta` into `HideoutCompromise` (plus `+10` `ParishAlert` when `AnySquadmateInEnemyLos = true`, triggering forced midnight bug-out at `100%`).

## Acceptance criteria

- **AC-1** — Given `src/StayBehind.Core/SiteManifest.fs`, `OperationRaidFold.fs`, `OperationHideout.fs`, and `Operation.fs`, when line counts and purity checks run, then every `.fs` file in `StayBehind.Core` is strictly `< 750` lines with zero `"Godot"` substrings (case-insensitive).
- **AC-2** — Given a fresh `OperationState` (`TargetSiteId = "farmstead"`), when `CycleTargetSite` runs three times (`"farmstead"` → `"roadside-relay"` → `"spike_woodland_approach"` → `"farmstead"`), then `OperationSnapshotDto` reports `SiteManifest`-driven `TargetSiteId`, `TargetSiteName` (`"Farmstead"`, `"Roadside Relay"`, `"Woodland Approach"`), `TargetRecipePath`, patrol/QRF forecasts, and persistent container counts (`4/4`, `4/4`, `1/1`) without loading 3D scenes, while `SelectTargetSite(RaidSiteKind)` continues to work unchanged.
- **AC-3** — Given an active `OperationState` and a `RaidMapDefinition` for `"spike_woodland_approach"`, when `Operation.beginRaidWithMap` (or `Interop.BeginRaidWithMap`) creates a raid, then living persistent squadmates spawn at `mapDef.SquadSpawns` with persistent `Hp`, `RevivedCap`, `EquippedCalibre`, `AmmoRounds`, `Readiness`, and `PocketItem`, `BaseEntrance` is `Some mapDef.BaseEntrance`, patrols scale with `ParishAlert`, and `LootNodes` bind `SiteIntel` container contents onto `mapDef.LootAnchors` world coordinates by `NodeId`.
- **AC-4** — Given a completed woodland-base raid carrying `BaseExposure = Some summary`, when `Operation.resolveRaid` folds the raid into `OperationState`, then `HideoutCompromise` increases by `summary.CompromiseDelta` (and `ParishAlert` adds `+10` when `summary.AnySquadmateInEnemyLos` is `true`), hitting `HideoutCompromise >= 100` triggers `resolveForcedBugOutIfNeeded` (`WasForcedBugOut = true`, `HideoutCompromise = 15`), depleted `"spike_woodland_approach"` containers persist across subsequent raids, and unrecovered field `CachedBergenLoot` is forfeited while carried bergen and pocket loot carry over.
- **AC-5** — Given `OperationSessionCoordinator`, when `SelectTargetSiteById("spike_woodland_approach")` (distinct method name, zero overload collisions on `SelectTargetSite` or `BuildViewModel`) and `TryQueueRaidScenePath()` run, then `ResolveTargetRaidScenePath()` returns `"res://Scenes/Maps/RaidHost.tscn"`, `TargetRecipePath` exposes `"res://Data/MapRecipes/spike_woodland_approach.json"`, and `ConsumeOrBeginRaidForMap(RaidMapDefinitionDto)` hydrates and consumes the pending campaign raid.

## Tests

- `OperationSiteManifestTests.Operation_modules_stay_under_750_lines_and_SiteManifest_previews_catalog_intel_while_preserving_RaidSiteKind_and_CycleTargetSite_contracts` — proves `AC-1`, `AC-2`, and `AC-5`.
- `OperationSiteManifestTests.BeginRaidWithMap_hydrates_persistent_squad_and_loot_anchors_and_ResolveRaid_folds_BaseExposure_compromise_forfeiture_and_100pct_bugout` — proves `AC-3` and `AC-4`.
- `OperationSiteManifestTests.Core_files_remain_engine_free_and_reflection_methods_stay_unambiguous` — proves `DC-7`.

## Files

- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/SiteManifest.fs`
- `src/StayBehind.Core/OperationRaidFold.fs`
- `src/StayBehind.Core/OperationHideout.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/InteropOperationDtos.fs`
- `src/StayBehind.Core/InteropOperation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenViewModel.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Formatting.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/OperationSiteManifestTests.fs`

## Out of scope

`RaidHost.tscn` scene node additions and `BaseEntrancePresenter.cs` 3D rendering (`Epic 03`), and authoring `Farmstead` / `RoadsideRelay` chunk `.tscn` recipes (`Phase 03`).

## Notes

- **No ambiguous reflection overloads (`AGENTS.md`):** Never add a second `SelectTargetSite(...)`, `ResolveRaidScenePath(...)` (if reflected without types), or `BuildViewModel(...)` overload on `OperationSessionCoordinator` or `HideoutScreenController`. Use distinct method names (`SelectTargetSiteById`, `ResolveRaidScenePathForSiteId`, `ConsumeOrBeginRaidForMap`).
- Preserve all existing `OperationSnapshotDto` constructors by chaining legacy constructors to the newest constructor (defaulting `TargetSiteId` and `TargetRecipePath` from `TargetSiteName` / `TargetSiteKind`).
- Keep `HideoutScreenController.cs` (`764` lines) untouched or move formatting helpers into `HideoutScreenController.Formatting.cs` (`378` lines) so `HideoutScreenController.cs` does not grow prior to its Phase 03 split.

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Extended `RaidSiteId` in `src/StayBehind.Core/Domain.fs` with `CustomSite of siteId: string` and added `OperationState.TargetSiteId` so legacy `Farmstead`/`RoadsideRelay` `Sites` dictionary keys and record-update shims stay intact while supporting arbitrary string `SiteId`s.
- Created `src/StayBehind.Core/SiteManifest.fs` with scene-independent site metadata for `"farmstead"`, `"roadside-relay"`, and `"spike_woodland_approach"` (`Woodland Approach`, `1/1` `"loot-approach-crate"`, `RecipePath = "res://Data/MapRecipes/spike_woodland_approach.json"`, `ScenePath = "res://Scenes/Maps/RaidHost.tscn"`), 3-site cycle ordering, and deterministic container seeding.
- Split `Operation.fs` into `src/StayBehind.Core/OperationHideout.fs`, `src/StayBehind.Core/OperationRaidFold.fs`, and the `src/StayBehind.Core/Operation.fs` façade (every `.fs` file in `StayBehind.Core` strictly `< 750` lines), adding `Operation.beginRaidWithMap`, `BaseExposure` compromise + `+10` LOS `ParishAlert` folding, woodland field `CachedBergenLoot` forfeiture, and `SiteId`-aware container persistence.
- Widened `OperationSnapshotDto` in `src/StayBehind.Core/InteropOperationDtos.fs` with `TargetSiteId` and `TargetRecipePath` while chaining all legacy constructors, and added `Interop.SelectTargetSiteById`, `Interop.TargetSiteId`, and `Interop.BeginRaidWithMap` across `InteropOperation.fs` and `Interop.fs`.
- Updated `OperationSessionCoordinator` and `OperationSession` in `src/StayBehind/Scripts/CoreBridge/OperationSession.cs` (`RaidHostScenePath`, `TargetSiteId`, `TargetRecipePath`, `SelectTargetSiteById`, `ResolveRaidScenePathForSiteId`, `ResolveRaidScenePathForSnapshot`, `ConsumeOrBeginRaidForMap`) plus `HideoutViewModel` and `HideoutScreenController.Formatting.cs` without modifying `HideoutScreenController.cs` or introducing reflection overload collisions.

### Tests added

- `tests/StayBehind.Core.Tests/OperationSiteManifestTests.fs`:
  - `Operation_modules_stay_under_750_lines_and_SiteManifest_previews_catalog_intel_while_preserving_RaidSiteKind_and_CycleTargetSite_contracts`
  - `BeginRaidWithMap_hydrates_persistent_squad_and_loot_anchors_and_ResolveRaid_folds_BaseExposure_compromise_forfeiture_and_100pct_bugout`
  - `Core_files_remain_engine_free_and_reflection_methods_stay_unambiguous`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   218, Skipped:     0, Total:   218, Duration: 259 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept `OperationState.TargetSite: RaidSiteId` (extended with `CustomSite of siteId: string`) and `Sites: Map<RaidSiteId, SiteIntelState>` with an `OperationState.TargetSiteId` computed property rather than replacing `Sites`'s key type with `string`, preserving all existing Slice 2A tests (`SiteLootDemolitionPrepTests`, `CommsRelayFinaleTests`, `RoadsideRelayMapTests`) without edits outside `## Files`.
- Also updated `src/StayBehind.Core/InteropSimulationConfigs.fs` (`CustomSite _` match arms) so `TreatWarningsAsErrors` passes with zero incomplete-match warnings.

### Follow-ups

- Wire `SimulationHost` and `RaidHost.tscn` to call `OperationSession.ConsumeOrBeginRaidForMap` and render `BaseEntrancePresenter` in `epic-03-raidhost-base-roundtrip-flow`.

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `OperationSiteManifestTests.Operation_modules_stay_under_750_lines_and_SiteManifest_previews_catalog_intel_while_preserving_RaidSiteKind_and_CycleTargetSite_contracts` |
| AC-2 | yes | `OperationSiteManifestTests.Operation_modules_stay_under_750_lines_and_SiteManifest_previews_catalog_intel_while_preserving_RaidSiteKind_and_CycleTargetSite_contracts` |
| AC-3 | yes | `OperationSiteManifestTests.BeginRaidWithMap_hydrates_persistent_squad_and_loot_anchors_and_ResolveRaid_folds_BaseExposure_compromise_forfeiture_and_100pct_bugout` |
| AC-4 | yes | `OperationSiteManifestTests.BeginRaidWithMap_hydrates_persistent_squad_and_loot_anchors_and_ResolveRaid_folds_BaseExposure_compromise_forfeiture_and_100pct_bugout` |
| AC-5 | yes | `OperationSiteManifestTests.Core_files_remain_engine_free_and_reflection_methods_stay_unambiguous` |

### Drift

- `docs/sdlc/architecture.md` (lines 31, 54, 71, 78) and `docs/adr/0002-config-driven-chunk-assembly.md` (line 14) are `doc out of date` against the approved Phase 02 plan (`phase.md` / `epic-02`): code splits `Operation.fs` into `SiteManifest.fs`, `OperationHideout.fs`, `OperationRaidFold.fs`, and `Operation.fs` (without `OperationTypes.fs`), adds `ScenePath` and `DefaultBasePatrolCount` to `SiteManifest`, keeps `Operation.beginRaid` alongside `Operation.beginRaidWithMap`, and extends `RaidSiteId` with `CustomSite of siteId: string` + computed `TargetSiteId` rather than breaking Slice 2A `Sites` map keys.

### Findings

None.

### Follow-ups

None.
