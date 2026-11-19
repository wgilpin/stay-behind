# Phase 03 — Russian Garrison Compound, Localised Alerts & 8-Man QRF

**Goal:** Split `QrfWave.fs`, author `RussianGarrisonPoiChunk.tscn` on the opposite parish fringe (`>= 150m` from `WoodlandBase`), scope gunfire/blast alerts locally by distance, and march `8`-man body-armoured QRF waves (`MaxLivingActiveEnemies = 20`) physically down the roads from the Garrison gate.

## Scope

- **Pure F# (`src/StayBehind.Core/`):** Split `QrfWave.fs` (`590L` → `QrfPursuer.fs` + `QrfWave.fs`) and `ParishGenerator.fs` (`459L` → `ParishCottages.fs` + `ParishGenerator.fs`, closing `ISS-19`), seed `russian_garrison_poi:loot-*` containers, scope loud gunshots, blasts (`GrenadeDetonated`, `ClaymoreDetonated`, `FixtureDestroyed`), `CheckInMissed`, and patrol fallback/runner triggers locally (`<= 85.0f` or matching `<instanceId>:` prefix) on parish raids (`SiteId = "parish_sector"`), and dispatch `8`-man body-armoured QRF waves (`ParishMaxLivingActiveEnemies = 20`, `ParishBaseQrfSeconds = 25.0f`) exclusively from `GarrisonQrfAnchor` while preserving legacy non-parish behaviour.
- **Interop & C# Planner/Bridge (`src/StayBehind.Core/Interop*.fs`, `src/StayBehind/Scripts/World/ParishLayoutPlanner.cs`):** Expose `GarrisonQrfAnchor` on `RaidMapDefinitionDto` (preserving existing constructor overloads), resolve the transformed Garrison gate `QrfEntryAnchor` and Garrison fixtures/containers/patrols in `ParishLayoutPlanner`, and verify `8`-man QRF audio/HUD/presenter contracts.
- **Godot Garrison Chunk & Scene Assembly (`src/StayBehind/Scenes/Chunks/RussianGarrisonPoiChunk.tscn`, `ParishSceneAssembler.cs`):** Author `RussianGarrisonPoiChunk.tscn` (`60m × 60m` compound `>= 150m` opposite `WoodlandBase`, road-facing gate `QrfEntryAnchor`, perimeter `WireFenceBreach`, enterable HQ with `>= 2.35m × >= 1.4m` doorway + `LockedDoorBreach`, `garrison-fuel-depot` thermite target, `garrison-hq-dump` PE8 target, armoured sentries, `occupation_id` fortifications, zero `BoxMesh`), register it as required in `ParishSceneAssembler`, and verify headlessly in `RaidHost.tscn`.

## Done criteria

1. **DC-1:** `QrfWave.fs` and `ParishGenerator.fs` (`ISS-19`) are split into cohesive modules strictly below `450` lines each (`QrfPursuer.fs` + `QrfWave.fs`; `ParishCottages.fs` + `ParishGenerator.fs`) while keeping `QrfWave.fs` and all existing `QrfWaveSpawningTests` and `CorridorQrfVerificationTests` contracts green.
2. **DC-2:** On parish raids (`SiteId = "parish_sector"`), loud gunshots (`LoudUnsuppressed`), explosive blasts, missed check-ins (`CheckInMissed`), and patrol fallback/runner triggers affect only sentries within `ParishLocalAlertRadiusMeters` (`85.0f`) or sharing the same `<instanceId>:` POI prefix—leaving sentries at POIs `> 85m` away `Patrolling` at their posts—while non-parish raids retain map-wide propagation unchanged.
3. **DC-3:** On parish raids, triggering QRF starts a `25.0f`-second Garrison muster countdown (vs. `120.0f` on legacy raids) and spawns `8`-man body-armoured QRF sections (`desiredCount = 8`, `IsArmoured = true`, `8` distinct staggered offsets, capped by `ParishMaxLivingActiveEnemies = 20`) from `GarrisonQrfAnchor`, marching physically toward the contact hint so arrival ETA scales with real distance from the Garrison gate.
4. **DC-4:** `ParishGenerator.seedPersistentContainers` seeds `russian_garrison_poi:loot-*` containers, `RaidMapDefinitionDto` projects `GarrisonQrfAnchor` (keeping existing constructor overloads), and `ParishLayoutPlanner.Plan` binds `RussianGarrison` patrols, containers, sabotage/breach fixtures, and gate `GarrisonQrfAnchor` without breaking legacy 3-descriptor planner tests.
5. **DC-5:** `RussianGarrisonPoiChunk.tscn` defines a `60m × 60m` fortified compound with a road-facing gate `QrfEntryAnchor`, `1` `WireFenceBreach`, an enterable HQ building (`>= 2.35m × >= 1.4m` doorway + `LockedDoorBreach` + `metadata/chunk_id`), `garrison-fuel-depot` (`InteriorThermiteTarget`) and `garrison-hq-dump` (`ExteriorPe8Target`) fixtures, armoured sentry spawns, `>= 2` `LootAnchor`s, `metadata/occupation_id` tags on Russian structures/vehicles/wire, and zero `BoxMesh`.
6. **DC-6:** Headless Godot `RaidHost.tscn` assembly on a seeded Parish operation places `RussianGarrisonPoiChunk` `>= 150m` from `WoodlandBase`, hides its `occupation_id` fortifications in Day-1 dimmed fog outside LOS, bakes continuous `NavigationServer3D.map_get_path` routes from the Garrison gate down the parish road to `Farmstead`, `RoadsideRelay`, and the woodland OB standoff ring (plus into the HQ interior and across the breached wire), and marches a spawned `8`-man armoured QRF section out of the Garrison gate while distant `Farmstead` sentries remain at their posts.

