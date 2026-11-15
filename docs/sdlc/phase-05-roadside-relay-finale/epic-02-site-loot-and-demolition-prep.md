# Epic 02 — Split Site Loot Pools and Demolition Prep

**Phase:** 05 Roadside Pharmacy and Comms Relay Finale
**Goal:** Split asymmetric site loot pools across `Farmstead` (food/fuel/codes/parts) and `RoadsideRelay` (pharmacy meds/batteries/parts), persist container depletion per site in `OperationState.Sites`, and surface site intel plus `DEMO PARTS` / `RELAY CODES` readiness on `HideoutScreen`.
**Done criteria covered:** DC-2, DC-6, DC-7

## Behaviour

After this epic, each raid site has a distinct logistical profile tracked persistently in `OperationState.Sites`: `Farmstead` supplies `Rations`, `Fuel`, `RelayCodes` (`Light`), and workshop `DemoParts` (`Heavy`), whereas `RoadsideRelay` concentrates `Meds` and `Batteries` inside the cutaway pharmacy plus `DemoParts` at the relay engineering cache. Containers searched on Day 1 stay depleted if the squad returns to the same site on Day 3, while uncollected bundles remain behind—and `HideoutScreen` shows each site's remaining loot profile alongside `DEMO PARTS: X/1 | RELAY CODES: Y/1` sabotage readiness.

## Acceptance criteria

- **AC-1** — Given `Logistics.fs` and `Operation.fs`, `Farmstead` seeds `4` containers (`loot-barn`: `Rations` + `Meds`; `loot-shed`: `Fuel` + `Batteries`; `loot-west-yard`: `Rations` + `1x RelayCodes`; `loot-east-yard`: `Fuel` + `1x DemoParts`), preserving Phase 02's 4-node count, coordinates, and `loot-barn`/`loot-shed` bundle contracts while making `Farmstead` rich in `Rations`/`Fuel` and the source of `RelayCodes`.
- **AC-2** — Given `Logistics.seedRoadsideRelayContainers`, `RoadsideRelay` seeds `4` containers (`loot-pharmacy-dispensary` and `loot-pharmacy-backroom` inside the cutaway pharmacy with `Meds` and `Batteries`, plus `loot-roadside-van` and `loot-relay-cabinet` with `Batteries` and `1x DemoParts`), and every container position projects `<= 0.6m` XZ onto baked `NavigationMesh_roadside_relay` triangles.
- **AC-3** — Given `OperationState.Sites` (`Map<RaidSiteId, SiteIntelState>`), `Operation.beginRaid` populates `SimulationState.LootNodes` from `op.Sites.[op.TargetSite]`, and `Operation.resolveRaid` persists the updated non-`Corpse` container `LootNode`s back into `op.Sites.[ raidSite ]` so emptied containers stay empty on subsequent raids to that site while unsearched or partially searched containers retain their remaining items (and raiding `RoadsideRelay` leaves `Farmstead`'s containers untouched).
- **AC-4** — Given `Interop.fs`, `HideoutScreen.tscn`, and `HideoutScreenController.cs`, `OperationSnapshotDto` and `HideoutViewModel` expose `DemolitionParts`, `RelayCodes`, `IsDemolitionReady` (`DemolitionParts >= 1 && RelayCodes >= 1`), and remaining container/supply intel for the selected `TargetSite`, rendered cleanly on `HideoutScreen` with `mouse_filter = 2` on all non-button controls.

## Tests

- `SiteLootDemolitionPrepTests.Sites_seed_asymmetric_Farmstead_and_RoadsideRelay_loot_pools_with_walkable_RoadsideRelay_nodes` — proves `AC-1` and `AC-2`.
- `SiteLootDemolitionPrepTests.ResolveRaid_persists_per_site_container_depletion_across_visits_and_folds_DemoParts_and_RelayCodes` — proves `AC-3`.
- `SiteLootDemolitionPrepTests.HideoutScreen_displays_site_loot_intel_and_DemolitionParts_RelayCodes_readiness` — proves `AC-4` and `DC-7`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Logistics.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/SiteLootDemolitionPrepTests.fs`

## Out of scope

`LootNodeKind.CommsRelay` rigging interaction, immediate `QRF` trigger on rigging, and `OperationVictory` (`Epic 03`).

## Notes

- Keep `loot-barn` (`[ Rations; Meds ]`) and `loot-shed` (`[ Fuel; Batteries ]`) first-light-item ordering intact on `Farmstead` so `ScavengingLogisticsTests` and `HideoutArmouryTests` pass with zero edits.
- Remember `RelayCodes` is `Light` (can be carried out in Fighting-Order `PocketItem` or a bergen) whereas `DemoParts` is `Heavy` (requires wearing a bergen or loading into `CachedBergenLoot` and extracting via `Victory`).
