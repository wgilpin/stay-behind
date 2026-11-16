# Epic 01 — RaidMapDefinition Contracts & Declarative MapRecipe Planner

**Phase:** 01 Navigation Stitching Spike & Chunk Tracer
**Goal:** Add `BaseEntranceZone` + `RaidMapDefinition` in `StayBehind.Core`, `Interop.CreateScenarioFromMapDefinition`, and pure C# `MapRecipeLoader` + `RaidLayoutPlanner` socket/anchor transform math.
**Done criteria covered:** DC-1, DC-2, DC-7

## Behaviour

After this epic, `StayBehind.Core` can initialize a playable `SimulationState` from a generic `RaidMapDefinition` DTO (carrying `SiteId`, `MapBounds`, woodland `BaseEntranceZone`, spawns, patrol tiers, `QrfEntryAnchors`, `RetreatExits`, `LootAnchors`, and `CommsRelayAnchor`) with zero dependency on hardcoded `Farmstead` or `RoadsideRelay` coordinates. In `StayBehind`, `MapRecipeLoader` and `RaidLayoutPlanner` parse JSON `MapRecipe` files, validate chunk socket compatibility and mandatory woodland `BaseEntranceZone` presence, compute merged world `MapBounds`, and transform chunk-local anchors (across translations and `0°/90°/180°/270°` Y rotations) into a ready-to-boot `RaidMapDefinitionDto`—all testable in milliseconds without launching Godot.

## Acceptance criteria

- **AC-1** — Given a `RaidMapDefinitionDto` with custom `SiteId`, `Bounds` (`[-30..30] × [-90..30]`), `BaseEntranceZone` (`IsWoodland = true`), 4 `SquadSpawns`, patrol spawns/waypoints, and `RetreatExits`, when `Interop.CreateScenarioFromMapDefinition` creates a `SimulationState`, then soldier positions, patrol positions/waypoints, `PatrolRetreatExit`, and `SimulationSnapshotDto.MapBounds` match the supplied definition without using `SimulationPresets` coordinates.
- **AC-2** — Given a JSON `MapRecipe` placing a `60m × 60m` `woodland_base` chunk at `(0, 0, 0)` connected via its `North` socket to a `60m × 60m` `rural_approach` chunk rotated `90°` or `180°` at `(0, 0, -60)`, when `MapRecipeLoader` and `RaidLayoutPlanner` resolve the layout against chunk descriptor metadata, then the resulting `RaidMapDefinitionDto` reports merged `Bounds` (`MinX = -30, MaxX = 30, MinZ = -90, MaxZ = 30`) and accurately rotated/translated world-space spawn, patrol, and `BaseEntranceZone` coordinates.
- **AC-3** — Given a `MapRecipe` referencing an unknown `ChunkId`, connecting incompatible/unaligned sockets, omitting a `BaseEntranceZone` anchor, or marking `BaseEntranceZone.IsWoodland = false`, when `RaidLayoutPlanner` validates the recipe, then it fails fast with a descriptive validation error instead of producing a broken `RaidMapDefinitionDto`.
- **AC-4** — Given all `src/StayBehind.Core/*.fs` source files and compiled `StayBehind.Core.dll`, when `StayBehind.Core.Tests` runs, then zero `.fs` files contain `"Godot"` (case-insensitive, including comments), `PlayerCommandKind` has exactly `14` cases, and all existing Slice 1/2A scenarios continue to pass unchanged.

## Tests

