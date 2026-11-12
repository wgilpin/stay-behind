# Epic 01 — End-to-End Movement Tracer Seam

**Phase:** 01 Isometric Squad Movement Tracer
**Goal:** Stand up the `.NET 10` F#/C# solution, pure four-soldier `MoveTo` simulation and `Interop` seam, and greybox `FarmsteadSlice1` Godot scene.
**Done criteria covered:** DC-1, DC-2, DC-4

## Behaviour

After this epic, a developer can run `dotnet test tests/StayBehind.Core.Tests` to verify pure four-soldier scenario seeding and `NavSteer`-driven `MoveTo`/`Hold` transitions in milliseconds without starting Godot. Launching `godot --path src/StayBehind` opens the greybox `FarmsteadSlice1` UK farmstead map with four squad soldiers placed on walkable `NavigationRegion3D` terrain amidst greybox hedgerows, walls, and a shed, synchronized each physics tick through `SimulationHost.cs` → `SpatialSensorService.cs` → `Interop.fs` → `ActorPresenter.cs`.

## Acceptance criteria

- **AC-1** — Given a clean checkout, when `dotnet test tests/StayBehind.Core.Tests` runs on `.NET 10`, then the solution compiles and passes and `StayBehind.Core` has zero assembly reference to `GodotSharp`.
- **AC-2** — Given a scenario configuration with four squad spawn coordinates, when `Interop.CreateScenario` initializes the simulation, then the state exposes four distinct soldiers at their configured `Vec3` positions with `Hp = 100` and `ActiveOrder = Hold`.
- **AC-3** — Given one soldier ordered to `MoveTo` a destination and three soldiers in `Hold`, when `Interop.Step` runs with a normalized `NavSteer` vector and positive `dt`, then the moving soldier advances by `baseSpeed * dt` along `NavSteer` while the three holding soldiers remain at their exact spawn coordinates.
- **AC-4** — Given a moving soldier within one step's travel distance of its `MoveTo` target, when `Interop.Step` runs, then the soldier's position snaps to the target, its `ActiveOrder` transitions to `Hold`, and an arrival `SimEvent` is returned.
- **AC-5** — Given the compiled solution, when `godot --path src/StayBehind` launches `FarmsteadSlice1.tscn`, then four squad soldier actors render at their seeded coordinates on a baked `NavigationRegion3D` ground mesh with greybox hedgerow, stone wall, and shed obstacles and an initial orthogonal isometric `Camera3D`.

## Tests

