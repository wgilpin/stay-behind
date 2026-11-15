# Epic 02 — GridMap UK Hedgerows and Dry-Stone Walls

**Phase:** 05 UK Rural Environment
**Goal:** Replace the six greybox hedgerow and stone-wall `BoxMesh` placeholders on `FarmsteadSlice1` with CC0 `.glb`-backed `MeshLibrary` items placed via Godot `GridMap` on `Cover` layer `16` with UK rural `StandardMaterial3D` overrides.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, the six solid-colour `BoxMesh` hedgerows and walls on `FarmsteadSlice1` (`HedgerowNorth`, `HedgerowEast`, `HedgerowWest`, `StoneWallWest`, `StoneWallSouth`, `StoneWallYardEast`) are replaced by modular low-poly UK hawthorn hedgerow and dry-stone wall segments imported from `.glb` environment kit assets into a Godot `MeshLibrary` and arranged with `GridMap` (`collision_layer = 16`, `collision_mask = 0`). Tactical gameplay behaviour matches or sharpens Phase 04: deliberate flanking gaps remain walkable on the re-baked `NavigationRegion3D` mesh, stationary soldiers snap to adjacent wall and hedgerow segments for `CoverGrade.Partial` (`[COV]`), `Standing` (`1.5m`) soldiers fire over low stone walls and hedge tops, and `Kneeling` (`C`, `0.85m`) soldiers break enemy line of sight behind them.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Environment/`, when inspected by automated tests, then valid binary glTF 2.0 (`.glb`) modular UK hedgerow and dry-stone wall kit assets (with CC0 attribution/provenance notes if sourced externally or Godot `GltfDocument` generation metadata) and a `MeshLibrary` resource exist with non-empty mesh surfaces, collider shapes, and `StandardMaterial3D` foliage/stone overrides.
- **AC-2** — Given `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`, when inspected by automated tests, then all six greybox `BoxMesh` sub-resources (`Mesh_hedgerow_n`, `Mesh_hedgerow_e`, `Mesh_hedgerow_w`, `Mesh_wall_w`, `Mesh_wall_s`, `Mesh_wall_yard_e`) are removed, `GridMap` cover placement under `NavigationRegion3D` sets `collision_layer = 16` (`Cover`) and `collision_mask = 0` with `bake_navigation = false`, and `src/StayBehind.Core/` remains untouched.
- **AC-3** — Given `FarmsteadSlice1` running in Godot, when a living soldier halts within `AdjacentCoverRadius` of a `GridMap` hedgerow or dry-stone wall segment, then `SpatialSensorService` reports `CoverGrade.Partial`, `Standing` (`1.5m`) sightlines pass over the `Cover` (`layer 16`) collider while `SampleTargetCover` (`0.7m`) applies directional partial cover, and toggling `Kneeling` (`C`, `0.85m`) occludes line of sight (`HasLineOfSight = false`) through the wall or hedgerow.
- **AC-4** — Given the re-baked `NavigationMesh_farmstead` around the `GridMap` hedgerows and dry-stone walls, when soldiers or patrol members navigate across the field and farmyard, then paths route cleanly through the hedgerow and wall flanking gaps without snagging or climbing onto top surfaces of `GridMap` cells.

## Tests

- `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` — verifies `.glb` binary validity, `MeshLibrary` mesh/shape/`StandardMaterial3D` definitions, removal of `Mesh_hedgerow_*` and `Mesh_wall_*` greybox `BoxMesh` sub-resources, `GridMap` `collision_layer = 16` / `collision_mask = 0` / `bake_navigation = false` settings, and untouched `StayBehind.Core` (`AC-1`, `AC-2`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies low-poly UK hedgerow/dry-stone wall rendering, adjacent `[COV]` snapping, `Standing` fire vs `Kneeling` (`C`) sightline occlusion, and `NavigationRegion3D` routing through gaps (`AC-3`, `AC-4`).

## Files

- `src/StayBehind/Assets/Environment/` (hedgerow and dry-stone wall `.glb` kit files, `StandardMaterial3D` `.tres` overrides, and `RuralCoverMeshLibrary.tres`)
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`

## Out of scope

Terrain height sculpting (`Epic 01`), replacing `FarmShed` or `BarnOutbuilding` (`Epic 03`), farmyard prop dressing (`Epic 04`), and Blender authoring.

## Notes

