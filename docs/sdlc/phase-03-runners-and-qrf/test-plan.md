# Test plan — Phase 03 Patrol Runners, Parish Alert, and QRF Scatter

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `PatrolRunnersTests.Broken_campaign_patrol_breaks_cover_sprints_toward_PatrolRetreatExit_and_can_be_eliminated_for_corpse_loot` and `PatrolRunnersTests.ActorPresenter_SpatialSensorService_and_TacticalHud_surface_RunningOffMap_and_hide_EscapedOffMap` | automated |
| DC-2 | `PatrolRunnersTests.Survivor_crossing_PatrolRetreatExit_emits_RunnerEscaped_hides_without_corpse_and_marks_patrol_routed` | automated |
| DC-3 | `QrfScatterTests.Qrf_stays_None_during_covert_ghost_raid_and_triggers_countdown_on_first_shot_or_confirmed_awareness` and `QrfScatterTests.TacticalHud_formats_Qrf_covert_countdown_and_scattered_banner_without_mouse_filter_regressions` | automated |
| DC-4 | `QrfScatterTests.Qrf_reaching_zero_resolves_ScatteredByQrf_preserving_survivor_PocketItem_while_forfeiting_bergens_bulk_loot_and_downed_casualties` | automated |
| DC-5 | `ParishAlertEscalationTests.ResolveRaid_spikes_ParishAlert_and_HideoutCompromise_on_escaped_runners_and_Qrf_scatter_while_ghost_raid_adds_zero`, `ParishAlertEscalationTests.BeginRaid_scales_patrol_count_durability_sweep_goal_and_Qrf_window_with_walkable_Farmstead_spawns`, and `ParishAlertEscalationTests.HideoutScreen_renders_ParishAlert_HideoutCompromise_and_forecasted_patrol_qrf_pressure` | automated |
| DC-6 | Manual step (backed by `ParishAlertEscalationTests.Multi_raid_runner_escape_alert_scaling_and_qrf_scatter_roundtrip`): 1. Run `dotnet build StayBehind.sln`, then launch `godot --path src/StayBehind` and confirm `HideoutScreen` shows `PARISH ALERT: 0%`, `HIDEOUT COMPROMISE: 0%`, and `PATROL: 6` / `QRF ~120S`. 2. Click `LAUNCH RAID`, confirm `TacticalHud` reads `QRF: COVERT` while moving stealthily, cache bergens (`B`), extract (`E`) unseen, and verify `DAY 2 / 7` stays at `PARISH ALERT: 0%` and `HIDEOUT COMPROMISE: 0%`. 3. Launch Raid 2, open fire on the patrol, confirm `QRF` begins counting down from `02:00`, down 5 of 6 patrol members so the last survivor turns `[RUNNER!]` and sprints north to `PatrolRetreatExit` (`RunnerEscaped`), then extract (`E`) and confirm `PARISH ALERT` and `HIDEOUT COMPROMISE` spiked on `HideoutScreen` and forecasted patrol strength increased. 4. Launch Raid 3, trigger loud contact, cache bergens (`B`) while holding `1` light pocket item, let `QRF` count down to `00:00`, and confirm `QRF OVERRUN` scatters the squad in Fighting Order—returning only the `1` pocket item on `HideoutScreen` while forfeiting cached bergens. | manual |
| DC-7 | `PatrolRunnersTests.Legacy_Slice1_scenarios_keep_EnablePatrolRunners_false_preserving_last_survivor_combat` and `QrfScatterTests.Legacy_Slice1_scenarios_keep_EnableQrfTimer_false` plus existing `PatrolAiRoutTests`, `PatrolFallbackWipeTests`, and Phase 01–02 suites | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
dotnet test tests/StayBehind.Core.Tests
```

For manual desktop verification of the Godot 4.7.2 shell:

```sh
godot --path src/StayBehind
```

## Test data

Pure in-memory F# `OperationState`, `SimulationState`, `SensorSnapshotDto`, and `OperationSnapshotDto` fixtures constructed inline per xUnit test, plus baked `NavigationMesh_farmstead` polygon validation for reinforcement spawns and `.tscn`/`.cs` reflection checks in `StayBehind.Core.Tests`. No database, external files, or network access required.
