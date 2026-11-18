# Test plan — Phase 04 Delay-Fuzed PE8 & Silent Thermite Sabotage

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `SabotagePe8Tests.UseKitItemAt_pe8_arms_exterior_fixture_for_60s_without_alert_or_qrf` + `SabotagePe8Tests.Pe8_plant_rejects_out_of_range_zero_count_dead_interior_and_already_armed_and_keeps_16_command_kinds` | automated |
| DC-2 | `SabotagePe8Tests.Armed_pe8_counts_down_then_blasts_and_starts_qrf_if_squad_still_in_raid` | automated |
| DC-3 | `SabotagePe8Tests.Arming_relay_mast_sets_IsRelayRigged_without_QrfTriggered_and_Interact_on_relay_no_longer_rigs` + updated `CommsRelayFinaleTests`, `GrenadesAndFinaleTests`, `StitchedRuralRoutesTests`, `CorridorQrfVerificationTests` | automated |
| DC-4 | `SabotageThermiteTests.UseKitItemAt_thermite_burns_interior_fixture_8s_to_DestroyedSilent_with_no_loud_event` + `SabotageThermiteTests.Thermite_plant_rejects_exterior_out_of_range_zero_count_and_dead` | automated |
| DC-5 | `SabotageThermiteTests.Patrol_with_los_to_burning_fixture_investigates_and_starts_radio_qrf` + `SabotageThermiteTests.No_los_or_smoke_masked_los_leaves_patrol_unaware` | automated |
| DC-6 | `SabotageThermiteTests.Destroyed_generator_or_vehicle_extends_qrf_countdown_and_wave_arrival_by_50_percent` | automated |
| DC-7 | `SabotageResolutionTests.Extract_with_armed_relay_pe8_resolves_blast_off_map_to_victory_with_post_blast_alert` + `SabotageResolutionTests.Extract_with_thermited_relay_rack_wins_with_no_alert_bonus` + `SabotageResolutionTests.Wiped_squad_never_wins_and_unrecovered_charges_are_forfeited` + existing `ExtractionVictoryTests`, `OperationLoopTests` | automated |
| DC-8 | `SabotageBridgeHudTests.Snapshot_exposes_fixture_states_timers_and_soldier_charges` + `SabotageBridgeHudTests.SimEventKind_appends_26_to_28_after_ClaymoreDetonated_and_events_map` + `SabotageBridgeHudTests.Kit_bar_shows_pe8_and_thermite_buttons_and_dispatches_UseKitItemAt` (reflection on `StayBehind.dll`) + `SabotageBridgeHudTests.Relay_objective_text_covers_both_modes` + `SabotageBridgeHudTests.Sabotage_presenter_and_audio_cues_build_without_BoxMesh` + `TacticalKitBarTests` + `OrdnanceKitTargetingTests` + `AmbienceAndUiSfxTests` | automated |
| DC-9 | `SabotageFixtureScenesTests.Roadside_and_Farmstead_chunks_declare_sabotage_fixture_anchors_with_expected_kinds` + `SabotageFixtureScenesTests.Planner_lists_sabotage_fixtures_in_map_definition` + headless `verify_sabotage_fixtures.gd` (batched scene load) | automated |
| DC-10 | Manual desktop playtest (steps below) | manual |
| DC-11 | `WholeSquadSelectionTests.SquadFormation_computes_distinct_clamped_offsets_and_steps_living_group_to_non_overlapping_positions` + `WholeSquadSelectionTests.Group_selection_selects_living_toggles_shift_click_prunes_casualties_and_cancels_single_operator_modes` + `WholeSquadSelectionTests.Group_right_click_and_stance_sprint_resolve_group_move_focus_fire_and_nearest_single_operator_actions` + `WholeSquadSelectionTests.ActorPresenter_and_TacticalHud_render_multi_rings_roster_button_and_group_card_without_BoxMesh_or_mouse_filter_regressions` + existing `SquadOrderTests`, `PresenterInputSplitTests`, `TacticalKitBarTests`, `AmbienceAndUiSfxTests` | automated |

## Gaps

None.

## Manual steps — DC-10

1. Run `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`. Start a new campaign. Keep the Day-1 presets (soldier-3 carries PE8 and thermite).
2. Launch a raid on the stitched `RoadsideRelay` site. Select soldier-3, click `PE8`, and click the relay mast within 3 m. Check: no alarm, a timer shows near 60 s, and no QRF starts.
3. Order the squad to the woodland base and extract before the timer ends. Check: campaign victory and a raised Parish Alert on the next screen.
4. Start a new campaign and raid again. Breach the backroom door with a pry bar, select soldier-3, click `THERMITE`, and click the relay rack. Check: a quiet burn of about 8 s, a wrecked rack, no blast sound, and no QRF unless a patrol is in sight.
5. Burn the generator too. Check that the QRF timer, if started by a later shot, runs longer.
6. Record pass or fail for each check in the epic-05 build note.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

`dotnet test` runs outside the sandbox (per `CONTEXT.md`). Rebuild the solution after any C# change so the reflection tests load the current `StayBehind.dll`. The headless scene check runs outside the sandbox: `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script <abs path>/verify_sabotage_fixtures.gd`.

## Test data

- Deterministic `SimulationState` fixtures: soldier-3 style loadout (`DelayPe8Charges = 1`, `ThermiteCharges = 1`), hand-set counts (0, 1) for rejection cases, fixtures `relay-mast-pe8`, `relay-rack-thermite`, `relay-generator`, `farm-vehicle` placed at 2.9 m and 3.1 m from the soldier.
- Hand-built `SensorSnapshot.Sightlines` for patrol↔fixture pairs, with and without a live smoke cloud across the segment.
- `Operation.createNew ()` campaign raids on `RoadsideRelay` for the fold tests, with the squad extracted, wiped, and partly KIA.
- Four-soldier `SimulationState` / `SimulationSnapshotDto` fixtures (all 4 living, mixed living + `0`-HP casualties, and near-boundary `MapBounds` destinations) for `WholeSquadSelectionTests`.
