# Epic 03 — Multi-Chunk Navigation Spike & Stitched RaidHost Tracer

**Phase:** 01 Navigation Stitching Spike & Chunk Tracer
**Goal:** Author flat-collared `WoodlandBaseChunk.tscn` and `RuralApproachChunk.tscn`, run the Godot 4.7 navigation stitching spike (`ADR 0003`), and wire `RaidSceneAssembler` + `RaidHost.tscn` end-to-end.
**Done criteria covered:** DC-5, DC-6, DC-7

## Behaviour

After this epic, the navigation stitching spike is settled with empirical Godot 4.7 evidence and recorded in `docs/adr/0003-multi-chunk-navigation-stitching.md`. Two modular `60m × 60m` chunk scenes (`WoodlandBaseChunk.tscn` with woodland canopy/tree cover around a concealed `BaseEntranceZone`, and `RuralApproachChunk.tscn` with hedgerow/lane cover and patrol anchors) meet cleanly along a flat `Y = 0.0m` socket collar with zero perimeter berms and zero `BoxMesh` primitives. Booting `Scenes/Maps/RaidHost.tscn` reads `Data/MapRecipes/spike_woodland_approach.json`, instantiates and stitches both chunks via `RaidSceneAssembler`, configures `IsometricCameraRig`, `FogOfWarRenderer`, and `SpatialSensorService` across the `60m × 120m` bounds, boots `SimulationHost` from the extracted `RaidMapDefinitionDto`, and navigates squadmates smoothly across the `Z = -30.0m` chunk seam.

## Acceptance criteria

- **AC-1** — Given `Scenes/Chunks/WoodlandBaseChunk.tscn` and `Scenes/Chunks/RuralApproachChunk.tscn`, when inspected by automated geometry tests and headless Godot 4.7, then both chunks span `60m × 60m` with flat `Y = 0.0m` (`|Y| <= 0.05m`) socket seam collars along connected edges (no perimeter berms on open sockets), zero `BoxMesh` resources, woodland tree cover around `BaseEntranceZone` (`IsWoodland = true`), and `Marker3D` gameplay/socket anchors.
- **AC-2** — Given a headless Godot 4.7 spike test comparing (a) per-chunk pre-baked `NavigationRegion3D` meshes bridged by `NavigationLink3D` at chunk sockets vs. (b) a unified runtime `NavigationRegion3D.BakeNavigationMesh()` across stitched chunks in `RaidHost.tscn`, when `NavigationServer3D.MapGetPath` and `SpatialSensorService.ComputeNavSteer` query routes from `(0, 0, +18)` across `Z = -30.0` to `(0, 0, -72)`, then the winning approach produces continuous, non-zero XZ steering across the seam and is documented in `docs/adr/0003-multi-chunk-navigation-stitching.md` and implemented in `RaidSceneAssembler.cs`.
- **AC-3** — Given `Scenes/Maps/RaidHost.tscn` configured with `Data/MapRecipes/spike_woodland_approach.json`, when `RaidHost.tscn` enters the Godot `SceneTree`, then `RaidSceneAssembler` instantiates both chunks, applies `Bounds` (`[-30..30] × [-90..30]`) to `IsometricCameraRig` and `FogOfWarRenderer` (`120 × 240` texels), initializes `SimulationHost` via `Interop.CreateScenarioFromMapDefinition`, and stepping a `MoveSoldier` command moves a squadmate across `Z = -30.0m` into `RuralApproachChunk` (`Z < -35.0m`).
- **AC-4** — Given standalone `FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`, and `HideoutScreen.tscn`, when the full `StayBehind.Core.Tests` suite runs after adding `RaidHost.tscn` and `RaidSceneAssembler.cs`, then all existing Slice 1 and Slice 2A scene, reflection, audio, and UI tests remain green with zero `BoxMesh` regressions and every new `.cs` file `< 750` lines.

## Tests

- `NavStitchSpikeTests.WoodlandBase_and_RuralApproach_chunks_enforce_flat_seam_collars_woodland_concealment_zero_BoxMesh_and_ADR_0003_nav_contract` — proves `AC-1` and `AC-2`.
- `NavStitchSpikeTests.RaidHost_tscn_and_RaidSceneAssembler_boot_stitched_woodland_approach_recipe_and_step_across_seam` — proves `AC-3` (paired with a batched headless Godot 4.7 `--script` verification pass during build).
- `NavStitchSpikeTests.Standalone_FarmsteadSlice1_and_RoadsideRelay_preserve_legacy_boot_and_bounds` — proves `AC-4`.

## Files

- `docs/adr/0003-multi-chunk-navigation-stitching.md`
- `src/StayBehind/Data/MapRecipes/spike_woodland_approach.json`
- `src/StayBehind/Scenes/Chunks/WoodlandBaseChunk.tscn`
- `src/StayBehind/Scenes/Chunks/RuralApproachChunk.tscn`
- `src/StayBehind/Scenes/Maps/RaidHost.tscn`
- `src/StayBehind/Scripts/World/ChunkAnchorNode.cs`
- `src/StayBehind/Scripts/World/RaidSceneAssembler.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/NavStitchSpikeTests.fs`

## Out of scope

Changing `project.godot` `run/main_scene` or `OperationSession` campaign raid routing (`Phase 02`–`Phase 03`), physical `BaseEntranceZone` extraction and exposure compromise (`Phase 02`), and converting `Farmstead` / `RoadsideRelay` buildings into chunks (`Phase 03`).

## Notes

- **Zero `BoxMesh` rule (`CONTEXT.md`):** Never add `BoxMesh` to `WoodlandBaseChunk.tscn`, `RuralApproachChunk.tscn`, `RaidHost.tscn`, or any `.cs` script—use `.glb` meshes (flat-collared terrain/tree/hedgerow assets), `CylinderMesh`, `PrismMesh`, or `QuadMesh`.
- **Scene hierarchy & `mouse_filter` rules (`CONTEXT.md`):** Place non-geometry presenters (`CombatAudioPresenter`, `ThreatAudioPresenter`, `AmbienceAndUiAudioPresenter`, `WeatherAtmosphere`, `FogOfWarRenderer`, `BuildingOcclusionController`) under the `RaidHost` root **outside** `NavigationRegion3D`, and instance `TacticalHud.tscn` unmodified so `mouse_filter = 2` invariants hold automatically.
- **Headless Godot 4.7 verification (`CONTEXT.md`):** Batch both the `NavigationLink3D`-vs-`BakeNavigationMesh` spike comparison and the live `RaidHost.tscn` cross-seam movement assertion into a single explicitly-typed GDScript (`--headless --path src/StayBehind --script ...`) attached to `get_root()` (`await process_frame` / `physics_frame` for `NavigationServer3D` map sync), and write the empirical winner + trade-offs into `docs/adr/0003-multi-chunk-navigation-stitching.md` (do not edit accepted `ADR 0001` or `ADR 0002`).
