# Architecture — Stay-Behind UK (Slice 1)

## Goals

- Prove the Slice 1 isometric real-time-with-pause firefight loop (readiness buffs, bergen caching, hover-lock drone, weather, cover/flanking combat, >50% patrol rout, and extraction) on one hand-authored rural UK map.
- Keep all tactical and survival rules deterministic and testable headlessly in milliseconds via `dotnet test` without launching Godot.
- Keep the scenario entry boundary clean so future hideout and regional insurgency layers can seed missions without refactoring combat code.

## Constraints

- Solo developer on macOS Arm64; avoid custom map generators, multi-storey interior cutaways, or dual geometry pipelines in Slice 1.
- Godot `4.7.2-stable` (.NET edition) requires `project.godot` and the host `.csproj` in the same folder (`src/StayBehind/`) and `StayBehind.sln` matching `assembly_name = "StayBehind"`.
- All projects target `net10.0` pinned via `global.json`.
- Local only — single-player desktop application with no network or auth surface.

## Approaches considered

1. **F# Functional Core + C# Godot Shell with pre-sampled `SensorSnapshot`:** Pure F# simulation library (`StayBehind.Core`) owns all domain state and rules with zero dependency on `GodotSharp`. Each unpaused physics tick, C# (`SpatialSensorService.cs`) samples Jolt 3D raycasts and `NavigationServer3D` steering vectors into a value-type `SensorSnapshot` and passes `(dt, playerCommands, sensorSnapshot)` into `Simulation.step`. Trade-off: requires a thin C#/F# interop façade (`Interop.fs`), but keeps 3D authoring in Godot and makes every rule unit-testable in pure F#.
2. **F# Functional Core with `ISpatialQueries` callback interface:** F# pulls raycasts and nav queries on demand through a C# interface passed into `Simulation.step`. Trade-off: avoids pre-sampling unused sightlines on huge maps, but mixes imperative Godot calls into pure F# functions and complicates test setup.
3. **Baked 2.5D tactical grid inside F# Core:** Export the Godot map into a custom tile/cover file loaded by `StayBehind.Core` so F# computes its own A* pathfinding and LOS. Trade-off: runs full spatial battles headlessly, but forces building a map-baking tool upfront and risks visual/logical drift between 3D hedgerows and the grid.

## Recommended approach

**Approach 1 — F# Functional Core + C# Godot Shell with pre-sampled `SensorSnapshot`.** Slice 1 has ~10 active actors total (4 squad, 1 drone, 6–8 patrol), which is under 100 Jolt raycasts per tick (<0.1 ms). Pre-sampling a `SensorSnapshot` once per tick keeps `Simulation.step` 100% pure, eliminates duplicate map data, and lets `StayBehind.Core.Tests` verify every combat, readiness, drone, and extraction rule with plain F# record literals.

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# state seeded from scenario config)
- Tests: xUnit via .NET CLI, run with `dotnet test tests/StayBehind.Core.Tests`
- Deploy: Local macOS Arm64 desktop run (`godot --path src/StayBehind`)

## Shape of the system

```text
stay-behind/
├── global.json
├── StayBehind.sln
├── src/
│   ├── StayBehind.Core/                 # Pure F# simulation (zero GodotSharp refs)
│   │   ├── Primitives.fs                # IDs, Vec3, quantities, deterministic RNG
│   │   ├── Domain.fs                    # Immutable state records, orders, events
│   │   ├── Readiness.fs                 # Food+water -> decaying stamina; warmth+dryness -> accuracy
│   │   ├── Weather.fs                   # Clear/rain/fog/snow -> sightline & drone limits
│   │   ├── Combat.fs                    # Cover modifiers, hit rolls, HP->speed, 25% first-aid cap
│   │   ├── Ai.fs                        # Stationary auto-cover/return fire, patrol AI, >50% rout
│   │   ├── Simulation.fs                # Pure step: State -> StepInput -> State * SimEvent list
│   │   └── Interop.fs                   # C#-friendly façade and blittable DTOs
│   └── StayBehind/                      # Godot 4.7.2 C# host project
│       ├── project.godot
│       ├── StayBehind.csproj
│       ├── Scenes/                      # FarmsteadSlice1.tscn, Soldier/Drone/Bergen actors, TacticalHud
│       └── Scripts/
│           ├── CoreBridge/SimulationHost.cs
│           ├── Camera/IsometricCameraRig.cs
│           ├── Input/CommandController.cs
│           ├── Sensors/SpatialSensorService.cs
│           └── Presentation/            # ActorPresenter.cs, FogOfWarRenderer.cs
└── tests/
    └── StayBehind.Core.Tests/           # Headless F# unit & state-transition tests
```

