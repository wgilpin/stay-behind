# Epic 02 — HP-Scaled Movement and 25%-Cap First-Aid Revival

**Phase:** 03 Readiness, Wounds, and Bergen Extraction
**Goal:** Scale living soldier movement speed linearly by `Hp / 100.0` and implement finite-kit `ReviveAlly` first-aid revival that restores `0` HP teammates to a permanent `25` HP cap.
**Done criteria covered:** DC-3, DC-4

## Behaviour

After this epic, wounded squadmates move proportionally slower (`Hp / 100.0` multiplier, so `50` HP moves at half speed and `25` HP limps at quarter speed, while `0` HP remains downed and immobile). The squad enters with a finite pool of first-aid kits (e.g. `2`). Right-clicking a downed (`0` HP) squadmate while a living teammate is selected issues `ReviveAlly`: the rescuer navigates along `NavSteer` to the casualty, consumes one first-aid kit on arrival, and restores the teammate to `25` HP with `RevivedCap = 25` so they can limp back into cover or toward extraction.

## Acceptance criteria

- **AC-1** — Given living soldiers at `100`, `50`, and `25` HP ordered to `MoveTo` along unobstructed `NavSteer` vectors, when `Interop.Step` advances one tick, then each soldier's step distance scales linearly by `float32 Hp / 100.0f` (`1.0x`, `0.5x`, and `0.25x` of their effective move speed), and `SoldierSnapshotDto` exposes `HpRatio` and `RevivedCap`.
- **AC-2** — Given a living soldier ordered with `PlayerCommandDto.Revive(rescuerId, allyId)` targeting a `0` HP squadmate while `FirstAidKits > 0`, when `Interop.Step` runs, then the rescuer advances along `NavSteer` until within revival range of the downed ally, consumes `1` first-aid kit, sets the ally to `Hp = 25` and `RevivedCap = 25` (`Hold` order), returns the rescuer to `Hold`, and emits `AllyRevived(rescuerId, allyId, 25)`.
- **AC-3** — Given `FirstAidKits = 0`, or a `ReviveAlly` command targeting a living (`Hp > 0`) ally, self, or a downed rescuer, when `Interop.Step` runs, then no kit is consumed, the target's HP is unchanged, and any revived soldier's HP remains clamped at `<= RevivedCap` (`25`).
- **AC-4** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when a squad soldier reaches `0` HP (`[DOWN]`) and the player selects a living teammate and right-clicks the downed soldier, then the rescuer navigates to the casualty, revives them to `25/25` HP, decrements the `FIRST AID` counter on `TacticalHud`, and allows left-clicking the revived soldier to limp at quarter speed.

## Tests

