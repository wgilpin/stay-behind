# Phase 02 — Pre-War Town Fog, Occupation Recce & Field Stashes

**Goal:** Split `FogOfWarRenderer.cs`, pre-fill `_exploredGrid = 1.0f` on parish maps while gating `occupation_only` props/crates behind live LOS and persistent `DiscoveredOccupationIds`, persist open breaches/wrecked fixtures and Fighting-Order `FieldStashes`, and add enterable `ScavengeCottageChunk`s.

## Scope

- **Pure F# (`src/StayBehind.Core/`):** Split `OperationRaidFold.fs` by extracting `ParishFold.fs` (`ISS-16`); persist and re-hydrate `ParishSectorState.FixtureStates` (`Open` breaches and `DestroyedSilent` / `DestroyedBlast` wreckage, resolving active `DelayArmed` PE8 fixtures off-map on extraction), `FieldStashes` (converting Fighting-Order `CachedAt` bergen drops outside `BaseEntranceZone` into persistent world `FieldStash` loot nodes instead of forfeiting them), and `DiscoveredOccupationIds`; extend `ParishGenerator.fs` to place `2–3` non-overlapping `20m × 20m` `scavenge_cottage_poi` lots beside parish roads with seeded containers; expose `OpenBreachIds`, `DestroyedFixtureIds`, and `DiscoveredOccupationIds` through `Interop`.
- **C# Fog, Visibility & CoreBridge (`src/StayBehind/Scripts/Presentation/`, `CoreBridge/`, `World/`):** Refactor `FogOfWarRenderer.cs` (`703L`) and `FogOfWarRenderer.StaticBake.cs` (`604L`) below `600` lines while preserving all source-scanned tokens, fix direct `OptionModule` usage in `OperationSession.cs` (`ISS-17`), pre-fill `_exploredGrid = 1.0f` on parish maps (`0.0f` on legacy maps), and gate `metadata/occupation_id` props, containers/stashes, and tactical fixtures via `OccupationVisibilityController` + `LootInteractablePresenter` until live LOS (`IsVisibleAt`) or `DiscoveredOccupationIds` membership.
- **Godot Chunks & Scene Assembly (`src/StayBehind/Scenes/Chunks/`, `Scenes/Maps/RaidHost.tscn`, `ParishSceneAssembler.cs`):** Author `ScavengeCottageChunk.tscn` (`20m × 20m` enterable cottage with `>= 2.35m × >= 1.4m` doorway clearance, cutaway occlusion support, pried back-door breach, loot anchors, zero `BoxMesh`), tag post-invasion props on `FarmsteadPoiChunk.tscn` and `RoadsideRelayPoiChunk.tscn` with `metadata/occupation_id`, pre-open persisted `OpenBreachIds` during `ParishSceneAssembler` assembly, and verify headlessly in `RaidHost.tscn`.

## Done criteria

