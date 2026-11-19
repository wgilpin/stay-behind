# Phase 03 — Local Unseen First-Shot Lethality & Close-Huddle Protection

**Goal:** Extract `SimulationAmbush.fs`, replace map-wide `isAmbushVolleyEligible` so any deliberate unseen shot against an `Awareness < 1.0` enemy (including `Investigating` and `IsArmoured`) kills in one hit locally, and snap living mates within `~5.5m` or active cone LOS of a shot/dropping comrade straight to `Awareness = 1.0` (`SeekingRadioCover`).

## Scope

- Pure F# local unseen first-shot lethality & module extraction (`src/StayBehind.Core/SimulationAmbush.fs`, `SimulationSoldiers.fs`, `SimulationPatrolAlert.fs`, `Simulation.fs`, `StayBehind.Core.fsproj`).
- Pure F# close-huddle (`<= 5.5m`) and active cone-LOS witness escalation into `Awareness = 1.0` / `SeekingRadioCover` (`src/StayBehind.Core/SimulationAmbush.fs`, `Simulation.fs`).
- C# comrade sightline sensor seam for obstacle-occluded patrol-to-patrol LOS (`src/StayBehind/Scripts/Sensors/SpatialSensorService.Sightlines.cs`).
- Automated xUnit verification, reflection tests, and intentional updates to superseded Slice 2A/2B ambush & close-cluster tests (`tests/StayBehind.Core.Tests/`).

## Done criteria

1. **DC-1** — Any deliberate (non-sprinting, non-pinned) unseen shot against an unalerted (`Patrolling`) or `Investigating` (`Awareness < 1.0`) enemy—whether `IsArmoured = true` or `false`, across all weapons (`.22 LR`, `9mm`, `Suppressed556`, `Unsuppressed556`, `Ru545`, `DaggerFs`)—is a guaranteed `100`-damage one-shot kill.
2. **DC-2** — Unseen one-shot lethality is scoped locally per target rather than map-wide: after one patrol or POI has been combat-alerted (`Awareness = 1.0`, `Engaging`) for more than `0.4s`, an unseen deliberate shot against an unalerted or `Investigating` (`Awareness < 1.0`) sentry elsewhere on the map still kills in one hit (`100` damage), while shots against seen, sprinting, pinned, or already combat-alerted (`Awareness >= 1.0`) targets use standard combat accuracy and damage (including `.22 LR` `5`-damage torso armour deflection on `Engaging` armoured targets).
3. **DC-3** — When a patrol member is hit or downed by a soldier attack (including subsonic `.22 LR`, `9mm`, or `DaggerFs`), every living non-escaped/non-routing mate within `5.5m` XZ of the struck comrade snaps immediately to `Awareness = 1.0` (`Posture = Engaging`) and enters `SeekingRadioCover` on the same tick (when `EnableQrfTimer` is true and QRF is `Dormant`), anchoring `KnownThreatPosition` to the comrade's position rather than leaking an unseen shooter's position.
4. **DC-4** — When a patrol member is hit or downed beyond `5.5m` of a living mate, that mate snaps to `Awareness = 1.0` (`SeekingRadioCover`) if and only if the mate has unobstructed geometric LOS (`(mateId, comradeId)` with `HasLineOfSight = true`) and the comrade lies inside the mate's active vision cone (`AiVision.isTargetInPatrolVisionCone`); mates beyond `5.5m` who are facing away or occluded by an obstacle remain unalerted by the witness check, and a synchronized same-step squad volley that drops every member of a huddle leaves zero surviving witnesses and QRF `Dormant`.
5. **DC-5** — `SpatialSensorService.Sightlines.cs` exposes `SelectLivingPatrolMateSightlinePairs(SimulationSnapshotDto)` selecting only living, non-escaped `(observer, comrade)` pairs where the comrade is within `EffectiveSightRange` and inside the observer's active vision cone, and `SampleSightlines` raycasts those pairs against `TerrainLayer | ObstacleLayer` to publish `(observerId, comradeId)` sightlines.
6. **DC-6** — Extracted `SimulationAmbush.fs` stays under `400` lines with zero `Godot`/`GodotSharp` references, and all touched files remain within repository line caps (`SimulationPatrolAlert.fs < 400L`, `SimulationSoldiers.fs < 600L`, `Simulation.fs < 600L`, `SpatialSensorService.Sightlines.cs < 600L`).

## Not in this phase

- POI map layouts, spawn counts, or `.tscn` scene edits.
- Dawn mechanics beyond existing `NightClock.sightMultiplierForLight` sight-range scaling.
- Open-firefight weapon rebalance after an enemy reaches full combat alert (`Awareness = 1.0`).
- Grey-man disguises, enemy thermals, or enemy drones.

## Epics

1. `epic-01-local-unseen-lethality.md` — Extract `SimulationAmbush.fs`, replace map-wide `isAmbushVolleyEligible` with local per-target unseen first-shot lethality across `Patrolling`, `Investigating`, and `IsArmoured` targets, and preserve combat-alerted damage/armour deflection rules.
2. `epic-02-close-huddle-witness-escalation.md` — Add `5.5m` proximity and active cone-LOS close-huddle witness escalation to `SimulationAmbush.fs` (feeding `SeekingRadioCover` without leaking unseen shooter coordinates), wire patrol-mate sightlines in `SpatialSensorService.Sightlines.cs`, and lock down Phase 03 line-cap and Godot-free invariants.

## Risks

- `SimulationSoldiers.fs` (`594L`), `Simulation.fs` (`591L`), and `SimulationPatrolAlert.fs` (`392L`) are within 6–9 lines of their caps; extracting `SimulationAmbush.fs` before `SimulationSoldiers.fs` in `StayBehind.Core.fsproj` frees space in all three files and avoids circular dependencies.
- Legacy Slice 2A/2B tests (`AmbushLethalityAndAlertTests.fs` and `WeaponAcousticsTests.fs`) explicitly assert the superseded map-wide `0.4s` volley lock, `.22 LR` `5`-damage chip on `Investigating` armoured targets, and `0.5m` / `0.2m` close-cluster subsonic/melee chain kills; Epics 01 and 02 update those exact assertions intentionally.
