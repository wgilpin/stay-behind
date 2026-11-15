# Epic 01 — Timed Scavenging and Bergen Hauling

**Phase:** 02 Scavenging, Bergens, and Calibre Scarcity
**Goal:** Build `Logistics.fs` pocket/bergen haul rules, timed container and downed-corpse `OrderInteract` + `OrderRetrieveBergens` in `Simulation.fs`/`Interop.fs`, `LootInteractablePresenter.cs`, `CommandController` right-click looting, and `TacticalHud` search/haul readouts while keeping Slice 1 contracts intact.
**Done criteria covered:** DC-1, DC-2, DC-3, DC-8

## Behaviour

After this epic, campaign raids on `FarmsteadSlice1` spawn searchable supply containers across the farmyard (`Rations`, `Fuel`, `Meds`, and `Batteries`) and spawn a searchable corpse marker (`Ammo545` + `Rifle545`) whenever a Russian patrol soldier drops to `0` HP. Right-clicking a container or downed corpse orders the selected soldier to move within interaction range and run a deterministic timed search bar (cancelled if the soldier moves, changes stance, or takes damage). Soldiers wearing bergens (`CarryingBergen = true`) pack heavy and light bundles into `CarriedBergenLoot`, whereas soldiers in Fighting Order (`CarryingBergen = false`) can carry at most `1` light `PocketItem` and leave heavy bundles behind. Caching bergens (`B`) transfers all worn `CarriedBergenLoot` into `CachedBergenLoot`, and pressing `G` near cached bergens deposits held `PocketItem`s into the stash or re-shoulders the squad's bergens.

## Acceptance criteria

- **AC-1** — Given `Logistics.fs` and `Domain.fs`, `SupplyKind` classifies `Meds`, `Batteries`, `Ammo556`, `Ammo545`, and `RelayCodes` as light and `Rations`, `Fuel`, `Rifle545`, and `DemoParts` as heavy; a soldier with `CarryingBergen = false` accepts at most `1` light `PocketItem` and rejects heavy bundles, whereas a soldier with `CarryingBergen = true` packs light and heavy bundles into `CarriedBergenLoot` up to bergen slot capacity (`4` bundles per bergen).
- **AC-2** — Given a `SimulationState` where soldiers hold `CarriedBergenLoot` and/or `PocketItem`, when `OrderCacheBergens` executes, all `CarriedBergenLoot` transfers into `SimulationState.CachedBergenLoot` while `BergenCache` remains `CachedAt pos`; when `OrderRetrieveBergens(actorId)` executes within `DefaultExtractionRadius` of `CachedAt pos`, any soldier `PocketItem` deposits into `CachedBergenLoot` (if bergens remain cached) or living soldiers within range re-shoulder bergens (`CarryingBergen = true`, `BergenCache = Uncached`) carrying the stored haul.
- **AC-3** — Given a campaign raid on `FarmsteadSlice1` (`SeedRaidLoot = true`), initial `LootNodes` contain 4 walkable yard/barn containers seeded deterministically with mixed `Rations`, `Fuel`, `Meds`, and `Batteries`, and reducing any `PatrolMemberState` from `Hp > 0` to `Hp = 0` spawns a `Corpse` `LootNode` at that patrol member's position containing `Ammo545` and `Rifle545`.
- **AC-4** — Given a living soldier ordered via `OrderInteract(actorId, lootNodeId)`, `SpatialSensorService` steers `OrderKind.Interact` to the `LootNode` position; once within `DefaultInteractRadius` (`2.2m`), `ActiveInteraction` ticks down (`~2.5s` container / `~2.0s` corpse), transfers compatible bundles into the soldier's bergen or pocket on completion (leaving uncarried bundles in the node), and cancels immediately with zero transfer if the soldier receives a move/attack/stance command or takes HP damage.
- **AC-5** — Given `FarmsteadSlice1.tscn`, `LootInteractablePresenter.cs`, `CommandController.cs`, `ActorPresenter.cs`, and `TacticalHud`, non-empty `LootNodes` render layer-32 (`Interactables`) colliders with `metadata/loot_node_id` without adding any `BoxMesh` to `FarmsteadSlice1.tscn`, right-clicking a `loot_node_id` collider enqueues `PlayerCommandDto.Interact`, pressing `G` enqueues `RetrieveBergens`, `ActorPresenter.PresentBergenStash` honors `snapshot.CanExtract`, and `TacticalHud` renders search progress and pocket/bergen/stash haul counts while keeping `mouse_filter = 2` on all non-button nodes.

## Tests