## Not in this phase

- Shared `28`-troop `GarrisonReserve` depletion across days (Phase 04).
- Comms (`+35s` delay), Fuel (`8 → 4`, slower), and Garrison HQ (`-10` reserve) sabotage multipliers, `0`-troop sector victory, or `100%` OB bunker destruction (Phase 04).

## Epics

Epics run sequentially (`01 → 02 → 03`); Epic 02 exposes Epic 01's `GarrisonQrfAnchor` and Garrison container/fixture contracts through `Interop` and `ParishLayoutPlanner`, and Epic 03 mounts `RussianGarrisonPoiChunk.tscn` onto Epic 01–02's runtime hooks.

1. `epic-01-local-alerts-qrf.md` — Split `QrfWave.fs` and `ParishGenerator.fs` (`ISS-19`), scope parish gunshot/blast/check-in/fallback alerts locally (`<= 85m`), and dispatch `8`-man armoured QRF waves (`MaxLivingActiveEnemies = 20`, `25s` muster) from `GarrisonQrfAnchor` (`DC-1`, `DC-2`, `DC-3`, `DC-4`).
2. `epic-02-garrison-planner-bridge.md` — Project `GarrisonQrfAnchor` through `Interop` / `RaidMapDefinitionDto`, bind `RussianGarrison` anchors/fixtures in `ParishLayoutPlanner`, and verify `8`-man QRF audio/HUD/presenter wiring (`DC-3`, `DC-4`).
3. `epic-03-russian-garrison-scene.md` — Author `RussianGarrisonPoiChunk.tscn`, register it as required in `ParishSceneAssembler`, and verify Garrison navmesh, occupation hiding, and physical `8`-man road march headlessly in `RaidHost.tscn` (`DC-4`, `DC-5`, `DC-6`).

## Risks

- **Legacy `QrfWaveSpawningTests` invariants (`3..4` wave size, `<= 14` cap, multi-anchor rotation):** `QrfWaveSpawningTests` asserts `3..4` QRF members, `<= 14` active enemies, and Wave 2 rotating to a secondary `QrfEntryAnchor` on non-parish `SimulationState` fixtures. Epic 01 gates `8`-man wave size, `20`-enemy cap, `25s` muster countdown, and exclusive `GarrisonQrfAnchor` selection strictly on `ParishIds.isParishSiteId state.SiteId` so every legacy suite passes unchanged.
- **8-man spawn clustering at the Garrison gate:** Spawning `8` `0.5m`-radius `PatrolMemberState` actors inside a narrow gate collar can clip walls if offsets are wide. Epic 01 arranges `parishWaveStaggerOffsets` in a `2 × 4` road-column formation (`±1.1m` X, `0.0m..-4.8m` along road axis) and Epic 03 verifies all `8` spawn points sit cleanly on baked road navmesh outside gate pillars.
