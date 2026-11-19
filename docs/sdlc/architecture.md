# Architecture — Stay-Behind UK (Slice 2E: Realistic Enemy Awareness & Patrol Behaviour)

## Goals

- Replace omniscient/timer-driven enemy awareness and telepathic alarms inside the pure-F# simulation core ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)) with strictly physical per-sentry perception: stationary `Bivouac` post discipline, narrower vision cones with slower spotting, prone-class (`0.25x`) corpse visibility, and zero missed check-in timers.
- Route all non-loud threat realisations (corpse discovery, close-huddle witness alert, and silent/suppressed visual contact before any unsuppressed shot is fired) through a per-sentry physical alarm chain (*walk over → inspect → realise → move to cover/crouch → radio transmission* with an audible radio call cue) that cancels cleanly if the caller is killed mid-transmission, and direct QRF to the call/incident location unless a living enemy currently spots the squad.
- Scope deliberate unseen one-shot lethality locally per target/group—including `Investigating` (`Awareness < 1.0`) and `IsArmoured` targets—while snapping mates within `~5.5m` or with active cone LOS to a shot/dropping comrade straight to `Awareness = 1.0` so tight groups require coordinated squad volleys.

## Constraints

- Solo developer on macOS Arm64; keep `net10.0` (SDK `10.0.404` in `global.json`), `/usr/local/share/dotnet/dotnet`, Godot `4.7.2-stable` .NET, Jolt Physics 3D, zero `GodotSharp` in `StayBehind.Core`, and zero new NuGet packages.
- Enforce the `400`-line soft / `600`-line hard file cap (`AGENTS.md`): `SimulationPresets.fs` (`596L`), `SimulationSoldiers.fs` (`594L`), `Simulation.fs` (`589L`), `CombatAudioPresenter.cs` (`564L`), `Ai.fs` (`521L`), and `SimulationPatrolAlert.fs` (`392L`) are at or near the cap and must have cohesive helpers extracted before adding new logic.
- Preserve existing test & reflection invariants: `PlayerCommandKind = 16` cases unchanged, zero `BoxMesh` anywhere, exact partial-file counts on `ThreatAudioPresenter*.cs` (`2`) and `AmbienceAndUiAudioPresenter*.cs` (`3`), trailing enum/DTO additions only (`SimEventKind.CheckInMissed` retained as an unused enum case for reflection/source-scan compatibility while adding `SimEventKind.RadioCallStarted`), managed `byte[]` PCM synthesis for procedural audio cues, and `docs/sdlc/issues.md` preserved in `docs/sdlc/`.

## Approaches considered

1. **Per-Sentry Physical Alarm State Machine (`PatrolAlarmPhase` DU on `PatrolMemberState`) + `QrfDispatchOrigin` on `SimulationState`:**
   Keep `PatrolPosture` (`Patrolling`, `Investigating`, `Engaging`, `FallingBack`, `Routing`, `RunningOffMap`, `EscapedOffMap`) intact for presenter/DTO compatibility, and add an internal F# `PatrolAlarmPhase` DU on `PatrolMemberState` (`NoAlarm` | `ApproachingCorpse` | `InspectingCorpse` | `SeekingRadioCover` | `TransmittingRadio`). Remove corpse `CheckInRemainingSeconds` ticking, global `SiteRadioConfirmRemainingSeconds`, and `QrfWave`'s instant `Awareness >= 1.0` QRF trigger (`patrolConfirmedThisStep`). QRF triggers *only* when a living sentry finishes `TransmittingRadio` or when a `LoudUnsuppressed` shot (including patrol return fire) / blast occurs, recording `QrfDispatchOrigin: Vec3 option` so QRF marches to and holds at the call/incident coordinates unless a living enemy currently has cone LOS on a squadmate.
   - *Trade-off:* Requires updating Slice 2B/2D corpse check-in and instant-alert xUnit tests, *but* eliminates every telepathic alarm path in one unified model, keeps `PatrolPostureKind` C# interop stable, and is 100% deterministic in millisecond pure-F# tests.
2. **Global Site-Level Multi-Stage Timer (`SimulationState` Counter):**
   Keep a single map-wide timer on `SimulationState` (extending `SiteRadioConfirmRemainingSeconds` from `6s` to `~15s`) whenever any corpse is seen or any guard alerts, cancelling only if all alerted witnesses across the entire map die.
   - *Trade-off:* Smaller diff in `Domain.fs`, *but* fails on the `180m × 240m` Parish map when two POIs have unrelated activity, cannot tie the radio call to a specific sentry moving into cover or emit a positional 3D/on-screen radio cue, and still teleports corpse discovery from max range without walking over.
