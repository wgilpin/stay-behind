# Stay-Behind UK — Project Context

Quick reference for build/test commands, codebase invariants, and headless Godot rules. Read alongside `docs/sdlc/architecture.md` and `docs/adr/0001-fsharp-core-sensor-snapshot.md`.

---

## 1. Build & Test Commands

The solution targets `net10.0` (pinned to SDK `10.0.404` in `global.json`). Because `/opt/homebrew/bin/dotnet` only carries .NET 8, always invoke `/usr/local/share/dotnet/dotnet`.

- **Build entire solution** (`StayBehind.Core`, `StayBehind`, and `StayBehind.Core.Tests`; `TreatWarningsAsErrors` is enabled on F# projects):
  ```sh
  /usr/local/share/dotnet/dotnet build StayBehind.sln
  ```
- **Run full xUnit suite** (must run with `BypassSandbox: true` — vstest/testhost local sockets and home/workload lookups block inside the sandbox, and reflection tests load `src/StayBehind/.godot/mono/temp/bin/Debug/StayBehind.dll`):
  ```sh
  /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
  ```
- **Fast slice loop** (also `BypassSandbox: true`; rebuild `StayBehind.sln` first whenever `StayBehind.Core` or `StayBehind` C# files changed so `StayBehind.dll` is current):
  ```sh
  /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build --filter <TestOrModuleName>
  ```
- **Run desktop game:**
  ```sh
  /Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind
  ```

---

## 2. Core Codebase Conventions & Invariants

- **Godot-free F# core (ADR 0001):** `src/StayBehind.Core/*.fs` and `StayBehind.Core.fsproj` must have **zero** Godot dependencies. Automated tests (`RuralEnvironmentTests`, `CombatSfxTests`, etc.) scan raw `.fs` source text for `"open Godot"` and `"GodotSharp"` (case-insensitive) and inspect assembly references—**never write `open Godot` or `GodotSharp` in `src/StayBehind.Core/*.fs`, even in comments.**
- **`Simulation.step` & `Interop.Step` argument order:**
  - `Simulation.step (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list` — `state` is always first, `StepInput` (`DeltaSeconds`, `Commands`, `Sensors`) is second.
  - `Interop.Step (state: SimulationState) (deltaSeconds: float32) (commands: IReadOnlyList<PlayerCommandDto>) (sensors: SensorSnapshotDto) : StepResultDto` — `state` first, then `deltaSeconds`, `commands`, `sensors`.
  - Standalone scene boots without an active `OperationSession` raid must keep Slice 1 fallback defaults (`AllowOpenExtraction = false`, `TrackAmmo = false`, `EnablePatrolRunners = false`, `EnableQrfTimer = false`).
- **`Domain.fs` enum vs. DU conventions:**
  - C#-visible types exposed through `Interop.fs` (`WeatherCondition`, `SupplyKind`, `SupplyWeightClass`, `RifleCalibre`, `LootNodeKind`, `CoverGrade`, `SoldierStance`, `SquadRoe`, `PatrolGoalKind`, `PatrolFallbackState`, `DroneFlightMode`, `RaidSiteKind`, `RadioMode`, plus `Interop.fs` `*Kind` enums) are integer-backed enums (`| Case = 0`). Lightweight value payloads use `[<Struct>]` records (`SupplyStock`, `SupplyBundle`, `CoverSlot`, `ReadinessState`, `SightlineSample`, and `*Dto` structs).
  - Pure F# internal types (`ActiveOrder`, `SoldierInteraction`, `PatrolPosture`, `BergenCacheState`, `MissionOutcome`, `RaidSiteId`, `PlayerCommand`, `SimEvent`, `OperationOutcome`) are discriminated unions; C# scripts should go through `Interop.fs` DTOs/methods rather than matching or comparing F# DUs directly.
- **`PlayerCommandKind = 16` invariant:**
  - `AmbienceAndUiSfxTests` and `GrenadesAndFinaleTests` assert `PlayerCommandKind` has exactly `16` cases (`0..15`, `MoveSoldier` through `UseKitItem`) and verify every case in `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey`. Reuse existing commands (e.g. `PlayerCommandKind.Interact` with a `nodeId`) rather than adding a 17th enum value (positioned kit use rides `UseKitItem` via `PlayerCommandDto.UseKitItemAt`) unless updating the contract and UI audio tests together.
- **`StayBehindAssemblyContext` pattern for testing `StayBehind.dll`:**
  - `StayBehind.Core.Tests` does not reference `StayBehind.csproj` directly. Reflection tests locate `src/StayBehind/.godot/mono/temp/bin/Debug/StayBehind.dll` and load it inside a collectible `AssemblyLoadContext` (`StayBehindAssemblyContext`):
    - Return `null` for `"StayBehind.Core"` so `StayBehind.dll` shares the test host's `StayBehind.Core` types and `Interop` DTOs without assembly-identity mismatch.
    - Load `Godot*.dll` dependencies from the same `bin/Debug` directory via `LoadFromAssemblyPath`, and call `ctx.Unload()` in a `finally` block.
  - Keep pure C# logic (e.g. `OperationSessionCoordinator`, `HideoutViewModel`, `Resolve*` helpers) decoupled from live Godot native objects so reflection tests can execute it without launching Godot.
- **Zero `BoxMesh` rule:**
  - Never add `BoxMesh` sub-resources or `new BoxMesh` to map scenes (`FarmsteadSlice1.tscn`, `RoadsideRelay.tscn`), UI scenes (`HideoutScreen.tscn`, `TacticalHud.tscn`), `BergenStashActor.tscn`, or presenters (`LootInteractablePresenter.cs`, etc.). Multiple test suites fail on `"BoxMesh"` checks. Use `.glb` assets, `CylinderMesh`, `PrismMesh`, `QuadMesh`, or `RibbonTrailMesh`.
- **Scene hierarchy & UI `mouse_filter` invariants:**
  - Every non-button `Control` node in `TacticalHud.tscn` (labels, bars, panels) must set `mouse_filter = 2` (`Ignore`) so it never intercepts 3D world clicks; interactive buttons use `mouse_filter = 0`.
  - Non-geometry presenters (`CombatAudioPresenter`, `ThreatAudioPresenter`, `AmbienceAndUiAudioPresenter`, `WeatherAtmosphere`, `FogOfWarRenderer`) belong under the map scene root **outside** `NavigationRegion3D`; `CoverGridMap` keeps `bake_navigation = false`.

---

## 3. Headless Godot Rules

- **Binary & invocation:**
  ```sh
  /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <abs_path_to_script.gd>
  ```
  (Set `HOME=/tmp/godot_home` if running in an environment without writable `$HOME`. Use `--quit` after scene paths for quick load/parse checks.)
- **Strict GDScript type annotations:**
  - Verification and utility `.gd` scripts run with `--script` (extending `SceneTree` or `MainLoop`) must annotate variables, parameters, and return types explicitly (e.g. `var region: NavigationRegion3D = scene.get_node("NavigationRegion3D") as NavigationRegion3D`) so Godot 4.7 does not error on untyped `Variant` inference.
- **`NavigationRegion3D` baking requires `SceneTree` ownership:**
  - Calling `bake_navigation_mesh()` on an unparented `NavigationRegion3D` fails or produces empty/incomplete navmeshes. Always attach the scene (`get_root().add_child(scene)`) into the live `SceneTree` before baking or querying `NavigationServer3D`.
  - Keep map doorways `>= 2.35m` high and `>= 1.4m` wide (`agent_height = 2.0`, `cell_height = 0.25`); note `FarmsteadSlice1.tscn` has a known boundary on `BarnOutbuilding/WallsBody/DoorLintel` (`ISS-4`), so do not blindly re-bake `FarmsteadSlice1.tscn` without preserving its doorway bridge.
- **Batch scene checks into one `--script` pass:**
  - Headless Godot boot + .NET/Jolt initialization is slow per invocation. Combine scene instantiation, physics-layer/collider checks, navmesh queries, and simulation/UI assertions into a single `--script` verification script that calls `quit(0)` / `quit(1)` rather than spawning one Godot process per check.
