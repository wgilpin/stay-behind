# Test plan — Phase 02 Three-Tier Acoustics, Armour & Corpse Discovery

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `WeaponAcousticsTests.Core_and_script_files_stay_under_750_lines_after_simulation_splits` + full xUnit suite | automated |
| DC-2 | `WeaponAcousticsTests.ActiveWeaponSlot_profiles_enforce_range_ammo_consumption_dagger_stalk_and_22lr_armour_deflection` | automated |
| DC-3 | `WeaponAcousticsTests.AcousticTiers_distinguish_loud_QRF_suppressed_masked_investigation_and_silent_kills_without_premature_fallback` | automated |
| DC-4 | `CorpseDiscoveryTests.Silent_kills_create_undiscovered_corpses_with_cone_LOS_check_in_expiry_and_cancellable_radio_window` | automated |
| DC-5 | `CorpseDiscoveryTests.BeginRaid_seeds_mixed_patrol_armour_and_Interop_projects_Investigating_armour_and_corpse_timers` | automated |
| DC-6 | `StealthSensorsAndAudioTests.SpatialSensorService_CombatAudioPresenter_ActorPresenter_and_Hud_wire_75m_sightlines_corpse_LOS_cues_and_badges` + `CombatSfxTests` | automated |
| DC-7 | `AmbushLethalityAndAlertTests.Unseen_ambush_shot_kills_in_one_hit_across_all_weapons_including_armoured_22lr_headshot` + `AmbushLethalityAndAlertTests.Opening_volley_grace_window_allows_synchronized_squad_kills_then_closes_after_combat_alert` + `AmbushLethalityAndAlertTests.Alerted_targets_enforce_22lr_torso_armour_deflection_and_standard_combat_damage` + `AmbushLethalityAndAlertTests.Acoustic_radii_allow_subsonic_cluster_chains_and_suppressed_556_isolated_chains_until_investigation_resets` + `AmbushLethalityAndAlertTests.Loud_gunfire_engages_los_and_nearby_mates_while_distant_unseen_patrols_investigate_rough_sector_and_files_stay_under_cap` + updated `WeaponAcousticsTests` + `PatrolAwarenessShockTests` + `QrfScatterTests` | automated |

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

Headless Godot scene & audio import verification (Epic 03):

```sh
HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <verification_script.gd>
```

## Test data

- Deterministic `SimulationState` fixtures built from `Interop.CreateSlice1Scenario` and `Operation.createNew () |> Operation.beginRaid` / `Operation.beginRaidWithMap` with Day-1 presets (`soldier-1` `Suppressed556`, `soldier-2` `Suppressed22Lr` + `9mm` + `F-S` dagger, `soldier-4` `Unsuppressed556`).
- Synthetic `SensorSnapshot` sightline maps including `75m` `.22 LR` pairs and `(patrolId, ActorId "corpse-patrol-1")` corpse-LOS entries.
- Collectible `StayBehindAssemblyContext` loading `src/StayBehind/.godot/mono/temp/bin/Debug/StayBehind.dll` for `SpatialSensorService`, `CombatAudioPresenter`, `ActorPresenter`, and `TacticalHud` reflection checks.
