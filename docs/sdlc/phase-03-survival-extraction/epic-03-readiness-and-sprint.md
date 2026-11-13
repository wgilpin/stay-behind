# Epic 03 — Survival Readiness, Stamina Sprinting, and Accuracy Modifiers

**Phase:** 03 Readiness, Wounds, and Bergen Extraction
**Goal:** Add `Readiness.fs` with decaying `Food`+`Hydration` `MaxStamina`, `Shift`-toggled sprint drain and regeneration, `Warmth`+`Dryness` weapon accuracy modifiers, and selected-soldier HUD readouts.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, each soldier enters with Valheim-style survival readiness (`Food`, `Hydration`, `Warmth`, `Dryness` in `0.0..1.0`). `Food` and `Hydration` fade slowly over elapsed time and sum to determine `MaxStamina` (`0..100`), which bounds sprint duration without starving or damaging HP. Pressing `Shift` with a soldier selected toggles `IsSprinting`: moving while sprinting boosts movement speed and drains `Stamina` down to `0` (automatically ending sprint at `0`), while holding or walking regenerates `Stamina` up to the current decayed `MaxStamina`. Meanwhile, `Warmth` and `Dryness` combine into a weapon accuracy multiplier in `Combat.fs` only. `TacticalHud` displays a status card for the selected soldier showing HP/cap, stamina/max-stamina, accuracy readiness, bergen status, and remaining squad first-aid kits.

## Acceptance criteria

- **AC-1** — Given a soldier initialized with `Food` and `Hydration` in `0.0..1.0`, when `Interop.Step` advances `DeltaSeconds > 0`, then `Food` and `Hydration` decay monotonically in `0.0..1.0` without reducing `Hp`, `MaxStamina` scales directly from `Food + Hydration`, and `Stamina` is clamped to `0.0 .. MaxStamina`.
- **AC-2** — Given a moving living soldier toggled to sprint via `PlayerCommandDto.SetSprint(actorId, true)` with `Stamina > 0`, when `Interop.Step` runs across ticks, then movement speed multiplies by the sprint factor while `Stamina` drains, sprinting automatically clears (`IsSprinting = false`) upon `Stamina` reaching `0.0` or the soldier stopping (`Hold`), and `Stamina` regenerates up to `MaxStamina` whenever not actively sprinting.
- **AC-3** — Given two firing soldiers at identical range and cover where one is warm and dry (`Warmth = 1.0`, `Dryness = 1.0`) and the other is cold and wet (`Warmth = 0.0`, `Dryness = 0.0`), when `Combat.resolveShot` / `Interop.Step` evaluates shots across ticks, then the cold/wet soldier has a strictly lower hit probability while suffering zero HP starvation/hypothermia ticks.
- **AC-4** — Given `godot --path src/StayBehind` on `FarmsteadSlice1.tscn`, when the player selects a living soldier and presses `Shift` during a `MoveTo` order, then `TacticalHud` shows the selected soldier's HP/cap, draining `Stamina / MaxStamina` readout, accuracy readiness percentage, bergen status, and first-aid kits, and the soldier moves faster until stamina hits `0` or `Shift` toggles sprint off.

## Tests

- `ReadinessSprintTests.Food_and_hydration_decay_reduces_MaxStamina_and_clamps_current_stamina` — verifies monotonic decay of `Food` and `Hydration`, derived `MaxStamina` ceiling, `Stamina <= MaxStamina` clamping, and zero HP loss (`AC-1`).
- `ReadinessSprintTests.Sprinting_boosts_move_speed_drains_stamina_to_zero_and_regenerates_when_stopped` — verifies sprint speed multiplier, stamina drain, automatic sprint cutoff at `0` stamina, and regeneration while walking or holding (`AC-2`).
- `ReadinessSprintTests.Warmth_and_dryness_scale_soldier_hit_probability_without_hp_loss` — verifies `Warmth` + `Dryness` accuracy multiplier in `Combat.fs` and confirms cold/wet soldiers lose accuracy only, never HP (`AC-3`).
- `Manual: DC-6 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies `Shift` sprint speed boost, stamina drain/regen against decaying `MaxStamina`, and selected-soldier HUD card (`AC-4`).

## Files

- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Readiness.fs`
- `src/StayBehind.Core/Combat.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/ReadinessSprintTests.fs`

## Out of scope

Rust-style starvation or hypothermia HP damage (explicitly rejected by `concept.md`), multi-item food/clothing inventories, and weather-driven wetness changes (weather belongs to Phase 04).

## Notes

- Independent of `Epic 02` once `Epic 01` is merged.
- Keep `StayBehind.Core.fsproj` compile order strict (`Primitives.fs` → `Domain.fs` → `Readiness.fs` → `Combat.fs` → `Ai.fs` → `Simulation.fs` → `Interop.fs`).
- Default existing Phase 01/02 scenario builders to full readiness (`Food = 1.0f`, `Hydration = 1.0f`, `Warmth = 1.0f`, `Dryness = 1.0f`) with neutral (`1.0x`) baseline accuracy at full warmth+dryness so every existing `CoverCombatTests` / `FocusFireOrderTests` / `PatrolAiRoutTests` deterministic hit-rate test continues passing unchanged.
- Ensure all new `TacticalHud.tscn` readiness/soldier-card panels use `mouse_filter = 2` (`Ignore`) so HUD panels never block ground or actor clicks in `CommandController.cs`.

---