- `WoundsAndRevivalTests.Soldier_move_speed_scales_linearly_with_hp_ratio` — verifies `100`, `50`, and `25` HP step distances scale linearly by `Hp / 100.0` while `0` HP stays immobile (`AC-1`).
- `WoundsAndRevivalTests.ReviveAlly_navigates_to_downed_teammate_consumes_kit_and_caps_hp_at_twenty_five` — verifies `NavSteer` approach, kit decrement, `Hp = 25` / `RevivedCap = 25` restoration, and `AllyRevived` event emission (`AC-2`).
- `WoundsAndRevivalTests.ReviveAlly_is_rejected_without_kits_or_on_invalid_targets_and_enforces_RevivedCap` — verifies zero-kit rejection, living-target rejection, and `RevivedCap = 25` ceiling (`AC-3`).
- `Manual: DC-4 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies wounded speed scaling, right-click `ReviveAlly` rescue, HUD kit count, and `25/25` HP quarter-speed limp (`AC-4`).

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scripts/Sensors/SpatialSensorService.cs`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/WoundsAndRevivalTests.fs`

## Out of scope

Self-revival from `0` HP, healing above `25%` HP once downed, patrol enemy revival, stamina sprinting (`Epic 03`), and bergen extraction completion (`Epic 04`).

## Notes

- Independent of `Epic 03` once `Epic 01` is merged.
- **Important collider detail:** `ActorPresenter.cs` currently sets `SelectionBody/CollisionShape3D.Disabled = isDowned` for both squad and patrol actors. Keep `SelectionBody/CollisionShape3D` **enabled** on downed squad soldiers (`SoldierActor`) while keeping it disabled on downed patrol enemies (`PatrolActor`), and add `SoldierCollisionLayer` to `CommandController.HandleRightClickAt` so right-clicking a `0` HP friendly soldier enqueues `PlayerCommandDto.Revive(selectedSoldierId, targetAllyId)` while `HandleLeftClickAt` still rejects selecting `0` HP soldiers.
- `SpatialSensorService.SampleNavSteers` must emit a `NavSteerEntryDto` from the rescuer's position toward the downed ally's position whenever `soldier.OrderKind == OrderKind.ReviveAlly`.
- Expose `HpRatio` (`float32 Hp / 100.0f`) and `RevivedCap` on `SoldierSnapshotDto` now so Phase 06's `AnimationTree` limp blend reads `HpRatio` directly without modifying `Interop.fs`.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `Domain.fs` with `FirstAidKits` (`SimulationState`, `ScenarioConfig`), `OrderReviveAlly` (`PlayerCommand`), and `AllyRevived` (`SimEvent`).
- Extended `Combat.fs` with `DefaultRevivedHpCap` (`25`), `DefaultFirstAidKits` (`2`), `hpRatio`, and `applyHealing` (clamped to `[0, RevivedCap]`).
- Extended `Simulation.fs` with `DefaultRevivalRange` (`1.25f`), linear HP speed scaling (`Combat.hpRatio soldier.Hp`) in `stepSoldier`, `OrderReviveAlly` validation (requiring `FirstAidKits > 0`, living rescuer, downed non-self target), `NavSteer`-guided approach, and `resolveRevivals` (consuming `1` kit, restoring ally to `min 25 RevivedCap` HP with `RevivedCap = 25` and `Hold` order, returning rescuer to `Hold`, and emitting `AllyRevived`).
- Extended `Interop.fs` with `SurvivalScenarioConfigDto.FirstAidKits`, `SoldierSnapshotDto.RevivedCap` / `HpRatio` / `ReviveTargetId`, `PlayerCommandKind.Revive` / `PlayerCommandDto.Revive`, `SimEventKind.AllyRevived`, and `SimulationSnapshotDto.FirstAidKits`.
- Extended `SpatialSensorService.cs` (`SampleNavSteers`) to emit `NavSteerEntryDto` toward the downed ally's position when `OrderKind == OrderKind.ReviveAlly`.
- Extended `ActorPresenter.cs` to keep `SelectionBody/CollisionShape3D` enabled on downed squad soldiers while still disabling it on downed patrol actors, and to display `{id} ({hp}/{revivedCap})` on revived soldiers.
- Extended `CommandController.cs` (`HandleRightClickAt`) to include `SoldierCollisionLayer` and enqueue `PlayerCommandDto.Revive` when right-clicking a downed friendly soldier while a living soldier is selected and `FirstAidKits > 0`, while `HandleLeftClickAt` continues rejecting downed soldier selection.
- Extended `SimulationHost.cs` (`FirstAidKits`, `AllyRevived` signal, `GetSoldierRevivedCap`, `GetSoldierHpRatio`) and `TacticalHud.tscn` / `TacticalHud.cs` (`FirstAidLabel` displaying `FIRST AID: <count>`).

### Tests added

- `tests/StayBehind.Core.Tests/WoundsAndRevivalTests.fs`: `Soldier_move_speed_scales_linearly_with_hp_ratio`
- `tests/StayBehind.Core.Tests/WoundsAndRevivalTests.fs`: `ReviveAlly_navigates_to_downed_teammate_consumes_kit_and_caps_hp_at_twenty_five`
- `tests/StayBehind.Core.Tests/WoundsAndRevivalTests.fs`: `ReviveAlly_is_rejected_without_kits_or_on_invalid_targets_and_enforces_RevivedCap`

### Suite result

- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet test /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests --no-restore`: `Passed!  - Failed:     0, Passed:    34, Skipped:     0, Total:    34, Duration: 31 ms - StayBehind.Core.Tests.dll (net10.0)`
- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet build /Users/will/projects/stay-behind/StayBehind.sln --no-restore`: `Build succeeded. 0 Warning(s), 0 Error(s)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/943eb327-81f7-442c-9fe0-13dd70a9b10f/scratch/verify_dc4.gd`: `VERIFY_DC4_PASS` (`DC4_CHECK_WOUNDED_SPEED: OK at 75 HP`, `DC4_CHECK_REVIVAL: OK (25/25 HP, FIRST AID: 1)`, `DC4_CHECK_LIMP_SPEED: OK (1.125 m/s == 0.25x of 4.5)`)

### Deviations from the plan

- Added `ReviveTargetId` on `SoldierSnapshotDto` so `SpatialSensorService.SampleNavSteers` resolves the target downed ally without overloading `AttackTargetId`.

### Follow-ups

- None.

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `WoundsAndRevivalTests.Soldier_move_speed_scales_linearly_with_hp_ratio` |
| AC-2 | yes | `WoundsAndRevivalTests.ReviveAlly_navigates_to_downed_teammate_consumes_kit_and_caps_hp_at_twenty_five` |
| AC-3 | yes | `WoundsAndRevivalTests.ReviveAlly_is_rejected_without_kits_or_on_invalid_targets_and_enforces_RevivedCap` |
| AC-4 | yes | `Manual: DC-4 walkthrough (test-plan.md)` (`verify_dc4.gd` passed) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
