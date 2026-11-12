# Stay-Behind — Architecture Starting Document (Slice 1)

## 1. Architectural Pattern: Functional Core / Imperative Shell

- **Functional Core (`StayBehind.Core`, F#)**: Pure, deterministic tactical simulation with **zero dependency on `GodotSharp`**. Owns squad/enemy state, readiness buffs, cover hit resolution, HP-scaled movement speed, 0-HP downing and 25%-HP first-aid cap, physical bergen drop/pickup state, drone battery and hover-lock rules, EW link degradation, autonomous stationary cover/return-fire logic, and the >50% casualty patrol rout rule.
- **Imperative Shell (`StayBehind`, C# + Godot 4.7.2 .NET)**: Thin presentation and spatial-query host. Owns the `Node3D` scene tree, orthogonal isometric camera rig, spacebar pause toggle, input raycasting, `NavigationRegion3D` path queries, Jolt 3D line-of-sight/cover raycasts, `AnimationTree` blending, fog-of-war mask rendering, shaders, audio, and HUD.
- **Test Runner (`StayBehind.Core.Tests`, F#)**: Headless unit and state-transition tests running via `dotnet test` in milliseconds without starting Godot.

---

## 2. Toolchain Baseline

- **Engine**: Godot `4.7.2-stable` (.NET edition, macOS Arm64).
- **Physics**: Jolt Physics 3D (Godot 4.7 default).
- **Target Framework**: `net10.0` across all projects, pinned via `global.json` so CLI tooling does not drift onto newer STS SDKs.

---

## 3. Repository & Multi-Project Solution Layout

Godot requires `project.godot` and the host `.csproj` to sit in the same directory, and expects the `.sln` filename in `solution_directory` to match `dotnet/project/assembly_name`. Keep both named `StayBehind` so Godot never generates a duplicate `.sln`:

```text
stay-behind/
├── global.json
├── StayBehind.sln
├── .exploration/
│   └── stay-behind-uk.md
├── docs/
│   ├── concept.md
│   └── architecture.md
├── src/
│   ├── StayBehind.Core/                 # Pure F# simulation library (NO Godot refs)
│   │   ├── StayBehind.Core.fsproj
│   │   ├── Primitives.fs                # IDs, quantities, math helpers
│   │   ├── Domain.fs                    # Immutable records & discriminated unions
│   │   ├── Readiness.fs                 # Food/water/warmth/dryness -> stat modifiers
│   │   ├── EwAndWeather.fs              # Rain/fog/snow & EW noise -> LOS/drone limits
│   │   ├── Combat.fs                    # Cover modifiers, hit rolls, HP->speed, 25% revive
│   │   ├── Ai.fs                        # Idle auto-cover/return fire, patrol AI, >50% rout
│   │   ├── Simulation.fs                # Pure step function: State -> Input -> State * Events
│   │   └── Interop.fs                   # C#-facing blittable structs & static façade
│   └── StayBehind/                      # Godot 4.7.2 C# host project
│       ├── project.godot
│       ├── StayBehind.csproj
│       ├── Scenes/
│       │   ├── Maps/FarmsteadSlice1.tscn
│       │   ├── Actors/SoldierActor.tscn
│       │   ├── Actors/DroneActor.tscn
│       │   ├── Actors/BergenStashActor.tscn
│       │   └── Ui/TacticalHud.tscn
│       ├── Scripts/
│       │   ├── CoreBridge/SimulationHost.cs
│       │   ├── Camera/IsometricCameraRig.cs
│       │   ├── Input/CommandController.cs
│       │   ├── Sensors/SpatialSensorService.cs
│       │   ├── Presentation/ActorPresenter.cs
│       │   └── Presentation/FogOfWarRenderer.cs
│       ├── Shaders/
│       └── Assets/
└── tests/
    └── StayBehind.Core.Tests/
        ├── StayBehind.Core.Tests.fsproj
        └── SimulationTests.fs
```
