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
