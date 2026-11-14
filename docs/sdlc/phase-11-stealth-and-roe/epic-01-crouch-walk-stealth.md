# Epic 01 — Persistent Crouch-Walk and Wall Stealth

**Phase:** 11 Squad Stealth, Leopard Crawl, and ROE
**Goal:** Let crouched (`Kneeling`) soldiers move along stone walls and hedgerows at `0.65x` crouch-walk speed without standing up or breaking `0.85m` `CoverLayer` line-of-sight occlusion.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After this epic, pressing `C` (`toggle_stance`) puts a selected soldier into `SoldierStance.Kneeling` without cancelling active movement (`MoveTo`, `ReviveAlly`, `Extract`, or `AttackTarget` chase), and issuing new ground movement orders while `Kneeling` keeps the soldier crouched instead of snapping back to `Standing`. Crouched soldiers advance at `0.65x` of their effective standing walk speed (`KneelingMoveSpeedMultiplier = 0.65f`, combining with `HpRatio` and `BergenSpeedMultiplier`), clear active sprinting when entering `Kneeling`, and stand back up to `Standing` whenever `SetSprint(actorId, true)` (`Shift`) or `SetStance(actorId, Standing)` (`C`) is issued. Because `SpatialSensorService` and `FogOfWarRenderer` sample `Kneeling` sightlines at `0.85m` against `Terrain | Obstacles | Cover` (`1 | 4 | 16`), a squadmate can sneak unseen behind `StoneWallWest` and `HedgerowNorth` while losing direct over-wall player vision (relying on overhead `DroneActor` recon or standing up to peek), and `ActorPresenter` plays a crouch-scaled walk cycle with `[KNEEL]` / `STANCE: KNEEL` readouts.

## Acceptance criteria

- **AC-1** — Given a living soldier in `Kneeling` (or a moving soldier toggled into `Kneeling` via `SetStance(actorId, Kneeling)`), when `MoveSoldier`, `OrderReviveAlly`, `OrderExtract`, or out-of-range `OrderAttackTarget` movement is stepped, then `Stance` remains `Kneeling`, `IsSprinting` is `false`, and per-tick ground displacement scales by `0.65x` relative to `Standing` under identical `Hp` and `CarryingBergen` state.
- **AC-2** — Given a living soldier in `Kneeling` with available stamina, when `SetSprint(actorId, true)` is stepped (and the soldier is not locked in `PilotDrone`), then `Stance` transitions to `Standing` and `IsSprinting` becomes `true`; conversely, when `SetStance(actorId, Kneeling)` is stepped on a sprinting soldier, `IsSprinting` becomes `false`, `Stance` becomes `Kneeling`, and any active `MoveTo` order continues at crouch-walk speed rather than halting into `Hold`.
- **AC-3** — Given a soldier crouch-walking (`Kneeling` + `MoveTo`) behind a `Cover` (`layer 16`) stone wall or hedgerow on `FarmsteadSlice1`, when `SpatialSensorService` and `FogOfWarRenderer` sample sightlines across ticks, then the moving soldier's eye height remains `0.85m` (`CoverLayer` occluded, `HasLineOfSight = false` to patrol observers on the far side and ground fog-of-war blocked across the wall) until the soldier stands (`1.5m`) or passes an open gap.
- **AC-4** — Given `ActorPresenter` and `TacticalHud` presenting a `Kneeling` soldier with `MoveTo` velocity, when rendered in `FarmsteadSlice1`, then the humanoid rig stays visibly lowered in crouch posture with crouch-scaled locomotion playback, `[KNEEL]` / `STANCE: KNEEL` remains displayed on `Label3D` and `TacticalHud`, and `Interop.PreviewCommands` reflects `SetStance` immediately while paused.
- **AC-5** — Given `StayBehind.Core` has been intentionally extended for Phase 11, when the full test suite runs, then `StayBehind.Core` enforces zero assembly/project dependency on `GodotSharp` per [ADR 0001](../../../adr/0001-fsharp-core-sensor-snapshot.md) without failing obsolete Phase 05–08 SHA-256 file-hash locks.

## Tests

