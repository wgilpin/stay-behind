# Phase 01 — Isometric Squad Movement Tracer

**Goal:** Prove the F# `StayBehind.Core` and C# Godot 4.7.2 `SensorSnapshot` seam end-to-end with pauseable four-soldier movement on a greybox UK map.

## Scope

Stands up the `.NET 10` multi-project solution (`global.json`, `StayBehind.sln`, `StayBehind.Core`, `StayBehind`, `StayBehind.Core.Tests`), the pure F# movement simulation (`Primitives.fs`, `Domain.fs`, `Simulation.fs`, `Interop.fs`), and the Godot 4.7.2 C# greybox scene (`FarmsteadSlice1.tscn`, `SoldierActor.tscn`, `TacticalHud.tscn`, `SimulationHost.cs`, `SpatialSensorService.cs`, `IsometricCameraRig.cs`, `CommandController.cs`, `ActorPresenter.cs`).

## Done criteria

1. **DC-1** — Running `dotnet test tests/StayBehind.Core.Tests` from the command line builds the `.NET 10` solution and passes the headless simulation test suite without launching Godot. *(Epic 01)*
2. **DC-2** — Stepping the headless simulation with a `MoveTo` order advances only the ordered soldier along its sampled navigation steering vector at base speed and transitions it back to `Hold` upon reaching the destination. *(Epic 01)*
3. **DC-3** — Stepping the headless simulation with multiple `MoveTo` orders routes separate squadmates independently, and a newer `MoveTo` order for the same soldier overrides its prior destination. *(Epic 03, Epic 04)*
4. **DC-4** — Launching `godot --path src/StayBehind` opens the greybox `FarmsteadSlice1` UK map showing four distinct squad soldiers standing at their seeded spawn coordinates on walkable `NavigationRegion3D` terrain alongside greybox hedgerow, wall, and shed obstacles. *(Epic 01)*
5. **DC-5** — Panning (`WASD` or arrow keys) and zooming (mouse wheel or `+`/`-` keys) moves the orthogonal isometric camera across the ground plane and clamps camera position and orthographic size at the configured map and zoom bounds. *(Epic 02)*
6. **DC-6** — Left-clicking any of the four soldiers highlights only that soldier as selected (with `Escape` or empty-ground click clearing selection), and right-clicking walkable ground moves the selected soldier around greybox obstacles on `NavigationRegion3D` to stop at the clicked point. *(Epic 03)*
7. **DC-7** — Pressing `Spacebar` toggles a visible `PAUSED` HUD indicator that freezes soldier movement while keeping camera pan/zoom, soldier selection, and right-click `MoveTo` order queueing active until `Spacebar` unpauses. *(Epic 04)*

## Not in this phase

Combat, line-of-sight fog of war, cover snapping, enemy patrols, readiness buffs, bergens, drones, or weather.

## Epics

1. `epic-01-movement-tracer.md` — Stand up the `.NET 10` F#/C# solution, pure four-soldier `MoveTo` simulation and `Interop` seam, and greybox `FarmsteadSlice1` Godot scene (`DC-1`, `DC-2`, `DC-4`).
2. `epic-02-isometric-camera.md` — Add bounded isometric camera panning and clamped orthographic zoom across `FarmsteadSlice1` (`DC-5`).
3. `epic-03-selection-and-orders.md` — Add individual left-click soldier selection and right-click terrain `MoveTo` pathfinding orders around greybox obstacles (`DC-3`, `DC-6`).
4. `epic-04-spacebar-pause.md` — Add `Spacebar` real-time-with-pause, a `PAUSED` HUD banner, and queued multi-soldier command execution on unpause (`DC-3`, `DC-7`).

Independence: `epic-02-isometric-camera.md` and `epic-03-selection-and-orders.md` are independent once `epic-01-movement-tracer.md` is built and can run in either order. `epic-04-spacebar-pause.md` depends on both `epic-02` and `epic-03`.

## Risks

- **Godot 4.7.2 `.sln` and assembly naming:** `project.godot` and `StayBehind.csproj` must share `src/StayBehind/` with `assembly_name = "StayBehind"` matching `StayBehind.sln` at repo root so Godot does not generate a duplicate solution file.
- **Navigation mesh readiness on frame 1:** `NavigationServer3D` synchronizes its navigation map on the first physics frame; `SpatialSensorService.cs` must treat pre-sync empty paths as a zero steering vector rather than throwing or snapping soldiers prematurely.
