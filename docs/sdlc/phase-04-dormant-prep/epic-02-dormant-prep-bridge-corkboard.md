# Epic 02 — Dormant Prep Bridge, Corkboard & World Hydration

**Phase:** 04 Dormant Prep & Campaign Verification
**Goal:** Expose dormant prep on `SabotageGraphSnapshotDto` and `ParishRuntimeModifiers`, render per-sector dormant-prep badges/notes on the OB Corkboard, and verify `ParishSceneAssembler` breach re-locking and dormant charge hydration.
**Done criteria covered:** DC-4, DC-5

## Behaviour

Between nights, the OB Corkboard surfaces surviving dormant prep per POI sector via `Interop.GetSabotageGraphSnapshot` — showing a compact `PREP N` badge on affected sector cards and listing the surviving breaches, forward caches, or staged charges in the hover/select intel note. When deploying into the parish, `ParishSceneAssembler` opens surviving clean-night breaches (and re-bakes navmesh), keeps breaches that were swept by a prior POI alert closed and collidable, and preserves dormant staged charges on hydrated fixtures without triggering premature blasts.

## Acceptance criteria

- **AC-1** — Given a parish operation with surviving dormant prep in `SabotageGraph.DormantPrepByPoi`, when `Interop.GetSabotageGraphSnapshot` is called, then the returned `SabotageGraphSnapshotDto` exposes every active `DormantPrepEntryDto` (`NodeId`, `WorldNodeId`, `PoiInstanceId`, `PreparedNight`, `PrepKind`) while existing 15-arg and 12-arg `SabotageGraphSnapshotDto` constructor overloads continue to compile and pass.
- **AC-2** — Given a `SabotageGraphSnapshotDto` containing dormant prep entries for a POI sector, when `CorkboardLayoutModel.ComputeLayout` runs, then cards belonging to that POI carry a non-empty dormant-prep badge (e.g., `PREP N`) and `GetIntelNote` includes a concise dormant-prep summary for that sector; when that POI's dormant prep is swept, the badge and summary clear.
- **AC-3** — Given `SabotageGraphRuntime.projectRuntimeModifiers` on a parish with surviving dormant staged charges, when a sortie begins, then `ParishRuntimeModifiers` projects the active dormant-prep fixture IDs (`ActiveDormantPrepIds`) and `SimulationState.TacticalFixtures` hydrates those fixtures in `DormantPe8`/`DormantThermite` state without arming or blasting them.
- **AC-4** — Given a parish raid folded cleanly with an open breach (`FixtureStates` = `Open`) versus folded after an alert at that POI (`FixtureStates` = `Locked`), when `ParishSceneAssembler` resolves persisted open breach IDs from `OperationSession`, then the clean-night sortie includes the breach ID in its open-breach pass while the post-alert sortie excludes it so the obstacle stays closed and collidable.

## Tests

- `ParishDormantPrepUiAndBridgeTests.Sabotage_graph_snapshot_and_corkboard_layout_surface_dormant_prep_badges_and_notes` — Proves `Interop.GetSabotageGraphSnapshot` dormant-prep DTO mapping, compat overloads, `CorkboardLayoutModel` sector `PREP` badge, and tooltip summary via `StayBehindAssemblyContext` (`AC-1`, `AC-2`, `DC-4`).
- `ParishDormantPrepUiAndBridgeTests.Parish_scene_assembler_preserves_clean_breaches_and_relocks_swept_breaches` — Proves `ParishRuntimeModifiers` dormant-prep projection, clean-night open-breach hydration, post-alert breach exclusion/re-locking, and non-detonating dormant charge hydration (`AC-3`, `AC-4`, `DC-5`).

## Files

- `src/StayBehind.Core/SabotageGraphTypes.fs` (add `ActiveDormantPrepIds: Set<NodeId>` to `ParishRuntimeModifiers`)
- `src/StayBehind.Core/SabotageGraphRuntime.fs` (project `ActiveDormantPrepIds` from `DormantPrepByPoi`)
- `src/StayBehind.Core/InteropSabotageGraphDtos.fs` (add `DormantPrepEntryDto` and trailing `DormantPrepEntries` arg on `SabotageGraphSnapshotDto` with compat overloads)
- `src/StayBehind/Scripts/Presentation/CorkboardLayoutModel.cs` (surface per-POI `DormantPrepCount` / `PREP` badge and tooltip summary; stay `< 400L`)
- `src/StayBehind/Scripts/Presentation/ObCorkboardControl.cs` (draw the compact `PREP` badge alongside hardening badges; stay `< 400L`)
- `src/StayBehind/Scripts/CoreBridge/OperationSession.Parish.cs` (expose helper for dormant prep inspection if needed for headless tests; stay `< 400L`)
- `tests/StayBehind.Core.Tests/ParishDormantPrepUiAndBridgeTests.fs` (new)

