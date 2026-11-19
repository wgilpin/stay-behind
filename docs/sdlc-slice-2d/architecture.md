# Architecture — Stay-Behind UK (Slice 2D: Seeded Persistent Parish & Garrison Attrition)

## Goals

- Extend the pure-F# `OperationState` → `SimulationState` core ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)) and unified runtime navigation host ([ADR 0003](file:///Users/will/projects/stay-behind/docs/adr/0003-multi-chunk-navigation-stitching.md)) with a deterministic, seed-generated `180m × 240m` persistent parish map (`WoodlandBase`,country roads, BUA closed house shells, placed POIs, and an opposite-side `RussianGarrison`).
- Support multi-week (`14`-day) parish persistence in pure F#—pre-war town geography visible in dimmed fog on Day 1 with Russian occupation/loot props hidden until first LOS, persistent cut breaches/wrecked fixtures/looted containers/forward `FieldStashes`, and a shared `28`-troop `GarrisonReserve` dispatching `8`-man armoured QRF waves until sabotage and attrition reduce total enemy strength to `0` (or `100%` OB compromise destroys the bunker).
- Keep all parish generation, non-overlap geometry math, occupation discovery, stash persistence, garrison attrition, and OB destruction deterministic and testable in milliseconds via `dotnet test` while preserving 100% of Slice 1–2C test suites via an opt-in `Parish: ParishSectorState option` seam.

## Constraints

- Solo developer on macOS Arm64; keep `net10.0` (SDK `10.0.404` in `global.json`), `/usr/local/share/dotnet/dotnet`, Godot `4.7.2-stable` .NET, Jolt Physics 3D, zero `GodotSharp` in `StayBehind.Core`, and zero new NuGet packages.
- Enforce the `400`-line soft / `600`-line hard file cap (`AGENTS.md`): keep new parish modules under `400` lines and split touched over-cap files (`FogOfWarRenderer.cs` `703L`, `OperationSession.cs` `711L`, `SimulationHost.cs` `658L`, `QrfWave.fs` `590L`, `OperationRaidFold.fs` `491L`) on first touch after checking `tests/StayBehind.Core.Tests/` and `.tscn` bindings for hardcoded paths or source-text scans.
- Preserve existing test invariants: `PlayerCommandKind = 16` cases unchanged, zero `BoxMesh` anywhere in scenes or procedural builders (use `ArrayMesh`, `PrismMesh`, `QuadMesh`, `CylinderMesh`, or `.glb` for road strips, BUA house shells, garden walls, and Garrison structures), exact partial-file counts on `AmbienceAndUiAudioPresenter*.cs` (`3`) and `ThreatAudioPresenter*.cs` (`2`), trailing constructor overloads on `[<Struct>]` snapshot DTOs, non-button HUD controls at `mouse_filter = 2`, and dedicated epics separating `.tscn` scene authoring from F#/C# core logic.

## Approaches considered