- `SoldierStanceTests.Kneeling_persists_across_MoveTo_ReviveAlly_Extract_and_AttackTarget_at_crouch_walk_speed` — proves `Kneeling` stays active across movement orders and scales displacement by `0.65x` (`AC-1`).
- `SoldierStanceTests.SetSprint_stands_kneeling_soldier_up_and_SetStance_Kneeling_clears_sprint_without_cancelling_MoveTo` — proves sprint/kneel mutual exclusion, continuous `MoveTo` preservation, `PreviewCommands` update while paused, and `PilotDrone` stance lock (`AC-2`, `AC-4`).
- `CrouchWalkPresentationTests.Moving_kneeling_soldier_preserves_cover_layer_occlusion_and_crouch_animation_scaling` — proves `0.85m` `CoverLayer` sightline/fog occlusion config and `ActorPresenter` crouch-walk posture/animation speed scaling (`AC-3`, `AC-4`).
- Updated architectural boundary tests in `RuralEnvironmentTests.fs`, `RiggedSoldiersGearTests.fs`, `ShadersAtmosphereTests.fs`, and `CombatSfxTests.fs` — proves `StayBehind.Core` has zero `GodotSharp` references while allowing Phase 11+ simulation changes (`AC-5`).

## Files

- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/SoldierStanceTests.fs`
- `tests/StayBehind.Core.Tests/CrouchWalkPresentationTests.fs`
- `tests/StayBehind.Core.Tests/RuralEnvironmentTests.fs`
- `tests/StayBehind.Core.Tests/RiggedSoldiersGearTests.fs`
- `tests/StayBehind.Core.Tests/ShadersAtmosphereTests.fs`
- `tests/StayBehind.Core.Tests/CombatSfxTests.fs`

## Out of scope

`SoldierStance.Prone` leopard crawling, bergen-cache stance gating, procedural `prone`/`crawl` `.fbx` clips (Epic 02), and squad-wide `Weapons Hold / Tight / Free` ROE controls (Epic 03).

## Notes

- Resolves Review Finding 1 from Phase 04 `epic-05-stance-toggle.md` (`Simulation.fs:218-221`, `278-280`, `324-330`, `396-398`, `564-584`) by making crouch-movement intentional and uniform across all ground movement orders at `KneelingMoveSpeedMultiplier = 0.65f`.
- `OrderCacheBergens` continues to operate stationary in-place and preserves the soldier's current stance.
- Phase 05–08 tests (`RuralEnvironmentTests.fs:48`, `RiggedSoldiersGearTests.fs:66`, `ShadersAtmosphereTests.fs:28`, `CombatSfxTests.fs:101`) locked Phase 04 SHA-256 file hashes of `src/StayBehind.Core/*.fs` for the presentation-only phases. Replace those hardcoded digest tables with an explicit check on `typeof<SimulationState>.Assembly.GetReferencedAssemblies()` and `StayBehind.Core.fsproj` confirming zero `GodotSharp` / `Godot` dependency ([ADR 0001](../../../adr/0001-fsharp-core-sensor-snapshot.md)).

## Build note — 2026-11-14

### Tasks done

- Added `Simulation.KneelingMoveSpeedMultiplier = 0.65f` and `preservedMoveStance` in `src/StayBehind.Core/Simulation.fs` so living soldiers not in `PilotDrone` preserve `SoldierStance` across `MoveSoldier`, `OrderAttackTarget`, `OrderCacheBergens`, `OrderReviveAlly`, `OrderExtract`, and `OrderExtractSquad`, while breaking out of `PilotDrone` still restores `SoldierStance.Standing`.
- Updated `SetStance` and `normalizeSoldierPostCommand` in `src/StayBehind.Core/Simulation.fs` so `SetStance(_, Kneeling)` clears `IsSprinting` without cancelling active movement orders, and `stepSoldier` scales movement speed by `KneelingMoveSpeedMultiplier` while gating sprint off when `Kneeling`.
- Exposed `SpatialSensorService.GetSightlineEyeHeight` and `SpatialSensorService.GetSightlineCollisionMask` in `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs` and reused `GetSightlineEyeHeight` in `src/StayBehind/Scripts/Presentation/FogOfWarRenderer.cs`.
- Extracted `ActorPresenter.ComputeMoveSpeedScale`, `ActorPresenter.ResolveTargetAnimState`, and `ActorPresenter.ComputeRigOffsetY` (`CrouchRigOffsetY = -0.34f`) in `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` so crouch-walking drives `"move"` at `0.65x` playback speed with lowered crouch posture while preserving `Label3D` ` [KNEEL]` and `TacticalHud` `STANCE: KNEEL`.
- Updated Phase 05–08 boundary tests in `RuralEnvironmentTests.fs`, `RiggedSoldiersGearTests.fs`, `ShadersAtmosphereTests.fs`, and `CombatSfxTests.fs` to check `StayBehind.Core.fsproj`, `src/StayBehind.Core/*.fs`, and `typeof<SimulationState>.Assembly.GetReferencedAssemblies()` for zero `Godot` / `GodotSharp` references instead of locked SHA-256 file hashes.

### Tests added / updated

- `SoldierStanceTests.Kneeling_persists_across_MoveTo_ReviveAlly_Extract_and_AttackTarget_at_crouch_walk_speed` (added/replaced legacy Phase 04 assertion in `tests/StayBehind.Core.Tests/SoldierStanceTests.fs`)
- `SoldierStanceTests.SetSprint_stands_kneeling_soldier_up_and_SetStance_Kneeling_clears_sprint_without_cancelling_MoveTo` (added/replaced legacy Phase 04 assertion in `tests/StayBehind.Core.Tests/SoldierStanceTests.fs`)
- `CrouchWalkPresentationTests.Moving_kneeling_soldier_preserves_cover_layer_occlusion_and_crouch_animation_scaling` (added in `tests/StayBehind.Core.Tests/CrouchWalkPresentationTests.fs`, registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`)
- Updated ADR 0001 boundary invariant tests in `RuralEnvironmentTests.fs`, `RiggedSoldiersGearTests.fs`, `ShadersAtmosphereTests.fs`, and `CombatSfxTests.fs`.

### Verification

- `/usr/local/share/dotnet/dotnet build --no-restore StayBehind.sln` -> `Build succeeded. 0 Warning(s), 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test --no-restore tests/StayBehind.Core.Tests` -> `Passed! - Failed: 0, Passed: 82, Skipped: 0, Total: 82, Duration: 84 ms`

### Deviations & follow-ups

- Deviations: When a command exits `PilotDrone` (`MoveSoldier`, `OrderAttackTarget`, `OrderCacheBergens`, `OrderReviveAlly`, `OrderExtract`, `OrderExtractSquad`), `preservedMoveStance` still transitions the former drone operator back to `SoldierStance.Standing` to preserve existing `DroneHoverBatteryTests` / `WeatherModifierTests` expectations, while all other living soldiers preserve their stance (`Standing` or `Kneeling`).
- Follow-ups: None.

---

## Review — 2026-11-14

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `SoldierStanceTests.Kneeling_persists_across_MoveTo_ReviveAlly_Extract_and_AttackTarget_at_crouch_walk_speed` |
| AC-2 | yes | `SoldierStanceTests.SetSprint_stands_kneeling_soldier_up_and_SetStance_Kneeling_clears_sprint_without_cancelling_MoveTo` |
| AC-3 | yes | `CrouchWalkPresentationTests.Moving_kneeling_soldier_preserves_cover_layer_occlusion_and_crouch_animation_scaling` |
| AC-4 | yes | `CrouchWalkPresentationTests.Moving_kneeling_soldier_preserves_cover_layer_occlusion_and_crouch_animation_scaling`, `SoldierStanceTests.SetSprint_stands_kneeling_soldier_up_and_SetStance_Kneeling_clears_sprint_without_cancelling_MoveTo` |
| AC-5 | yes | `RuralEnvironmentTests.StayBehind_Core_and_Interop_preserve_ADR_0001_Godot_free_boundary_with_Phase_04_Slice1_baseline`, `RiggedSoldiersGearTests.StayBehind_Core_preserves_ADR_0001_Godot_free_boundary_in_Phase_06`, `ShadersAtmosphereTests.StayBehind_Core_preserves_ADR_0001_Godot_free_boundary_in_Phase_07`, `CombatSfxTests.StayBehind_Core_preserves_ADR_0001_Godot_free_boundary_in_Phase_08` |

### Drift

None.

### Findings

None.

### Follow-ups

None.