## Build note — 2026-11-13

**Result:** green

### Tasks done

- Extended `Domain.fs` with `ReadinessState` (`Food`, `Hydration`, `Warmth`, `Dryness`), `SoldierState` readiness/stamina/sprint fields (`Readiness`, `Stamina`, `IsSprinting`), and `PlayerCommand.SetSprint`.
- Created `Readiness.fs` (and added it to `StayBehind.Core.fsproj` between `Domain.fs` and `Combat.fs`) implementing monotonic `Food`/`Hydration` decay (`stepDecay`) with zero HP loss, `MaxStamina` derivation (`(Food + Hydration) * 50.0` in `0..100`), `1.5x` sprint speed boost with `20.0/s` stamina drain (`consumeSprintStamina`), `12.0/s` regeneration up to `MaxStamina` (`regenerateStamina`), and `Warmth`/`Dryness` weapon accuracy scaling (`0.50..1.00` via `accuracyMultiplier`).
- Extended `Combat.fs` with `hitProbabilityWithAccuracy` and `resolveShotWithAccuracy` while preserving `hitProbability`/`resolveShot` at neutral `1.0x` accuracy for patrol fire and existing Phase 01/02 tests.
- Extended `Simulation.fs` (`createScenario`, `applyCommand`, `normalizeSoldierPostCommand`, `stepSoldier`, `resolveRevivals`, `resolveSoldierShot`, `resolvePatrolShot`) to decay readiness, scale sprint speed and drain/regenerate stamina, auto-clear `IsSprinting` at `0.0` stamina or `Hold`, and pass soldier `Readiness.accuracyMultiplier` into `Combat.resolveShotWithAccuracy`.
- Extended `Interop.fs` with readiness/stamina/sprint/accuracy fields on `SoldierSnapshotDto`, `PlayerCommandKind.SetSprint`, `PlayerCommandDto.SetSprint`, and command mapping in `toCommandList`.
- Extended `project.godot` (`toggle_sprint` bound to `Shift`), `CommandController.cs` (`SelectionChanged` signal and `Shift` sprint toggle via `HandleToggleSprint`), `SimulationHost.cs` (readiness/stamina/sprint/accuracy query helpers), and `TacticalHud.tscn` / `TacticalHud.cs` (bottom-left `SelectedSoldierCard` with `mouse_filter = 2` on all nodes showing soldier ID/`[SPRINT]`, `HP/cap`, `STAMINA / MaxStamina` text + bar, `ACCURACY %`, `BERGEN` status, and `FIRST AID` count).

### Tests added

- `tests/StayBehind.Core.Tests/ReadinessSprintTests.fs`: `Food_and_hydration_decay_reduces_MaxStamina_and_clamps_current_stamina`
- `tests/StayBehind.Core.Tests/ReadinessSprintTests.fs`: `Sprinting_boosts_move_speed_drains_stamina_to_zero_and_regenerates_when_stopped`
- `tests/StayBehind.Core.Tests/ReadinessSprintTests.fs`: `Warmth_and_dryness_scale_soldier_hit_probability_without_hp_loss`

### Suite result

- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet test /Users/will/projects/stay-behind/tests/StayBehind.Core.Tests --no-restore`: `Passed!  - Failed:     0, Passed:    37, Skipped:     0, Total:    37, Duration: 32 ms - StayBehind.Core.Tests.dll (net10.0)`
- `DOTNET_CLI_HOME=/tmp/dotnet_home HOME=/tmp/dotnet_home /usr/local/share/dotnet/dotnet build /Users/will/projects/stay-behind/StayBehind.sln --no-restore`: `Build succeeded. 0 Warning(s), 0 Error(s)`
- `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --fixed-fps 60 --path /Users/will/projects/stay-behind/src/StayBehind --script /Users/will/.gemini/antigravity/brain/943eb327-81f7-442c-9fe0-13dd70a9b10f/scratch/verify_dc6.gd`: `VERIFY_DC6_PASS` (`DC6_CHECK_WALK_VS_SPRINT: OK (walk_0.5s=1.519 m, sprint_0.5s=2.531 m)`, `DC6_CHECK_STAMINA_DRAIN_AND_REGEN: OK (0 -> 24.00 / 98.11)`, `DC6_CHECK_HUD_CARD: OK (HP: 100/100 | STAMINA: 24 / 98 | ACCURACY: 100% | BERGEN: CARRIED | FIRST AID: 2)`)

### Deviations from the plan

- Kept `PlayerCommandDto` as a 4-field struct record (`Kind`, `ActorId`, `Destination`, `TargetId`) and encoded `SetSprint` boolean in `TargetId` (`"true"`/`"false"`) rather than adding a 5th record field, preserving source compatibility with existing Phase 01/02 test record literals.

### Follow-ups

- None.

---

## Review — 2026-11-13

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ReadinessSprintTests.Food_and_hydration_decay_reduces_MaxStamina_and_clamps_current_stamina` |
| AC-2 | yes | `ReadinessSprintTests.Sprinting_boosts_move_speed_drains_stamina_to_zero_and_regenerates_when_stopped` |
| AC-3 | yes | `ReadinessSprintTests.Warmth_and_dryness_scale_soldier_hit_probability_without_hp_loss` |
| AC-4 | yes | `Manual: DC-6 walkthrough (test-plan.md)` (`verify_dc6.gd` passed) |

### Drift

None.

### Findings

None.

### Follow-ups

None.
