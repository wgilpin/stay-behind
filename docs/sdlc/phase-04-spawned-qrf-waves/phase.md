# Phase 04 — Spawned QRF Combat Waves

**Goal:** Split `ThreatAudioPresenter.cs` (`< 750` lines) and replace `QRF = 0:00` teleport-scatter with spawned Russian QRF combat waves entering at `QrfEntryAnchor`s and sweeping back toward the woodland withdrawal corridor.

## Scope

Extracts QRF state transitions out of `Simulation.fs` (`749` lines) into a dedicated pure-F# `QrfWave.fs` module (`< 750` lines across all `StayBehind.Core` files), replacing `QRF = 0:00` teleport-scatter on woodland-base raids with `QrfWaveState` (`Dormant | Countdown | WaveActive`), spawned `"patrol-qrf-w*"` (`IsQrfMember = true`) pursuer squads entering from `QrfEntryAnchors` with escalating follow-up waves, corridor pursuit steering, non-routing QRF discipline, and `OperationRaidFold` alert scaling; splits `ThreatAudioPresenter.cs` (`803` lines) below `750` lines while wiring `SimEventKind.QrfWaveSpawned` across `SimulationHost`, 3D `ThreatCues` arrival audio, and `TacticalHud` (`QRF: WAVE N [NEXT MM:SS]`); and adds withdrawal-corridor `QrfEntryAnchor`s to `HedgerowLaneChunk.tscn` with end-to-end Godot 4.7 multi-chunk pursuit verification.

## Done criteria

1. **DC-1** — `QrfWave.fs` extracts QRF countdown and wave transitions out of `Simulation.fs` so `Simulation.fs`, `QrfWave.fs`, `InteropSimulationSnapshotDto.fs`, and every `.fs` file in `StayBehind.Core` stay strictly `< 750` lines, introducing `QrfWaveState` (`Dormant | Countdown | WaveActive`), `PatrolMemberState.IsQrfMember`, and `SimEvent.QrfWaveSpawned(waveIndex, spawnedCount, entryPosition)` (`SimEventKind.QrfWaveSpawned`). *(Epic 01)*
2. **DC-2** — On woodland-base raids carrying `QrfEntryAnchors` (`BaseEntrance.IsSome && not (List.isEmpty QrfEntryAnchors)`), reaching `QrfRemainingSeconds = 0.0f` never triggers `ScatteredByQrf`; instead it transitions to `WaveActive(1, nextWaveSeconds)` (`45..60s` scaled by `ParishAlert`), spawns Wave 1 (`"patrol-qrf-w1-*"` with `IsQrfMember = true`, `Awareness = 1.0f`) at `QrfEntryAnchors`, and emits `QrfWaveSpawned`, with subsequent `nextWaveSeconds = 0.0f` expiries spawning escalating follow-up waves (`Wave 2+`, capped at `<= 14` total living active enemies). *(Epic 01)*
3. **DC-3** — Spawned QRF pursuers (`IsQrfMember = true`) sweep from their entry anchor through last-known threat positions toward the squad's withdrawal corridor (`BaseEntranceZone` approach), never rout or flee off-map as `RunningOffMap` runners, never skew original garrison patrol runner-break counts, and add `+5` `ParishAlert` per spawned wave in `OperationRaidFold` (while QRF proximity/LOS at extraction feeds `BaseExposureSummary` compromise). *(Epic 01)*
4. **DC-4** — `ThreatAudioPresenter.cs` (`803` lines) is split into `< 750`-line `partial` files preserving all `OffScreenThreatAudioTests` source and reflection contracts, plays spatial 3D threat cues on `SimEventKind.QrfWaveSpawned` alongside unseen QRF footsteps/gunfire, and `SimulationHost` + `TacticalHud` present `QRF: WAVE N [NEXT MM:SS]` and `QRF WAVE N DEPLOYED — BREAK CONTACT TO WOODS!` during `WaveActive`. *(Epic 02)*
5. **DC-5** — `Scenes/Chunks/HedgerowLaneChunk.tscn` authors walkable flank `QrfEntryAnchor` markers (`qrf-lane-west`, `qrf-lane-east`) so `farmstead_route.json` and `roadside_relay_route.json` expose both POI-edge and withdrawal-corridor QRF entry points that project cleanly onto the baked runtime `NavigationMesh` (`ADR 0003`) and steer spawned `PatrolActor` QRF waves across chunk seams toward the squad. *(Epic 03)*
6. **DC-6** — Launching the desktop game into stitched `Farmstead` or `Roadside Relay`, triggering `QRF` via gunfire or `Comms Relay` rigging, and letting the `QRF` timer reach `00:00` spawns live Russian QRF waves (updating `TacticalHud` to `QRF WAVE 1 DEPLOYED — BREAK CONTACT TO WOODS!` with zero teleport-scatter), forcing physical withdrawal down `HedgerowLane` into `WOODLAND BASE` to extract. *(Epic 03)*
7. **DC-7** — Legacy Slice 2A scenarios without woodland `BaseEntrance` / `QrfEntryAnchors` (`QrfScatterTests.fs`), standalone `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn` boots, `StayBehind.Core` engine-free purity (`zero` `"Godot"` substrings), zero `BoxMesh`, `< 750` lines across all `.fs` and split `.cs` files, and `PlayerCommandKind = 14` remain green across the full `StayBehind.Core.Tests` suite. *(Epic 01, Epic 02, Epic 03)*

