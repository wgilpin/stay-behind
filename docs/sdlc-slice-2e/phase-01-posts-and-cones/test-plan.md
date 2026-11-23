# Test plan — Phase 01 Stationary Bivouac Posts, Narrow Cones & Ground Concealment

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `PatrolGoalsTests.Bivouac_holds_campfire_warmers_and_outer_sentries_stationary_at_posts_while_VillageSweep_walks_loops` + `OffScreenThreatAudioTests` (`Bivouac` silent vs. `VillageSweep` footsteps) + Parish low-alert vs. high-alert patrol movement check | automated |
| DC-2 | `PatrolAwarenessShockTests.Directional_vision_cones_detect_in_narrow_forward_arc_reduced_peripheral_and_1_5m_rear_proximity` | automated |
| DC-3 | `PatrolAwarenessShockTests.Slower_awareness_buildup_gives_prone_multi_second_concealment_and_dawn_scales_range_only` | automated |
| DC-4 | `CorpseDiscoveryTests.Undiscovered_corpses_use_0_25x_ground_concealment_range_in_core_and_SpatialSensorService` | automated |
| DC-5 | `CorpseDiscoveryTests.Silent_kill_corpses_have_no_checkin_timer_and_never_emit_CheckInMissed` + `LocalAlertsAndParishQrfTests` | automated |
| DC-6 | `PatrolAwarenessShockTests.Phase01_core_and_sensor_files_respect_line_caps_and_zero_Godot_dependency` | automated |

Every done criterion has a row. A criterion with no row is a gap.

## Gaps

None.

## How to run

`/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`

## Test data

Deterministic in-memory `SimulationState` scenarios constructed via `Interop.CreateSlice1Scenario`, `Operation.createNewParishWithSeed`, and `StayBehindAssemblyContext` reflection against `StayBehind.dll` (`SpatialSensorService.SelectUndiscoveredCorpseSightlinePairs` and `ThreatAudioPresenter` off-screen footstep tracker).
