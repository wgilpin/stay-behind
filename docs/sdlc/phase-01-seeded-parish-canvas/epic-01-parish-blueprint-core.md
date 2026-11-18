# Epic 01 — Seeded Parish Blueprint & Multi-POI Operation Core

**Phase:** 01 Seeded Parish Canvas & Multi-POI Village Tracer
**Goal:** Add pure-F# `ParishTypes`, deterministic `ParishGenerator`, `OperationState.Parish` (`MaxDays = 14`), namespaced multi-POI container persistence, and `Interop` parish DTOs without breaking legacy `7`-day `Operation.createNew()` tests.
**Done criteria covered:** DC-1, DC-2, DC-3

## Behaviour

Starting a parish campaign (`Operation.createNewParishWithSeed` / `Interop.CreateNewParishOperation`) initializes an active `14`-day operation carrying a deterministic `180m × 240m` `ParishBlueprint` (`WoodlandBase`, country roads, BUA polygon, non-overlapping `Farmstead` and `RoadsideRelay` POIs, and closed BUA house shell/hedge placements). Launching and resolving sorties across days keeps that `ParishBlueprint` frozen at identical coordinates, namespaces container IDs per POI instance (`<instanceId>:<localNodeId>`), persists looted containers across both POIs, and keeps the `14`-day operation active even after `RoadsideRelay` is sabotaged. Legacy `Operation.createNew()` remains `Parish = None` (`MaxDays = 7`) so all Slice 1–2C suites stay green.

## Acceptance criteria

- **AC-1** — Given any `uint32` seed in `1u..25u`, when `Operation.createNewParishWithSeed` runs, then `MaxDays = 14`, `Parish.IsSome = true`, `Blueprint.Bounds` spans `[-90..90] × [-120..120]` (`180m × 240m`), `WoodlandBase`, `Farmstead`, and `RoadsideRelay` footprints lie wholly inside bounds with zero pairwise AABB overlap, at least one road polyline and a valid BUA polygon exist, and every stamped roadside shell/hedge clears road corridors and POI footprints.
- **AC-2** — Given the same `uint32` seed, when `ParishGenerator.generate` is called twice and when a parish operation steps through `beginRaidWithMap` → `resolveRaid` → `stepHideoutColdRest`, then all road vertices, BUA vertices, POI origins/rotations, and roadside shell transforms remain byte-for-byte identical, while `Operation.createNew()` still returns `Parish = None` and `MaxDays = 7`.
- **AC-3** — Given a parish operation seeded with namespaced containers (`farmstead_poi:loot-*` and `roadside_relay_poi:loot-*`), when a sortie loots one container at `Farmstead`, rigs `RoadsideRelay`, and extracts at `BaseEntranceZone`, then `resolveRaid` persists the emptied `Farmstead` container alongside untouched `RoadsideRelay` containers in `ParishSectorState.PersistentContainers` and keeps `Outcome = OperationOutcome.OperationActive` on Day `2 / 14`.
- **AC-4** — Given a parish `OperationState`, when `Interop.ToOperationSnapshot` and `Interop.TryGetParishBlueprint` project to C# DTOs, then `OperationSnapshotDto` exposes `IsParishOperation = true` (preserving all existing trailing constructor overloads) and `ParishBlueprintDto` exposes blittable road, BUA, POI placement, and roadside shell arrays with zero `GodotSharp` references in `StayBehind.Core`.

## Tests

- `ParishBlueprintCoreTests.CreateNewParishWithSeed_generates_180x240_non_overlapping_POIs_roads_BUA_shells_and_preserves_legacy_CreateNew` — sweeps seeds `1u..25u` verifying `180m × 240m` bounds, pairwise POI/road/shell non-overlap, `MaxDays = 14`, and legacy `Operation.createNew()` `7`-day compatibility (`AC-1`, `AC-2`).
- `ParishBlueprintCoreTests.ParishGenerator_is_seed_deterministic_and_freezes_blueprint_across_multi_day_raid_folds` — verifies identical blueprint output per seed and blueprint immutability across `beginRaidWithMap`, `resolveRaid`, and `stepHideoutColdRest` (`AC-2`).
- `ParishBlueprintCoreTests.Multi_POI_parish_raid_fold_namespaces_containers_persists_both_POIs_and_keeps_14_day_operation_active_on_relay_rig` — verifies `<instanceId>:<localNodeId>` container seeding/persistence across both POIs and non-early-victory behaviour when `Parish.IsSome` (`AC-3`).
- `ParishBlueprintCoreTests.Interop_projects_ParishBlueprintDto_and_OperationSnapshotDto_keeping_legacy_ctor_overloads_and_Godot_free_core` — verifies C#-consumable DTO projection, older `OperationSnapshotDto` constructor overloads, and zero `"open Godot"` / `"GodotSharp"` in `StayBehind.Core` (`AC-4`).

## Files

- `src/StayBehind.Core/ParishTypes.fs` (new, `< 250L`)
- `src/StayBehind.Core/ParishGenerator.fs` (new, `< 380L`)
- `src/StayBehind.Core/Domain.fs` (add `Parish: ParishSectorState option` on `OperationState`)
- `src/StayBehind.Core/Operation.fs`, `src/StayBehind.Core/OperationRaidFold.fs`, `src/StayBehind.Core/OperationRaidResolution.fs` (parish creation, namespaced container binding/persistence, keep `OperationActive` on relay rig when `Parish.IsSome`)
- `src/StayBehind.Core/InteropParishDtos.fs` (new, `< 250L`), `src/StayBehind.Core/InteropOperationDtos.fs`, `src/StayBehind.Core/InteropOperation.fs`, `src/StayBehind.Core/Interop.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/ParishBlueprintCoreTests.fs` (new), `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Splitting C# `OperationSession.cs` / `SimulationHost.cs` or updating `HideoutScreenController` (Epic 02).
- Godot `Node3D` mesh instantiation, `ParishSceneAssembler`, or `NavigationRegion3D` baking (Epic 03).
- `ScavengeCottageChunk`, `RussianGarrisonPoiChunk`, `FieldStashes`, or `28`-troop `GarrisonReserve` depletion (Phases 02–04).

## Notes

- Compile order in `StayBehind.Core.fsproj`: place `ParishTypes.fs` right after `Domain.fs` (or before `OperationState` in `Domain.fs` if `OperationState` holds `Parish: ParishSectorState option`), and place `ParishGenerator.fs` after `SimulationPresets.fs` and `Logistics.fs` per `AGENTS.md`.
- Define new C#-consumed `[<Struct>]` DTOs needing constructor overloads as `[<Struct>] type TDto(...)` with `new(...)` overloads rather than F# records (`FS0896`), and keep all existing `OperationSnapshotDto` constructor arities intact.
- Never write `open Godot` or `GodotSharp` anywhere in `src/StayBehind.Core/*.fs`, even in comments (`CONTEXT.md`).
