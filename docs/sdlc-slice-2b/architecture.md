# Architecture — Stay-Behind UK (Slice 2B)

## Goals

- Extend Slice 2A's pure F# `OperationState` → `SimulationState` architecture ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)) with a physical woodland base entrance, config-driven stitched POI chunks ([ADR 0002](file:///Users/will/projects/stay-behind/docs/adr/0002-config-driven-chunk-assembly.md)), hideout exposure on extraction, spawned QRF combat waves, suppression, and grenades.
- Eliminate monolithic demo bottlenecks by separating static `SiteManifest` metadata + runtime `RaidMapDefinition` geometry from `StayBehind.Core` coordinate tables, and splitting >750-line F#/C# files in the first phase that touches each file.
- Keep all campaign, exposure, suppression, grenade, and QRF wave logic deterministic and testable in milliseconds via `dotnet test` without launching Godot, while preserving existing Slice 1/2A standalone and reflection test contracts.

## Constraints

- Solo developer on macOS Arm64; keep `net10.0` (SDK `10.0.404`), Godot `4.7.2-stable` .NET, Jolt Physics 3D, zero `GodotSharp` in `StayBehind.Core`, and zero `BoxMesh` rules intact.
- Preserve primary `.cs` script paths bound in `.tscn` scenes (using `partial` classes and collaborator types when splitting >750-line files), keep `RaidSiteKind` convenience shims for existing tests, and keep `PlayerCommandKind` at `14` cases until Phase 05 explicitly widens it (`14 → 15` for `ThrowGrenade`).
- Author stitched chunk sockets with flat `Y = 0.0m` seam collars (no perimeter berms across open sockets) and doorway clearances `>= 2.35m` high × `>= 1.4m` wide (`agent_height = 2.0`). Local only, zero new NuGet packages.

## Approaches considered

1. **Two-Tier `SiteManifest` + Scene-First Config-Driven Chunk Assembly (`MapRecipe` → `RaidMapDefinition`):** Lightweight `SiteManifest` definitions give `Operation.fs` and `HideoutScreen` pre-raid intel (patrol/QRF curves and persistent `LootNodeKind.Container` seeds) with no 3D scene loaded. At raid boot, `RaidSceneAssembler` reads a JSON/Resource `MapRecipe`, stitches flat-collared `.tscn` chunks inside `RaidHost.tscn`, bridges navigation seams, applies dynamic `MapBounds` to camera/fog/sensors, and extracts world-space anchors into `RaidMapDefinition` for `Operation.beginRaid`.
   - *Trade-off:* Keeps Godot as single source of truth for 3D geometry while preserving pure-F# hideout operation on 2D screens and scaling to config-composed built-up towns; requires a Phase 01 spike to settle `NavigationLink3D` vs. runtime `NavigationRegion3D.BakeNavigationMesh`.
2. **F#-Driven Grid Blueprint → Godot Tile Instancing:** `StayBehind.Core` holds a fixed-footprint (`40m × 40m`) chunk template registry with local-space coordinates and computes layouts purely in F#.
   - *Trade-off:* Zero-Godot layout generation, *but* duplicates building doorways, rooms, and loot coordinates outside `.tscn` files and locks towns to rigid square tiles.
3. **Pre-Stitched Composite `.tscn` Maps per Route:** Hand-assemble `WoodlandToFarmstead.tscn` and `WoodlandToRelay.tscn` in the editor with pre-baked navmeshes.
   - *Trade-off:* Zero runtime navmesh risk, *but* causes N×M monolithic route scene bloat and blocks config-driven large maps.

## Recommended approach

**Approach 1 — Two-Tier `SiteManifest` + Config-Driven Chunk Assembly (`MapRecipe` → `RaidMapDefinition`), paired with QRF Timer = Wave Arrival ETA.** The deciding factor is keeping ADR 0001's pure-F# campaign/tactical boundary intact—so `HideoutScreen` runs with zero 3D scene loaded while stitched 3D chunks own all world coordinates—without breaking existing reflection tests.

