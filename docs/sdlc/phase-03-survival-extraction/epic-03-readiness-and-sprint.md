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