- `ScavengingLogisticsTests.Logistics_classifies_light_vs_heavy_bundles_and_enforces_FightingOrder_single_pocket_vs_bergen_capacity` — proves `AC-1`.
- `ScavengingLogisticsTests.Caching_and_retrieving_bergens_transfers_CarriedBergenLoot_and_PocketItem_into_CachedBergenLoot_without_breaking_CachedAt` — proves `AC-2`.
- `ScavengingLogisticsTests.Campaign_Farmstead_seeds_containers_and_downed_patrol_spawns_corpse_with_545_rifle_and_ammo` — proves `AC-3`.
- `ScavengingLogisticsTests.Timed_OrderInteract_transfers_compatible_loot_after_duration_and_cancels_on_move_stance_or_damage` — proves `AC-4`.
- `ScavengingLogisticsTests.FarmsteadSlice1_LootInteractablePresenter_CommandController_and_TacticalHud_wire_layer32_loot_without_BoxMesh_or_mouse_filter_regressions` — proves `AC-5`.
- `ScavengingLogisticsTests.Standalone_Slice1_scenarios_preserve_CachedAt_Victory_and_unlimited_ammo_defaults` — proves `DC-8` backwards compatibility alongside existing Slice 1 suites.

## Files

- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Logistics.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/ScavengingLogisticsTests.fs`

## Out of scope

Map-edge emergency retreats (`Epic 02`), finite `5.56mm`/`5.45mm` round consumption and `OperationState` supply folding (`Epic 03`), and `HideoutScreen` stockpile / rifle calibre swapping (`Epic 04`).

## Notes

- Keep `type BergenCacheState = Uncached | CachedAt of position: Vec3` unchanged in `Domain.fs` so `BergenCachingTests` and `ExtractionVictoryTests` compile and pass untouched; store cached bundles on `SimulationState.CachedBergenLoot: SupplyBundle list`.
- Place the 4 `FarmsteadSlice1` container coordinates on verified walkable `NavigationMesh_farmstead` ground clear of building shells and `CoverGridMap` walls—e.g. barn interior `(8.5, 0.0, -15.5)`, shed south apron `(-3.0, 0.0, -6.6)`, west yard `(-8.0, 0.0, -9.5)`, and east yard `(12.2, 0.0, -10.5)`.
- Never write `"GodotSharp"` or `"open Godot"` anywhere in `src/StayBehind.Core/*.fs` (even in comments), never add `BoxMesh` to `FarmsteadSlice1.tscn`, and set `mouse_filter = 2` on every non-button node added to `TacticalHud.tscn`.

---

## Build note — 2026-11-15

**Result:** green

### Tasks done

- Added `NodeId` to `src/StayBehind.Core/Primitives.fs` and added `SupplyKind`, `SupplyWeightClass`, `SupplyBundle`, `LootNodeKind`, `LootNode`, `SoldierInteraction`, `ActiveOrder.Interact`, `PlayerCommand.OrderInteract` / `OrderRetrieveBergens`, `SimEvent.LootCollected` / `BergensRetrieved`, and `ScenarioConfig.SeedRaidLoot` to `src/StayBehind.Core/Domain.fs` while keeping `BergenCacheState` (`Uncached | CachedAt of Vec3`) and `MissionOutcome.Victory` unchanged.
- Created `src/StayBehind.Core/Logistics.fs` (registered in `StayBehind.Core.fsproj`) implementing light/heavy bundle classification, Fighting Order 1-light-pocket vs. Bergen 4-slot packing, bergen caching/depositing/retrieval at `CachedAt pos`, deterministic 4-container Farmstead seeding, and downed-patrol `Ammo545` + `Rifle545` corpse spawning.
- Updated `src/StayBehind.Core/Simulation.fs`, `src/StayBehind.Core/Operation.fs`, and `src/StayBehind.Core/Interop.fs` to wire `OrderInteract` steering/countdown/cancellation (move/attack/stance/damage), corpse loot node creation on patrol downs, `OrderRetrieveBergens`, `SeedRaidLoot = true` for `Operation.beginRaid`, `SeedRaidLoot = false` for standalone Slice 1 scenarios, and DTO/snapshot extensions (`SupplyBundleDto`, `LootNodeSnapshotDto`, `OrderKind.Interact`, `PlayerCommandKind.Interact`/`RetrieveBergens`, `SimEventKind.LootCollected`/`BergensRetrieved`).
- Created `src/StayBehind/Scripts/Presentation/LootInteractablePresenter.cs` (using `CylinderMesh`, layer-32 `Interactables`, and `metadata/loot_node_id`) and wired it into `src/StayBehind/Scenes/Maps/FarmsteadSlice1.tscn` with zero `BoxMesh`.
- Updated `SpatialSensorService.cs` (`InteractablesLayer` + `OrderKind.Interact` nav steer), `CommandController.cs` (right-click `loot_node_id` -> `PlayerCommandDto.Interact`, `G` -> `HandleRetrieveBergens` before `HandleGroundDrone`), `ActorPresenter.cs` (`[SEARCH]` suffix + `FormatBergenStashText` honoring `snapshot.CanExtract`), `AmbienceAndUiAudioPresenter.cs` (`Interact` / `RetrieveBergens` UI cues), `TacticalHud.tscn` (`StashLootLabel`, `SelectedPocketLabel`, `SelectedBergenLootLabel`, `SelectedSearchLabel`, `SelectedSearchBar` with `mouse_filter = 2`), and `TacticalHud.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/ScavengingLogisticsTests.fs`:
  - `Logistics_classifies_light_vs_heavy_bundles_and_enforces_FightingOrder_single_pocket_vs_bergen_capacity`
  - `Caching_and_retrieving_bergens_transfers_CarriedBergenLoot_and_PocketItem_into_CachedBergenLoot_without_breaking_CachedAt`
  - `Campaign_Farmstead_seeds_containers_and_downed_patrol_spawns_corpse_with_545_rifle_and_ammo`
  - `Timed_OrderInteract_transfers_compatible_loot_after_duration_and_cancels_on_move_stance_or_damage`
  - `FarmsteadSlice1_LootInteractablePresenter_CommandController_and_TacticalHud_wire_layer32_loot_without_BoxMesh_or_mouse_filter_regressions`
  - `Standalone_Slice1_scenarios_preserve_CachedAt_Victory_and_unlimited_ammo_defaults`

### Suite result

- `/usr/local/share/dotnet/dotnet build src/StayBehind/StayBehind.csproj` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` -> `Passed!  - Failed:     0, Passed:   132, Skipped:     0, Total:   132, Duration: 162 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Added `NodeId` strongly typed wrapper to `src/StayBehind.Core/Primitives.fs` to match `ActorId` conventions.
- Extended `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs` and updated the `PlayerCommandKind` enum count assertion (11 -> 13) in `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs` so UI audio cue tests remain exhaustive across the new `Interact` and `RetrieveBergens` command kinds.
- Left `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` untouched because existing `CurrentSnapshot`, `SnapshotChanged`, and `StepEventsDispatched` already propagate all updated snapshot/event DTOs.

### Follow-ups

None.

---

## Review — 2026-11-15

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ScavengingLogisticsTests.Logistics_classifies_light_vs_heavy_bundles_and_enforces_FightingOrder_single_pocket_vs_bergen_capacity` |
| AC-2 | yes | `ScavengingLogisticsTests.Caching_and_retrieving_bergens_transfers_CarriedBergenLoot_and_PocketItem_into_CachedBergenLoot_without_breaking_CachedAt` |
| AC-3 | yes | `ScavengingLogisticsTests.Campaign_Farmstead_seeds_containers_and_downed_patrol_spawns_corpse_with_545_rifle_and_ammo` |
| AC-4 | yes | `ScavengingLogisticsTests.Timed_OrderInteract_transfers_compatible_loot_after_duration_and_cancels_on_move_stance_or_damage` |
| AC-5 | yes | `ScavengingLogisticsTests.FarmsteadSlice1_LootInteractablePresenter_CommandController_and_TacticalHud_wire_layer32_loot_without_BoxMesh_or_mouse_filter_regressions` |

### Drift

- `docs/sdlc/architecture.md` lines 77–78 describe `BergenCacheState` carrying `StoredLoot` and `Searching(NodeId, remaining)`; `Domain.fs` keeps `BergenCacheState = Uncached | CachedAt of Vec3` (storing loot on `SimulationState.CachedBergenLoot` for Slice 1 compatibility) and adds `totalSeconds` to `Searching` (`doc out of date`).

### Findings

- `src/StayBehind.Core/Logistics.fs` lines 115–131 (`retrieveOrDepositAtCache`, low): when re-shouldering cached bergens, if `cachedLoot.Length` exceeds the total `BergenSlotCapacity` (`4` slots each) of living soldiers within `DefaultExtractionRadius`, `left` overflow bundles are dropped while `BergenCache` resets to `Uncached`.
- `src/StayBehind/Scripts/Input/CommandController.cs` lines 686–696 (info): right-clicking an already-emptied `loot_node_id` collider before the node visually despawns returns `false` instead of falling through to a ground move order.

### Follow-ups

- Preserve uncarried overflow bundles in `CachedBergenLoot` (or keep `CachedAt`) when fewer soldiers are in range than cached slots require in `Logistics.retrieveOrDepositAtCache`.
- Update `docs/sdlc/architecture.md` lines 77–78 to match `SimulationState.CachedBergenLoot` and `Searching(nodeId, remainingSeconds, totalSeconds)`.