- **Keep:** `Primitives.fs`, `Readiness.fs`, `Weather.fs`, `OperationSession` autoload contract, `SensorSnapshot` push boundary, `WeatherAtmosphereController` camera-XZ particle tracking (`ISS-31`), `BuildingOcclusionController` (`ISS-26`/`ISS-32`), and Slice 1/2A survival/calibre/healing rules.
- **Refactor (Split-on-First-Touch, <=750 lines/file):**
  - *Phase 01:* Split `SpatialSensorService.cs` (1,225 lines) and `FogOfWarRenderer.cs` (990 lines); replace fixed `[-30, 30]` / `120×120` fog arrays and `IsometricCameraRig` `[-28, 28]` clamps with dynamic `MapBounds` (`~0.5m/cell` `(CellsX, CellsZ)` fog texture + `map_min`/`map_size` shader uniforms) and `MaxSightRange` sensor distance culling.
  - *Phase 02:* Split `Operation.fs` (837 lines) into `OperationTypes.fs`, `OperationHideout.fs`, and `OperationRaidFold.fs` behind the `Operation` façade; key `OperationState.Sites` by `SiteId` (`string`) while keeping `RaidSiteKind` (`Farmstead`, `RoadsideRelay`) `Interop` shims.
  - *Phase 03:* Split `ActorPresenter.cs` (1,646 lines), `CommandController.cs` (1,208 lines), `TacticalHud.cs` (904 lines), and `HideoutScreenController.cs` (764 lines) via `partial` classes and collaborator helpers while converting `Farmstead` and `RoadsideRelay` to stitched POI chunks.
  - *Phase 04–05:* Split `ThreatAudioPresenter.cs` (803 lines) and `AmbienceAndUiAudioPresenter.cs` (1,440 lines) when wiring QRF wave, suppression, and grenade audio/UI cues.
