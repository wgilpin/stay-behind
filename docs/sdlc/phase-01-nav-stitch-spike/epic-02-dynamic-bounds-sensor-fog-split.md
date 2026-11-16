# Epic 02 — Dynamic MapBounds & Sensor / Fog De-Monolithing

**Phase:** 01 Navigation Stitching Spike & Chunk Tracer
**Goal:** Split `SpatialSensorService.cs` and `FogOfWarRenderer.cs` (`< 750` lines), add sightline distance culling, and wire dynamic `MapBounds` across `IsometricCameraRig` and non-square `0.5m/cell` `FogOfWarRenderer` grids.
**Done criteria covered:** DC-3, DC-4, DC-7

## Behaviour

After this epic, `SpatialSensorService.cs` (`1,225` lines) and `FogOfWarRenderer.cs` (`990` lines) are decomposed into cohesive `< 750`-line `partial` files while keeping all existing `.tscn` script bindings and test contracts green. `SpatialSensorService` culls pairwise Jolt sightline raycasts beyond each observer's maximum effective detection envelope so multi-chunk maps stay fast without breaking `30m` bergen detection or airborne drone recon. `FogOfWarRenderer` replaces fixed `120 × 120` / `[-30..30]` buffers with `ConfigureMapBounds(MapBounds)` allocating non-square `(CellsX, CellsZ)` grids at `0.5m/cell` (`120 × 240` for `60m × 120m` routes) and pushing `map_min` / `map_size` uniforms to `FogMaterial`, while `IsometricCameraRig.ConfigureMapBounds` unlocks camera panning across arbitrary stitched `MapBounds`.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Scripts/Sensors/SpatialSensorService*.cs` and `src/StayBehind/Scripts/Presentation/FogOfWarRenderer*.cs`, when line counts and existing reflection/source-scan suites are checked, then every `.cs` file in both families is strictly `< 750` lines and all existing Slice 1/2A sensor and fog tests remain green.
- **AC-2** — Given `SpatialSensorService` sightline sampling with `EffectiveSightRange = 28.0f`, when horizontal XZ distance between two actors exceeds the observer's maximum detection envelope (e.g. `> 42.0m` for ground actors, while still sampling at `30.0m` for patrol-vs-bergen-carrier detection and up to `Drone.ReconRadius` for airborne drones), then `ShouldSampleSightlinePair` returns `false` and emits no Jolt `IntersectRay` call for that pair.
- **AC-3** — Given `FogOfWarRenderer` configured via `ConfigureMapBounds(new MapBounds(-30f, 30f, -90f, 30f))`, when grid dimensions and UV/world index helpers run, then `(CellsX, CellsZ)` resolves to `(120, 240)` (`0.5m × 0.5m` square cells, zero `3:1` rectangular stretching), `WorldToGridIndex` maps across `[-30..30] × [-90..30]`, and `FogMaterial` receives `map_min = (-30, -90)` and `map_size = (60, 120)`.
- **AC-4** — Given `IsometricCameraRig` configured via `ConfigureMapBounds(new MapBounds(-30f, 30f, -90f, 30f), edgeInsetMeters: 2.0f)`, when `GetMapBounds()` / `Interop.CameraMath.StepPan` steps northward (`Z < -28f`), then camera target positions pan cleanly down to `Z = -88.0f`, while an unconfigured `IsometricCameraRig` and `FogOfWarRenderer` preserve legacy `[-28..28]` camera bounds and `120 × 120` (`[-30..30]`) fog bounds.

## Tests

- `DynamicMapBoundsTests.SpatialSensorService_partial_files_stay_under_750_lines_and_cull_distant_sightlines_while_preserving_30m_bergen_and_drone_envelopes` — proves `AC-1` and `AC-2`.
- `DynamicMapBoundsTests.FogOfWarRenderer_partial_files_stay_under_750_lines_and_allocate_non_square_half_meter_grid_and_shader_bounds` — proves `AC-1` and `AC-3`.
- `DynamicMapBoundsTests.IsometricCameraRig_ConfigureMapBounds_expands_stitched_pan_clamps_and_preserves_legacy_defaults` — proves `AC-4`.

