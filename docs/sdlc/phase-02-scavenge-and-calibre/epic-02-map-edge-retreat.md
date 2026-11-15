# Epic 02 — Map-Edge Fighting-Order Retreat

**Phase:** 02 Scavenging, Bergens, and Calibre Scarcity
**Goal:** Add Fighting-Order map-edge emergency retreat (`OrderRetreatMapEdge` / `OrderRetreatSquad`, hotkey `R`, `RetreatedMapEdge` outcome + HUD banner) forfeiting bergens and bulk haul while preserving `1` light `PocketItem` per survivor.
**Done criteria covered:** DC-4, DC-8

## Behaviour

After this epic, when a raid goes loud or cached bergens are cut off, the player can press `R` (`OrderRetreatSquad`) or issue `OrderRetreatMapEdge` to abort the raid down the southern sunken-lane map edge (`Vec3(0.0f, 0.0f, 25.5f)`). Ordering a map-edge retreat immediately drops any still-worn bergens on the spot (`CarryingBergen = false`) so the squad sprints in Fighting Order to the map edge. Once every mobile (`Hp > 0`) soldier enters the southern map-edge retreat zone (`Z >= 24.5`), the raid ends in `RetreatedMapEdge(retreated, lost)`: surviving mobile squadmates escape with their equipped rifles, personal ammo, and `1` light `PocketItem` each, while cached/dropped bergens, all `CachedBergenLoot` / `CarriedBergenLoot`, and any unrevived `0`-HP casualties are permanently lost, and `TacticalHud` presents the retreat summary banner with a `RETURN TO HIDEOUT` button.

## Acceptance criteria

- **AC-1** — Given an `InProgress` raid (`AllowOpenExtraction = true`), when `OrderRetreatSquad` or `OrderRetreatMapEdge(actorId)` is stepped, mobile (`Hp > 0`) retreating soldiers drop any worn bergens (`CarryingBergen = false`, forfeiting `CarriedBergenLoot`), cancel any active search interaction, transition to `Standing`, `IsSprinting = true` (clamped by stamina), and `ActiveOrder = RetreatMapEdge`, while `SpatialSensorService` steers `OrderKind.RetreatMapEdge` toward the walkable southern lane exit (`Vec3(0.0f, 0.0f, 25.5f)`).
- **AC-2** — Given at least one living soldier in `ActiveOrder = RetreatMapEdge`, when all mobile (`Hp > 0`) soldiers reach the southern map-edge retreat zone (`Z >= 24.5f` within `4.5m` of the lane exit), `Simulation.step` resolves `Outcome = RetreatedMapEdge(retreated, lost)` and emits `SquadRetreatedMapEdge(retreated, lost)` without requiring `BergenCache = CachedAt _` or `IsPatrolRouted = true`.
- **AC-3** — Given `Outcome = RetreatedMapEdge(retreated, lost)` where soldiers had `CachedBergenLoot`, `CarriedBergenLoot`, `PocketItem`s, and an unrevived `0`-HP squadmate, `Operation.resolveRaid` marks `lost` soldiers `IsDead = true`, carries over `retreated` survivors' `Hp`, `RevivedCap`, and `PocketItem`s, and permanently discards all `CachedBergenLoot` and dropped bergen haul.
- **AC-4** — Given `CommandController.cs`, `TacticalHud.tscn`, and `TacticalHud.cs`, pressing `R` during an active raid enqueues `PlayerCommandDto.RetreatSquad()`, and `MissionOutcomeKind.Retreated` displays a retreat outcome banner (`SQUAD RETREATED — BERGENS LOST`) with a clickable `RETURN TO HIDEOUT` button when `OperationSession.IsOperationActive` is `true` while keeping `mouse_filter = 2` on all non-button controls.

## Tests

- `MapEdgeRetreatTests.OrderRetreatSquad_and_OrderRetreatMapEdge_drop_bergens_and_resolve_RetreatedMapEdge_at_south_lane_exit` — proves `AC-1` and `AC-2`.
- `MapEdgeRetreatTests.RetreatedMapEdge_preserves_survivor_PocketItem_while_forfeiting_CachedBergenLoot_CarriedBergenLoot_and_downed_casualties` — proves `AC-3`.
- `MapEdgeRetreatTests.CommandController_R_hotkey_and_TacticalHud_retreat_banner_route_back_to_HideoutScreen` — proves `AC-4` and preserves `Victory(extracted, lost)` compatibility (`DC-8`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/MapEdgeRetreatTests.fs`

## Out of scope

`QRF = 0:00` countdown scatter (`Phase 03`), broken-patrol off-map runners (`Phase 03`), finite `5.56mm` / `5.45mm` ammo consumption (`Epic 03`), and `HideoutScreen` rifle swap controls (`Epic 04`).

## Notes

- Keep `MissionOutcome.Victory of extracted: ActorId list * lost: ActorId list` unchanged and add `RetreatedMapEdge of retreated: ActorId list * lost: ActorId list` (`MissionOutcomeKind.Retreated = 3`) so existing `ExtractionVictoryTests` and `RaidRoundtripTests` remain 100% compatible.
- `NavigationMesh_farmstead` extends along the southern sunken lane to `Z = 26.97` around `X = 0`; placing the retreat target at `Vec3(0.0f, 0.0f, 25.5f)` keeps navmesh pathfinding completely inside baked walkable polygons.
