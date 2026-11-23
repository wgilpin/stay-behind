# Epic 01 — Local Unseen First-Shot Lethality

**Phase:** 03 Local Unseen First-Shot Lethality & Close-Huddle Protection
**Goal:** Extract `SimulationAmbush.fs` and replace map-wide `isAmbushVolleyEligible` so any deliberate unseen shot against an `Awareness < 1.0` target (including `Investigating` and `IsArmoured`) kills in one hit locally while preserving standard combat damage and `.22 LR` armour deflection on combat-alerted or seeing targets.
**Done criteria covered:** DC-1, DC-2, DC-6 (core ambush files)

## Behaviour

When an operator takes a deliberate (non-sprinting, non-pinned) shot at an enemy who cannot see them and has not yet reached full combat alert (`Awareness < 1.0`, whether `Patrolling` or `Investigating`, armoured or unarmoured), the shot is a guaranteed one-hit kill (`100` damage) across every weapon. Alerting a patrol at one POI no longer revokes unseen one-shot lethality at another POI across the parish. Once a specific target is combat-alerted (`Awareness >= 1.0` / `Engaging`) or actively sees the shooter, shots against that target revert to standard accuracy, weapon damage, and `.22 LR` torso armour deflection.

## Acceptance criteria

- **AC-1** — Given a deliberate (non-sprinting, non-pinned) operator firing any weapon (`Suppressed22Lr`, `Sidearm9mm`, `Suppressed556`, `Unsuppressed556`, `Ru545`, or `DaggerFs`) from outside the target's active cone LOS against an `Investigating` (`Awareness = 0.65`) or `Patrolling` (`Awareness = 0.0`) sentry with `IsArmoured = true` or `false` and `100` HP, when `Interop.Step` resolves the shot, then the shot hits deterministically for `100` damage and downs the sentry in one hit.
- **AC-2** — Given `patrol-1` at one location has been combat-alerted (`Posture = Engaging`, `Awareness = 1.0`) for more than `0.4s` (previously closing the map-wide `AmbushVolleyWindowSeconds`), when an unseen deliberate operator fires at an unalerted (`Patrolling`, `Awareness = 0.0`) or `Investigating` (`Awareness = 0.65`) `patrol-3` elsewhere on the map, then `patrol-3` is still killed in one hit (`100` damage).
- **AC-3** — Given a target that is combat-alerted (`Posture = Engaging`, `Awareness = 1.0`) or actively sees the shooter in its forward vision cone, or a shooter who is sprinting or pinned (`Suppression = 1.0`), when the operator fires, then unseen ambush lethality does not apply: standard accuracy/RNG applies, `Suppressed22Lr` deals `5` chip damage to `IsArmoured = true` (`20` to unarmoured), `Sidearm9mm` deals `35`, and rifles deal `WeaponDamage` (`25`).
- **AC-4** — Given `SimulationAmbush.fs` is extracted before `SimulationSoldiers.fs` in `StayBehind.Core.fsproj` and `isAmbushVolleyEligible` / `stepAmbushAlertElapsed` are retired from `SimulationPatrolAlert.fs` and `Simulation.fs`, when file caps and Godot-free invariants are checked, then `SimulationAmbush.fs < 400` lines, `SimulationPatrolAlert.fs < 400` lines, `SimulationSoldiers.fs < 600` lines, `Simulation.fs < 600` lines, and `SimulationAmbush.fs` contains zero `Godot` references while `SortieResolution.isUntouchedSortie` remains intact.

## Tests

- `LocalAmbushAndHuddleTests.Unseen_deliberate_shot_kills_Patrolling_and_Investigating_targets_including_armoured_across_all_weapons` — proves AC-1 across all weapons, both `Patrolling` and `Investigating` (`Awareness < 1.0`), and both `IsArmoured = true` and `false`.
- `LocalAmbushAndHuddleTests.Remote_POI_combat_alert_does_not_revoke_local_unseen_lethality_while_alerted_or_seen_targets_take_standard_damage` — proves AC-2 and AC-3 (remote alert > `0.4s` keeps local unseen 1-shot intact; `Engaging`, seen, sprinting, and pinned shots revert to standard RNG and damage/chip rules).
- `AmbushLethalityAndAlertTests` (updated) & `WeaponAcousticsTests` (updated) — updates superseded map-wide `0.4s` volley-window lockout and `Investigating` `.22 LR` chip-damage assertions to match local unseen lethality while keeping `Engaging` combat-alerted armour deflection verified (AC-1, AC-2, AC-3).
- `AmbushLethalityAndAlertTests` / `LocalAmbushAndHuddleTests` file-cap check — proves AC-4 (`SimulationAmbush.fs < 400L`, `SimulationPatrolAlert.fs < 400L`, `SimulationSoldiers.fs < 600L`, `Simulation.fs < 600L`, zero `Godot` references).

## Files

- `src/StayBehind.Core/SimulationAmbush.fs` (new)
- `src/StayBehind.Core/StayBehind.Core.fsproj` (register `SimulationAmbush.fs` after `SimulationPresets.fs` and before `SimulationSoldiers.fs`)
- `src/StayBehind.Core/SimulationSoldiers.fs` (delegate unseen ambush check to `SimulationAmbush.isLocalUnseenAmbushStrike`; remove `patrolEligibleForAmbush` and redundant `isSubsonicWitnessSilencing` split)
- `src/StayBehind.Core/SimulationPatrolAlert.fs` (retire `isAmbushVolleyEligible` and `stepAmbushAlertElapsed`)
- `src/StayBehind.Core/Simulation.fs` (stop computing `patrolEligibleForAmbush` / `wasAlertedBeforeShots`; keep `AmbushAlertElapsedSeconds = None`)
- `tests/StayBehind.Core.Tests/LocalAmbushAndHuddleTests.fs` (new, registered in `StayBehind.Core.Tests.fsproj`)
- `tests/StayBehind.Core.Tests/AmbushLethalityAndAlertTests.fs` (update superseded assertions)
- `tests/StayBehind.Core.Tests/WeaponAcousticsTests.fs` (update superseded `Investigating` `.22 LR` chip assertion to `Engaging`)