## Files

- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Cover.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs`
- `src/StayBehind/Scripts/Camera/IsometricCameraRig.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/DynamicMapBoundsTests.fs`

## Out of scope

Authoring `.tscn` chunk scenes, `RaidHost.tscn`, or `RaidSceneAssembler` (`Epic 03`), `MapRecipe` JSON parsing (`Epic 01`), and splitting unrelated C# presenters (`Phase 03`–`Phase 05`).

## Notes

- **Preserve exact tokens scanned by existing tests in primary `.cs` files (`AGENTS.md`):**
  - Keep in `SpatialSensorService.cs` itself: `MapGetClosestPointToSegment`, `ProjectToNavMesh`, `BergenDetectionRangeMultiplier`, `KneelingDetectionRangeMultiplier`, `patrolDetectionMultiplier`, `IsPatrolDetectingSoldier`, `patrol.Awareness`, `patrol.ShockRemainingSeconds`, `PatrolPostureKind.RunningOffMap`, `PatrolPostureKind.EscapedOffMap`, `PatrolPostureKind.FallingBack`, `OrderKind.Interact`, `InteractTargetId`, `patrol.HasMoveTarget`, `patrol.MoveTarget`, `SampleNearbyCover`, `NearbyCoverEntryDto`, `assignNonOverlappingNearbyCover`, `TryResolvePatrolNavTarget`, and `new SensorSnapshotDto(navEntries, sightlineEntries, coverEntries, nearbyCoverEntries)`. Extract the heavy helper implementations (`ComputeNearbyCover*`, `SampleAdjacentCover*`, `SampleSightlinesCore`, etc.) into `.Cover.cs` / `.Sightlines.cs` `partial` files so every file sits comfortably under `750` lines.
  - Keep in `FogOfWarRenderer.cs` itself: `public override void _Process(`, `public void Apply(`, `private void UpdateFogTexture(`, `ImageTexture`, `EffectiveSightRange`, `ReconRadius`, `DroneFlightMode.Grounded`, `PhysicsRayQueryParameters3D`, `TerrainLayer`, `ObstacleLayer`, `MaterialOverlay`, `SetShaderParameter`, `member.IsSpotted`, `SelectionBody/CollisionShape3D`, `GetVisibilityAt`, `GetExploredAt`, `HeightMapShape3D`, `EnsureStaticOcclusionBaked`, `HasGridLos(`, `GetSightlineEyeHeight`, `prev.Stance != s.Stance`, `ObserverMoveEpsilonSq`, `_coverMaxY`, `SoldierStance.Standing`. Extract collider/heightmap baking helpers (`CollectStaticCollidersRecursive`, `SampleHeightMapGrid`, mesh/box AABB rasterizers) into `FogOfWarRenderer.StaticBake.cs`.
  - Never introduce `"clear_inner_radius"` into `FogOfWarRenderer.cs` or `SpatialSensorService.cs` (`ShadersAtmosphereTests` asserts `DoesNotContain`).
- In `FogOfWarRenderer`, duplicate (`FogMaterial.Duplicate() as ShaderMaterial` or per-instance parameter application) or reset `map_min` / `map_size` cleanly so configuring stitched bounds on `RaidHost` never corrupts subsequent standalone `FarmsteadSlice1` / `RoadsideRelay` runs in the same process.

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Split `SpatialSensorService.cs` (`1,225` lines) into `SpatialSensorService.cs` (`657` lines), `SpatialSensorService.Cover.cs` (`397` lines), and `SpatialSensorService.Sightlines.cs` (`240` lines) while preserving every primary-file token required by existing source-scan tests.
- Added `ComputeGroundSightlineEnvelope`, `ComputePairSightlineEnvelope`, and `ShouldSampleSightlinePair` on `SpatialSensorService` and wired XZ distance culling before terrain snapping and `IntersectRay` calls in both ground soldier-patrol and airborne drone-patrol sightline loops.
- Split `FogOfWarRenderer.cs` (`990` lines) into `FogOfWarRenderer.cs` (`701` lines) and `FogOfWarRenderer.StaticBake.cs` (`514` lines), introducing the pure-C# `FogGridLayout` value type and `ConfigureMapBounds(MapBounds)` to allocate non-square `0.5m × 0.5m` cell grids (`(120, 240)` for `60m × 120m`), push `map_min` / `map_size` uniforms, and duplicate `FogMaterial` per instance (`EnsureFogMaterialInstance`) so stitched bounds never mutate shared `.tres` assets.
- Added `InsetMapBounds`, `ConfigureMapBounds(MapBounds, float edgeInsetMeters = 2.0f)`, and public `GetMapBounds()` on `IsometricCameraRig` (`275` lines) while preserving legacy `[-28..28]` camera clamps and `120 × 120` (`[-30..30]`) fog defaults when unconfigured.

### Tests added

- `tests/StayBehind.Core.Tests/DynamicMapBoundsTests.fs`:
  - `SpatialSensorService_partial_files_stay_under_750_lines_and_cull_distant_sightlines_while_preserving_30m_bergen_and_drone_envelopes`
  - `FogOfWarRenderer_partial_files_stay_under_750_lines_and_allocate_non_square_half_meter_grid_and_shader_bounds`
  - `IsometricCameraRig_ConfigureMapBounds_expands_stitched_pan_clamps_and_preserves_legacy_defaults`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
`/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   207, Skipped:     0, Total:   207, Duration: 230 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

None.

### Follow-ups

None (wiring `RaidSceneAssembler` to call `ConfigureMapBounds` on `FogOfWarRenderer` and `IsometricCameraRig` belongs to `epic-03-nav-stitch-spike-and-raidhost`).

### Tooling / Invariant candidates

- Reflection tests loading `StayBehind.dll` in `StayBehindAssemblyContext` (outside a Godot runtime) cannot instantiate `Godot.Node` subclasses directly because `GodotObject` constructors invoke native Godot bindings; keep grid/bounds math in pure C# value types or static helpers (e.g. `FogGridLayout`, `ComputeGridLayout`, `InsetMapBounds`) so `StayBehind.Core.Tests` can exercise them without launching Godot.
- Avoid overloading public methods on C# presenter/service classes tested via `Type.GetMethod(name, flags)` without parameter types, which would otherwise throw `AmbiguousMatchException`.

---

## Review — 2026-11-16

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `DynamicMapBoundsTests.SpatialSensorService_partial_files_stay_under_750_lines_and_cull_distant_sightlines_while_preserving_30m_bergen_and_drone_envelopes`, `DynamicMapBoundsTests.FogOfWarRenderer_partial_files_stay_under_750_lines_and_allocate_non_square_half_meter_grid_and_shader_bounds` |
| AC-2 | yes | `DynamicMapBoundsTests.SpatialSensorService_partial_files_stay_under_750_lines_and_cull_distant_sightlines_while_preserving_30m_bergen_and_drone_envelopes` |
| AC-3 | yes | `DynamicMapBoundsTests.FogOfWarRenderer_partial_files_stay_under_750_lines_and_allocate_non_square_half_meter_grid_and_shader_bounds` |
| AC-4 | yes | `DynamicMapBoundsTests.IsometricCameraRig_ConfigureMapBounds_expands_stitched_pan_clamps_and_preserves_legacy_defaults` |

### Drift

None.

### Findings

- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.StaticBake.cs:330` (Low): `CollectStaticCollidersRecursive` tracks only a single `heightMapNode`/`heightMapShape` across the `NavigationRegion3D` tree; if multiple stitched chunks use `HeightMapShape3D` instead of mesh colliders, only the last heightmap is sampled and extrapolated across the grid.

### Follow-ups

- Support sampling multiple `HeightMapShape3D` nodes (or mark per-chunk heightmap bounds in `terrainOverrideMask`) in `FogOfWarRenderer.StaticBake.cs` if any stitched chunk uses `HeightMapShape3D` terrain colliders.