- `InteropSeamTests.Core_assembly_has_zero_GodotSharp_references` — verifies `StayBehind.Core` references no `GodotSharp` assembly (`AC-1`).
- `InteropSeamTests.CreateScenario_seeds_four_holding_soldiers_at_configured_spawns` — verifies four distinct squadmates spawn at expected `Vec3` coordinates in `Hold` (`AC-2`).
- `MovementTracerTests.Step_advances_only_moving_soldier_along_nav_steer` — verifies per-tick velocity advancement along `SensorSnapshot` `NavSteer` and stationary `Hold` allies (`AC-3`).
- `MovementTracerTests.Step_clamps_position_to_target_and_returns_to_Hold_on_arrival` — verifies target clamping, transition back to `Hold`, and arrival `SimEvent` emission (`AC-4`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies `FarmsteadSlice1` loads cleanly with four seeded soldiers and greybox UK farmstead obstacles (`AC-5`).

## Files

- `global.json`
- `StayBehind.sln`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Primitives.fs`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/StayBehind.csproj`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scenes/Actors/SoldierActor.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/InteropSeamTests.fs`
- `tests/StayBehind.Core.Tests/MovementTracerTests.fs`

## Out of scope

Interactive camera panning/zooming (`Epic 02`), mouse soldier selection and terrain right-click input (`Epic 03`), spacebar pause and HUD (`Epic 04`), combat, fog of war, cover snapping, enemy patrols, readiness buffs, bergens, drones, and weather.

## Notes

- Follow [ADR 0001](../../adr/0001-fsharp-core-sensor-snapshot.md): `Interop.fs` must expose C#-friendly value structs/classes and static façade methods so `SimulationHost.cs` never handles raw `FSharpList` or F# discriminated unions directly.
- Match the domain vocabulary in `docs/sdlc/architecture.md` (`SimulationState`, `ActorId`, `Vec3`, `SoldierState`, `ActiveOrder`, `SensorSnapshot`, `StepInput`, `SimEvent`); fields unused until Phases 02–04 (such as `Patrol`, `Drone`, `BergenCache`, `Weather`, `Outcome`) may be initialized to inert defaults (`Map.empty`, `None`, `Uncached`, `Clear`, `InProgress`) so the state shape stays aligned from day one.
- Keep `project.godot` `dotnet/project/assembly_name="StayBehind"` and `dotnet/project/solution_directory="../.."` aligned with `StayBehind.sln` at the repository root.

---

## Build note — 2026-11-12

**Result:** green

### Tasks done

- Scaffolded `.NET 10` multi-project solution (`global.json`, `StayBehind.sln`, `.gitignore`) with `StayBehind.Core`, `StayBehind`, and `StayBehind.Core.Tests`.
- Implemented pure F# domain and movement simulation (`Primitives.fs`, `Domain.fs`, `Simulation.fs`) plus C#-friendly DTO façade (`Interop.fs`) with zero `GodotSharp` references.
- Built Godot 4.7.2 Jolt 3D greybox scene (`FarmsteadSlice1.tscn`, `SoldierActor.tscn`) with `NavigationRegion3D`, hedgerows, stone walls, farm shed, orthogonal isometric `Camera3D`, `SimulationHost.cs`, `SpatialSensorService.cs`, and `ActorPresenter.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/InteropSeamTests.fs`: `Core_assembly_has_zero_GodotSharp_references`, `CreateScenario_seeds_four_holding_soldiers_at_configured_spawns`
- `tests/StayBehind.Core.Tests/MovementTracerTests.fs`: `Step_advances_only_moving_soldier_along_nav_steer`, `Step_clamps_position_to_target_and_returns_to_Hold_on_arrival`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` (after `dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false -p:UseSharedCompilation=false -m:1`)
- Summary: `Passed!  - Failed:     0, Passed:     4, Skipped:     0, Total:     4, Duration: 17 ms - StayBehind.Core.Tests.dll (net10.0)`
- Headless Godot check: `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --quit-after 5` exited 0 with zero warnings and zero errors.

### Deviations from the plan

- Added `BaseMoveSpeed` and `ArrivalRadius` fields to `SimulationState` (`Domain.fs`) so `Interop.Step` respects scenario-configured speed/radius without changing the `Interop.Step` signature.
- Added `.gitignore` at repository root to exclude `bin/`, `obj/`, `.godot/`, `*.user`, and `.DS_Store`.

### Follow-ups

- Visually confirm `DC-4` in desktop Godot (`godot --path src/StayBehind`) during review/playtest (`--headless --quit-after 5` verified scene load, navmesh bake, and 5 physics ticks cleanly).

---

## Review — 2026-11-12

**Verdict:** fail

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `InteropSeamTests.Core_assembly_has_zero_GodotSharp_references` |
| AC-2 | yes | `InteropSeamTests.CreateScenario_seeds_four_holding_soldiers_at_configured_spawns` |
| AC-3 | yes | `MovementTracerTests.Step_advances_only_moving_soldier_along_nav_steer` |
| AC-4 | yes | `MovementTracerTests.Step_clamps_position_to_target_and_returns_to_Hold_on_arrival` |
| AC-5 | no | no test (manual `DC-4` desktop walkthrough deferred in build note; `NavigationMesh` baked at runtime rather than saved in `.tscn`) |

### Drift

None

### Findings

- `docs/sdlc/phase-01-movement-tracer/epic-01-movement-tracer.md:85` & `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn:23` (High — blocks `AC-5`): `DC-4` is marked `manual` in `test-plan.md`, requiring a desktop `godot --path src/StayBehind` visual walkthrough recorded in the build note, whereas only `--headless --quit-after 5` was executed; in addition, `NavigationMesh_farmstead` has no pre-baked polygons saved in `FarmsteadSlice1.tscn` (relying on runtime `BakeNavigationMesh(false)`).
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs:40-42` (Low): `SpatialSensorService.Sample` runs before `_pendingCommands` are applied to `_state`, so newly ordered or retargeted soldiers wait one physics tick for updated `NavSteer` (or step one tick along the prior target's steering vector when retargeted mid-move).
- `src/StayBehind.Core/Simulation.fs:60` (Low): `distToDest <= stepDistance` snaps straight to `dest` without checking that `steer` aligns with `dest - soldier.Position`, which could clip across a thin wall on a large `dt` spike.
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs:22` (Low): `CurrentSnapshot` invokes `Interop.ToSnapshot(_state)` without guarding against `_state == null` prior to `_Ready()`.

### Follow-ups

- Serialize baked `NavigationMesh` polygons into `FarmsteadSlice1.tscn` and execute/record the `DC-4` desktop visual walkthrough (`godot --path src/StayBehind`) to close `AC-5`.
- Apply queued commands before sampling `SpatialSensorService` (or sample post-command targets) before `Epic 03`/`Epic 04` interactive retargeting lands.

---

## Build note — 2026-11-12 (Fix pass)

**Result:** green

### Tasks done

- Added `Vec3.dot` (`Primitives.fs`) and a `steerAlignsWithTarget` dot-product check (`Simulation.fs`) so `distToDest <= stepDistance` does not clip across obstacles when `NavSteer` diverges from the direct line to target.
- Added `Interop.PreviewCommands` (`Interop.fs`) and updated `SimulationHost.cs` to sample `SpatialSensorService` against post-command targets each tick, plus added a null guard on `SimulationHost.CurrentSnapshot` prior to `_Ready()`.
- Shifted `HedgerowEast` to `(7, 0.8, -1.5)` so `soldier-4` is unobstructed in isometric view, and serialized the 56 pre-baked `NavigationMesh` polygons directly into `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`.
- Ran desktop Godot (`godot --path src/StayBehind`) for the `DC-4` walkthrough: verified Metal 4.0 Forward+ launch with zero errors/warnings (`NavPolygons=56`, `PresenterChildren=4`, `Ortho=true`) and visually confirmed in the captured frame (`dc4_farmstead.png`) that all four distinct colored/labeled soldiers stand on walkable ground alongside the greybox hedgerows, stone walls, and farm shed.

### Tests added

- `tests/StayBehind.Core.Tests/MovementTracerTests.fs`: `Step_does_not_snap_across_obstacle_when_nav_steer_diverges_from_target`
- `tests/StayBehind.Core.Tests/InteropSeamTests.fs`: `PreviewCommands_projects_pending_MoveSoldier_targets_before_sensor_sampling`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` (after `dotnet build StayBehind.sln --no-restore -p:EnableSourceControlManagerQueries=false -p:UseSharedCompilation=false -m:1`)
- Summary: `Passed!  - Failed:     0, Passed:     6, Skipped:     0, Total:     6, Duration: 20 ms - StayBehind.Core.Tests.dll (net10.0)`
- Desktop Godot walkthrough (`DC-4`): `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind --script .../scratch/verify_dc4.gd` exited 0 (`NavPolygons=56 PresenterChildren=4 Ortho=true`).

### Deviations from the plan

- None beyond the prior build note (`BaseMoveSpeed`/`ArrivalRadius` on `SimulationState`, `.gitignore`).

### Follow-ups

- None.

---

## Review — 2026-11-12 (Round 2)

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `InteropSeamTests.Core_assembly_has_zero_GodotSharp_references` |
| AC-2 | yes | `InteropSeamTests.CreateScenario_seeds_four_holding_soldiers_at_configured_spawns` |
| AC-3 | yes | `MovementTracerTests.Step_advances_only_moving_soldier_along_nav_steer` |
| AC-4 | yes | `MovementTracerTests.Step_clamps_position_to_target_and_returns_to_Hold_on_arrival` |
| AC-5 | yes | `Manual: DC-4 walkthrough (test-plan.md)` — 56 baked `NavigationMesh` polygons in `FarmsteadSlice1.tscn`, desktop Forward+ render verified (`dc4_farmstead.png`) |

### Drift

None

### Findings

None

### Follow-ups

None