## Out of scope

- Close-huddle (`<= 5.5m`) and active cone-LOS witness escalation (Epic 02).
- `SpatialSensorService.Sightlines.cs` patrol-mate sightline sampling (Epic 02).
- Deleting `SimulationState.AmbushAlertElapsedSeconds` field from `Domain.fs` (leave field as `None` so `SortieResolution.isUntouchedSortie` and presets stay stable).

## Notes

- Compile order in `StayBehind.Core.fsproj`: place `SimulationAmbush.fs` right after `SimulationPresets.fs` (or right before `SimulationSoldiers.fs`) so both `SimulationSoldiers.fs` and `Simulation.fs` can call it without circular references.
- Remember Slice 1 standalone fallback (`usesCovertOrRaidAmbushRules` / `Ai.usesTacticalAwareness state.PatrolGoal`): preserve `Acoustics.isGuaranteedStealthStrike` fallback for non-tactical `WaypointPatrol` standalone scenarios without `TrackAmmo`/`EnableQrfTimer`/`BaseEntrance`.
- `Acoustics.isTargetUnalerted target` already checks `target.Awareness < 1.0f && target.Posture <> Engaging && target.Posture <> FallingBack && target.Posture <> Routing && target.Posture <> RunningOffMap` (covering both `Patrolling` and `Investigating`). Also guard `target.Posture <> EscapedOffMap` and `target.Hp > 0`.

---

## Build note — 2026-11-19

**Result:** green

### Tasks done

- Extracted `src/StayBehind.Core/SimulationAmbush.fs` (`isDeliberateShot`, `isLocalUnseenAmbushStrike`) and registered it in `src/StayBehind.Core/StayBehind.Core.fsproj` before `SimulationSoldiers.fs`.
- Replaced `isUnseenAmbushStrike` and the redundant `isSubsonicWitnessSilencing` split in `src/StayBehind.Core/SimulationSoldiers.fs` with `SimulationAmbush.isLocalUnseenAmbushStrike` so any deliberate unseen shot against an unalerted/investigating (`Awareness < 1.0`) target—regardless of weapon or `IsArmoured`—deals deterministic `100` damage while preserving Slice 1 standalone `WaypointPatrol` fallback (`Acoustics.isGuaranteedStealthStrike`).
- Retired map-wide `isAmbushVolleyEligible` and `stepAmbushAlertElapsed` from `src/StayBehind.Core/SimulationPatrolAlert.fs`, stopped computing `patrolEligibleForAmbush` / `wasAlertedBeforeShots` in `src/StayBehind.Core/Simulation.fs`, and kept `AmbushAlertElapsedSeconds = None` so `SortieResolution.isUntouchedSortie` remains intact.
- Created `tests/StayBehind.Core.Tests/LocalAmbushAndHuddleTests.fs` (registered in `StayBehind.Core.Tests.fsproj`) and updated superseded map-wide `0.4s` volley-window and `Investigating` `.22 LR`/rifle assertions in `AmbushLethalityAndAlertTests.fs` and `WeaponAcousticsTests.fs`.

### Tests added

- `tests/StayBehind.Core.Tests/LocalAmbushAndHuddleTests.fs`:
  - `Unseen_deliberate_shot_kills_Patrolling_and_Investigating_targets_including_armoured_across_all_weapons`
  - `Remote_POI_combat_alert_does_not_revoke_local_unseen_lethality_while_alerted_or_seen_targets_take_standard_damage`
  - `Phase03_ambush_and_sensor_files_respect_line_caps_and_zero_Godot_refs`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln --no-restore && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
`Passed!  - Failed:     0, Passed:   384, Skipped:     0, Total:   384, Duration: 9 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Kept `isPatrolCombatAlerted` in `src/StayBehind.Core/SimulationPatrolAlert.fs` (only retiring `isAmbushVolleyEligible` and `stepAmbushAlertElapsed` as specified) and kept `Acoustics.resolveShotDamage` signature untouched (passing `false` for `isSubsonicWitnessSilencing` from `SimulationSoldiers.fs`) to minimize churn outside the files listed in the epic.

### Follow-ups

- Epic 02 (`epic-02-close-huddle-witness-escalation`): add `<= 5.5m` proximity and active cone-LOS close-huddle witness escalation to `SimulationAmbush.fs`, wire `SpatialSensorService.Sightlines.cs` patrol-mate sightlines, and add its huddle/sensor tests to `LocalAmbushAndHuddleTests.fs`.

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-19

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `LocalAmbushAndHuddleTests.Unseen_deliberate_shot_kills_Patrolling_and_Investigating_targets_including_armoured_across_all_weapons` |
| AC-2 | yes | `LocalAmbushAndHuddleTests.Remote_POI_combat_alert_does_not_revoke_local_unseen_lethality_while_alerted_or_seen_targets_take_standard_damage` |
| AC-3 | yes | `LocalAmbushAndHuddleTests.Remote_POI_combat_alert_does_not_revoke_local_unseen_lethality_while_alerted_or_seen_targets_take_standard_damage` |
| AC-4 | yes | `LocalAmbushAndHuddleTests.Phase03_ambush_and_sensor_files_respect_line_caps_and_zero_Godot_refs` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
