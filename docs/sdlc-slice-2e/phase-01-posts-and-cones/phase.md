# Phase 01 — Stationary Bivouac Posts, Narrow Cones & Ground Concealment

**Goal:** Extract `AiVision.fs` and `SimulationPatrolTuning.fs`, hold all `Bivouac` POI sentries stationary and warm at their posts while leaving `VillageSweep` patrols walking loops, narrow forward/peripheral cones with slower awareness buildup, apply `0.25x` ground concealment to both prone operators and corpses, and remove passive corpse check-in timers.

## Scope

- Pure F# patrol tuning & movement (`src/StayBehind.Core/SimulationPatrolTuning.fs`, `SimulationPresets.fs`, `SimulationPatrolModes.fs`, `StayBehind.Core.fsproj`).
- Pure F# vision cone geometry, awareness gain rates, corpse detection range, and check-in timer retirement (`src/StayBehind.Core/AiVision.fs`, `Ai.fs`, `Logistics.fs`, `SimulationCorpseAlert.fs`).
- Thin C# sightline sensor envelope sync for undiscovered corpses (`src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs`).
- Automated xUnit verification and intentional updates to superseded Slice 1/2B/2D expectations (`tests/StayBehind.Core.Tests/`).

## Done criteria

1. **DC-1** — In any `PatrolGoalKind.Bivouac` scenario or low-alert Parish sortie (`ParishAlert < 40`), every unalerted POI sentry (campfire warmers and outer post lookouts across Farmstead, Roadside Relay, and Russian Garrison) holds stationary at its `PostAnchor` (`HasMoveTarget = false`, zero off-screen walking footstep cues) until alerted, while `PatrolGoalKind.VillageSweep` and `PatrolGoalKind.WaypointPatrol` patrols continue walking their waypoint loops.
2. **DC-2** — Enemy vision cones classify `Forward` at `cos >= 0.70` (`~90°` arc), `Peripheral` at `0.25 <= cos < 0.70` (`~150°` arc, `0.55x` range), and `RearClose` within `1.5m`, leaving approaches at `cos < 0.25` beyond `1.5m` in `VisionConeBand.Blind` (`Awareness` gain `= 0.0`).
3. **DC-3** — Enemy awareness gain slows across stances and distances—eliminating sub-`0.1s` instant standing snaps and requiring `>= 3.5s` of continuous forward-cone exposure to fully alert (`Awareness = 1.0`) against a prone operator at mid-range—while `NightClock` dawn light continues scaling sight range only without altering cone angles or awareness gain rates.
4. **DC-4** — Undiscovered corpses (`LootNodeKind.Corpse`) apply the `0.25x` ground-concealment range multiplier (`Ai.CorpseDetectionRangeMultiplier = 0.25f`) in both `SimulationCorpseAlert` and `SpatialSensorService.SelectUndiscoveredCorpseSightlinePairs`, so an unalerted sentry with `28m` clear sight range spots a corpse inside cone LOS at `<= 7.0m` (`<= 3.85m` peripheral) and ignores corpses at `10.0m+`.
5. **DC-5** — Silent kills create corpse nodes with `CheckInRemainingSeconds = None`, and stepping `60+` seconds with an undiscovered corpse emits zero `CheckInMissed` events and keeps QRF `Dormant` while retaining `SimEventKind.CheckInMissed` for C# switch/reflection compatibility.
6. **DC-6** — Extracted modules (`AiVision.fs`, `SimulationPatrolTuning.fs`) stay under `400` lines, touched existing files (`SimulationPresets.fs`, `Ai.fs`, `SpatialSensorService.Sightlines.cs`) stay below `600` lines, and `StayBehind.Core` retains zero `GodotSharp` references.

## Not in this phase

- Per-sentry *walk → inspect → cover/crouch → radio* state machine (`PatrolAlarmPhase`) and `"sfx_radio_call"` audio cue (Phase 02).
- Retiring `QrfWave`'s `patrolConfirmedThisStep` or adding `QrfDispatchOrigin` incident-site holding (Phase 02).
- Local unseen one-shot lethality for `Investigating` / `IsArmoured` targets and `~5.5m` / cone-LOS close-huddle instant alert (Phase 03).

## Epics

1. `epic-01-static-bivouac-posts.md` — Extract `SimulationPatrolTuning.fs` and hold all unalerted `Bivouac` POI sentries stationary at their posts while preserving `VillageSweep` loops and lookout armour flags.
2. `epic-02-cones-and-concealment.md` — Extract `AiVision.fs`, narrow vision cones, slow spotting buildup, apply `0.25x` corpse ground concealment in F# and C#, and remove passive 40s corpse check-in timers.

(Epic 02 edits `StayBehind.Core.fsproj` after Epic 01, so run sequentially: Epic 01 → Epic 02.)

## Risks

- `ParishSessionAndPlannerTests` and `Acoustics.assignDefaultCampaignPatrolArmour` expect `IsCampfireWarmer = true` only on campfire warmers (`patrol-1..3`), so outer `Bivouac` sentries must stay stationary via `PatrolGoalKind.Bivouac` post-holding rather than flipping `IsCampfireWarmer = true`.
- `PatrolGoalsTests`, `OffScreenThreatAudioTests`, `PatrolAwarenessShockTests`, `CorpseDiscoveryTests`, and `LocalAlertsAndParishQrfTests` assert the old `Bivouac` pacing, wide `139°`/`209°` cones, `2.5m` rear proximity, `1.0x` corpse sight range, and `40s` `CheckInMissed` timer; each owning epic updates those exact tests deliberately.