- **Tick seam (`SimulationHost.cs` → `Interop.fs`):** Spacebar toggles pause in `SimulationHost.cs`. When unpaused, `_PhysicsProcess` gathers queued `PlayerCommand` items from `CommandController.cs`, calls `SpatialSensorService.Sample(state)` to build `SensorSnapshot`, invokes `Simulation.step(state, stepInput)`, and dispatches the new `SimulationState` and `SimEvent` list to `ActorPresenter.cs`, `FogOfWarRenderer.cs`, and `TacticalHud`.

## Data

- **`SimulationState`:** Holds `ElapsedSeconds`, `Weather` (`Clear | Rain | Fog | Snow`), `Soldiers` (`Map<ActorId, SoldierState>`), `Patrol` (`Map<ActorId, PatrolMemberState>`), `Drone` (`DroneState option`), `BergenCache` (`Uncached | CachedAt of Vec3`), and `Outcome` (`InProgress | Victory of extracted: ActorId list * lost: ActorId list | Defeat`).
- **`SoldierState`:**
  - `Hp` (`0..100`) and `RevivedCap` (`100` initially; set to `25` once revived from `0` HP with a first-aid kit). Movement speed scales linearly with `Hp / 100.0`; `0` HP is downed and immobile.
  - `Readiness`: `Food` and `Hydration` (`0.0..1.0`) decay over time and sum to set `MaxStamina`, which governs sprint duration; `Warmth` and `Dryness` (`0.0..1.0`) combine into a weapon accuracy multiplier only.
  - `CarryingBergen` (`bool`): applies movement speed and stealth detection penalties until dropped at the squad cache.
  - `ActiveOrder`: `Hold | MoveTo of Vec3 | AttackTarget of ActorId | ReviveAlly of ActorId | CacheBergens | PilotDrone of Vec3 | Extract`.
- **`DroneState`:** `OperatorId`, `Position`, `Battery` (`0.0..1.0`), `FlightMode` (`Piloted | HoverLocked | Grounded`). If the operator receives any movement order while `Piloted`, `FlightMode` transitions to `HoverLocked` in place (continuing battery drain as a fixed aerial camera) until piloted again or battery hits `0`.
- **`PatrolState` & Rout Rule:** Tracks initial patrol count vs downed/dead count. Once casualties exceed 50% of initial strength, all surviving patrol members transition to `Routing` (fleeing toward map exit) and the extraction objective unlocks at `CachedAt`.
- **`SensorSnapshot`:**
  - `Sightlines`: pairwise `(ObserverId, TargetId) -> { HasLineOfSight: bool; TargetCover: CoverGrade; Distance: float32 }`.
  - `AdjacentCover`: `ActorId -> CoverSlot option` (nearest low/high cover normal within snap radius for stationary soldiers).
  - `NavSteer`: `ActorId -> Vec3` (normalized next-waypoint direction from `NavigationServer3D`).

## Key decisions

- **Pure F# Core + C# Godot Shell over all-C# MonoBehaviours:** Keeps combat, readiness, drone, and AI state transitions 100% deterministic and testable via `dotnet test` in milliseconds without starting Godot ([ADR 0001](../adr/0001-fsharp-core-sensor-snapshot.md)).
- **Pre-sampled `SensorSnapshot` over callbacks or baked grids:** Keeps 3D level authoring inside Godot (`NavigationRegion3D` + Jolt colliders) while keeping `Simulation.step` a pure function ([ADR 0001](../adr/0001-fsharp-core-sensor-snapshot.md)).
- **Deferred Electronic Warfare out of Slice 1:** Per approved `concept.md`, Slice 1 uses `Weather.fs` (rain/fog/snow sightline and drone limits) and omits EW noise/jammers.
- **Unrevived 0-HP casualties lost on extraction:** Surviving squadmates can complete extraction at the cached bergens once the patrol routs; any `0` HP teammate left behind is recorded as lost in `Victory(extracted, lost)`.

## Risks and spikes

- **Cover-raycast classification in Jolt 3D:** Distinguishing full sightline blockage (walls, terrain) from directional partial cover (hedgerows, stone walls) depends on clean physics layer conventions in `SpatialSensorService.cs`. Keep Slice 1 geometry to exterior terrain, hedgerows, walls, and single-storey sheds.
- **No pre-phase spikes required:** The F# / C# `.sln` build and `SensorSnapshot` seam will be proved in Phase 1 Epic 1.

## Open questions

None.
