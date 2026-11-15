# Test plan — Phase 03 Readiness, Wounds, and Bergen Extraction

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `BergenCachingTests.Carrying_bergen_reduces_move_speed_and_expands_patrol_detection_range` and `BergenCachingTests.CacheBergens_establishes_CachedAt_and_clears_squad_bergen_penalties` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Select a soldier (`soldier-1`), observe `BERGEN: CARRIED` on `TacticalHud`, and note encumbered ground speed. 3. Press `B` (or pause with `Spacebar`, press `B`, and unpause); confirm a `BergenStashActor` appears at `soldier-1`'s position, HUD switches to `BERGEN: CACHED`, and squad movement speed increases. | manual |
| DC-3 | `WoundsAndRevivalTests.Soldier_move_speed_scales_linearly_with_hp_ratio` and `WoundsAndRevivalTests.ReviveAlly_navigates_to_downed_teammate_consumes_kit_and_caps_hp_at_twenty_five` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind` and let a squad soldier take patrol fire (wounded below `100` HP, then downed at `0` HP `[DOWN]`). 2. Select a living squadmate, confirm HUD shows `FIRST AID: 2`, and right-click the `[DOWN]` squadmate; confirm the rescuer navigates to the casualty, revives them to `25/25` HP (`FIRST AID: 1`), and left-clicking the revived soldier lets them limp across terrain at quarter speed. | manual |
| DC-5 | `ReadinessSprintTests.Food_and_hydration_decay_reduces_MaxStamina_and_clamps_current_stamina`, `ReadinessSprintTests.Sprinting_boosts_move_speed_drains_stamina_to_zero_and_regenerates_when_stopped`, and `ReadinessSprintTests.Warmth_and_dryness_scale_soldier_hit_probability_without_hp_loss` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind`, select a living soldier, and confirm `TacticalHud` displays HP (`100/100`), stamina bar, accuracy multiplier, bergen state, and first-aid kits. 2. Order a long `MoveTo` and press `Shift` to sprint; confirm the soldier moves faster while stamina drains to `0`, auto-drops out of sprint at `0`, and regenerates when walking/holding up to a gradually decaying `MaxStamina`. | manual |
| DC-7 | `ExtractionVictoryTests.Extract_order_is_rejected_until_bergens_are_cached_and_patrol_is_routed` and `ExtractionVictoryTests.All_living_soldiers_reaching_cached_bergens_after_rout_triggers_Victory_and_records_unrevived_lost` | automated |
| DC-8 | Manual step: 1. Run `godot --path src/StayBehind`, select a soldier, and press `B` to cache bergens near the south lane. 2. Engage and down 4 of the 6 patrol members to trigger `PATROL ROUTED` (optionally leaving one `0` HP squadmate unrevived or reviving them to `25` HP). 3. Right-click `BergenStashActor` with selected soldiers (or press `E` to rally all living squadmates) and confirm that when all living squadmates reach the stash, `TacticalHud` displays `MISSION COMPLETE — EXTRACTED` with accurate extracted and lost counts. | manual |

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

Pure in-memory F# scenario configurations with explicit readiness values (`Food`, `Hydration`, `Warmth`, `Dryness`), `FirstAidKits` counts, deterministic RNG seeds (`Seed: uint32`), and `Interop` DTO sensor fixtures (`NavSteerEntryDto[]`, `SightlineEntryDto[]`, `AdjacentCoverEntryDto[]`) constructed inline per xUnit test. No database, external files, or running Godot instance required for automated tests.