## Out of scope

- Multi-seed 7-night campaign simulation matrix and live headless Godot `SceneTree` campaign runner (Epic 03).
- New `.tscn` scene files or `BoxMesh` primitives.

## Notes

- `CorkboardLayoutModel.cs` is at `360L` and `ParishSceneAssembler.cs` is at `386L` — keep additions compact or extract a small helper so neither crosses the `400`-line soft cap.
- `CorkboardLayoutModel.cs` must remain Godot-free (pure C# value types only) so `StayBehindAssemblyContext` reflection tests run cleanly without launching Godot.
- Remember `AGENTS.md`: never add `BoxMesh` anywhere in presenters or scenes, and expose any F# CLR re-exports consumed by C# with explicit parameter lists.

---

## Build note — 2026-11-24

**Result:** green

### Tasks done

- Added `ActiveDormantPrepIds: Set<NodeId>` to `ParishRuntimeModifiers` (`SabotageGraphTypes.fs`) and projected it from `SabotageGraph.DormantPrepByPoi` in `SabotageGraphRuntime.projectRuntimeModifiers`.
- Added `DormantPrepKindDto` (`QuietBreach | ForwardCache | StagedCharge`), `DormantPrepEntryDto`, and trailing `DormantPrepEntries` on `SabotageGraphSnapshotDto` in `InteropSabotageGraphDtos.fs`, preserving the 15-arg and 12-arg compatibility constructor overloads and mapping `DormantPrepByPoi` in `InteropSabotageGraphMapping.toSabotageGraphSnapshotDto`.
- Extracted `CorkboardDormantPrepHelper.cs` (pure C#, Godot-free, `78L`) and updated `CorkboardLayoutModel.cs` (`375L`) and `ObCorkboardControl.cs` (`303L`) to render `PREP N` badges per POI sector, surface concise dormant-prep summaries in `CorkboardLayoutModel.GetIntelNote` / `ObCorkboardControl.GetIntelNote`, and clear badges/notes when that POI's dormant prep is swept.
- Extracted `ParishSceneAssembler.ResolvePersistedOpenBreachIds` in `ParishSceneAssembler.Mutations.cs` (`299L`) + `ParishSceneAssembler.cs` (`386L`), and exposed `DormantPrepEntries` / `GetDormantPrepEntriesForTest` on `OperationSessionCoordinator` / `OperationSession` in `OperationSession.Parish.cs` (`364L`).

### Tests added

- `tests/StayBehind.Core.Tests/ParishDormantPrepUiAndBridgeTests.fs`:
  - `Sabotage_graph_snapshot_and_corkboard_layout_surface_dormant_prep_badges_and_notes`
  - `Parish_scene_assembler_preserves_clean_breaches_and_relocks_swept_breaches`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Summary: `Passed!  - Failed:     0, Passed:   420, Skipped:     0, Total:   420, Duration: 17 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Extracted `CorkboardDormantPrepHelper.cs` (pure C#, Godot-free) and put `ParishSceneAssembler.ResolvePersistedOpenBreachIds` in `ParishSceneAssembler.Mutations.cs` instead of adding new lines directly to `CorkboardLayoutModel.cs` and `ParishSceneAssembler.cs` so both files remain under the `400`-line soft cap (`375L` and `386L`).

### Follow-ups

- Multi-seed 7-night campaign simulation matrix and live headless Godot `SceneTree` campaign verification (Epic 03).

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-24

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishDormantPrepUiAndBridgeTests.Sabotage_graph_snapshot_and_corkboard_layout_surface_dormant_prep_badges_and_notes` |
| AC-2 | yes | `ParishDormantPrepUiAndBridgeTests.Sabotage_graph_snapshot_and_corkboard_layout_surface_dormant_prep_badges_and_notes` |
| AC-3 | yes | `ParishDormantPrepUiAndBridgeTests.Parish_scene_assembler_preserves_clean_breaches_and_relocks_swept_breaches` |
| AC-4 | yes | `ParishDormantPrepUiAndBridgeTests.Parish_scene_assembler_preserves_clean_breaches_and_relocks_swept_breaches` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
