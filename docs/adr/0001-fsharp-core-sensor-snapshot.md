# 0001 — F# Functional Core with pre-sampled SensorSnapshot

**Status:** accepted
**Date:** 2026-11-12

## Context

Stay-Behind UK combines small-unit tactics (sightlines, directional cover, autonomous return fire, patrol rout rules, HP-scaled speed, 25% first-aid cap) with survival readiness and hover-locking drones inside a 3D isometric Godot 4.7.2 scene. Putting tactical rules directly inside C# `Node3D` scripts couples simulation logic to the Godot runtime, making headless automated testing slow and brittle. Conversely, baking a duplicate 2.5D grid into the simulation library requires maintaining a custom map-export pipeline and risks mismatch between 3D hedgerows/walls in Godot and the abstract grid.

## Decision

Split the solution into:

1. `StayBehind.Core` (F# 9 on `net10.0`, zero dependency on `GodotSharp`), owning all immutable simulation state and a pure step function `Simulation.step : SimulationState -> StepInput -> SimulationState * SimEvent list`.
2. `StayBehind` (C# 14 on Godot 4.7.2 .NET), owning the 3D scene tree, camera, input, rendering, and `SpatialSensorService.cs`.
3. A per-tick `SensorSnapshot` value pushed into `Simulation.step` each unpaused physics tick containing pre-sampled Jolt 3D pairwise sightline/cover checks, adjacent cover slots for stationary actors, and `NavigationServer3D` next-waypoint vectors.

## Consequences

- **Easy:** Every combat, readiness, drone, weather, and extraction rule runs deterministically in `StayBehind.Core.Tests` via `dotnet test` in milliseconds using plain F# record literals, without launching Godot.
- **Easy:** Map authoring stays entirely inside the Godot 3D editor (`NavigationRegion3D` + Jolt colliders) with no secondary grid export step, and future regional/hideout layers can drive or test missions through the same pure F# types.
- **Hard:** Requires a thin C#-friendly façade (`Interop.fs`) so C# scripts do not deal with raw F# discriminated unions or `FSharpList`, and pairwise sensor sampling scales as $O(N^2)$ raycasts per tick (well within budget for Slice 1's ~10 actors, ~50–100 rays/tick).

## Alternatives rejected

- **All-C# logic inside Godot `Node3D` scripts:** Rejected because unit testing combat, AI, and readiness state transitions would require spinning up the Godot runtime and scene tree.
- **`ISpatialQueries` callback interface passed into F#:** Rejected because imperative engine callbacks inside `Simulation.step` break referential transparency and make test fixtures verbose.
- **Baked 2.5D tactical grid inside `StayBehind.Core`:** Rejected for Slice 1 because building and debugging a custom geometry exporter delays playable firefights and duplicates Godot's Jolt Physics and `NavigationServer3D` data.
