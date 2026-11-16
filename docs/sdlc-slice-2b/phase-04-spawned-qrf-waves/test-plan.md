# Test plan — Phase 04 Spawned QRF Combat Waves

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `QrfWaveSpawningTests.Core_files_stay_under_750_lines_and_QrfWave_module_exposes_Dormant_Countdown_and_WaveActive_transitions` | automated |
| DC-2 | `QrfWaveSpawningTests.Woodland_raid_at_zero_spawns_Qrf_wave_instead_of_ScatteredByQrf_and_escalates_follow_up_waves_up_to_enemy_cap` | automated |
| DC-3 | `QrfWaveSpawningTests.Qrf_pursuers_sweep_withdrawal_corridor_never_rout_or_skew_garrison_runners_and_fold_ParishAlert_and_exposure` | automated |
| DC-4 | `ThreatAudioAndQrfHudTests.ThreatAudioPresenter_partial_files_stay_under_750_lines_and_emit_QrfWaveSpawned_3D_cues_while_preserving_OffScreenThreatAudio_contracts` and `ThreatAudioAndQrfHudTests.SimulationHost_and_TacticalHud_surface_QrfWaveSpawned_signal_and_WaveActive_break_contact_banner` | automated |
| DC-5 | `CorridorQrfVerificationTests.HedgerowLane_and_stitched_routes_provide_navmesh_valid_POI_and_corridor_QrfEntryAnchors_and_steer_spawned_waves_across_seams` (plus batched headless Godot 4.7 `--script` verification across `RaidHost.tscn` during Epic 03 build) | automated |
| DC-6 | Manual step (backed by `CorridorQrfVerificationTests.Stitched_RoadsideRelay_rigging_spawns_live_Qrf_waves_and_requires_physical_woodland_extraction`): 1. Run `/usr/local/share/dotnet/dotnet build StayBehind.sln`, then launch `/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`. 2. Launch a raid on `Farmstead` (or `Roadside Relay`), fire a shot or rig `Comms Relay` to start `QRF: MM:SS`, and hold position until `00:00`. 3. Confirm the raid does **not** end in teleport-scatter; instead `TacticalHud` switches to `QRF WAVE 1 DEPLOYED — BREAK CONTACT TO WOODS!` (`QRF: WAVE 1 [NEXT MM:SS]`), a directional arrival audio cue plays, and Russian QRF troopers spawn on the flanks and sweep down `HedgerowLane` toward your squad. 4. Fight/withdraw south across both chunk seams into `WOODLAND BASE` (`E` or right-click) and click `RETURN TO HIDEOUT` to confirm `HideoutCompromise` and `ParishAlert` reflect wave escalation and any entry LOS/proximity exposure. | manual |
| DC-7 | `QrfWaveSpawningTests.Legacy_BaseEntrance_None_scenarios_preserve_ScatteredByQrf_and_PlayerCommandKind_stays_at_14` plus existing `QrfScatterTests`, `OffScreenThreatAudioTests`, and the full `StayBehind.Core.Tests` suite | automated |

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

Inline pure-F# `SimulationState`, `OperationState`, `RaidMapDefinition`, and `SensorSnapshot` fixtures, `StayBehindAssemblyContext` collectible reflection checks against compiled `StayBehind.dll`, and `.tscn` / `.json` route inspection in `StayBehind.Core.Tests`. No database, network, or external services required.
