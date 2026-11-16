# Test plan — Phase 05 Suppression & Grenades

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `AmbienceAudioSplitTests.AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts` | automated |
| DC-2 | `SuppressionAndPinningTests.Sustained_fire_builds_cover_mitigated_suppression_degrades_aim_and_speed_and_pins_patrol_and_Qrf_AI_without_breaking_single_shot_return_fire` and `SuppressionAndPinningTests.TacticalHud_and_ActorPresenter_surface_SUPP_and_PINNED_indicators` | automated |
| DC-3 | `GrenadesAndFinaleTests.ThrowGrenade_consumes_finite_stock_ticks_fuse_applies_cover_mitigated_shrapnel_and_heavy_pinning_suppression_and_triggers_Qrf` | automated |
| DC-4 | `GrenadesAndFinaleTests.PlayerCommandKind_widens_to_15_with_G_targeting_CommandController_UI_and_explosion_audio_arc_VFX_zero_BoxMesh_and_hideout_readout` | automated |
| DC-5 | `GrenadesAndFinaleTests.OperationSession_carries_over_expended_and_scavenged_grenades_and_RaidHost_executes_grenade_pin_and_extract` (plus batched headless Godot 4.7 `--script` verification on `RaidHost.tscn` during Epic 03 build) | automated |
| DC-6 | Manual step (backed by `GrenadesAndFinaleTests.OperationSession_carries_over_expended_and_scavenged_grenades_and_RaidHost_executes_grenade_pin_and_extract`): 1. Run `/usr/local/share/dotnet/dotnet build StayBehind.sln`, then launch `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`. 2. Confirm `HideoutScreen` displays `GRENADES: 4` and launch stitched `Farmstead` (`RaidHost.tscn`). 3. Engage a patrol to observe `[SUPP]` / `[PINNED]` tags under sustained fire, then select a soldier with grenades, press `G` (`[G: AIM GRENADE]`), and right-click enemy cover within `16m`; confirm the grenade arcs through 3D space, detonates after `1.6s` with flash/explosion SFX, damages/downs enemies, and pins (`[PINNED]`) nearby survivors or pursuing QRF troopers. 4. Break contact down `HedgerowLane` into `WOODLAND BASE` (`E`), verify grenade carryover on `HideoutScreen`, then raid `Roadside Relay`, rig `Comms Relay`, use a grenade to pin inbound QRF pursuers while withdrawing to `WOODLAND BASE`, and confirm `OPERATION COMPLETE — RELAY DESTROYED`. | manual |
| DC-7 | `AmbienceAudioSplitTests.AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts` and `GrenadesAndFinaleTests.Standalone_fallbacks_engine_free_Core_zero_BoxMesh_and_750_line_ceiling_hold_across_entire_solution` plus the full `StayBehind.Core.Tests` suite | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

For headless Godot 4.7 verification and manual desktop walkthrough:

```sh
/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind
```

## Test data

Inline pure-F# `SimulationState`, `OperationState`, `ActiveGrenade`, and `SensorSnapshot` fixtures, `StayBehindAssemblyContext` collectible reflection checks against compiled `StayBehind.dll`, PCM16 `.wav` + `.import` validation for `sfx_grenade_explode.wav`, and `.tscn` / source-line checks in `StayBehind.Core.Tests`. No database, network, or external services required.
