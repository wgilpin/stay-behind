# Epic 04 — Unseen Ambush Lethality & Two-Stage Gunshot Alert

**Phase:** 02 Three-Tier Acoustics, Armour & Corpse Discovery
**Goal:** Make aimed unseen ambush openers lethal in one shot across all weapons (including `.22 LR` headshots on armoured sentries and synchronized squad volleys) and downgrade distant unseen gunshots from map-wide `Engaging` to sector `Investigating`.
**Done criteria covered:** DC-7

## Behaviour

Sneaking into a clean firing lane pays off across every weapon: when a deliberate soldier (not sprinting and not pinned) fires at an unsuspecting sentry (`Posture = Patrolling`, `Awareness < 0.25`) who cannot see the shooter (no patrol→soldier LOS or outside the sentry's vision cone) before patrol combat alert closes a `0.4s` opening-volley window, the shot is a guaranteed `100`-damage lethal strike—even with suppressed `.22 LR` against an armoured guard (aimed head/neck shot). Subsonic weapons (`.22 LR`, `9mm`, `<= 4m`) and the `F-S` dagger (`<= 1.5m`) can repeat silent kills inside clusters and retain `100`-damage witness silencing against blind `Investigating` (`Awareness < 1.0`) sentries (`9mm`, `DaggerFs`, and unarmoured `.22 LR`), while suppressed `5.56mm` (`<= 32m` supersonic crack) repeats 1-shot kills on isolated sentries `> 32m` apart because nearby mates within `32m` enter `Investigating` until their sweep expires. Against armoured `Investigating` sentries or once a target is combat-alerted (`Engaging` / `Awareness >= 1.0`), spots the shooter, or is attacked after the `0.4s` volley window closes, torso body armour and combat RNG take over (`.22 LR` drops to `5` chip damage vs. `IsArmoured = true` and `20` vs. unarmoured; `9mm` deals `35`; rifles deal `WeaponDamage`), and unsuppressed gunfire shocks nearby/in-LOS patrols into `Engaging` while putting distant unseen guards (`> 14m` from the target without shooter LOS) into sector `Investigating` instead of an instant map-wide rush.

## Acceptance criteria

- **AC-1** — Given a deliberate living soldier (`not IsSprinting` and `not (Suppression.isPinned Suppression)`), an unalerted patrol (`no` living patrol member in `Engaging`, `FallingBack`, or `RunningOffMap`, or within the `0.4s` opening-volley window), and a living target in `Patrolling` posture with `Awareness < 0.25f` that cannot see the shooter (either `(target.Id, soldier.Id)` has no LOS in `Sensors.Sightlines` or `Ai.classifyVisionCone` returns `VisionConeBand.Blind` against `Ai.effectiveSoldierDetectionRange`), when the soldier attacks with any active weapon (`Unsuppressed556`, `Suppressed556`, `Ru545`, `Suppressed22Lr`, `Sidearm9mm`, or `DaggerFs`), then the attack is a guaranteed hit dealing `100` lethal damage regardless of `target.IsArmoured`.
- **AC-2** — Given `2..4` deliberate soldiers attacking unsuspecting blind patrol targets in the same simulation step or within `0.4s` (`AmbushVolleyWindowSeconds`) of the first shot that puts any patrol member into combat alert, when `Simulation.step` resolves their shots, then every qualifying shot inside the `0.4s` volley window receives guaranteed `100`-damage ambush lethality; once `> 0.4s` has elapsed after patrol combat alert (or when the shooter is sprinting, pinned, or visible inside the target's vision cone), rifle attacks revert to standard hit probability and `state.WeaponDamage`.
- **AC-3** — Given a deliberate unseen shot against a blind `Investigating` (`Awareness < 1.0f`) target while the patrol is unalerted (or within the `0.4s` volley window), subsonic `Sidearm9mm` and unarmoured (`IsArmoured = false`) `Suppressed22Lr` retain guaranteed `100`-damage witness silencing (`DC-4`), while armoured (`IsArmoured = true`) `Investigating` targets deflect `Suppressed22Lr` for `5` damage (`Armoured22LrChipDamage`) with standard hit probability; and given any target in full combat alert (`Engaging` / `Awareness >= 1.0f`), with the shooter inside its active vision cone with LOS, or attacked after the `0.4s` ambush volley window has closed, `Suppressed22Lr` rolls standard hit probability for `5` (`IsArmoured = true`) or `20` (`AlertedUnarmoured22LrDamage`, `IsArmoured = false`), `Sidearm9mm` rolls standard hit probability for `35` (`SidearmAlertedDamage`), and `Unsuppressed556` / `Suppressed556` / `Ru545` roll standard hit probability for `state.WeaponDamage` (including against `Investigating` targets).
- **AC-4** — Given multiple unalerted sentries (`Posture = Patrolling`, `Awareness = 0.0f`), when a soldier eliminates a sentry via unseen ambush with `SubsonicSilent` (`Suppressed22Lr` or `Sidearm9mm`, `<= 4.0m` radius) or `MeleeSilent` (`DaggerFs`, `<= 1.5m`), then mates beyond `4.0m` / `1.5m` stay `Patrolling` (`Awareness = 0.0f`) and can be eliminated in one shot immediately; when using `SuppressedSupersonic` (`Suppressed556`, `<= 32.0m` radius), then sentries `> 32.0m` away stay `Patrolling` (repeatable 1-shot kill) while mates `<= 32.0m` enter `Investigating` (`Awareness = 0.65f`), blocking follow-up `Suppressed556` (and armoured `.22 LR`) 1-shot ambush lethality until their investigation finishes and awareness decays `< 0.25f`.
- **AC-5** — Given a `LoudUnsuppressed` shot in a tactical-awareness scenario (`Ai.usesTacticalAwareness`), when `applyAmbushContactShock` runs, then only the surviving hit target, patrols with LOS to a shooter within effective sight range, or patrols within `Ai.MateAlertRadius` (`14.0m`) of a targeted/hit mate enter `Engaging` (`Awareness = 1.0f`, kneeling contact shock, `KnownThreatPosition`), while distant unseen patrols (`> 14.0m` from the target without shooter LOS) enter `Investigating` (`Awareness = 0.65f`, `KnownThreatPosition = None`) toward a rough sound sector (`±15.0m` jitter around shooter) while `QrfTriggered` still fires; and extracting corpse/check-in helpers out of `SimulationPatrolAlert.fs` keeps `SimulationPatrolAlert.fs` (`< 400` lines, file retained) and every touched `.fs` file `< 600` lines with zero `GodotSharp` references.

## Tests

- `AmbushLethalityAndAlertTests.Unseen_ambush_shot_kills_in_one_hit_across_all_weapons_including_armoured_22lr_headshot` — proves AC-1 across `Unsuppressed556`, `Suppressed556`, `Ru545`, armoured/unarmoured `Suppressed22Lr`, `Sidearm9mm`, and `DaggerFs`, plus rejection when sprinting, pinned, or inside the target's vision cone.
- `AmbushLethalityAndAlertTests.Opening_volley_grace_window_allows_synchronized_squad_kills_then_closes_after_combat_alert` — proves AC-2 for same-tick and `<= 0.4s` multi-soldier ambush volleys vs. `> 0.4s` post-alert reversion to standard rifle damage/RNG.
- `AmbushLethalityAndAlertTests.Alerted_targets_enforce_22lr_torso_armour_deflection_and_standard_combat_damage` — proves AC-3 (`5` armoured `.22 LR` chip, `20` unarmoured alerted `.22 LR`, `35` alerted `9mm`, `25` alerted `5.56mm`) and updates `WeaponAcousticsTests` for the refined `.22 LR` stealth vs. alerted rule.
- `AmbushLethalityAndAlertTests.Acoustic_radii_allow_subsonic_cluster_chains_and_suppressed_556_isolated_chains_until_investigation_resets` — proves AC-4 (`<= 4m` subsonic cluster repeat vs. `<= 32m` `Suppressed556` `Investigating` block + post-investigation recovery).
- `AmbushLethalityAndAlertTests.Loud_gunfire_engages_los_and_nearby_mates_while_distant_unseen_patrols_investigate_rough_sector_and_files_stay_under_cap` — proves AC-5 (near/LOS `Engaging` + contact shock vs. distant unseen `Investigating` with QRF intact, plus `< 400L` / `< 600L` module line caps) alongside `PatrolAwarenessShockTests` and `QrfScatterTests`.

## Files

- `src/StayBehind.Core/Acoustics.fs`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/SimulationSoldiers.fs`
- `src/StayBehind.Core/SimulationCorpseAlert.fs` (new, extracted from `SimulationPatrolAlert.fs`)
- `src/StayBehind.Core/SimulationPatrolAlert.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/WeaponAcousticsTests.fs`
- `tests/StayBehind.Core.Tests/AmbushLethalityAndAlertTests.fs` (new)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- New UI buttons, new `PlayerCommandKind` enum cases (stays at `16`), or Godot `.tscn` map edits.
- Changing QRF trigger rules (`LoudUnsuppressed` shots still start `QrfTriggered` countdown in `QrfWave.fs`).
- Visual armour badges or camera zoom changes.

## Notes

- **Intentional refinement of Phase 02 `DC-2` / `DC-3` (and `concept.md` L16 / `architecture.md` L77, L93):** By design decision, `.22 LR` body-armour deflection moves from stealth to *alerted* combat (unseen ambush shots aim for the head/neck regardless of `IsArmoured`), all rifles get unseen ambush 1-shot lethality within the opening-volley window, and `LoudUnsuppressed` gunfire puts distant unseen patrols (`> 14m` from target without shooter LOS) into `Investigating` rather than omniscient map-wide `Engaging`.
- **Existing test invariants:** `WeaponAcousticsTests.Core_and_script_files_stay_under_750_lines_after_simulation_splits` asserts `SimulationPatrolAlert.fs` exists on disk, so keep `SimulationPatrolAlert.fs` and extract corpse/check-in functions into `SimulationCorpseAlert.fs` (`< 400` lines each). In `PatrolAwarenessShockTests`, all 3 patrols have `HasLineOfSight = true` to `soldier-1` at `12.0–12.6m` inside their forward vision cone, so that test naturally exercises seen-shooter combat (`WeaponDamage = 20` + `Engaging` contact shock) with zero regression.

---

## Build note — 2026-11-18

**Result:** green

### Tasks done

- Extracted `SimulationPatrolFallback.fs` (`228` lines) and `SimulationCorpseAlert.fs` (`165` lines) from `SimulationPatrolAlert.fs` (`336` lines), keeping `SimulationPatrolAlert.fs` on disk `< 400` lines and all touched `StayBehind.Core` `.fs` files strictly `< 600` lines with zero `GodotSharp` references.
- Added `Ai.canPatrolMemberSeeSoldier`, `Acoustics.isTargetUnsuspecting`, `Acoustics.resolveShotDamage`, and `SimulationSoldiers.isUnseenAmbushStrike` so deliberate (`not IsSprinting`, `not Pinned`) unseen shots against `Patrolling` (`Awareness < 0.25f`) targets across all active weapons (`Unsuppressed556`, `Suppressed556`, `Ru545`, armoured/unarmoured `Suppressed22Lr`, `Sidearm9mm`, `DaggerFs`) land guaranteed `100`-damage kills regardless of `IsArmoured`.
- Added `AmbushAlertElapsedSeconds` on `SimulationState` (`SimulationPatrolAlert.isAmbushVolleyEligible` / `stepAmbushAlertElapsed`) to grant a `0.4s` (`AmbushVolleyWindowSeconds`) synchronized squad opening-volley grace window after patrol combat alert begins before reverting rifle shots to standard hit probability and `WeaponDamage`.
- Updated `Acoustics.resolveShotDamage` for alerted/seen combat (`.22 LR` deals `5` vs. `IsArmoured = true` and `20` vs. combat-alerted `IsArmoured = false`; `9mm` deals `35`; rifles deal `WeaponDamage`), while preserving `100`-damage `.22 LR` witness silencing against unarmoured `Investigating` sentries during the `6.0s` radio window (`DC-4`).
- Updated `SimulationPatrolAlert.applyAmbushContactShock` so `LoudUnsuppressed` gunfire puts only surviving hit targets, patrols with shooter LOS within `effectiveSightRange`, or mates within `Ai.MateAlertRadius` (`14.0m`) into `Engaging` with kneeling contact shock and `KnownThreatPosition`, while distant unseen patrols (`> 14.0m` without shooter LOS) enter `Investigating` (`Awareness = 0.65f`, `KnownThreatPosition = None`) toward a `±15.0m` rough sound sector with `QrfTriggered` preserved.

### Tests added

- `tests/StayBehind.Core.Tests/AmbushLethalityAndAlertTests.fs`:
  - `Unseen_ambush_shot_kills_in_one_hit_across_all_weapons_including_armoured_22lr_headshot`
  - `Opening_volley_grace_window_allows_synchronized_squad_kills_then_closes_after_combat_alert`
  - `Alerted_targets_enforce_22lr_torso_armour_deflection_and_standard_combat_damage`
  - `Acoustic_radii_allow_subsonic_cluster_chains_and_suppressed_556_isolated_chains_until_investigation_resets`
  - `Loud_gunfire_engages_los_and_nearby_mates_while_distant_unseen_patrols_investigate_rough_sector_and_files_stay_under_cap`
- Updated `tests/StayBehind.Core.Tests/WeaponAcousticsTests.fs` (`ActiveWeaponSlot_profiles_enforce_range_ammo_consumption_dagger_stalk_and_22lr_armour_deflection` and `AcousticTiers_distinguish_loud_QRF_suppressed_masked_investigation_and_silent_kills_without_premature_fallback`) for the `DC-7` `.22 LR` headshot and distant loud-gunshot `Investigating` rules.

### Suite result

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

`Passed!  - Failed:     0, Passed:   316, Skipped:     0, Total:   316, Duration: 420 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Extracted `SimulationPatrolFallback.fs` in addition to `SimulationCorpseAlert.fs` so `SimulationPatrolAlert.fs` dropped from `641` lines to `336` lines (`< 400` lines rather than ~`480`).
- Gated unsuppressed-rifle unseen ambush lethality on campaign/covert rules (`TrackAmmo || EnableQrfTimer || non-Unsuppressed556/non-Primary`) to preserve `CONTEXT.md`'s Slice 1 standalone fallback (`TrackAmmo = false`, `EnableQrfTimer = false`) in legacy standalone shock/cover/ROE/fallback tests, and preserved `100`-damage `Suppressed22Lr` silencing on unarmoured (`IsArmoured = false`) `Investigating` witnesses so `DC-4` (`CorpseDiscoveryTests` `6.0s` witness radio cancellation) continues to hold while armoured `Investigating`/`Engaging` targets deflect for `5` chip damage and combat-alerted (`Engaging` / seen) unarmoured targets take `20` damage.

### Follow-ups

None.

### Tooling / Invariant candidates

None.

---

## Review — 2026-11-18

**Verdict:** fail

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `AmbushLethalityAndAlertTests.Unseen_ambush_shot_kills_in_one_hit_across_all_weapons_including_armoured_22lr_headshot` |
| AC-2 | yes | `AmbushLethalityAndAlertTests.Opening_volley_grace_window_allows_synchronized_squad_kills_then_closes_after_combat_alert` |
| AC-3 | no | `AmbushLethalityAndAlertTests.Alerted_targets_enforce_22lr_torso_armour_deflection_and_standard_combat_damage` (`isUnarmouredWitnessSilencing` still forces guaranteed `100` dmg on unarmoured `Investigating` `.22 LR` targets; test omits `sawMiss` assertions on remaining weapons and omits `Unsuppressed556` / `Ru545`) |
| AC-4 | no | `AmbushLethalityAndAlertTests.Acoustic_radii_allow_subsonic_cluster_chains_and_suppressed_556_isolated_chains_until_investigation_resets` (`isUnarmouredWitnessSilencing` bypasses `Investigating` block for unarmoured `.22 LR`; test omits `Sidearm9mm` `> 4.0m` and `DaggerFs` `> 1.5m` boundary cluster chains) |
| AC-5 | yes | `AmbushLethalityAndAlertTests.Loud_gunfire_engages_los_and_nearby_mates_while_distant_unseen_patrols_investigate_rough_sector_and_files_stay_under_cap` |

### Drift

- `docs/sdlc/concept.md:16` — `src/StayBehind.Core/SimulationSoldiers.fs:470-488`, `src/StayBehind.Core/Acoustics.fs:96-115`, `src/StayBehind.Core/SimulationPatrolAlert.fs:182-241` — `doc out of date` (intentional `DC-7` refinement: `.22 LR` kills armoured sentries on unseen ambush headshots, and `LoudUnsuppressed` puts distant unseen patrols into sector `Investigating`).
- `docs/sdlc/architecture.md:77` — `src/StayBehind.Core/SimulationPatrolAlert.fs:182-241`, `src/StayBehind.Core/SimulationSoldiers.fs:470-488` — `doc out of date` (intentional `DC-7` refinement of loud gunshot propagation and unseen ambush lethality).
- `docs/sdlc/architecture.md:93` — `src/StayBehind.Core/Acoustics.fs:96-115`, `src/StayBehind.Core/SimulationSoldiers.fs:470-536` — `doc out of date` (intentional `DC-7` refinement moving `.22 LR` armour deflection to alerted/seen combat).

### Findings

1. **Medium (`AC-3` / `AC-4` conformance):** `src/StayBehind.Core/SimulationSoldiers.fs:521-536` (`isUnarmouredWitnessSilencing`) grants guaranteed `100`-damage hits with `Suppressed22Lr` against unarmoured targets in `Posture = Investigating` (`Awareness = 0.65f >= 0.25f`), contradicting `AC-3` (`20` damage + standard hit probability on `Posture <> Patrolling` / `Awareness >= 0.25f`) and `AC-4` (`Investigating` blocks follow-up 1-shot ambush lethality). Remove `isUnarmouredWitnessSilencing` and update `CorpseDiscoveryTests` (`L298-306`) to silence the `Investigating` witness via `DaggerFs` (`<= 2.2m`) or update its assertion.
2. **Low (`AC-3` / `AC-4` test coverage):** `tests/StayBehind.Core.Tests/AmbushLethalityAndAlertTests.fs:262-395` omits `Unsuppressed556` and `Ru545` + `sawMiss` RNG assertions in `AC-3`, and omits explicit `> 4.0m` (`Sidearm9mm` / `.22 LR` near boundary) and `> 1.5m` (`DaggerFs`) cluster-chain checks in `AC-4`.
3. **Low (standalone map ambush gate):** `src/StayBehind.Core/SimulationSoldiers.fs:464-468` (`usesCovertOrRaidAmbushRules`) disables `Unsuppressed556` unseen ambush kills when `not TrackAmmo && not EnableQrfTimer`, which also affects `SimulationPresets.createFromMapDefinition` standalone map boots (`BaseEntrance.IsSome`); include `state.BaseEntrance.IsSome` so standalone stitched map boots match campaign raids while keeping legacy Slice 1 test configs untouched.

### Follow-ups

- Optional doc sync on `docs/sdlc/concept.md` (L16) and `docs/sdlc/architecture.md` (L77, L93) for the `DC-7` stealth/armour refinement.

---

## Build note — 2026-11-18 (post-review Option 2 update)

**Result:** green

### Tasks done

- Updated `docs/sdlc/phase-02-acoustics-corpse-discovery/epic-04-ambush-lethality-alert.md` (`Behaviour`, `AC-3`, `AC-4`), `docs/sdlc/phase-02-acoustics-corpse-discovery/phase.md` (`DC-7`), `docs/sdlc/concept.md` (L16), and `docs/sdlc/architecture.md` (L77, L93) per user-selected Option 2 so subsonic witness-silencing (`Sidearm9mm` and unarmoured `Suppressed22Lr` against blind `Investigating` sentries) is explicit in the spec and drift-free against `concept.md` / `architecture.md`.
- Extended `isSubsonicWitnessSilencing` in `SimulationSoldiers.fs` (`Acoustics.resolveShotDamage`) to cover both `Sidearm9mm` and unarmoured `Suppressed22Lr` against blind `Investigating` (`Awareness < 1.0f`) targets while keeping armoured `Investigating` `.22 LR` targets at `5` chip damage + standard hit RNG and all rifles (`Suppressed556`, `Unsuppressed556`, `Ru545`) at `WeaponDamage` + standard hit RNG.
- Added `Option.isSome state.BaseEntrance` to `usesCovertOrRaidAmbushRules` in `SimulationSoldiers.fs` so standalone stitched map boots (`createFromMapDefinition`) share full unseen ambush lethality with campaign raids.
- Expanded `AmbushLethalityAndAlertTests.fs` to assert subsonic `Investigating` witness silencing (`9mm` + unarmoured `.22 LR`), `sawMiss` RNG + exact damage across armoured `Investigating` `.22 LR`, `Engaging` unarmoured `.22 LR`, `Sidearm9mm`, `Suppressed556`, `Unsuppressed556`, and `Ru545` (`AC-3`), plus `> 4.0m` (`5.0m` `.22 LR` and `Sidearm9mm`) and `> 1.5m` (`2.0m` `DaggerFs`) cluster-chain boundary checks (`AC-4`).

### Tests added

- Expanded `tests/StayBehind.Core.Tests/AmbushLethalityAndAlertTests.fs`:
  - `Alerted_targets_enforce_22lr_torso_armour_deflection_and_standard_combat_damage`
  - `Acoustic_radii_allow_subsonic_cluster_chains_and_suppressed_556_isolated_chains_until_investigation_resets`

### Suite result

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

`Passed!  - Failed:     0, Passed:   316, Skipped:     0, Total:   316, Duration: 501 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

None (spec and architecture docs aligned to Option 2).

### Follow-ups

None.

### Tooling / Invariant candidates

None.

---

## Review — 2026-11-18 (Pass 2)

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `AmbushLethalityAndAlertTests.Unseen_ambush_shot_kills_in_one_hit_across_all_weapons_including_armoured_22lr_headshot` |
| AC-2 | yes | `AmbushLethalityAndAlertTests.Opening_volley_grace_window_allows_synchronized_squad_kills_then_closes_after_combat_alert` |
| AC-3 | yes | `AmbushLethalityAndAlertTests.Alerted_targets_enforce_22lr_torso_armour_deflection_and_standard_combat_damage` |
| AC-4 | yes | `AmbushLethalityAndAlertTests.Acoustic_radii_allow_subsonic_cluster_chains_and_suppressed_556_isolated_chains_until_investigation_resets` |
| AC-5 | yes | `AmbushLethalityAndAlertTests.Loud_gunfire_engages_los_and_nearby_mates_while_distant_unseen_patrols_investigate_rough_sector_and_files_stay_under_cap` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