3. **Godot SceneTree `Timer` / C# Presenter-Driven Inspection & Radio Logic:**
   Drive sentry inspection delays, cover movement, and radio call cancellation inside C# `ActorPresenter` / `SpatialSensorService` and push a `RadioCompleted` sensor flag into F#.
   - *Trade-off:* Easy to hook directly to audio nodes, *but* violates [ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md) by moving authoritative tactical rules into Godot C# scripts and makes fast headless xUnit verification impossible.

## Recommended approach

**Approach 1 — Per-Sentry Physical Alarm State Machine in pure F# + `QrfDispatchOrigin` incident routing + procedural radio call cue in `CombatAudioPresenter.CovertCues.cs`.** The deciding factor is keeping every perception, lethality, close-huddle, radio-interception, and QRF-routing rule 100% deterministic and testable in `StayBehind.Core` without breaking C# `PatrolPostureKind` presenter contracts or touching `.tscn` scenes.

- **Keep:** `SensorSnapshot` sightline/cover push boundary ([ADR 0001](file:///Users/will/projects/stay-behind/docs/adr/0001-fsharp-core-sensor-snapshot.md)), `NearbyCover` candidate probing in `SpatialSensorService.Cover.cs` (extending threat-position lookup so sentries in `SeekingRadioCover` also receive nearby cover candidates), `NightClock.sightMultiplierForLight` range-only dawn scaling, and existing acoustic hearing radii (`SubsonicSilent = 4m`, `MeleeSilent = 1.5m`, `SuppressedSupersonic = 32m`, `LoudUnsuppressed = ∞`).
- **Add:**
  - *Pure F# (`StayBehind.Core`, all `< 400L`):*
    - `AiVision.fs` (extracted from `Ai.fs`): tightened forward/peripheral vision cone thresholds, slower distance-and-stance awareness gain curve, and shared ground-concealment (`0.25x`) detection multiplier for both `SoldierStance.Prone` and `LootNodeKind.Corpse`.
    - `SimulationPatrolTuning.fs` (extracted from `SimulationPresets.fs`): keeps all `Bivouac` POI sentries stationary at their `PostAnchor` (`RestStance` / warm idle, zero waypoint pacing) while leaving `VillageSweep` patrols walking sweeping loops.
    - `SimulationAmbush.fs` (extracted from `SimulationSoldiers.fs` & `SimulationPatrolAlert.fs`): per-target unseen one-shot lethality (`Awareness < 1.0`, shooter unseen by target, deliberate non-sprinting/non-pinned shot -> `100` lethal damage regardless of `Investigating` or `IsArmoured`) + close-huddle witness escalation (any living mate within `~5.5m` of a shot/downed comrade or with active cone LOS to that comrade snaps immediately to `Awareness = 1.0` and enters `SeekingRadioCover`).
    - `SimulationRadioAlarm.fs` (replaces `CheckInMissed` / global `SiteRadioConfirmRemainingSeconds` logic in `SimulationCorpseAlert.fs`): steps per-sentry `ApproachingCorpse → InspectingCorpse → SeekingRadioCover → TransmittingRadio` (and routes silent/suppressed newly `Awareness = 1.0` sentries into `SeekingRadioCover → TransmittingRadio` when QRF is still `Dormant`), emitting `SimEvent.RadioCallStarted(callerId, pos)` when transmission starts and returning `Some callPos` only if the caller survives to `0.0s`.
  - *Audio & Interop (`StayBehind.Core` + `StayBehind`):*
    - Trailing `SimEvent.RadioCallStarted of actorId: ActorId * position: Vec3` mapped to trailing `SimEventKind.RadioCallStarted`, synthesised as `"sfx_radio_call"` (two-tone squelch + voice-band modulation) in `CombatAudioPresenter.CovertCues.cs` and routed in `CombatAudioPresenter.CueResolvers.cs`.
- **Change:**
  - `QrfWave.fs` & `QrfPursuer.fs`: remove `patrolConfirmedThisStep` instant QRF trigger; trigger QRF from `Dormant` only on completed radio call (`Some radioCallPos`) or loud gunshot/blast (`Some acousticOriginPos`), storing `QrfDispatchOrigin: Vec3 option` on `SimulationState`. Update `QrfPursuer` so QRF refreshes `KnownThreatPosition` whenever any living enemy has cone-visible LOS to a squadmate, otherwise marches to `QrfDispatchOrigin` and holds there on arrival—never telepathically falling back to `BaseEntrance.Center` or reading unspotted `Soldiers` coordinates.
- **Delete / Retire:**
  - Active corpse check-in countdown creation (`Logistics.createCorpseLootNodeForKill` sets `CheckInRemainingSeconds = None`) and `CheckInMissed` emission in `SimulationCorpseAlert.fs` (retaining the dead `SimEventKind.CheckInMissed` enum value solely for existing C# switch/reflection compatibility).
  - Map-wide `isAmbushVolleyEligible` lock (`AmbushAlertElapsedSeconds` no longer blocks unseen shots against unalerted/investigating targets).

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState`, `ParishSectorState`, and `SimulationState`)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Shape of the system

```text
stay-behind/
├── src/
│   ├── StayBehind.Core/                     # Pure F# (zero GodotSharp refs, <400L new/split modules)
│   │   ├── Domain.fs                        # + PatrolAlarmPhase DU, PatrolMemberState.AlarmPhase,
│   │   │                                    #   SimulationState.QrfDispatchOrigin, SimEvent.RadioCallStarted
│   │   ├── AiVision.fs, Ai.fs               # Narrower cones, slower spotting, 0.25x prone & corpse range
│   │   ├── SimulationPatrolTuning.fs        # Bivouac static/warm post hold vs. VillageSweep loops
│   │   ├── SimulationAmbush.fs              # Local unseen 1-shot kill (incl. Investigating/Armoured)
│   │   │                                    # + ~5.5m / cone-LOS close-huddle instant alert
│   │   ├── SimulationRadioAlarm.fs          # Walk -> inspect -> cover/crouch -> radio call + cancel on death
│   │   ├── QrfWave.fs, QrfPursuer.fs        # Acoustic/radio-only QRF trigger + call-origin vs. spotted pursuit
│   │   └── InteropEventDtos.fs, Interop*.fs # Trailing SimEventKind.RadioCallStarted + IsRadioCalling flag
│   └── StayBehind/
│       └── Scripts/
│           ├── Sensors/SpatialSensorService.Cover.cs        # Cover candidates for SeekingRadioCover sentries
│           └── Presentation/CombatAudioPresenter*.cs        # "sfx_radio_call" managed PCM16 cue on RadioCallStarted
└── tests/
    └── StayBehind.Core.Tests/               # Pure F# awareness/ambush/radio/QRF tests + audio reflection tests
```

- **Sightline & cover sensor seam (`SpatialSensorService` → `SensorSnapshot` → `AiVision` / `SimulationRadioAlarm`):** `SpatialSensorService.Sightlines.cs` continues pushing raw geometric LOS + distance pairs for soldiers and undiscovered corpses, while `AiVision` applies narrower cones (`Forward` narrowed from `~139°` to `~90°` via `cos >= 0.70`, `Peripheral` narrowed from `~209°` to `~150°` via `cos >= 0.25`, `RearClose` tightened to `1.5m`) and `0.25x` ground concealment for both prone operators and corpses. `SpatialSensorService.Cover.cs` supplies `NearbyCover` candidates whenever a sentry has a `KnownThreatPosition` or is in `SeekingRadioCover` (using the corpse/incident position as the threat vector when no shooter position is known).
- **Physical discovery → cover → radio → QRF seam (`SimulationRadioAlarm` → `QrfWave` → `QrfPursuer`):**
  1. Spotting an undiscovered corpse within `0.25x` cone range puts the observer into `ApproachingCorpse(corpseNodeId, corpsePos)` (`Posture = Investigating`, `MoveTarget = Some corpsePos`) without yet marking the corpse globally alarmed.
  2. Arriving within ` inspectRadius (~2.2m)` transitions to `InspectingCorpse(corpseNodeId, remSec ~1.8s)` (kneeling to check the body).
  3. Completing inspection marks `IsCorpseDiscovered = true`, sets `Awareness = 1.0`, alerts mates within `MateAlertRadius`, and transitions the discoverer to `SeekingRadioCover(targetCoverOpt, maxSeekRem ~3.0s)` (moving to aligned `NearbyCover`, or crouching in place immediately if none exists). Newly `Awareness = 1.0` sentries from close-huddle kills or silent/suppressed contact also enter `SeekingRadioCover` when QRF is `Dormant` (while still able to fight if an operator is in their weapon sights—firing a loud rifle immediately triggers acoustic QRF anyway).
  4. Reaching cover (or `maxSeekRem` expiry) transitions to `TransmittingRadio(remSec ~3.5s)` (kneeling/crouched in cover) and emits `RadioCallStarted(actorId, pos)` once so `CombatAudioPresenter` plays `"sfx_radio_call"`.
  5. If `Hp <= 0` at any point before `TransmittingRadio` hits `0.0s`, `AlarmPhase` resets to `NoAlarm` and no QRF call is sent. When `TransmittingRadio` completes (`<= 0.0s`), `QrfTriggered` fires with `QrfDispatchOrigin = Some callerPos`.

## Data

- **`PatrolAlarmPhase` (internal F# DU in `Domain.fs`):**
  - `NoAlarm`
  - `ApproachingCorpse of corpseId: NodeId * corpsePos: Vec3`
  - `InspectingCorpse of corpseId: NodeId * corpsePos: Vec3 * remainingSeconds: float32`
  - `SeekingRadioCover of anchorThreatPos: Vec3 * coverTarget: Vec3 option * remainingSeconds: float32`
  - `TransmittingRadio of callOrigin: Vec3 * remainingSeconds: float32`
- **`PatrolMemberState` additions (`Domain.fs`):**
  - `AlarmPhase: PatrolAlarmPhase` (defaults to `NoAlarm`)
- **`SimulationState` additions (`Domain.fs`):**
  - `QrfDispatchOrigin: Vec3 option` (set on `QrfTriggered` to the radio caller's position or loud shot/blast position; updated whenever any living enemy has cone-visible LOS to a squadmate; used by `QrfWave.spawnWave` and `QrfPursuer.stepQrfPursuer` instead of falling back to `BaseEntrance.Center`).
- **DTO additions (`InteropEventDtos.fs` / `InteropSimulationDtos.fs`):**
  - `SimEventKind.RadioCallStarted = 25` (appended after existing cases so integer values `0..24` never shift).
  - Optional trailing `HasRadioThreatPos: bool` / `RadioThreatPosition: Vec3` (or reuse `KnownThreatPosition` populated with the corpse/incident vector on `SeekingRadioCover`) so `SpatialSensorService.Cover.cs` collects cover candidates without breaking existing `PatrolMemberSnapshotDto` constructor overloads.

## Key decisions

- **Unified physical/acoustic QRF trigger over instant `Awareness >= 1.0` trigger:** Removing `patrolConfirmedThisStep` from `QrfWave.fs` ensures enemies never summon QRF telepathically; either a loud gunshot/explosion echoes across the parish or a living sentry physically completes `TransmittingRadio`.
- **`QrfDispatchOrigin` incident holding over `BaseEntrance` fallback:** Fixes the Slice 2B–2D leak where QRF marched toward the player's hidden woodland OB hatch whenever `KnownThreatPosition` cleared or a body was found without a spotted shooter. Standoff clamping around `BaseEntrance` still protects the hatch if the squad is actually spotted retreating to it.
- **Local unseen lethality (`Awareness < 1.0` + unseen by target) including `Investigating` and `IsArmoured`:** Replaces map-wide `isAmbushVolleyEligible` and `.22 LR` investigation chip-damage traps so stealth shots always reward positioning, while `~5.5m` / cone-LOS close-huddle escalation (`Awareness = 1.0`) prevents solo chain-plinking of grouped guards.
- **Reuse `KnownThreatPosition` for `SeekingRadioCover` cover queries & put `"sfx_radio_call"` on `CombatAudioPresenter.CovertCues.cs`:** Avoids changing `SpatialSensorService` physics layers and keeps `ThreatAudioPresenter*.cs` (`2` files) and `AmbienceAndUiAudioPresenter*.cs` (`3` files) at their test-enforced partial counts.
- **Scale & failure handling:** Single local player, `<= 20` active patrol/QRF actors per tick (`O(N)` per-tick state transitions in `< 0.05 ms`). If `SpatialSensorService` reports no `NearbyCover` within `8m` (open field/road) or nav steering stalls before arrival, `SeekingRadioCover`'s `maxSeekRem` (`~3.0s`, or `0.4s` immediate crouch when `coverTarget = None`) guarantees transition to `TransmittingRadio` so alarms never deadlock.

## Risks and spikes

- **No pre-phase spike required:** Nearby cover probing (`SpatialSensorService.Cover.cs`), corpse LOS raycasting (`SpatialSensorService.Sightlines.cs`), and procedural PCM16 cue synthesis (`CombatAudioPresenter.CovertCues.cs`) are already proven in production across Slices 2A–2D.
- **Legacy test assertions on `CheckInMissed`, `Bivouac` pacing, `.22 LR` `Investigating` chip damage, and instant `Engaging` QRF:** `CorpseDiscoveryTests`, `LocalAlertsAndParishQrfTests`, `AmbushLethalityAndAlertTests`, and `QrfWaveSpawningTests` contain explicit assertions for the superseded mechanics. Each phase's epic plan will enumerate and update those exact tests intentionally while keeping reflection/source-scan invariants (`SimEventKind.CheckInMissed` enum presence, file-line caps, partial counts) green.
- **F# compile-order couplings in `StayBehind.Core.fsproj`:** Splitting `AiVision.fs`, `SimulationPatrolTuning.fs`, `SimulationAmbush.fs`, and `SimulationRadioAlarm.fs` must strictly respect F# top-down file order (`AiVision.fs` before `Ai.fs`; `SimulationPatrolTuning.fs` right after `SimulationPresets.fs`; `SimulationAmbush.fs` and `SimulationRadioAlarm.fs` before `Simulation.fs`).

## Open questions

None.

## Exposure

Local only — no network or auth surface.
