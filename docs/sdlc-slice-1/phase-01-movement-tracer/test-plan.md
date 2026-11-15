# Test plan — Phase 01 Isometric Squad Movement Tracer

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `InteropSeamTests.Core_assembly_has_zero_GodotSharp_references` and `InteropSeamTests.CreateScenario_seeds_four_holding_soldiers_at_configured_spawns` via `dotnet test tests/StayBehind.Core.Tests` | automated |
| DC-2 | `MovementTracerTests.Step_advances_only_moving_soldier_along_nav_steer` and `MovementTracerTests.Step_clamps_position_to_target_and_returns_to_Hold_on_arrival` | automated |
| DC-3 | `SquadOrderTests.MoveSoldier_routes_multiple_selected_soldiers_independently`, `SquadOrderTests.MoveSoldier_replaces_in_flight_destination_for_same_soldier`, and `PauseQueueTests.Queued_command_batch_applies_latest_destination_when_soldier_reordered_while_paused` | automated |
| DC-4 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Confirm `FarmsteadSlice1` opens with zero errors in the Godot output log and displays four distinct squad soldiers at their spawn positions on walkable ground alongside greybox hedgerows, stone walls, and a single-storey shed. | manual |
| DC-5 | Manual step (backed by `CameraRigMathTests` bounds/yaw math): 1. Run `godot --path src/StayBehind`. 2. Pan with `W`, `A`, `S`, `D` and arrow keys (cardinal and diagonal) and confirm the orthogonal isometric view translates parallel to screen axes and clamps cleanly at map edges. 3. Zoom in and out with the mouse wheel and `+`/`-` keys and confirm orthographic size stops cleanly at minimum and maximum bounds without inverting or clipping terrain. | manual |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind` and left-click Soldier 1; confirm only Soldier 1 shows a selection indicator, left-click Soldier 2 to switch selection, then press `Escape` (or left-click empty ground) to confirm selection clears. 2. Select Soldier 2 and right-click walkable ground behind a greybox hedgerow or wall; confirm Soldier 2 navigates around the obstacle along `NavigationRegion3D` and stops at the clicked destination while uncommanded squadmates hold position. 3. Order two soldiers to separate points and confirm both navigate independently. | manual |
| DC-7 | Manual step (backed by `PauseQueueTests` zero-`dt` and FIFO batch tests): 1. Run `godot --path src/StayBehind`, order Soldier 1 to a distant point, and press `Spacebar` mid-walk; confirm `PAUSED` appears on the HUD and Soldier 1 freezes in place. 2. While paused, pan/zoom the camera, select Soldier 2 and right-click point A, then select Soldier 3 and right-click point B; confirm all soldiers remain frozen while `PAUSED` is shown. 3. Press `Spacebar` to unpause; confirm `PAUSED` clears and Soldiers 1, 2, and 3 immediately move toward their respective destinations. | manual |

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

Pure in-memory F# scenario configurations and `Interop` value-type DTO fixtures (`ScenarioConfigDto`, `SensorSnapshotDto`, `PlayerCommandDto`) constructed inline per xUnit test. No database, external files, or running Godot instance required for automated tests.