- **Add:** `SiteManifest.fs`, `Suppression.fs`, `Grenades.fs`, `QrfWave.fs` in `StayBehind.Core`; `MapRecipeLoader`, `RaidSceneAssembler`, `ChunkDescriptor`, `RaidHost.tscn`, and flat-collared `.tscn` chunks (`WoodlandBaseChunk`, connectors, POI chunks) in `StayBehind`.
- **Replace:** Campaign raids replace instant `BergenCache` / `RetreatMapEdge` extraction and `QRF = 0:00` teleport-scatter with physical extraction at the woodland `BaseEntranceZone` plus spawned QRF combat waves at `0:00` (standalone direct launches of `FarmsteadSlice1.tscn` / `RoadsideRelay.tscn` retain legacy fallback behaviour).

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState` and `SimulationState`; static JSON/Resource `MapRecipe` files)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Shape of the system

```text
stay-behind/
├── src/
│   ├── StayBehind.Core/                 # Pure F# (zero GodotSharp refs)
│   │   ├── Primitives.fs, Domain.fs, SiteManifest.fs, Readiness.fs, Weather.fs, Logistics.fs
│   │   ├── Combat.fs, Suppression.fs, Grenades.fs, Ai.fs, QrfWave.fs
│   │   ├── SimulationCommands.fs, SimulationSoldiers.fs, SimulationPatrol.fs, Simulation.fs
│   │   ├── OperationTypes.fs, OperationHideout.fs, OperationRaidFold.fs, Operation.fs
│   │   └── Interop*.fs                  # Blittable DTOs, SiteId + RaidSiteKind shims
│   └── StayBehind/                      # Godot 4.7.2 C# host
│       ├── Data/MapRecipes/*.json       # Config-driven chunk layouts & socket placements
│       ├── Scenes/Chunks/*.tscn         # Flat-collared WoodlandBase, connector, & POI chunks
│       ├── Scenes/Maps/                 # RaidHost.tscn + standalone FarmsteadSlice1/RoadsideRelay
│       └── Scripts/
│           ├── World/                   # MapRecipeLoader, RaidSceneAssembler, ChunkAnchors
│           ├── CoreBridge/              # OperationSession, SimulationHost
│           ├── Camera/                  # IsometricCameraRig (bound to RaidMapDefinition.Bounds)
│           ├── Sensors/                 # SpatialSensorService (partial splits + sight culling)
│           ├── Input/                   # CommandController (partial splits)
│           └── Presentation/            # Actor, FogOfWar (dynamic grid), HUD, Audio (<=750 lines)
└── tests/
    └── StayBehind.Core.Tests/           # Pure F# unit tests + StayBehindAssemblyContext reflection tests
```

- **Pre-raid vs. raid-boot seam (`SiteManifest` → `MapRecipe` → `RaidMapDefinition`):** `OperationState` initializes from `SiteManifest` entries so `HideoutScreen` displays patrol/QRF forecasts and persistent container counts without loading 3D scenes. Launching a raid loads `RaidHost.tscn`, where `RaidSceneAssembler` instantiates `MapRecipe` chunks, connects navigation, configures `IsometricCameraRig` and `FogOfWarRenderer` bounds, binds world-space `LootAnchor` transforms onto `SiteIntelState.Containers` by `NodeId`, and passes `RaidMapDefinition` to `Operation.beginRaid`.
- **Woodland extraction, casualties & exposure seam:** Extraction in campaign raids requires all *living mobile (`Hp > 0`)* squadmates to be inside `BaseEntranceZone` (`IsWoodland = true`). Unrevived `0`-HP squadmates left outside the zone do not block survivors from extracting—they become permanent KIA (`lost`), and any unrecovered `BergenCache` + `CachedBergenLoot` left in the field is forfeited when extracting in Fighting Order. On the extraction tick, `Simulation.step` evaluates `SensorSnapshot` enemy-to-soldier LOS flags and minimum living-enemy distance to `BaseEntranceZone.Center`, emitting `BaseExposureSummary` for `OperationRaidFold` to apply `HideoutCompromise` (triggering midnight bug-out at `100%`).
- **QRF wave, suppression & grenade seam:** `QrfRemainingSeconds = 0.0` transitions `QrfWaveState` to `WaveActive`, spawning rapid-reaction squads at `QrfEntryAnchors` (with escalating follow-up timers) that sweep last-known contact and the woodland withdrawal corridor. `Suppression` and `Grenades` resolve purely inside `Simulation.step` and emit `SimEvent` DTOs.

## Data

- **`SiteManifest` & `RaidMapDefinition`:**
  - `SiteManifest`: `{ SiteId: string; DisplayName: string; RecipePath: string; HasCommsRelay: bool; InitialContainers: SeededContainerSpec list; BaseQrfSeconds: float32 }`.
  - `RaidMapDefinition`: `{ SiteId: string; Bounds: MapBounds; BaseEntrance: BaseEntranceZone; SquadSpawns: SoldierSpawnConfig list; BivouacPatrolSpawns: PatrolSpawnConfig list; SweepPatrolSpawns: PatrolSpawnConfig list; ReinforcementSpawns: PatrolSpawnConfig list; CampfirePosition: Vec3 option; QrfEntryAnchors: Vec3 list; RetreatExits: Vec3 list; LootAnchors: Map<NodeId, Vec3>; CommsRelayAnchor: Vec3 option }`.
- **`BaseEntranceZone` & `BaseExposureSummary`:** `BaseEntranceZone = { Center: Vec3; Radius: float32; IsWoodland: bool }`; `BaseExposureSummary = { AnySquadmateInEnemyLos: bool; NearestEnemyDistance: float32; CompromiseDelta: int }`.
- **`QrfWaveState`:** `Dormant | Countdown of remainingSeconds: float32 | WaveActive of waveIndex: int * nextWaveSeconds: float32`, spawning `PatrolMemberState` units tagged as QRF pursuers from `QrfEntryAnchors`.
- **`Suppression` & `ActiveGrenade`:** `Suppression: float32` (`0.0..1.0`) on `SoldierState` and `PatrolMemberState` degrading aim/speed and pinning AI to cover; `ActiveGrenade = { Id: int; ThrowerId: ActorId; Origin: Vec3; Target: Vec3; RemainingSeconds: float32; TotalSeconds: float32 }` with finite grenade counts on `SoldierState` / `SupplyStock` and `PlayerCommand.ThrowGrenade(actorId, targetPos)` (`PlayerCommandKind` case `14`, total `15` cases in Phase 05).

## Key decisions

- **Split `SiteManifest` (2D hideout) from `RaidMapDefinition` (3D stitched scene):** Lets `HideoutScreen` and pure F# `Operation` tests run without instantiating Godot `.tscn` chunks while keeping all 3D coordinates inside Godot chunk prefabs.
- **Flat-collar chunk sockets (`Y = 0.0m`) + dynamic `MapBounds` across camera, non-square fog grid, and sight-culled sensors:** Prevents terrain berm collisions, `3:1` fog texel stretching, and `±28m` camera lockouts on multi-chunk routes.
- **Keep `RaidSiteKind` shims over string `SiteId`s and stage `PlayerCommandKind` (`14 → 15`) in Phase 05:** Avoids gratuitous breakage across 55 existing Slice 1/2A test suites.
- **Split >750-line files on first touch using `partial` classes / sub-modules:** Satisfies `AGENTS.md` incrementally without breaking `.tscn` primary script bindings.

## Risks and spikes

- **Phase 01 Spike — Multi-Chunk Navigation & Flat-Collar Seam Continuity:**
  - *Question:* Across two stitched flat-collar chunks (`Y = 0.0m` socket seam), does Godot 4.7 `NavigationServer3D` pathfind and raycast more reliably via per-chunk pre-baked `NavigationRegion3D`s bridged by `NavigationLink3D`, or via one runtime `NavigationRegion3D.BakeNavigationMesh()` pass in `RaidHost.tscn`?
  - *Decision impact:* Locks down the chunk navigation contract in Phase 01 before authoring `Farmstead` and `RoadsideRelay` POI chunks in Phase 03.
- **Cutaway & floor-split buildings inside instanced POI chunks:** Ensure `RoofCutawayController` and `BuildingOcclusionController` (`ISS-26`/`ISS-32`) discover tracked buildings across child chunk instances inside `RaidHost.tscn`, not just direct children of legacy map roots.

## Open questions

None.

## Exposure

Local only — no network or auth surface.