1. **DC-1:** `OperationRaidFold.fs` is split below `500` lines by extracting parish fold logic into `ParishFold.fs` (`ISS-16`), and across parish sorties `beginRaidWithMap` and `resolveRaid` persist and re-hydrate `FixtureStates` (`Open` wire/door breaches, `DestroyedSilent`, and `DestroyedBlast`, resolving active `DelayArmed` PE8 timers to `DestroyedBlast` on extraction) so cut wire, pried doors, and wrecked targets persist onto subsequent days.
2. **DC-2:** Extracting from a parish sortie in Fighting Order while `BergenCache = CachedAt pos` outside `BaseEntranceZone` converts `CachedBergenLoot` into a persistent `FieldStash` container at `pos` inside `ParishSectorState.FieldStashes` instead of forfeiting it, re-hydrates non-empty `FieldStashes` into `SimulationState.LootNodes` on later sorties, drops emptied `FieldStashes` on fold, and starts the next sortie with squadmates carrying empty bergens.
3. **DC-3:** `ParishGenerator.generate` places `2–3` non-overlapping `20m × 20m` `scavenge_cottage_poi` instances (`scavenge_cottage_01..03`) beside parish roads with full clearance from roads, `60m` POIs, and BUA shells, and seeds namespaced scavenge containers (`scavenge_cottage_0N:loot-*`) into `ParishSectorState.PersistentContainers`.
4. **DC-4:** Every `FogOfWarRenderer*.cs` partial file stays strictly below `600` lines while preserving all existing source-scanned tokens (and `OperationSession.cs` removes `Microsoft.FSharp.Core` `OptionModule` per `ISS-17`); parish maps initialize `_exploredGrid = 1.0f` across all cells on frame `0` (`GetExploredAt == 1.0f` before observer movement while `GetVisibilityAt == 0.0f` outside sight range), whereas non-parish maps keep `_exploredGrid = 0.0f`.
5. **DC-5:** On parish maps, `metadata/occupation_id` props, dynamic `LootInteractablePresenter` containers/stashes, and tactical fixtures stay hidden (`Visible = false`) until their `(X, Z)` enters live squad/drone visibility (`IsVisibleAt`) or `DiscoveredOccupationIds`, and newly observed IDs persist across raid folds in `ParishSectorState.DiscoveredOccupationIds` so spotted installations remain visible in dimmed fog on subsequent days.
6. **DC-6:** `ScavengeCottageChunk.tscn` provides a `20m × 20m` enterable cottage with `>= 2.35m × >= 1.4m` doorway clearance, cutaway occlusion support, a locked door breach, two loot anchors, and zero `BoxMesh`; headless Godot `RaidHost.tscn` assembly mounts the `2–3` cottages with valid interior `NavigationServer3D.map_get_path` routes, pre-fills Day-1 explored fog, hides distant undiscovered occupation props/containers until observed, and pre-opens persisted `Open` breaches on Day-2 assembly.

## Not in this phase

- `RussianGarrisonPoiChunk.tscn`, localised POI alert scoping, or `8`-man armoured QRF waves (Phase 03).
- Shared `28`-troop `GarrisonReserve` depletion, Comms/Fuel/HQ sabotage multipliers, `0`-troop sector victory, or `100%` OB bunker destruction (Phase 04).

## Epics

Epics run sequentially (`01 → 02 → 03`); Epic 02 builds on Epic 01's `ParishFold` / `Interop` discovery and pre-opened breach contracts, and Epic 03 mounts `ScavengeCottageChunk.tscn` and occupation metadata onto Epic 01–02's runtime hooks.

1. `epic-01-parish-persistence-stashes.md` — Extract `ParishFold.fs` (`ISS-16`), persist parish breaches/wreckage, Fighting-Order `FieldStashes`, and `DiscoveredOccupationIds`, and seed `2–3` `20m × 20m` scavenge cottages in `ParishGenerator` (`DC-1`, `DC-2`, `DC-3`).
2. `epic-02-prewar-fog-recce.md` — Split `FogOfWarRenderer*.cs` (`< 600L`), fix `ISS-17`, pre-fill Day-1 parish `_exploredGrid = 1.0f`, and gate occupation props/containers/fixtures behind live LOS and `DiscoveredOccupationIds` (`DC-4`, `DC-5`).
3. `epic-03-scavenge-cottage-scenes.md` — Author `ScavengeCottageChunk.tscn`, tag POI occupation props, wire `ParishSceneAssembler` pre-opened breaches + Day-1 fog/visibility in `RaidHost.tscn`, and verify headlessly (`DC-3`, `DC-5`, `DC-6`).

## Risks

- **Exact-path regex scans on `FogOfWarRenderer.cs`:** `ShadersAtmosphereTests`, `LeopardCrawlTests`, `CrouchWalkPresentationTests`, and `PatrolRunnersTests` assert 22 tokens/method signatures directly inside `FogOfWarRenderer.cs` (`Apply`, `UpdateFogTexture`, `_Process`, `EnsureStaticOcclusionBaked`, `HasGridLos(`, `GetSightlineEyeHeight`, etc.). Epic 02 keeps those signatures in `FogOfWarRenderer.cs` while extracting overlay/material binding, parish pre-explored grid helpers, and static-bake sub-helpers so all `FogOfWarRenderer*.cs` files sit `< 600` lines.
- **`20m × 20m` vs. `60m × 60m` footprint handling in `ParishGenerator`:** `ParishGenerator.makePoi` currently assumes a fixed `30m` half-extent (`60m × 60m`). Epic 01 generalizes `makePoiWithHalfExtent` (`10m` half-extent for `scavenge_cottage_poi`) so cottages tuck cleanly beside country roads without overlapping `60m` POIs or BUA shells.
