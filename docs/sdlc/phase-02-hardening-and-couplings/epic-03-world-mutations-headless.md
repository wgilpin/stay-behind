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

---

## Build note — 2026-11-23

**Result:** green

### Tasks done

- Added `OperationSessionCoordinator.ActiveFloodlightPois` / `IsDieselLouvresOpen` and matching `OperationSession` properties + `Variant`-returning headless test helpers (`GetActiveFloodlightPoisForTest`, `IsDieselLouvresOpenForTest`, `EquipArmouryThermiteForTest`, and expanded `GetSabotageGraphStateForTest`) in `src/StayBehind/Scripts/CoreBridge/OperationSession.Parish.cs` (215 lines).
- Added `src/StayBehind/Scripts/World/ParishSceneAssembler.Mutations.cs` (296 lines) implementing `ApplyParishWorldMutations` to spawn procedural `CylinderMesh` + angled `SpotLight3D` floodlight masts under `NavigationRegion3D/ParishFloodlights` (tracked in `_assembledNodes`, zero `BoxMesh`) for `ActiveFloodlightPois` and attach/toggle `HeadworksExhaustLouvre` (`CylinderMesh` collar/glow + `PrismMesh` slats, `metadata/diesel_louvres_open`, `0°` sealed vs. `35°` open with warm diesel-vent emission) under `russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack`.
- Hooked `ApplyParishWorldMutations` into `src/StayBehind/Scripts/World/ParishSceneAssembler.cs` (386 lines) via `AssembleBlueprintCore` after `ApplyPersistedFixtureStates` and before `RaidSceneAssembler.EnsureUnifiedNavigationMesh` / `BakeNavigationMesh`.
- Added `tests/StayBehind.Core.Tests/ParishWorldMutationsTests.fs` and registered it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

### Tests added

- `tests/StayBehind.Core.Tests/ParishWorldMutationsTests.fs`:
  - `OperationSessionCoordinator_exposes_ActiveFloodlightPois_and_IsDieselLouvresOpen_without_BoxMesh_and_under_400_lines`
  - `Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   407, Skipped:     0, Total:   407, Duration: 18 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Also added a fast reflection/contract test (`OperationSessionCoordinator_exposes_ActiveFloodlightPois_and_IsDieselLouvresOpen_without_BoxMesh_and_under_400_lines`) alongside the required headless Godot test (`Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh`) and added `EquipArmouryThermiteForTest` + `feeder_power_world_id`/`motor_fuel_world_id` fields in `OperationSession.Parish.cs` so the headless GDScript check can drive real multi-sortie sabotage without hardcoding seed-randomized fixture bindings.

### Follow-ups

- None.

### Tooling / Invariant candidates

- None (existing `ParishSceneAssembler.AssembleFromBlueprint` reflection test uses parameterless `GetMethod`, so keep `AssembleFromBlueprint` / `AssembleFromBlueprintWithPersistence` un-overloaded and route mutation args through an internal/private helper).

---

## Review — 2026-11-23

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishWorldMutationsTests.Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh` |
| AC-2 | yes | `ParishWorldMutationsTests.Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh` |
| AC-3 | yes | `ParishWorldMutationsTests.Headless_ParishSceneAssembler_spawns_floodlights_darkens_on_FeederPowerCut_and_opens_Headworks_louvres_without_BoxMesh` |
| AC-4 | yes | `ParishWorldMutationsTests.OperationSessionCoordinator_exposes_ActiveFloodlightPois_and_IsDieselLouvresOpen_without_BoxMesh_and_under_400_lines` |

### Drift

- `docs/sdlc/architecture.md` (lines 19, 42, 82) describes `ParishSceneAssembler.Mutations` reading `ParishRuntimeModifiers` and registering buddy-pair patrol spawn offsets, whereas `epic-02` / `epic-03` placed buddy-pair expansion in `StayBehind.Core` (`ParishAlertHardening`) and read `ActiveFloodlightPois` / `IsDieselLouvresOpen` from `SabotageGraphSnapshotDto` (`doc out of date`).
- `docs/sdlc/architecture.md` (line 121) states `ParishSceneAssembler.Mutations` logs a warning when skipping missing optional anchors, whereas `ParishSceneAssembler.Mutations.cs` (lines 70–73, 191–195) skips missing POI placements and `GarrisonHqDumpStack` silently (`code omits warning`).

### Findings

- `src/StayBehind/Scripts/World/ParishSceneAssembler.Mutations.cs`: lines 70–73 and 191–195 silently `continue` / `return` when a POI placement or `GarrisonHqDumpStack` is missing instead of emitting `GD.PushWarning(...)`.

### Follow-ups

1. Add `GD.PushWarning` when `ParishSceneAssembler.Mutations.cs` skips a missing floodlight POI placement or `GarrisonHqDumpStack`, and update `docs/sdlc/architecture.md` (lines 19, 42, 82) to match the `SabotageGraphSnapshotDto` + `ParishAlertHardening` seam.