- Depends on `Epic 01`; independent of `Epic 03` (can be built before or after `Epic 03`).
- **Cover collider height alignment:** Ensure `MeshLibrary` collision shapes on dry-stone wall items are `~1.15m–1.25m` tall and hawthorn hedgerow items are `~1.55m–1.65m` tall on `collision_layer = 16`. In `SpatialSensorService.cs`, `Standing` (`1.5m`) omits `CoverLayer` (`16`) from `losMask` while `SampleTargetCover` (`0.7m`), `TrySampleActorCover` (`0.6m`), and `Kneeling` (`0.85m`) include `CoverLayer` (`16`), so these heights preserve exact Phase 04 cover and stance mechanics.
- **Layout fidelity:** Align `GridMap` cell coordinates to the Phase 04 hedgerow and wall runs (`HedgerowNorth` around `Z = -2`, `HedgerowEast` around `X = 7`, `HedgerowWest` around `X = -15`, `StoneWallWest` around `(-9, 2)`, `StoneWallSouth` around `(4, -7)`, `StoneWallYardEast` around `(14.5, -11.5)`) so all tactical sightline lanes and flanking gaps stay intact, then re-bake `NavigationMesh_farmstead`.

## Build note — 2026-11-13

- **Tasks done:**
  - **Slice A (Cover `.glb` kit, `StandardMaterial3D` overrides, and `MeshLibrary`):**
    - Generated modular low-poly UK hawthorn hedgerow (`uk_hedgerow_segment.glb`, 1m modular run with `0.35m` downward plinth skirt and `1.60m` crown) and dry-stone wall (`uk_stone_wall_segment.glb`, 1m modular run with `0.35m` downward plinth skirt and `1.20m` coping stones) via Godot headless `GLTFDocument`, plus CC0 provenance documentation (`PROVENANCE.md`).
    - Created procedural `NoiseTexture2D` `StandardMaterial3D` `.tres` assets (`mat_uk_hawthorn_hedge.tres`, `mat_uk_dry_stone.tres`), remapped embedded glTF materials via `.glb.import` `_subresources` and `godot --headless --import`, and assembled `src/StayBehind/Assets/Environment/RuralCoverMeshLibrary.tres` (`item 0`: `"uk_hedgerow_segment"` with tapered `ConvexPolygonShape3D` `Y in [-0.35, 1.60]`; `item 1`: `"uk_stone_wall_segment"` with `BoxShape3D` `Vector3(1, 1.55, 0.8)` spanning `Y in [-0.35, 1.20]`).
  - **Slice B (`FarmsteadSlice1.tscn`, `SpatialSensorService.cs`, and re-baked `NavigationMesh_farmstead`):**
    - Removed the six greybox `StaticBody3D` + `BoxMesh` hedgerow/wall nodes (`HedgerowNorth`, `HedgerowEast`, `HedgerowWest`, `StoneWallWest`, `StoneWallSouth`, `StoneWallYardEast`) and their 14 `Mat_*` / `Mesh_*` / `Shape_*` sub-resources from `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`.
    - Added `CoverGridMap` (`GridMap`) under `NavigationRegion3D` (`cell_size = Vector3(1, 0.1, 1)`, `cell_center_y = false`, `collision_layer = 16`, `collision_mask = 0`, `bake_navigation = false`) with 61 terrain-Y-snapped cells across all six runs.
    - Updated `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` (`TryGetCollisionLayer`) so both `CollisionObject3D` and `GridMap` raycast colliders report `collision_layer` (`16`) to `SampleTargetCover` and `TrySampleActorCover`.
    - Re-baked `NavigationMesh_farmstead` (`147` vertices, `175` polygons), carving clean flanking gaps without walkable polygons on top of `CoverGridMap` cells.
  - **Slice C (Tests & repeatable headless Godot verification):**
    - Added `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` in `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs` (verified Red before scene/asset work, Green after).
    - Verified runtime Godot behaviour via `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic02_cover.gd` and ran `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic01_terrain.gd` as an Epic 01 non-regression check.
