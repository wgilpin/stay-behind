# Epic 04 — Unseen Ambush Lethality & Two-Stage Gunshot Alert

**Phase:** 02 Three-Tier Acoustics, Armour & Corpse Discovery
**Goal:** Make aimed unseen ambush openers lethal in one shot across all weapons (including `.22 LR` headshots on armoured sentries and synchronized squad volleys) and downgrade distant unseen gunshots from map-wide `Engaging` to sector `Investigating`.
**Done criteria covered:** DC-7

## Behaviour

Sneaking into a clean firing lane pays off across every weapon: when a deliberate soldier (not sprinting and not pinned) fires at an unsuspecting sentry (`Posture = Patrolling`, `Awareness < 0.25`) who cannot see the shooter (no patrol→soldier LOS or outside the sentry's vision cone) before patrol combat alert closes a `0.4s` opening-volley window, the shot is a guaranteed `100`-damage lethal strike—even with suppressed `.22 LR` against an armoured guard (aimed head/neck shot). Subsonic weapons (`.22 LR`, `9mm`, `<= 4m`) and the `F-S` dagger (`<= 1.5m`) can repeat silent kills inside clusters, while suppressed `5.56mm` (`<= 32m` supersonic crack) repeats 1-shot kills on isolated sentries `> 32m` apart because nearby mates within `32m` enter `Investigating` until their sweep expires. Once a target is alerted or spots the shooter, torso body armour takes over (`.22 LR` drops to `5` chip damage vs. `IsArmoured = true` and `20` vs. unarmoured; `9mm` deals `35`; rifles deal `WeaponDamage`), and unsuppressed gunfire shocks nearby/in-LOS patrols into `Engaging` while putting distant unseen guards (`> 14m` from the target without shooter LOS) into sector `Investigating` instead of an instant map-wide rush.

## Acceptance criteria

- **AC-1** — Given a deliberate living soldier (`not IsSprinting` and `not (Suppression.isPinned Suppression)`), an unalerted patrol (`no` living patrol member in `Engaging`, `FallingBack`, or `RunningOffMap`, or within the `0.4s` opening-volley window), and a living target in `Patrolling` posture with `Awareness < 0.25f` that cannot see the shooter (either `(target.Id, soldier.Id)` has no LOS in `Sensors.Sightlines` or `Ai.classifyVisionCone` returns `VisionConeBand.Blind` against `Ai.effectiveSoldierDetectionRange`), when the soldier attacks with any active weapon (`Unsuppressed556`, `Suppressed556`, `Ru545`, `Suppressed22Lr`, `Sidearm9mm`, or `DaggerFs`), then the attack is a guaranteed hit dealing `100` lethal damage regardless of `target.IsArmoured`.
- **AC-2** — Given `2..4` deliberate soldiers attacking unsuspecting blind patrol targets in the same simulation step or within `0.4s` (`AmbushVolleyWindowSeconds`) of the first shot that puts any patrol member into combat alert, when `Simulation.step` resolves their shots, then every qualifying shot inside the `0.4s` volley window receives guaranteed `100`-damage ambush lethality; once `> 0.4s` has elapsed after patrol combat alert (or when the shooter is sprinting, pinned, or visible inside the target's vision cone), rifle attacks revert to standard hit probability and `state.WeaponDamage`.
- **AC-3** — Given a target that is alerted (`Posture <> Patrolling` or `Awareness >= 0.25f`), has the shooter inside its active vision cone with LOS, or is attacked after the `0.4s` ambush volley window has closed, when a soldier attacks with `Suppressed22Lr`, then shots roll standard hit probability and deal `5` damage (`Armoured22LrChipDamage`) against `IsArmoured = true` targets and `20` damage (`AlertedUnarmoured22LrDamage`) against `IsArmoured = false` targets; `Sidearm9mm` rolls standard hit probability for `35` damage (`SidearmAlertedDamage`); and `Unsuppressed556` / `Suppressed556` / `Ru545` roll standard hit probability for `state.WeaponDamage`.
- **AC-4** — Given multiple unalerted sentries (`Posture = Patrolling`, `Awareness = 0.0f`), when a soldier eliminates a sentry via unseen ambush with `SubsonicSilent` (`Suppressed22Lr` or `Sidearm9mm`, `<= 4.0m` radius) or `MeleeSilent` (`DaggerFs`, `<= 1.5m`), then mates beyond `4.0m` / `1.5m` stay `Patrolling` (`Awareness = 0.0f`) and can be eliminated in one shot immediately; when using `SuppressedSupersonic` (`Suppressed556`, `<= 32.0m` radius), then sentries `> 32.0m` away stay `Patrolling` (repeatable 1-shot kill) while mates `<= 32.0m` enter `Investigating` (`Awareness = 0.65f`), blocking follow-up 1-shot ambush lethality until their investigation finishes and awareness decays `< 0.25f`.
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