1. **Continuous `180m × 240m` Parish Canvas + Placed POI Sub-Scenes + Procedural Road/BUA Ribbon Stamper:**
   Pure F# `ParishGenerator.fs` rolls a frozen `ParishBlueprint` from the sector seed (`WoodlandBase` on one fringe, `RussianGarrisonChunk` opposite `>= 150m` away, `1–2` country road polylines, a BUA polygon, non-overlapping AABB placements of `FarmsteadPoiChunk`, `RoadsideRelayPoiChunk`, and `2–3` compact enterable `ScavengeCottageChunk`s beside roads, plus closed UK house shells and garden hedges stamped along remaining BUA road frontages). At raid boot, `ParishSceneAssembler` lays one `180m × 240m` flat ground collider under `RaidHost/NavigationRegion3D`, instances road meshes, BUA shells, and POI chunks, pre-fills `FogOfWarRenderer._exploredGrid = 1.0f`, hides undiscovered occupation props, applies persistent open breaches/wreckage, and calls `NavigationRegion3D.BakeNavigationMesh(false)`.
   - *Trade-off:* Adds `ParishSceneAssembler` alongside [RaidSceneAssembler.cs](file:///Users/will/projects/stay-behind/src/StayBehind/Scripts/World/RaidSceneAssembler.cs) and suppresses embedded chunk base ground quads where needed, *but* avoids authoring combinatoric `60m` road/BUA `.tscn` tiles in Godot, eliminates checkerboard streets, reuses playtested `Farmstead` and `RoadsideRelay` chunks directly, and keeps 100% of layout/collision/persistence math in fast pure-F# unit tests.
2. **`3 × 4` Grid Mosaic of `60m × 60m` Chunks (`MapRecipe` Generator):**
   Generate a runtime `MapRecipe` snapping every road, BUA street, and POI onto a rigid `3 × 4` checkerboard of `60m` socketed chunks assembled by `RaidSceneAssembler`.
   - *Trade-off:* Reuses `RaidSceneAssembler` socket validation unchanged, *but* forces `60m`-spaced checkerboard roads and requires hand-building straight, corner, T-junction, and crossroads BUA `.tscn` chunks in the Godot editor.
3. **100% Procedural Geometry (POIs and interiors built in C# code):**
   Construct every building, compound wall, doorway, and interior procedurally from F# room boxes in C#, dropping `.tscn` POI chunks altogether.
   - *Trade-off:* Zero Godot `.tscn` work even for the Russian Garrison and scavenge cottages, *but* discards existing `Farmstead` and `RoadsideRelay` cutaway buildings/breach doors and re-introduces procedural doorway/camera bugs.

## Recommended approach

**Approach 1 — Continuous `180m × 240m` Parish Canvas + Placed POI Sub-Scenes + Procedural Road/BUA Ribbon Stamper, backed by `Parish: ParishSectorState option` on `OperationState`.** The deciding factor is keeping layout generation, non-overlap invariants, and 14-day garrison/stash persistence 100% in pure testable F# without wrestling with Godot's editor to build combinatoric road tiles, while reusing existing POI chunks and preserving every legacy Slice 1–2C test.

- **Keep:** `OperationSession` autoload and `SensorSnapshot` push boundary ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)), legacy `SiteManifest` + `RaidSceneAssembler` ([ADR 0002](file:///Users/will/projects/stay-behind/docs/adr/0002-config-driven-chunk-assembly.md)) for existing `Operation.createNew()` tests, unified runtime `NavigationRegion3D.BakeNavigationMesh(false)` ([ADR 0003](file:///Users/will/projects/stay-behind/docs/adr/0003-multi-chunk-navigation-stitching.md)), and all Slice 2A–2C readiness, loadout, acoustics, breach, PE8/thermite sabotage, smoke, and Claymore mechanics.
- **Add:**
  - *Pure F# (`StayBehind.Core`):* `ParishTypes.fs`, `ParishGenerator.fs` (seeded roads, BUA polygon, non-overlapping POI + BUA shell placement, daily patrol route rolling), `ParishGarrison.fs` (`28`-troop `GarrisonReserve`, `8`-man armoured QRF waves, relay/fuel/HQ sabotage modifiers, `0`-troop sector victory), and `ParishFold.fs` (multi-POI container/fixture/breach persistence, discovered occupation IDs, Fighting-Order `BergenCache` → persistent `FieldStash` conversion, and overnight vs. hot-extraction `100%` OB destruction).
  - *Godot C# & Chunks (`StayBehind`):* `ParishSceneAssembler.cs` + `ParishGeometryBuilder.cs` (`ArrayMesh`/`PrismMesh` roads, closed BUA house shells, garden hedges), `OccupationVisibilityController.cs` (hides `occupation_only` props/crates/fixtures until live LOS or `DiscoveredOccupationIds` membership), plus `RussianGarrisonPoiChunk.tscn` and `ScavengeCottageChunk.tscn`.
- **Change / Split (`< 400`–`600` lines):**
  - Split `FogOfWarRenderer.cs` (`703L`), `OperationSession.cs` (`711L`), and `SimulationHost.cs` (`658L`) into cohesive partials before wiring parish pre-explored fog (`_exploredGrid = 1.0f`), parish raid boot, pre-opened persistent breaches, and live occupation-discovery events.
  - Update `HideoutScreenController` when `IsParishOperation = true` to replace the legacy `Farmstead`/`RoadsideRelay` target cycler with parish sector status (Day `N/14`, discovered targets/intel summary, `GarrisonReserve` estimate, and overnight `100%` OB-compromise lethal warning).

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState`, `ParishSectorState`, and `SimulationState`)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Shape of the system

```text
stay-behind/
├── src/
│   ├── StayBehind.Core/                 # Pure F# (zero GodotSharp refs, <400L new modules)
│   │   ├── Primitives.fs, Loadout.fs, Domain.fs, ParishTypes.fs
│   │   ├── ParishGenerator.fs           # Seeded 180m×240m roads, BUA, POI & shell layout
│   │   ├── ParishGarrison.fs            # 28-troop reserve, 8-man QRF, sabotage modifiers
│   │   ├── QrfWave.fs, Simulation*.fs   # Localised POI alert + Garrison-gate QRF dispatch
│   │   ├── ParishFold.fs, Operation*.fs # Persistent breaches/fixtures/stashes & OB blow-up
│   │   └── Interop*.fs                  # ParishBlueprintDto + trailing snapshot overloads
│   └── StayBehind/                      # Godot 4.7.2 C# host
│       ├── Scenes/Chunks/               # WoodlandBase, Farmstead, RoadsideRelay,
│       │                                # RussianGarrisonPoiChunk, ScavengeCottageChunk
│       └── Scripts/
│           ├── World/                   # ParishSceneAssembler, ParishGeometryBuilder, RaidSceneAssembler
│           ├── CoreBridge/              # OperationSession (+ .Parish.cs), SimulationHost (+ .Parish.cs)
│           └── Presentation/            # FogOfWarRenderer (+ .Parish.cs), OccupationVisibilityController,
│                                        # LootInteractablePresenter, HideoutScreenController
└── tests/
    └── StayBehind.Core.Tests/           # Pure F# generator/garrison/fold tests + C# reflection tests
```

- **Sector creation → raid assembly seam (`ParishGenerator.fs` → `ParishBlueprintDto` → `ParishSceneAssembler.cs`):** `Operation.createNewParishWithSeed` rolls one `ParishBlueprint` (`180m × 240m`, `[-90..90] × [-120..120]`) and stores it in `OperationState.Parish`. Every sortie in that sector passes the identical `ParishBlueprintDto` + persistent `OpenBreachIds` / `DestroyedFixtureIds` to `ParishSceneAssembler`, which builds the continuous ground plane, road ribbons, closed BUA shells, and placed POI sub-scenes (disabling duplicate chunk base ground meshes, pre-opening previously breached doors/wire, and baking one unified `NavigationRegion3D` mesh in `~70 ms`).
- **Pre-war fog vs. hidden occupation seam (`FogOfWarRenderer` + `OccupationVisibilityController` → `SensorSnapshot`):** On parish boot, `FogOfWarRenderer` initializes `_exploredGrid` to `1.0f` so pre-war roads, hedges, houses, farms, and the relay mast render immediately in `explored_darkness` (`0.44`). Nodes tagged `metadata/occupation_id` (Russian garrison barriers/tents/trucks, razor wire, generators, and dynamic `LootInteractablePresenter` crates/fixtures) stay `Visible = false` until their world `(X, Z)` enters live squad/drone visibility (`GetVisibilityAt > 0.5f`), emitting `DiscoveredOccupationIds` into `SimulationState` and persisting across days in `ParishSectorState` so spotted fixed installations remain visible in dimmed fog thereafter.
- **Garrison attrition, localised alert & field-stash seam (`ParishGarrison.fs`, `ParishFold.fs`):** Contact at one POI alerts sentries within local earshot/sector radius rather than snapping sentries `200m` away off their posts, while QRF marches physically from the `RussianGarrison` gate (`MaxLivingActiveEnemies = 20`, `8`-man armoured waves while Fuel/Vehicles are intact and `GarrisonReserve` permits). Sabotaging the Comms Relay adds `+35s` QRF call-in delay; sabotaging Fuel/Vehicles halves max QRF wave size (`8 → 4`) and slows march speed; sabotaging the Garrison HQ/Dump subtracts `10` from `GarrisonReserve`. On raid fold, dead enemies stay permanently deducted, unkilled sentries return to `GarrisonReserve`, unrecovered `CachedAt` bergen drops convert into persistent `FieldStash` containers at their world coordinates, total remaining enemies `= 0` triggers `OperationVictory`, and `HideoutCompromise >= 100` blows the OB (all KIA if triggered overnight inside; stockpile wiped + sector forfeited with surviving squadmates preserved if triggered on hot extraction).

## Data

- **`ParishBlueprint` (immutable per sector):** `{ Bounds: MapBounds; Roads: RoadPolyline list; BuaPolygon: Vec3 list; WoodlandOb: PlacedPoiSpec; RussianGarrison: PlacedPoiSpec; Pois: PlacedPoiSpec list; RoadsideShells: RoadsideShellSpec list }`, where every `PlacedPoiSpec` (`InstanceId`, `ChunkId`, `Origin`, `RotationDegrees`, `FootprintAabb`) is guaranteed pairwise non-overlapping and road-accessible, with `||WoodlandOb.Origin - RussianGarrison.Origin||_XZ >= 150m`.
- **`ParishSectorState` (on `OperationState.Parish: ParishSectorState option`):**
  - `Blueprint: ParishBlueprint`
  - `GarrisonReserve: int` (starts at `28`, `>= 0`)
  - `IsRelaySabotaged: bool`, `IsFuelSabotaged: bool`, `IsGarrisonHqSabotaged: bool`
  - `PersistentContainers: Map<NodeId, LootNode>` (keyed globally by `<instanceId>:<localNodeId>` so multi-POI IDs never collide)
  - `FieldStashes: Map<NodeId, LootNode>` (created from unrecovered `CachedAt` bergen drops on Fighting-Order extraction)
  - `FixtureStates: Map<NodeId, TacticalFixtureState>` (persists `Open` breaches and `DestroyedSilent` / `DestroyedBlast` wreckage across days; off-map `DelayArmed` PE8 resolves to `DestroyedBlast` on extraction fold)
  - `DiscoveredOccupationIds: Set<string>` (spotted fixed Russian props/fixtures/containers remembered across days)
  - `IsObDestroyed: bool` (`true` when `HideoutCompromise >= 100` blows the bunker).

## Key decisions

- **Continuous `180m × 240m` parish canvas with placed POI chunks + procedural BUA shells over `60m` tile mosaics or a Godot `EditorPlugin` ([ADR 0004](file:///Users/will/projects/stay-behind/docs/adr/0004-seeded-continuous-parish-canvas.md)):** Gives organic UK village streets and 100% pure-F# generator tests while reusing `FarmsteadPoiChunk` and `RoadsideRelayPoiChunk` and avoiding manual Godot tile authoring.
- **Opt-in `Parish: ParishSectorState option` on `OperationState` (`MaxDays = 14`):** Leaves `Operation.createNew()` (`Parish = None`, `MaxDays = 7`) 100% backwards-compatible with all 60+ Slice 1–2C xUnit and reflection test suites while making Parish mode the live campaign default.
- **Pre-fill `_exploredGrid = 1.0f` + `DiscoveredOccupationIds` prop gating instead of rewriting `fog_of_war.gdshader`:** Reuses the existing two-channel (`live_visible`, `explored`) shader verbatim so pre-war geography is visible on Day 1 while Russian occupation remains hidden until scouted.
- **Namespace multi-POI node IDs (`<instanceId>:<nodeId>`) and convert Fighting-Order `CachedAt` packs into `FieldStashes`:** Prevents `loot-1` / `breach-door-1` collisions when multiple cottages/POIs coexist on one map and lets players stage forward supply dumps without losing future sortie pack capacity.
- **Scale & failure handling:** Designed for 1 local player, `180m × 240m` (`360 × 480 = 172,800` fog cells `< 1 MB`; `~70 ms` unified navmesh bake), 4 squadmates, `<= 20` simultaneously active enemies (`<= 28` total garrison pool), and `< 30` placed POIs/shells. If a random seed fails road/POI non-overlap placement on the first roll, `ParishGenerator` deterministically retries `seed + attempt` (with a guaranteed fallback template) so sector generation never throws or overlaps.

## Risks and spikes

- **No blocking pre-phase spike required:** [ADR 0003](file:///Users/will/projects/stay-behind/docs/adr/0003-multi-chunk-navigation-stitching.md) already validated runtime `NavigationRegion3D.BakeNavigationMesh(false)` across multiple instanced chunks (`~12 ms` per `60m × 120m` → `~70 ms` for `180m × 240m`), and `FogOfWarRenderer` already supports dynamic `MapBounds`.
- **Embedded POI ground-plane overlap on the continuous canvas:** Existing POI chunks carry their own `60m × 60m` `GroundBody` at `Y = 0.0m`. `ParishSceneAssembler` must either disable child chunk `GroundBody` meshes/colliders in favour of the unified `180m × 240m` parish ground (or offset road ribbons `+0.02m` above `Y = 0.0m`) to prevent Z-fighting and double static-collider baking; verified headlessly in the scene-assembly phase.
- **Over-cap host files (`OperationSession.cs` `711L`, `FogOfWarRenderer.cs` `703L`, `SimulationHost.cs` `658L`):** Mitigated by splitting those three C# classes into `partial` files (checking exact-path reflection tests first) before adding parish wiring.

## Open questions

None.

## Exposure

Local only — no network or auth surface.