- **Files created & modified:**
  - Created: `src/StayBehind/Assets/Environment/PROVENANCE.md`, `src/StayBehind/Assets/Environment/RuralCoverMeshLibrary.tres`, `src/StayBehind/Assets/Environment/mat_uk_dry_stone.tres`, `src/StayBehind/Assets/Environment/mat_uk_hawthorn_hedge.tres`, `src/StayBehind/Assets/Environment/uk_hedgerow_segment.glb`, `src/StayBehind/Assets/Environment/uk_hedgerow_segment.glb.import`, `src/StayBehind/Assets/Environment/uk_stone_wall_segment.glb`, `src/StayBehind/Assets/Environment/uk_stone_wall_segment.glb.import`.
  - Modified: `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`, `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`, `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`, `docs/sdlc/phase-05-uk-rural-environment/epic-02-gridmap-hedgerows-walls.md`, `docs/sdlc/state.md`.
  - `git diff -- src/StayBehind.Core/`: empty (`StayBehind.Core` and `Interop.fs` remain byte-identical to Phase 04).
- **Verification results:**
  - `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln`: `Build succeeded. 0 Warning(s), 0 Error(s)`.
  - `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests`: `Passed! - Failed: 0, Passed: 59, Skipped: 0, Total: 59, Duration: 51 ms`.
  - Epic 02 headless Godot check (`verify_epic02_cover.gd`, exit code `0`): `PASS [AC-1+AC-2/MeshLibrary]` (`61` cells, `mat_uk_hawthorn_hedge.tres` / `mat_uk_dry_stone.tres`), `PASS [AC-2/TerrainFlush]` (`61/61` flush), `PASS [AC-4/NavPath/*]` (`GapNorthEast`, `GapNorthWest`, `GapYardEast`, `LaneToGap` all clear with `max_y <= 0.857`), `PASS [AC-4/MoveThroughGap]` (`soldier-4` reached `Hold`), `PASS [AC-3/StoneWall]` & `PASS [AC-3/Hedgerow]` (`[COV]` active, `Standing` LOS open, `Kneeling` `0.85m` occluded by `CoverGridMap`), `VERIFY_EPIC02_OK`.
  - Epic 01 non-regression Godot check (`verify_epic01_terrain.gd`, exit code `0`): `VERIFY_OK`.
- **Deviations from plan:**
  - In Godot 4.7.2 Jolt physics, raycasts hitting a `GridMap` return `collider` of type `GridMap` rather than `CollisionObject3D`, so `SpatialSensorService.cs` gained `TryGetCollisionLayer` to inspect `GridMap.CollisionLayer` cleanly (keeping `StayBehind.Core` untouched).
  - `CoverGridMap` uses `cell_size = Vector3(1, 0.1, 1)` (`cell_center_y = false`) rather than `0.25m` vertical steps for tighter terrain-Y snapping, and `StoneWallSouth` abuts `HedgerowEast` cleanly without overlapping a grid cell.
- **Follow-ups:**
  - Optional desktop visual inspection of hedgerow/stone-wall silhouettes, normal maps, and seams in the Godot editor or live slice playtest.

---

## Review — 2026-11-13

