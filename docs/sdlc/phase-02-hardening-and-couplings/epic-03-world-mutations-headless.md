# Epic 03 — Procedural Floodlights & Headworks Louvre World Mutations

**Phase:** 02 Sector Alert-Hardening & Systemic Couplings
**Goal:** Add `ParishSceneAssembler.Mutations.cs` (`< 400L`) and `OperationSession.Parish.cs` accessors to spawn procedural floodlight poles + `SpotLight3D`s for powered hardened POIs and attach/toggle the Bunker Headworks exhaust louvre visual & metadata without `.tscn` edits or `BoxMesh`.
**Done criteria covered:** DC-6

## Behaviour

`OperationSession.Parish.cs` (and `OperationSessionCoordinator`) exposes the current parish's `ActiveFloodlightPois` and `IsDieselLouvresOpen` from `Interop.GetSabotageGraphSnapshot` (plus `Variant`-returning test helpers for headless GDScript checks). During `ParishSceneAssembler.AssembleForSession` (after `ApplyPersistedFixtureStates` and before `BakeNavigationMesh`), a new partial class `ParishSceneAssembler.Mutations.cs` applies data-driven world mutations:
1. For every POI in `ActiveFloodlightPois`, spawns a procedural floodlight mast (`CylinderMesh` pole + angled `SpotLight3D` illuminating the POI yard, zero `BoxMesh`) tracked in `_assembledNodes` so `ClearAssembledNodes()` removes it cleanly. When `FeederPowerCut` is active, `ActiveFloodlightPois` is empty so no active floodlights spawn (or existing floodlights stay unlit/omitted).
2. Under `russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack`, attaches a procedural Bunker Headworks exhaust louvre assembly (`PrismMesh`/`CylinderMesh` slats, zero `BoxMesh`) carrying `metadata/diesel_louvres_open = true | false`, rotated open (`35°`) with warm diesel-vent emissive accent when `IsDieselLouvresOpen = true` and sealed flush (`0°`) when `false`.

## Acceptance criteria

- **AC-1** — Given a parish operation where `farmstead_poi` is hardened (`FloodlightsActive = true`) and `FeederPowerCut` is NOT active, when `ParishSceneAssembler.AssembleForSession` runs in headless Godot, then a procedural floodlight node (`SpotLight3D` + `CylinderMesh` mast, zero `BoxMesh`) is mounted for `farmstead_poi` under the assembled parish nodes.
- **AC-2** — Given the same hardened parish after `sys-feeder-power` is sabotaged (`FeederPowerCut` active), when `ParishSceneAssembler.AssembleForSession` runs on the next sortie, then no active floodlight `SpotLight3D` is mounted for `farmstead_poi`.
- **AC-3** — Given a parish operation with `DieselLouvresOpen = false` vs. `DieselLouvresOpen = true`, when `ParishSceneAssembler.AssembleForSession` runs, then `russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack` contains the procedural `HeadworksExhaustLouvre` node with `metadata/diesel_louvres_open` matching `false` vs. `true` and distinct open/sealed transform state.
- **AC-4** — Zero `.tscn` files are modified, zero `BoxMesh` references exist in any new/modified file, and `ParishSceneAssembler.cs` + `ParishSceneAssembler.Mutations.cs` + `OperationSession.Parish.cs` each stay under `400` lines.

## Tests

- `ParishWorldMutationsTests.Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh` — proves AC-1, AC-2, AC-3, and AC-4 via one batched headless Godot `--script` pass (`HOME=/tmp/godot_home`, `BypassSandbox: true`, pipe-safe `ReadToEndAsync` + `WaitForExit` timeout) plus source/line-cap checks.

## Files

- `src/StayBehind/Scripts/CoreBridge/OperationSession.Parish.cs` (add `ActiveFloodlightPois` / `IsDieselLouvresOpen` coordinator/session helpers + `Variant`-returning headless test helpers)
- `src/StayBehind/Scripts/World/ParishSceneAssembler.cs` (minimal hook calling `ApplyParishWorldMutations(...)` before navmesh bake; keep `< 400L`)
- `src/StayBehind/Scripts/World/ParishSceneAssembler.Mutations.cs` (new, `< 400L`, procedural floodlight `SpotLight3D` + `CylinderMesh` mast + `HeadworksExhaustLouvre` `PrismMesh`/`CylinderMesh` assembly)
- `tests/StayBehind.Core.Tests/ParishWorldMutationsTests.fs` (new)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Hand-authored `.tscn` edits to `RussianGarrisonPoiChunk.tscn` or any other POI chunk.
- OB Corkboard UI panel and VHF QRF lure toggle (Phase 03).

## Notes

- Follow `AGENTS.md` headless Godot rules strictly: run `Godot_mono.app --headless --script` outside the sandbox (`HOME=/tmp/godot_home`), use `ReadToEndAsync()` + `WaitForExit(timeoutMs)` with `Kill(true)` on timeout, annotate all GDScript variables/returns explicitly, attach scenes to `get_root()` before baking, and validate C# helper availability before `quit(1)`.
- Never write `BoxMesh` anywhere in `ParishSceneAssembler.Mutations.cs` (not even in comments).
- Avoid eager static `new Godot.*` initializers on any C# class loaded via `StayBehindAssemblyContext`.
