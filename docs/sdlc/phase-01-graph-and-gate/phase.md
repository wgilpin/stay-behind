# Phase 01 — Causal Graph & Headworks Gate

**Goal:** Generate the seeded 4-tier `AND`/`OR` sabotage graph with a 7-night operational clock, enforce the Night 1 Bunker Headworks physical state gate, and allow completing a vector via POI leverage pickups and fixtures to unlock and destroy the Headworks.

## Scope

- Pure F# `SabotageGraphTypes.fs` and `SabotageGraph.fs` in `StayBehind.Core`: 4-tier `AND`/`OR` DAG, guaranteed non-burnable fallback vector, `isGraphSolvable` invariant, 7-night operational countdown (`OperationalClockTotalNights = 7`, `ParishMaxDays = 7`), and `ParishRuntimeModifiers` projection.
- `ParishTypes.fs`, `Operation.fs`, and `OperationHideout.fs`: attach `SabotageGraphState` to `ParishSectorState` on `createNewParishWithSeed` and tick the 7-night countdown in hideout day transitions while leaving `Parish = None` legacy operations untouched.
- `Domain.fs`, `SabotageFixtures.fs`, `ParishFold.fs`, and `OperationRaidFold.fs`: project `ParishRuntimeModifiers` into `SimulationState`, block `pe8`/`thermite` on the Bunker Headworks (`russian_garrison_poi:garrison-hq-dump`) while `IsHeadworksVulnerable = false` (emitting `HeadworksGateBlocked`), fold collected POI leverage pickups and fixture sabotage into graph nodes, and award `OperationVictory` on Headworks destruction + living extraction.
- `InteropSabotageGraphDtos.fs`, `InteropSimulationSnapshotDto.fs`, `InteropSnapshotMapping.fs`, `Interop.fs`, `SimulationHost`, `TacticalHud`, and `HideoutScreenController.Parish.cs`: expose `GetSabotageGraphSnapshot` and `IsHeadworksVulnerable`, emit `HeadworksGateBlocked`, and surface Headworks gate/destruction status in HUD & hideout text without `.tscn` edits or `BoxMesh`.

## Done criteria

- **DC-1:** `Operation.createNewParishWithSeed` generates a deterministic 4-tier `AND`/`OR` `SabotageGraphState` whose node/POI bindings vary across seeds and whose `isGraphSolvable` invariant remains true even when every burnable node is marked `Burned`.
- **DC-2:** New parish operations run on a 7-night operational countdown (`MaxDays = 7`, `OperationalClockTotalNights = 7`); advancing past Night 7 without destroying the Bunker Headworks resolves the campaign to `OperationDefeat`, while legacy `Parish = None` campaigns keep existing behaviour.
- **DC-3:** On Night 1 (and whenever `IsHeadworksVulnerable = false`), attempting to plant `pe8` or `thermite` on the Bunker Headworks (`russian_garrison_poi:garrison-hq-dump`) is rejected without consuming charges, leaves the fixture `Intact`, and emits `SimEvent.HeadworksGateBlocked`.
- **DC-4:** Searching graph-bound POI containers or sabotaging graph-bound POI fixtures in a living-extraction raid folds those nodes to `Prepared` in `SabotageGraph` and unlocks a `HeadworksVector` (`IsHeadworksVulnerable = true`) for subsequent sorties once all `AND` prerequisites of that vector are `Prepared`.
- **DC-5:** When `IsHeadworksVulnerable = true`, destroying the Bunker Headworks (in-raid blast/thermite or off-map armed demolition) and extracting with living soldiers awards `OperationOutcome.OperationVictory`, whereas extracting with `GarrisonReserve = 0` while the Headworks remains intact no longer grants early parish victory.
- **DC-6:** `Interop.GetSabotageGraphSnapshot` and `SimulationSnapshotDto.IsHeadworksVulnerable` surface accurate graph/gate state, `SimulationHost` forwards `HeadworksGateBlocked`, and `TacticalHud` / `HideoutScreenController` format sealed, vulnerable, gate-blocked, and Headworks-destroyed status strings cleanly with zero `BoxMesh` regressions.

## Not in this phase

- Per-POI alert-hardening (buddy patrols, floodlights, lead burning) — Phase 02.
- Cross-POI systemic world mutations (feeder power darkening floodlights / opening diesel exhaust louvres) — Phase 02.
- Visual OB Corkboard UI panel (`CorkboardLayoutModel`, `ObCorkboardControl`, `HideoutScreenController.Corkboard.cs`) — Phase 03.
- Pre-sortie VHF QRF lure toggle — Phase 03.
- Persistent multi-night dormant staged charges — Phase 04.

## Epics

1. `epic-01-seeded-dag-clock.md` — Generate the seeded 4-tier `AND`/`OR` sabotage graph with a non-burnable fallback vector and enforce the 7-night operational countdown (`DC-1`, `DC-2`).
2. `epic-02-headworks-gate-victory.md` — Enforce the Night 1 Bunker Headworks gate, fold in-raid POI leverage pickups/fixtures to open vectors, and award victory on Headworks destruction (`DC-3`, `DC-4`, `DC-5`).
3. `epic-03-graph-interop-hud.md` — Expose `SabotageGraphSnapshotDto` and Headworks gate state through `Interop`, `SimulationHost`, `TacticalHud`, and `HideoutScreenController` (`DC-6`).

## Risks

- **Updating Slice 2C/2D Parish assertions:** Existing tests (`GarrisonAttritionAndObCoreTests`, `ParishHideoutAndHudBridgeTests`, `ParishFinaleEndToEndTests`, `NightClockTests`) pin `ParishMaxDays = 14` or `GarrisonReserve <= 0` victory. Epics 01–03 must update those parish-specific assertions intentionally while keeping all standalone (`Parish = None`) tests untouched.
- **File size caps (`AGENTS.md`):** `Domain.fs` (`540L`), `Simulation.fs` (`598L`), `InteropOperationDtos.fs` (`568L`), `InteropSimulationSnapshotDto.fs` (`518L`), and `OperationRaidFold.fs` (`494L`) are near the `600L` hard cap; new graph logic and DTOs must live in new `< 400L` modules (`SabotageGraphTypes.fs`, `SabotageGraph.fs`, `InteropSabotageGraphDtos.fs`).
