# Epic 02 — Hover-Lock Auto-Transition, Battery Depletion, and Recall

**Phase:** 04 Recon Drone, Weather, and Farmstead Polish
**Goal:** Automatically switch a `Piloted` quadcopter to a draining `HoverLocked` aerial camera whenever its operator moves or is downed, support manual `OrderGroundDrone` (`G`) landing and `0.0` battery forced grounding, and surface live drone telemetry on `TacticalHud`.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, ordering a piloting operator to move, attack, revive, cache bergens, or extract — or the operator dropping to `0` HP — automatically transitions `Drone.FlightMode` from `Piloted` to `HoverLocked` at its current aerial coordinate, freeing the operator to maneuver and fight while the quadcopter stays aloft spotting enemies and draining battery. Selecting the operator and pressing `Q` (or issuing `PilotDrone`) resumes `Piloted` flight from the hover-locked position, pressing `G` (`OrderGroundDrone`) lands/grounds the drone (`FlightMode = Grounded`, pausing battery drain), and draining `Battery` to `0.0f` forces `FlightMode = Grounded` (returning a `Piloted` operator to `Hold`). `Interop.fs` computes `SignalQuality` (`0.0..1.0` from link distance, battery, and weather) and `TacticalHud` displays live `DRONE` mode, battery percentage, and signal status.

## Acceptance criteria

- **AC-1** — Given a drone in `FlightMode = Piloted` at `hoverPos` with its operator locked in `Stance = Kneeling`, when its operator receives `MoveSoldier` (or `AttackTarget`, `Revive`, `CacheBergens`, `Extract`) or drops to `0` HP, then `Drone.FlightMode` transitions to `HoverLocked` at `hoverPos`, a living operator returns to `Stance = Standing` to execute the new ground order (or downs cleanly at `0` HP), and subsequent ticks continue draining `Drone.Battery` while preserving overhead `"drone"` patrol spotting.
- **AC-2** — Given a drone in `FlightMode = HoverLocked` with `Battery > 0.0f`, when `PlayerCommandDto.PilotDrone` is issued for the living operator, then `Drone.FlightMode` resumes `Piloted` from its hover-locked position and locks the standing operator back in `Kneeling`; conversely, when `PlayerCommandDto.GroundDrone` is issued, `Drone.FlightMode` becomes `Grounded`, any `PilotDrone` operator returns to `Hold` and `Standing`, and battery drain stops.
- **AC-3** — Given an airborne drone (`Piloted` or `HoverLocked`) whose `Battery` drains to `0.0f` on a simulation step, when `Interop.Step` completes, then `Battery` clamps to `0.0f`, `Drone.FlightMode` transitions to `Grounded` (ending overhead spotting and rejecting re-launch), any operator in `ActiveOrder = PilotDrone` returns to `Hold` and `Standing`, and `DroneSnapshotDto.SignalQuality` reports `0.0f` (scaling in `0.0..1.0` with distance/max-range and battery while airborne).
- **AC-4** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when the player flies `DroneActor` over the farmyard, exits drone control (`Q`), and right-clicks terrain to move `soldier-1`, then `soldier-1` walks while `DroneActor` hovers in place (`DRONE: HOVER-LOCKED` on `TacticalHud`) spotting enemies as battery drains, and pressing `G` grounds `DroneActor` (`DRONE: GROUNDED`).

## Tests