## Not in this phase

Splitting `AmbienceAndUiAudioPresenter.cs` (`Phase 05`), firefight suppression (`Phase 05`), and thrown grenades or widening `PlayerCommandKind` (`Phase 05`).

## Epics

1. `epic-01-qrf-wave-spawning-and-pursuit.md` — Extract `QrfWave.fs` (`Simulation.fs < 750` lines), implement `QrfWaveState` arrival/escalation waves, non-routing corridor pursuit AI, `OperationRaidFold` wave alert scaling, and `Interop` DTOs (`DC-1`, `DC-2`, `DC-3`, `DC-7`).
2. `epic-02-threat-audio-split-and-qrf-hud.md` — Split `ThreatAudioPresenter.cs` (`< 750` lines) and wire `SimEventKind.QrfWaveSpawned` + `WaveActive` status across `SimulationHost`, 3D `ThreatCues` arrival audio, and `TacticalHud` (`DC-4`, `DC-7`).
3. `epic-03-corridor-qrf-anchors-and-verification.md` — Add withdrawal-corridor `QrfEntryAnchor`s to `HedgerowLaneChunk.tscn` and prove end-to-end multi-chunk QRF wave spawning, seam navigation, and woodland break-contact extraction in Godot 4.7 (`DC-5`, `DC-6`, `DC-7`).

Independence: Epics run sequentially (`epic-01` → `epic-02` → `epic-03`) because `epic-02` binds `SimEventKind.QrfWaveSpawned` and `QrfWaveState` snapshot fields introduced in `epic-01`, and `epic-03` verifies the full stitched 3D loop across both.

## Risks

- **`Simulation.fs` (`749` lines) & `InteropSimulationSnapshotDto.fs` (`718` lines) line-limit ceiling:** `OperationSiteManifestTests` enforces `< 750` lines across every `.fs` file in `src/StayBehind.Core/`. Move existing QRF logic out of `Simulation.fs` into `QrfWave.fs` first, and place new QRF snapshot enums/structs in `InteropSimulationDtos.fs` (or extract legacy snapshot constructor shims) so `InteropSimulationSnapshotDto.fs` stays well below `750` lines.
- **Actor ID prefix in `ThreatAudioPresenter` (`"patrol-*"`):** `ThreatAudioPresenter.ResolveDistantPatrolShotCueKeys` filters enemy gunfire by `actorId.StartsWith("patrol-")`. Prefix all spawned QRF actor IDs with `"patrol-qrf-w{wave}-{index}"` so footsteps, distant gunfire, `ActorPresenter`, and `FogOfWarRenderer` work seamlessly without special cases.
- **Legacy `QrfScatterTests.fs` compatibility:** `QrfScatterTests.fs` exercises `Operation.beginRaid` (`BaseEntrance = None`, `QrfEntryAnchors = []`) and asserts `ScatteredByQrf` at `0:00`. Gate spawned-wave replacement on `state.BaseEntrance.IsSome && not (List.isEmpty state.QrfEntryAnchors)` so all Slice 2A scatter tests stay green while every Slice 2B stitched route uses spawned QRF waves.