- `RaidMapContractsTests.CreateScenarioFromMapDefinition_seeds_spawns_waypoints_retreat_exit_and_bounds_without_hardcoded_presets` — proves `AC-1`.
- `RaidMapContractsTests.MapRecipeLoader_and_RaidLayoutPlanner_compose_stitched_bounds_and_rotated_world_anchors` — proves `AC-2`.
- `RaidMapContractsTests.RaidLayoutPlanner_rejects_unknown_chunks_socket_mismatches_and_missing_or_non_woodland_base_entrance` — proves `AC-3`.
- `RaidMapContractsTests.Core_remains_engine_free_and_PlayerCommandKind_stays_at_14_cases` — proves `AC-4`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSimulationSnapshotDto.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind.Core/InteropSimulationConfigs.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/World/ChunkMetadata.cs`
- `src/StayBehind/Scripts/World/MapRecipeLoader.cs`
- `src/StayBehind/Scripts/World/RaidLayoutPlanner.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/RaidMapContractsTests.fs`

## Out of scope

Godot `.tscn` chunk prefabs and navmesh baking (`Epic 03`), `SpatialSensorService` / `FogOfWarRenderer` splits (`Epic 02`), woodland `BaseEntranceZone` extraction gameplay and exposure compromise (`Phase 02`), and `SiteManifest` hideout integration (`Phase 02`).

## Notes

- **Never write the word `"Godot"` anywhere in `src/StayBehind.Core/*.fs` (even in comments):** `ShadersAtmosphereTests` asserts `Assert.DoesNotContain("Godot", src, StringComparison.OrdinalIgnoreCase)` across every `.fs` file in `StayBehind.Core`.
- Keep all existing `SimulationSnapshotDto` constructors intact (chaining to the newest constructor or exposing `MapBounds` defaulting to `MapBounds.create -30.0f 30.0f -30.0f 30.0f`) so zero existing test files break on signature changes.
- Keep `MapRecipeLoader` (`System.Text.Json`) and `RaidLayoutPlanner` pure C# types free of live `Godot.Node` instantiation so `RaidMapContractsTests` can invoke them directly via `StayBehindAssemblyContext` reflection in milliseconds.

---

## Build note — 2026-11-16

**Result:** green

### Tasks done

- Added `BaseEntranceZone`, `RaidMapDefinition`, and dynamic map fields (`SiteId`, `MapBounds`, `BaseEntrance`, `QrfEntryAnchors`, `RetreatExits`) on `SimulationState` in `src/StayBehind.Core/Domain.fs`.
- Implemented `SimulationPresets.createFromMapDefinition` / `Simulation.createFromMapDefinition`, `LootAnchorDto`, `RaidMapDefinitionDto`, `SimulationSnapshotDto.MapBounds` (preserving all existing constructors defaulting to `[-30..30] × [-30..30]`), `InteropSnapshotMapping.ToSnapshot` mapping, and `Interop.CreateScenarioFromMapDefinition`.
- Implemented pure C# `ChunkMetadata` (`ChunkDescriptor`, `ChunkSocketDescriptor`, `ChunkBaseEntranceDescriptor`, spawn/loot descriptors), `MapRecipeLoader` (`System.Text.Json`), and `RaidLayoutPlanner` (right-handed Y-up `0°/90°/180°/270°` socket/anchor transforms, merged `MapBounds`, socket alignment/normal/profile validation, and mandatory woodland `BaseEntranceZone` validation).
- Added `tests/StayBehind.Core.Tests/RaidMapContractsTests.fs` covering AC-1 through AC-4 and registered it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

### Tests added

- `tests/StayBehind.Core.Tests/RaidMapContractsTests.fs`: `CreateScenarioFromMapDefinition_seeds_spawns_waypoints_retreat_exit_and_bounds_without_hardcoded_presets`
- `tests/StayBehind.Core.Tests/RaidMapContractsTests.fs`: `MapRecipeLoader_and_RaidLayoutPlanner_compose_stitched_bounds_and_rotated_world_anchors`
- `tests/StayBehind.Core.Tests/RaidMapContractsTests.fs`: `RaidLayoutPlanner_rejects_unknown_chunks_socket_mismatches_and_missing_or_non_woodland_base_entrance`
- `tests/StayBehind.Core.Tests/RaidMapContractsTests.fs`: `Core_remains_engine_free_and_PlayerCommandKind_stays_at_14_cases`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   204, Skipped:     0, Total:   204, Duration: 199 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- `SimulationPresets.fs` was also modified alongside `Simulation.fs` to keep scenario construction helpers co-located with `SimulationPresets.createScenario` and re-exported through `Simulation.createFromMapDefinition`.

### Follow-ups

- Wire `Operation.beginRaid` and `RaidSceneAssembler` to consume `RaidMapDefinitionDto` and `ChunkDescriptor` in Epic 03 / Phase 02.

### Tooling / Invariant candidates

- In F# `StayBehind.Core`, types sharing a name with a companion module (`Vec3`, `MapBounds`) expose their F# module in C# as `<Name>Module` (`Vec3Module`, `MapBoundsModule`); C# code can construct them directly via `new Vec3(...)` and `new MapBounds(...)`.

---

## Review — 2026-11-16

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `RaidMapContractsTests.CreateScenarioFromMapDefinition_seeds_spawns_waypoints_retreat_exit_and_bounds_without_hardcoded_presets` |
| AC-2 | yes | `RaidMapContractsTests.MapRecipeLoader_and_RaidLayoutPlanner_compose_stitched_bounds_and_rotated_world_anchors` |
| AC-3 | yes | `RaidMapContractsTests.RaidLayoutPlanner_rejects_unknown_chunks_socket_mismatches_and_missing_or_non_woodland_base_entrance` |
| AC-4 | yes | `RaidMapContractsTests.Core_remains_engine_free_and_PlayerCommandKind_stays_at_14_cases` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
