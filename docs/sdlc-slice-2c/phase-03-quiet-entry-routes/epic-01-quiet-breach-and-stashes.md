# Epic 01 — Pure-F# Quiet Breaches, Covert Stash Loot & Interop Contracts

**Phase:** 03 Quiet Entry Breaches & Upgraded POI Routes
**Goal:** Add `Sabotage.fs` (`TacticalFixture`, `2.0s` `Breaching` channel gated on `BoltCutters`/`PryBar`, silent `BreachOpened`), covert `SupplyKind` resupply folding into `ArmouryStock`, flank-lookout unarmoured rules, and `Interop` DTO projections while keeping all `.fs` files `< 750` lines.
**Done criteria covered:** DC-1, DC-2

## Behaviour

`StayBehind.Core` introduces `Sabotage.fs` defining `TacticalFixtureKind` (`WireFenceBreach = 0`, `LockedDoorBreach = 1`, plus Phase 04's `ExteriorPe8Target = 2` and `InteriorThermiteTarget = 3` enum values so the enum is stable), `TacticalFixtureState` (`Locked`, `Open`), and `TacticalFixture` stored in `SimulationState.TacticalFixtures` (hydrated from `RaidMapDefinition.TacticalFixtures`). Ordering `OrderInteract(actorId, nodeId)` on a `Locked` breach succeeds only when the living soldier carries the required `EntryToolKind` (`BoltCutters` for `WireFenceBreach`, `PryBar` for `LockedDoorBreach`); within `2.2m`, `SoldierInteraction.Breaching(nodeId, 2.0f, 2.0f)` counts down (cancelling on move, stance change, pinning, or damage) and flips the fixture to `Open`, emitting `SimEvent.BreachOpened(actorId, nodeId, pos)` with zero acoustic alert and zero QRF trigger. `SupplyKind` adds `Ammo22Lr`, `Ammo9mm`, `SmokeGrenades`, `ThermiteCharges`, `DelayPe8Charges`, and `ClaymoreMines`, seeded into `loot-barn` (Farmstead) and `loot-pharmacy-backroom` (Roadside Relay) behind the new locked doors and folded into `OperationState.Armoury` on raid return without changing `SupplyStock` or the `4`-container counts per site.

## Acceptance criteria

- **AC-1** — Given a `SimulationState` containing a `Locked` `WireFenceBreach` and a `Locked` `LockedDoorBreach` (`EnableQrfTimer = true`), when `soldier-1` (`BoltCutters`), `soldier-3` (`PryBar`), and `soldier-4` (`EntryToolKind.None`) issue `OrderInteract`, then `soldier-4` and mismatched tools are ignored, matching-tool operators channel `Breaching` for `2.0s` within `2.2m` (aborting if moved, pinned, or damaged), flip the fixture to `Open`, emit `SimEvent.BreachOpened` (`SimEventKind.BreachOpened`), leave unalerted patrols at `Awareness = 0.0` (`Patrolling`), keep `QrfWaveState = Dormant`, and keep `PlayerCommandKind` at `16` cases.
- **AC-2** — Given `Operation.createNew ()`, when inspecting `Farmstead` (`loot-barn`) and `RoadsideRelay` (`loot-pharmacy-backroom`) containers and running a raid that loots them and extracts (vs. retreats in Fighting Order with one `Light` covert pocket item), then both sites retain exactly `4` containers (preserving `Rations`/`Meds` at `loot-barn` indices `0..1` and zero `Rations`/`Fuel`/`RelayCodes` on `RoadsideRelay`), `SupplyStock` remains unchanged by covert bundles, and `Operation.resolveRaid` credits recovered covert bundles (`Ammo22Lr`, `Ammo9mm`, `SmokeGrenades`, `ThermiteCharges`, `DelayPe8Charges`, `ClaymoreMines`) into `OperationState.Armoury` without double-counting pocket items on subsequent raids.
- **AC-3** — Given `Acoustics.assignDefaultCampaignPatrolArmour` across both `Bivouac` and `VillageSweep` patrol goals, when a patrol member occupies a designated flank-lookout slot (e.g. `patrol-4` / `sweep-4` / `sweep-5` or `lookout` ID), then that lookout is guaranteed `IsArmoured = false` in both patrol goals while core rifle regulars and QRF waves remain `IsArmoured = true`.
- **AC-4** — Given `SimulationState` with `TacticalFixtures` and an active `Breaching` soldier, when `Interop.ToSnapshot` and `Interop.Step` run, then `SimulationSnapshotDto.TacticalFixtures` (`TacticalFixtureSnapshotDto[]`), `SoldierSnapshotDto.IsBreaching`, and `SimEventDto` (`SimEventKind.BreachOpened`) project accurately, and every `.fs` file in `src/StayBehind.Core/` stays `< 750` lines with zero `"Godot"` references.

## Tests

- `QuietBreachAndStashesTests.Interact_gates_wire_and_door_breaches_on_BoltCutters_and_PryBar_and_completes_silently_without_QRF` — proves AC-1 and AC-4 (`BoltCutters` vs. `PryBar` vs. `None`, `2.0s` `Breaching`, cancellation, `BreachOpened`, zero acoustic/QRF trigger, `PlayerCommandKind = 16`, DTO projection).
- `QuietBreachAndStashesTests.Covert_stash_bundles_seed_in_locked_containers_and_fold_into_ArmouryStock_under_750_lines` — proves AC-2, AC-3, and AC-4 (`loot-barn` / `loot-pharmacy-backroom` seeding, `4`-container & `SupplyStock` invariants, `ArmouryStock` fold on extraction vs. pocket retreat, flank-lookout `IsArmoured = false` in `Bivouac` & `VillageSweep`, `< 750` lines across all `.fs` files).

## Files

- `src/StayBehind.Core/Sabotage.fs` (new; added to `StayBehind.Core.fsproj` after `AmbushOrdnance` / `Grenades.fs`)
- `src/StayBehind.Core/Domain.fs` (`SupplyKind` covert cases, `SoldierInteraction.Breaching`, `TacticalFixture*`, `SimEvent.BreachOpened`, `RaidMapDefinition.TacticalFixtures`)
- `src/StayBehind.Core/Logistics.fs` (`isLight`, covert container seeding in `loot-barn` & `loot-pharmacy-backroom`, in-raid ammo/bundle transfer)
- `src/StayBehind.Core/Acoustics.fs` (flank-lookout unarmoured guarantee in `Bivouac` & `VillageSweep`)
- `src/StayBehind.Core/SimulationCommands.fs` (`OrderInteract` validation for `TacticalFixtures`)
- `src/StayBehind.Core/SimulationInteractions.fs` (`Breaching` channel step + `BreachOpened` emission)
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/OperationRaidFold.fs` (delegate covert-bundle `ArmouryStock` fold helper to `Sabotage.fs` or `Loadout.fs` so `OperationRaidFold.fs` stays `< 750` lines!)
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind.Core/InteropSimulationConfigs.fs` (`RaidMapDefinitionDto` optional/backwards-compatible `TacticalFixtures`)
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/QuietBreachAndStashesTests.fs` (new; added to `StayBehind.Core.Tests.fsproj`)

## Out of scope

- C# `ChunkAnchorNode`, `RaidLayoutPlanner`, `SpatialSensorService`, `CommandController`, `CombatAudioPresenter`, `LootInteractablePresenter`, `RaidSceneAssembler`, and `FogOfWarRenderer` wiring (Epic 02).
- `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` scene edits and headless navmesh re-bake verification (Epic 03).

## Notes

- **Preserve 4-container & content invariants:** `SiteLootDemolitionPrepTests.fs` asserts `4` containers on both `Farmstead` and `RoadsideRelay`, `barn.Contents.[0] = Rations`, `barn.Contents.[1] = Meds`, and zero `Rations`/`Fuel`/`RelayCodes` on `RoadsideRelay`; `ContainerPropsTests.fs` asserts `9` distinct prop kinds across those containers + `CommsRelay`; `StitchedRuralRoutesTests.fs` asserts `4` `LootNodes`. Keeping `TacticalFixtures` in its own map on `SimulationState` (rather than adding breach entries into `LootNodes`) and appending covert bundles at indices `2+` of `loot-barn` and `loot-pharmacy-backroom` keeps every existing test green!
- **Backwards-compatible `RaidMapDefinitionDto`:** Keep any existing `RaidMapDefinitionDto` constructor signature(s) used by `RaidLayoutPlanner` and Slice 2B tests intact by adding an overload or default empty `TacticalFixtures` array.

---

## Build note — 2026-11-17

**Result:** green

### Tasks done

- Added `TacticalFixtureKind` (`WireFenceBreach = 0`, `LockedDoorBreach = 1`, `ExteriorPe8Target = 2`, `InteriorThermiteTarget = 3`), `TacticalFixtureState`, `TacticalFixture`, `SoldierInteraction.Breaching`, `SimEvent.BreachOpened`, covert `SupplyKind` cases (`Ammo22Lr`, `Ammo9mm`, `SmokeGrenades`, `ThermiteCharges`, `DelayPe8Charges`, `ClaymoreMines`), `SimulationState.TacticalFixtures`, and `RaidMapDefinition.TacticalFixtures` in `Domain.fs`.
- Created `Sabotage.fs` (wired into `StayBehind.Core.fsproj` after `Grenades.fs`) with `2.0s` breach channel rules gated on `BoltCutters` (`WireFenceBreach`) / `PryBar` (`LockedDoorBreach`) and covert-bundle `ArmouryStock` raid-resolution helpers (`foldArmouryAfterRaid`, `shouldUnpackPocketToHideout`).
- Wired `OrderInteract` breach validation in `SimulationCommands.fs`, breach approach movement in `SimulationSoldiers.fs`, `Breaching` countdown/cancellation and silent `BreachOpened` emission in `SimulationInteractions.fs`, and `TacticalFixtures` threading in `SimulationPresets.fs`, `Simulation.fs`, and `OperationRaidFold.fs` (keeping `OperationRaidFold.fs` at `714` lines).
- Seeded covert stash bundles at indices `2+` of `loot-barn` and `3+` of `loot-pharmacy-backroom` in `Logistics.fs`, added `Light` vs. `Heavy` covert classification, in-raid `.22 LR` / `9mm` webbing top-up, and covert side-pouch bergen carry so existing `4`-slot bulk bergen contracts remain intact.
- Updated `Acoustics.assignDefaultCampaignPatrolArmour` in `Acoustics.fs` to guarantee designated flank-lookout slots (`patrol-4`, `sweep-4`, `sweep-5`, and `lookout` IDs, including chunk-prefixed IDs) are `IsArmoured = false` in both `Bivouac` and `VillageSweep` while core regulars and QRF waves remain `IsArmoured = true`.
- Projected `TacticalFixtureSnapshotDto`, `TacticalFixtureStateKind`, `TacticalFixtureAnchorDto`, `SimulationSnapshotDto.TacticalFixtures` (preserving 43-arg overload), `SoldierSnapshotDto.IsBreaching`, `SimEventKind.BreachOpened`, and backwards-compatible 14-arg + 15-arg `RaidMapDefinitionDto` struct constructors across `InteropSimulationDtos.fs`, `InteropSimulationSnapshotDto.fs`, `InteropSnapshotMapping.fs`, and `InteropSimulationConfigs.fs`.

### Tests added

- `tests/StayBehind.Core.Tests/QuietBreachAndStashesTests.fs`:
  - `QuietBreachAndStashesTests.Interact_gates_wire_and_door_breaches_on_BoltCutters_and_PryBar_and_completes_silently_without_QRF`
  - `QuietBreachAndStashesTests.Covert_stash_bundles_seed_in_locked_containers_and_fold_into_ArmouryStock_under_750_lines`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` -> `Passed!  - Failed:     0, Passed:   260, Skipped:     0, Total:   260, Duration: 354 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Converted `RaidMapDefinitionDto` from an F# record struct to an explicit `[<Struct>]` with both a 15-parameter primary constructor (carrying `TacticalFixtures`) and a 14-parameter overload (defaulting `TacticalFixtures` to `Array.empty`) because F# record types prohibit additional constructors (`FS0896`) while `RaidLayoutPlanner.cs` invokes the 14-arg constructor; updated the 3 F# test call sites (`OperationSiteManifestTests.fs`, `LoadoutArmouryTests.fs`, `RaidMapContractsTests.fs`) and 4 `RaidMapDefinition` record literals (`ThreatAudioAndQrfHudTests.fs`, `QrfWaveSpawningTests.fs`, `CorpseDiscoveryTests.fs`, `OperationSiteManifestTests.fs`) accordingly.
- Treated covert stash bundles (`Ammo22Lr`, `Ammo9mm`, `SmokeGrenades`, `ThermiteCharges`, `DelayPe8Charges`, `ClaymoreMines`) as compact bergen pouch items when `CarryingBergen = true` (while still enforcing single-pocket `Light`-only rules in Fighting Order) so adding 3 covert bundles to `loot-barn` and `loot-pharmacy-backroom` preserves single-pass container emptying and `BergenSlotCapacity = 4` bulk-item assertions in `HideoutArmouryTests` and `ScavengingLogisticsTests`.

### Follow-ups

- Epic 02 wires C# `ChunkAnchorNode`, `ChunkDescriptor`, `RaidLayoutPlanner`, `SpatialSensorService`, `CommandController`, `CombatAudioPresenter.CovertCues.cs`, `LootInteractablePresenter`, `TacticalHud`, `HideoutScreenController`, `RaidSceneAssembler`, and `FogOfWarRenderer` to these `TacticalFixture` contracts.
- Epic 03 authors physical wire-fence and locked-door breach geometry on `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` and verifies runtime navmesh re-baking headlessly in `RaidHost.tscn`.

### Tooling / Invariant candidates

- **F# `[<Struct>]` DTO Constructor Overloads:** When a C#-consumed `[<Struct>]` DTO in `StayBehind.Core` needs a backwards-compatible constructor overload (while remaining usable as `Nullable<TDto>` in C#), define it as an explicit `[<Struct>] type TDto(...)` with `new(...)` overloads rather than an F# record (`FS0896` forbids extra constructors on records).

---

## Review — 2026-11-17

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `QuietBreachAndStashesTests.Interact_gates_wire_and_door_breaches_on_BoltCutters_and_PryBar_and_completes_silently_without_QRF` |
| AC-2 | yes | `QuietBreachAndStashesTests.Covert_stash_bundles_seed_in_locked_containers_and_fold_into_ArmouryStock_under_750_lines` |
| AC-3 | yes | `QuietBreachAndStashesTests.Covert_stash_bundles_seed_in_locked_containers_and_fold_into_ArmouryStock_under_750_lines` |
| AC-4 | yes | `QuietBreachAndStashesTests.Interact_gates_wire_and_door_breaches_on_BoltCutters_and_PryBar_and_completes_silently_without_QRF`, `QuietBreachAndStashesTests.Covert_stash_bundles_seed_in_locked_containers_and_fold_into_ArmouryStock_under_750_lines` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
