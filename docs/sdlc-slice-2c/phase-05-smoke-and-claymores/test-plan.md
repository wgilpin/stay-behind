# Test plan — Phase 05 Visual Smoke & Claymore Ambush Ordnance

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `SmokeSightlineTests.UseKitItemAt_smoke_throws_within_16m_spawns_5_5m_cloud_after_fuse_and_dissipates_after_14s` + `SmokeSightlineTests.Smoke_throw_rejects_out_of_range_zero_count_and_dead_and_keeps_16_command_kinds` + `SmokeSightlineTests.Smoke_decrement_persists_through_raid_fold` | automated |
| DC-2 | `SmokeSightlineTests.Active_cloud_masks_soldier_patrol_drone_corpse_and_base_exposure_sightlines_until_dissipated` + `SmokeSightlineTests.Patrol_does_not_spot_soldier_through_smoke` | automated |
| DC-3 | `SmokeSightlineTests.Snapshot_exposes_smoke_clouds_and_SpatialSensorService_drops_pursuit_hold_through_smoke` (reflection on `StayBehind.dll`) | automated |
| DC-4 | `ClaymoreAmbushTests.UseKitItemAt_claymore_emplaces_within_3m_facing_target_and_arms_after_1_5s` + `ClaymoreAmbushTests.Claymore_emplace_rejects_out_of_range_zero_count_and_dead` | automated |
| DC-5 | `ClaymoreAmbushTests.Armed_tripwire_detonates_on_hostile_within_5m` + `ClaymoreAmbushTests.Clacker_detonates_only_owners_armed_command_mines` | automated |
| DC-6 | `ClaymoreAmbushTests.Detonation_kills_in_8m_arc_wounds_and_pins_to_14m_and_spares_outside_arc` + `ClaymoreAmbushTests.Detonation_raises_loud_alert_and_QRF_like_frag` | automated |
| DC-7 | `SmokeSightlineTests.Kit_bar_smoke_button_enters_16m_targeting_and_dispatches_UseKitItemAt` (smoke part) + `OrdnanceKitTargetingTests.Kit_bar_shows_claymore_and_clacker_buttons_and_dispatches_commands` + `OrdnanceKitTargetingTests.Claymore_targeting_respects_3m_range_cancel_and_G_key_unchanged` + `TacticalKitBarTests` | automated |
| DC-8 | `OrdnanceVfxAudioTests.CovertOrdnance_presenter_builds_smoke_and_claymore_visuals_without_BoxMesh` + `OrdnanceVfxAudioTests.CovertCues_return_byte_cues_for_smoke_and_claymore_events_and_keep_partial_counts` + `CombatSfxTests` + `BreachSensorsAndHudTests` | automated |
| DC-9 | Manual desktop playtest (steps below) | manual |

## Gaps

None.

## Manual steps — DC-9

1. Run `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`. Start a new campaign and keep the Day-1 presets (soldier-1 and soldier-2 carry smoke, soldier-4 carries a Claymore).
2. Launch a raid on the stitched `Farmstead` site.
3. Fire an unsuppressed shot to start a pursuit. Select soldier-1, click `SMOKE`, and click a point between the nearest patrol and the squad. Check: a grey cloud forms after about a second, the patrol stops firing and loses its pursuit within about 4 seconds, and the cloud fades out after about 14 seconds.
4. Select soldier-4, click `CLAY TRIP`, and click within 3m on the withdrawal lane, facing back toward the site. Check: a small mine appears with a tripwire line. Withdraw past it and wait for a pursuer to trigger it. Check the blast flash, the sound, and that casualties appear only in front of the mine.
5. Recover or reassign a Claymore (or start a new raid), emplace one with `CLAY CMD`, wait 2 seconds, and click `CLACKER`. Check that it fires at once.
6. Record pass or fail for each check in the epic-04 build note.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

`dotnet test` runs outside the sandbox (per `CONTEXT.md`). Rebuild the solution after any C# change so the reflection tests load the current `StayBehind.dll`.

## Test data

- Deterministic `SimulationState` fixtures: soldiers with Day-1 `SoldierLoadout` presets (`soldier-1` Smoke ×1, `soldier-4` Claymore ×1), plus hand-set counts (0, 1, 2) for rejection cases.
- Hand-built `SensorSnapshot.Sightlines` maps covering soldier↔patrol, `drone`↔patrol, patrol↔corpse node, and the `BaseExposure` pairs, with positions placed on either side of a cloud centre and alongside it (not crossing).
- Patrol and QRF members placed inside the arc at `5m`, `7.9m`, `8.1m`, `13.9m`, `14.1m`, and outside the arc at `61°` / `90°` / behind, plus one friendly soldier in the arc.
- `Operation.createNew ()` campaign raid for the raid-fold persistence check.