**Verdict:** fail

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` + `verify_epic02_cover.gd` (`[AC-1+AC-2/MeshLibrary]`, `PROVENANCE.md`) |
| AC-2 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` + `StayBehind_Core_and_Interop_remain_unmodified_from_Phase_04_baseline` + `verify_epic02_cover.gd` |
| AC-3 | no | `verify_epic02_cover.gd` proves `Standing` vs `Kneeling` (`C`) sightline occlusion through `CoverGridMap` and `[COV]` / `CoverIndicator` activation, but does **not** assert `CoverGrade.Partial` (`1`) specifically (vs `High`) or exercise `SampleTargetCover` (`0.7m` waist-height directional cover returning `CoverGrade.Partial` on `SightlineEntryDto.TargetCover`). |
| AC-4 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` + `verify_epic02_cover.gd` (`[AC-4/NavPath/*]`, `[AC-4/MoveThroughGap]`) |

### Suite result

- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed! - Failed: 0, Passed: 59, Skipped: 0, Total: 59, Duration: 52 ms`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --log-file /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/godot_verify_epic02_review.log --script /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic02_cover.gd` -> exit code `0`, `0` errors/warnings, `VERIFY_EPIC02_OK`

### Drift check

- `clean`: `.glb.import` external `StandardMaterial3D` bindings, `RuralCoverMeshLibrary.tres`, `PROVENANCE.md`, `SpatialSensorService.TryGetCollisionLayer`, and untouched `src/StayBehind.Core/` / `Interop.fs` all align with `concept.md` and `architecture.md`.

### Findings

1. **Test gap on `AC-3` (`verify_epic02_cover.gd`):** `AC-3` explicitly requires proving `SpatialSensorService` reports `CoverGrade.Partial` (`AdjacentCoverEntryDto.Grade == CoverGrade.Partial`) and `SampleTargetCover` (`0.7m`) applies directional partial cover (`SightlineEntryDto.TargetCover == CoverGrade.Partial`). Runtime verification checks `CoverIndicator.visible` / `[COV]` (which cannot distinguish `Partial` from `High`) and omits `SampleTargetCover` (`0.7m`) checks.

### Follow-ups

- Expose Variant-readable cover/target-cover inspection or add a deterministic probe in `verify_epic02_cover.gd` asserting `CoverGrade.Partial` for both adjacent cover and `SampleTargetCover` (`0.7m`) across `StoneWallSouth` and `HedgerowNorth`.

---

## Build note (repair) — 2026-11-13

- **Changes made:**
  - `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`:
    - Cached the last `SensorSnapshotDto` returned by `Sample(...)` in `_lastSampledSnapshot` and added Variant-readable read-only inspection helpers `GetLastAdjacentCoverGrade(string actorId)` and `GetLastSightlineTargetCover(string observerId, string targetId)` returning `(int)CoverGrade` (`0 = None`, `1 = Partial`, `2 = High`).
    - Set `coverQuery.HitFromInside = true` in `SampleTargetCover` (`WaistHeight = 0.7f`, `CoverCheckRadius = 1.6f`) after repair verification revealed that for the wider `1.22m`-thick `HedgerowNorth` `ConvexPolygonShape3D` (`Z` half-extent `~0.61m` at `0.7m` height), a soldier standing beside the hedge at `Z = -1.2` puts `waistProbe` (`Z = -2.8`) inside the hedgerow collider, causing Jolt's default `HitFromInside = false` raycast to miss `CoverLayer` (`16`) directional cover.
  - `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`:
    - Added `public int GetSoldierCoverGrade(string actorId)` returning `(int)soldier.CoverGrade` from `CurrentSnapshot` (matching `GetSoldierOrderKind` / `GetSoldierStance`).
  - `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic02_cover.gd`:
    - Updated `AC-3` runtime checks to assert `SpatialSensorService.GetLastAdjacentCoverGrade` == `1` (`CoverGrade.Partial`), `SimulationHost.GetSoldierCoverGrade` == `1`, directional `SpatialSensorService.GetLastSightlineTargetCover` == `1` across both `StoneWallSouth` (`patrol-1 -> soldier-4`) and `HedgerowNorth` (`patrol-3 -> soldier-3`), reverse directional open-field `TargetCover` == `0` (`soldier-4 -> patrol-1`, `soldier-3 -> patrol-3`), open-field `soldier-2` `AdjacentCover` / `CoverGrade` == `0`, and open-field `soldier-4` at `(4.8, -4.5)` returning `AdjacentCover` == `0` and `TargetCover(patrol-1 -> soldier-4)` == `0` under active `Clear` sightline.
- **Complete touched / created file list (repair + epic):**
  - Created (prior build): `src/StayBehind/Assets/Environment/PROVENANCE.md`, `src/StayBehind/Assets/Environment/RuralCoverMeshLibrary.tres`, `src/StayBehind/Assets/Environment/mat_uk_dry_stone.tres`, `src/StayBehind/Assets/Environment/mat_uk_hawthorn_hedge.tres`, `src/StayBehind/Assets/Environment/uk_hedgerow_segment.glb`, `src/StayBehind/Assets/Environment/uk_hedgerow_segment.glb.import`, `src/StayBehind/Assets/Environment/uk_stone_wall_segment.glb`, `src/StayBehind/Assets/Environment/uk_stone_wall_segment.glb.import`.
  - Modified (prior build + repair): `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`, `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`, `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`, `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`, `docs/sdlc/phase-05-uk-rural-environment/epic-02-gridmap-hedgerows-walls.md`, `docs/sdlc/state.md`.
  - Scratch verification script updated: `/Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic02_cover.gd`.
  - `git diff -- src/StayBehind.Core/`: empty (`StayBehind.Core` and `Interop.fs` remain unmodified).
- **Verification commands & outputs (after final edit):**
  - `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln`:
    - `Build succeeded. 0 Warning(s), 0 Error(s)` (exit code `0`).
  - `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests`:
    - `Passed! - Failed: 0, Passed: 59, Skipped: 0, Total: 59, Duration: 52 ms - StayBehind.Core.Tests.dll (net10.0)` (exit code `0`).
  - `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --log-file /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/godot_verify_epic02_repair.log --script /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic02_cover.gd`:
    - Exit code `0`, `0` warnings/errors in log, key output:
      - `PASS [AC-1+AC-2/MeshLibrary]: cells=61 hedge_mat=res://Assets/Environment/mat_uk_hawthorn_hedge.tres wall_mat=res://Assets/Environment/mat_uk_dry_stone.tres`
      - `PASS [AC-2/TerrainFlush]: all 61 cells flush on sculpted terrain`
      - `PASS [AC-4/NavPath/GapNorthEast]`, `GapNorthWest`, `GapYardEast`, `LaneToGap` (`max_y <= 0.857`)
      - `PASS [AC-4/MoveThroughGap]: soldier-4 navigated through gap from (4.791691, 0.429131, 4.98754) to (4.799999, 0.259317, -4.5)`
      - `PASS [AC-3/StoneWall]: AdjacentCover=Partial(1), TargetCover(patrol-1->soldier-4)=Partial(1), TargetCover(soldier-4->patrol-1)=None(0), Standing LOS open, Kneeling (0.85m) occluded by CoverGridMap`
      - `PASS [AC-3/Hedgerow]: AdjacentCover=Partial(1), TargetCover(patrol-3->soldier-3)=Partial(1), TargetCover(soldier-3->patrol-3)=None(0), Standing LOS open, Kneeling (0.85m) occluded by CoverGridMap`
      - `PASS [AC-3/OpenFieldNegative]: AdjacentCover=None(0), TargetCover(patrol-1->soldier-4)=None(0) at (4.8, -4.5)`
      - `VERIFY_EPIC02_OK: MeshLibrary/materials, GridMap CoverLayer=16, Standing/Kneeling LOS, and NavigationRegion3D gap routing verified`

---

## Review (re-review) — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` + `verify_epic02_cover.gd` (`[AC-1+AC-2/MeshLibrary]`, `PROVENANCE.md`) |
| AC-2 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` + `StayBehind_Core_and_Interop_remain_unmodified_from_Phase_04_baseline` + `verify_epic02_cover.gd` (`[AC-2/TerrainFlush]`) |
| AC-3 | yes | `verify_epic02_cover.gd` (`[AC-3/StoneWall]`, `[AC-3/Hedgerow]`, `[AC-3/OpenFieldNegative]`) asserting `CoverGrade.Partial` (`1`) via `SpatialSensorService.GetLastAdjacentCoverGrade`, `SimulationHost.GetSoldierCoverGrade`, directional `SpatialSensorService.GetLastSightlineTargetCover` (`0.7m`), `Standing` (`1.5m`) open sightlines, and `Kneeling` (`0.85m`) occlusion by `CoverGridMap` |
| AC-4 | yes | `RuralEnvironmentTests.FarmsteadSlice1_replaces_greybox_hedgerows_and_walls_with_glb_backed_Cover_GridMap` + `verify_epic02_cover.gd` (`[AC-4/NavPath/*]`, `[AC-4/MoveThroughGap]`) |

### Suite result

- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed! - Failed: 0, Passed: 59, Skipped: 0, Total: 59, Duration: 62 ms`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --log-file /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/godot_verify_epic02_rereview.log --script /Users/will/.gemini/antigravity/brain/684bba30-e488-4459-bc56-f2dcfc19af42/scratch/verify_epic02_cover.gd` -> exit code `0`, `0` errors/warnings, `VERIFY_EPIC02_OK`

### Drift check

- `clean` — `.glb.import` external `StandardMaterial3D` bindings, `RuralCoverMeshLibrary.tres`, `PROVENANCE.md`, C# shell diffs (`SpatialSensorService.cs`, `SimulationHost.cs`), untouched `src/StayBehind.Core/` / `Interop.fs`, and repository file inventory all align 1:1 with `architecture.md` and `Build note (repair) — 2026-11-13`.

### Correctness & security

- `TryGetCollisionLayer` cleanly unifies `CollisionObject3D` and `GridMap` physics layer lookups across `SampleTargetCover` and `TrySampleActorCover` without duplication. `HitFromInside = true` fixes directional `Partial` cover on wide hedgerow colliders whose `waistProbe` originates inside the collision hull. Variant-facing cover getters check for null snapshots and empty IDs. Zero defects or security issues found.

### Follow-ups

- None (optional live desktop window visual check tracked under Phase 05 `ISS-1` / Epic 04).
