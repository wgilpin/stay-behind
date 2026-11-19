# Test plan — Phase 03 Local Unseen First-Shot Lethality & Close-Huddle Protection

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `LocalAmbushAndHuddleTests.Unseen_deliberate_shot_kills_Patrolling_and_Investigating_targets_including_armoured_across_all_weapons` + updated `AmbushLethalityAndAlertTests` / `WeaponAcousticsTests` | automated |
| DC-2 | `LocalAmbushAndHuddleTests.Remote_POI_combat_alert_does_not_revoke_local_unseen_lethality_while_alerted_or_seen_targets_take_standard_damage` + updated `AmbushLethalityAndAlertTests` | automated |
| DC-3 | `LocalAmbushAndHuddleTests.Close_huddle_mate_within_5_5m_snaps_to_Awareness_1_and_SeekingRadioCover_without_leaking_unseen_shooter` | automated |
| DC-4 | `LocalAmbushAndHuddleTests.Cone_LOS_witness_beyond_5_5m_escalates_while_facing_away_occluded_and_sync_volley_leave_no_alerted_witness` + updated `AmbushLethalityAndAlertTests` | automated |
| DC-5 | `LocalAmbushAndHuddleTests.SpatialSensorService_selects_and_raycasts_living_patrol_mate_cone_sightline_pairs` | automated |
| DC-6 | `LocalAmbushAndHuddleTests.Phase03_ambush_and_sensor_files_respect_line_caps_and_zero_Godot_refs` | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`

## Test data

Deterministic in-memory `SimulationState` scenarios constructed via `Interop.CreateSlice1Scenario`, synthetic `SensorSnapshotDto` sightlines (soldier-patrol and patrol-patrol pairs), and `StayBehindAssemblyContext` reflection against `StayBehind.dll` (`SpatialSensorService.SelectLivingPatrolMateSightlinePairs`).
