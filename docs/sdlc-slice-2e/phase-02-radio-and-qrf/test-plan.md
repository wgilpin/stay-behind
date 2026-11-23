# Test plan — Phase 02 Physical Discovery-to-Radio Chain, Audio Cue & QRF Routing

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `RadioAlarmChainTests.Corpse_sighting_walks_to_body_inspects_then_discovers_and_seeks_radio_cover` + `CorpseDiscoveryTests` | automated |
| DC-2 | `RadioAlarmChainTests.SeekingRadioCover_uses_nearby_cover_or_crouch_fallback_then_emits_RadioCallStarted_once` + `SabotageThermiteTests` | automated |
| DC-3 | `RadioAlarmChainTests.Killing_caller_in_any_alarm_phase_cancels_radio_while_completed_transmission_triggers_QRF` | automated |
| DC-4 | `RadioAlarmChainTests.Awareness_one_without_loud_shot_or_completed_radio_keeps_QRF_dormant_while_loud_acoustics_trigger_immediately` + updated `QrfWaveSpawningTests` / `LocalAlertsAndParishQrfTests` / `GarrisonPlannerAndBridgeTests` / `QrfScatterTests` | automated |
| DC-5 | `QrfWaveSpawningTests.Qrf_marches_to_QrfDispatchOrigin_and_holds_when_unspotted_while_refreshing_and_clamping_standoff_when_spotted` + `LocalAlertsAndParishQrfTests` | automated |
| DC-6 | `RadioAudioAndCoverSensorTests.SpatialSensorService_probes_cover_for_SeekingRadioCover_and_CombatAudioPresenter_routes_sfx_radio_call_3D` | automated |
| DC-7 | `RadioAudioAndCoverSensorTests.Phase02_core_sensor_and_audio_files_respect_line_caps_partial_counts_and_zero_Godot_refs` | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`

## Test data

Deterministic in-memory `SimulationState` scenarios constructed via `Interop.CreateSlice1Scenario`, `Operation.createNewParishWithSeed`, synthetic `SensorSnapshot` sightlines and `NearbyCover` entries, and `StayBehindAssemblyContext` reflection against `StayBehind.dll` (`SpatialSensorService` cover-probe helpers and `CombatAudioPresenter` `TryResolveActionOrStingCue` / `BuildCovertProceduralPcm16Data`).