- `DroneHoverBatteryTests.Operator_ground_order_or_downing_transitions_Piloted_drone_to_HoverLocked_preserving_spotting` — verifies `Piloted -> HoverLocked` auto-transition on operator ground orders and `0` HP downing, continued spotting, and ongoing battery drain (`AC-1`).
- `DroneHoverBatteryTests.GroundDrone_lands_airborne_drone_and_SignalQuality_scales_with_range_and_battery` — verifies resuming `Piloted` from `HoverLocked`, manual `GroundDrone` landing/drain halt, and `SignalQuality` range/battery scaling (`AC-2`, `AC-3`).
- `DroneHoverBatteryTests.Battery_depletion_forces_drone_Grounded_and_releases_piloted_operator_to_Hold` — verifies `0.0f` battery clamp, forced `Grounded` state, operator release from `PilotDrone` to `Hold`, and re-launch rejection at `0.0f` battery (`AC-3`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies `Piloted -> HoverLocked` operator move, live `TacticalHud` drone readout, and `G` grounding (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/DroneHoverBatteryTests.fs`

## Out of scope

Weather-driven drone grounding and cold-battery multipliers (`Epic 03`), electronic warfare jammers (out of Slice 1 scope), and drone camera static shader visuals (Phase 07, which consumes `DroneSnapshotDto.SignalQuality`).

## Notes

- Depends on `Epic 01` (`DroneState` flight and `DroneActor.tscn`); independent of `Epic 03` (`Weather.fs`).
- When `CommandController.IsDroneControlMode` is toggled off with `Q` (or when another soldier is selected), keep `Drone.FlightMode` unchanged until the operator actually receives a ground command or `GroundDrone` (`G`) so pausing/switching selection never drops an active drone unexpectedly.
- When `GroundDrone` transitions an airborne drone to `Grounded`, sync its grounded position back to the operator (if living) and hide or park `DroneActor` cleanly in `ActorPresenter.cs`.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Added `OrderGroundDrone of actorId: ActorId option` in `src/StayBehind.Core/Domain.fs` and `PlayerCommandKind.GroundDrone` + `PlayerCommandDto.GroundDrone` in `src/StayBehind.Core/Interop.fs`.
- Updated `src/StayBehind.Core/Simulation.fs` to auto-transition `Drone.FlightMode` from `Piloted` to `HoverLocked` at its current aerial coordinate whenever the operator receives a ground order (`MoveSoldier`, `OrderAttackTarget`, `OrderCacheBergens`, `OrderReviveAlly`, `OrderExtract`, `OrderExtractSquad`) or drops to `0` HP (including in-step patrol fire), while keeping `"drone"` spotting and battery drain active.
- Implemented `OrderGroundDrone` landing (syncing grounded position to living operator, releasing `PilotDrone` order/stance back to `Hold`/`Standing`, halting battery drain) and `0.0f` battery clamping + forced `Grounded` transition (ending spotting, releasing `PilotDrone` operators, rejecting re-launch, reporting `0.0f` `SignalQuality`).
- Added `ground_drone` (`G`) input action in `src/StayBehind/project.godot`, `CommandController.HandleGroundDrone` and `_Process` stale-pilot cleanup in `CommandController.cs`, `DroneSignalQuality`/`DroneOperatorId` in `SimulationHost.cs`, grounded label reset in `ActorPresenter.cs`, and live `DroneStatusLabel` (`DRONE: GROUNDED | PILOTED | HOVER-LOCKED`) + `DroneTelemetryLabel` (`BAT` / `SIG`) in `TacticalHud.tscn` and `TacticalHud.cs`.
- Verified `AC-4` / `DC-4` headlessly on `FarmsteadSlice1.tscn` using `/Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic02_hover_battery.gd`.

### Tests added

- `tests/StayBehind.Core.Tests/DroneHoverBatteryTests.fs`:
  - `Operator_ground_order_or_downing_transitions_Piloted_drone_to_HoverLocked_preserving_spotting`
  - `GroundDrone_lands_airborne_drone_and_SignalQuality_scales_with_range_and_battery`
  - `Battery_depletion_forces_drone_Grounded_and_releases_piloted_operator_to_Hold`

### Suite result

- `/usr/local/share/dotnet/dotnet build --no-restore /Users/will/projects/stay-behind/StayBehind.sln` -> `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-build /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests` -> `Passed! - Failed: 0, Passed: 46, Skipped: 0, Total: 46, Duration: 43 ms - StayBehind.Core.Tests.dll (net10.0)`
- `/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/09c1d8d6-c81d-49a9-8983-d54e0afee8c7/scratch/verify_epic02_hover_battery.gd` -> `CHECKPOINT_HOVER_OK status=DRONE: HOVER-LOCKED telemetry=BAT: 96% | SIG: 64% spotted=6 bat=0.96000289916992` / `PASS_AC4_DC4 status=DRONE: GROUNDED telemetry=BAT: 96% | SIG: 0% battery=0.96000289916992` (exit code 0)

### Deviations from the plan

None (provided overloaded `PlayerCommandDto.GroundDrone()` and `PlayerCommandDto.GroundDrone(actorId)` so callers and `CommandController.cs` can ground an airborne drone regardless of current selection).

### Follow-ups

None.

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `DroneHoverBatteryTests.Operator_ground_order_or_downing_transitions_Piloted_drone_to_HoverLocked_preserving_spotting` |
| AC-2 | yes | `DroneHoverBatteryTests.GroundDrone_lands_airborne_drone_and_SignalQuality_scales_with_range_and_battery` |
| AC-3 | yes | `DroneHoverBatteryTests.Battery_depletion_forces_drone_Grounded_and_releases_piloted_operator_to_Hold` |
| AC-4 | yes | `Manual: DC-4 walkthrough (test-plan.md)` (verified headless on `FarmsteadSlice1.tscn` via `verify_epic02_hover_battery.gd`) |

### Drift

None — `StayBehind.Core` has zero `GodotSharp` dependencies, `SensorSnapshot` and `Interop.fs` DTO boundaries remain intact, and weather/EW/shaders remain out of scope.

### Findings

None.

### Follow-ups

- Optional manual desktop GUI sanity playtest (`godot --path src/StayBehind`) for `DC-4`, since headless `verify_epic02_hover_battery.gd` verified the scene end-to-end.
