# Phase 02 — Sector Alert-Hardening & Systemic Couplings

**Goal:** Fold per-POI raid incidents (corpses, blasts, completed radio calls) into paired buddy patrols (`<= 3.0m`), powered procedural floodlights, and burned/rotated stealth leads, alongside cross-POI systemic couplings that physically alter target sites on subsequent nights.

## Scope

- Pure F# `ParishAlertHardening.fs` (`< 400L`) in `StayBehind.Core`: per-POI incident scoring (dead non-QRF patrol corpses, newly blasted fixtures, completed radio/QRF alarms), `SectorHardeningState` progression (`HardeningLevel` 0 -> 1 -> 2), compromised burnable lead burning with `isGraphSolvable` protection, and sloppy-abort reserve-attrition prevention.
- `SabotageGraphRuntime.fs`, `SabotageGraphTypes.fs`, `ParishGarrison.fs`, `ParishFold.fs`, and `AiVision.fs`: derive `ActiveCouplings` (`FeederPowerCut`, `FuelLineDisrupted`, `DieselLouvresOpen`), project `ActiveFloodlightPois`, `ActiveFloodlightZones`, and `HardenedBuddyPois` into `ParishRuntimeModifiers`, inject buddy-pair spawns (`<= 3.0m` lateral offset inside the `5.5m` close-huddle witness radius, respecting `ParishMaxLivingActiveEnemies = 20`), and apply local powered floodlight sight-range multipliers in `AiVision` (plus `SpatialSensorService.Sightlines.cs` raycast envelope bump).
- `InteropSabotageGraphDtos.fs`, `OperationSession.Parish.cs`, and `ParishSceneAssembler.Mutations.cs` (`< 400L`): expose `ActiveCouplings`, `ActiveFloodlightPois`, and `SectorHardening` on `SabotageGraphSnapshotDto`, spawn procedural floodlight poles + `SpotLight3D`s (omitted/darkened when `FeederPowerCut` is active), and attach/toggle the Bunker Headworks exhaust louvre (`metadata/diesel_louvres_open`, zero `.tscn` edits, zero `BoxMesh`).

## Done criteria

- **DC-1:** Leaving dead sentries, loud fixture blasts, or a completed radio/QRF alarm in a POI folds into `ParishSectorState.SectorHardening` (`HardeningLevel` 0 -> 1 -> 2, enabling `BuddyPairsEnabled` and `FloodlightsActive` and recording `LastIncidentNight`), while an untouched scrub or clean zero-incident sortie leaves that POI's hardening unchanged.
- **DC-2:** Reaching `HardeningLevel >= 2` in a POI marks burnable `PhysicalAccess` / `IntelLead` nodes bound to that POI as `Burned` while preserving `SabotageGraph.isGraphSolvable = true` via the non-burnable fallback vector; additionally, aborting or retreating from a sloppy raid with alerted POI incidents stops free permanent `GarrisonReserve` drain for those alerted POIs.
- **DC-3:** On subsequent sorties, POIs in `HardenedBuddyPois` deploy paired buddy sentries (`<poi>:<localId>-buddy` within `<= 3.0m` XZ of their partner, inside the `5.5m` close-huddle witness radius) via `ParishGarrison.deploySentriesForSortie`, keeping Day-1 unhardened mounted patrols `<= 12` and total deployed sentries within `ParishMaxLivingActiveEnemies` (`20`).
- **DC-4:** Powered floodlights (`FloodlightsActive && not (ActiveCouplings.Contains FeederPowerCut)`) boost `AiVision` soldier and corpse detection ranges inside those POI floodlight zones (with matching C# `SpatialSensorService.Sightlines` raycast envelope expansion), and sabotaging `sys-feeder-power` sets `FeederPowerCut` so floodlights darken on subsequent nights.
- **DC-5:** Sabotaging `sys-feeder-power` and `sys-motor-fuel` populates `FeederPowerCut`, `FuelLineDisrupted`, and `DieselLouvresOpen` in `SabotageGraph.ActiveCouplings`, and `Interop.GetSabotageGraphSnapshot` surfaces `ActiveCouplings`, `ActiveFloodlightPois`, and `SectorHardening` cleanly to C#.
- **DC-6:** `ParishSceneAssembler.Mutations.cs` spawns procedural floodlight poles + `SpotLight3D`s for powered hardened POIs (omitted/darkened when `FeederPowerCut` is active) and attaches/toggles the Bunker Headworks exhaust louvre (`metadata/diesel_louvres_open`) on `russian_garrison_poi/GarrisonProps/GarrisonHqDumpStack` with zero `.tscn` edits, zero `BoxMesh`es, and a passing headless Godot `--script` check.

## Not in this phase

- Visual OB Corkboard panel (`CorkboardLayoutModel`, `ObCorkboardControl`, `HideoutScreenController.Corkboard.cs`) — Phase 03.
- Pre-sortie VHF QRF lure toggle (`SetVhfLureArmed`) and relay VHF code unlock — Phase 03.
- Persistent multi-night dormant staged demolition charges and covert perimeter prep survival — Phase 04.

## Epics

1. `epic-01-hardening-incidents-burns.md` — Fold per-POI raid incidents into `SectorHardeningState`, burn compromised leads at lock-down while preserving graph solvability, and stop sloppy-abort reserve attrition (`DC-1`, `DC-2`).
2. `epic-02-buddy-pairs-floodlights-couplings.md` — Derive systemic couplings (`FeederPowerCut`, `FuelLineDisrupted`, `DieselLouvresOpen`), deploy buddy-pair sentries, boost `AiVision` + `SpatialSensorService` sight inside powered floodlight zones, and expose hardening/couplings on `SabotageGraphSnapshotDto` (`DC-3`, `DC-4`, `DC-5`).
3. `epic-03-world-mutations-headless.md` — Add `ParishSceneAssembler.Mutations.cs` for procedural floodlights and Headworks exhaust louvre state and verify in headless Godot `--script` (`DC-6`).

## Risks

- **Day-1 patrol capacity (`<= 12` mounted) & QRF headroom (`ParishMaxLivingActiveEnemies = 20`):** Buddy-pair deployment must only trigger on hardened POIs (`HardeningLevel >= 1`, never Day 1) and cap total mounted sentries so QRF waves still have room to spawn.
- **C# sightline raycast envelope (`SpatialSensorService.Sightlines.cs`):** If F# `AiVision` boosts detection range inside floodlights without expanding the C# raycast envelope, Godot will clip sightlines before F# sees them. Epic 02 keeps both sides in lockstep.
- **File size caps (`AGENTS.md`):** `ParishGarrison.fs` (`358L`), `ParishSceneAssembler.cs` (`370L`), `OperationSession.cs` (`396L`), and `SpatialSensorService.Sightlines.cs` (`481L`) are near or over the `400L` soft cap; new logic lives in `ParishAlertHardening.fs`, `ParishSceneAssembler.Mutations.cs`, `OperationSession.Parish.cs`, and `InteropSabotageGraphDtos.fs`.
