# Test plan — Phase 11 Squad Stealth, Leopard Crawl, and ROE

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `SoldierStanceTests.Kneeling_persists_across_MoveTo_ReviveAlly_Extract_and_AttackTarget_at_crouch_walk_speed`, `SoldierStanceTests.SetSprint_stands_kneeling_soldier_up_and_SetStance_Kneeling_clears_sprint_without_cancelling_MoveTo`, `CrouchWalkPresentationTests.Moving_kneeling_soldier_preserves_cover_layer_occlusion_and_crouch_animation_scaling`, and zero-`GodotSharp` purity assertions in `RuralEnvironmentTests` / `RiggedSoldiersGearTests` / `ShadersAtmosphereTests` / `CombatSfxTests` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Select `soldier-2` behind `StoneWallWest` (or move behind `StoneWallWest`), press `C` (`STANCE: KNEEL`), and right-click a point further along the wall. 3. Confirm `soldier-2` crouch-walks at slower pace without standing up, remains unseen by patrol members across the wall, and cannot see directly over the wall until pressing `C` to stand, pressing `Shift` to sprint, or flying `DroneActor` (`Q`) overhead. | manual |
| DC-3 | `LeopardCrawlTests.Prone_stance_requires_cached_bergen_and_rejects_carrying_bergen_or_drone_piloting`, `LeopardCrawlTests.Prone_persists_across_movement_at_leopard_crawl_speed_and_stands_on_sprint`, `LeopardCrawlTests.Prone_reduces_open_ground_detection_to_quarter_range_and_grants_ranged_partial_cover_floor`, and `LeopardCrawlTests.Prone_sightline_height_animation_library_and_hotkey_wiring_are_configured` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind`, select `soldier-2` while still carrying bergens, and press `X` and `C`; confirm `Prone` is blocked (`C` toggles `STAND <-> KNEEL` only). 2. Press `B` to cache bergens, then press `X` (or cycle `C` to `PRONE`); confirm `soldier-2` drops flat into the rigged `prone` pose with `[PRONE]` and `STANCE: PRONE` shown. 3. Right-click toward the farmyard and confirm `soldier-2` advances in a slow procedural `crawl` animation close to the patrol without early open-ground detection, and stands immediately if `Shift` is pressed. | manual |
| DC-5 | `SquadRoeTests.WeaponsHold_suppresses_all_autonomous_fire_while_allowing_explicit_AttackTarget`, `SquadRoeTests.WeaponsTight_holds_fire_while_unspotted_and_returns_fire_on_viable_shots_once_compromised`, `SquadRoeTests.WeaponsFree_opens_synchronized_volley_and_PreviewCommands_updates_Roe_while_paused`, and `SquadRoeTests.TacticalHud_ROE_buttons_and_hotkeys_switch_posture_without_world_click_leak` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind` and confirm `TacticalHud` starts with `TIGHT` highlighted (`ROE: TIGHT`). 2. Select `soldier-2`, press `Space` to pause, and left-click `HOLD`, `TIGHT`, and `FREE` (and press `1`, `2`, `3`); confirm the active ROE button updates immediately while paused, Spacebar still toggles pause cleanly, and `soldier-2` remains selected without any accidental ground click. 3. Unpause, cache bergens (`B`), crawl two squadmates within weapon range of the patrol under `HOLD` or `TIGHT` confirming neither fires prematurely, then click `FREE` (or press `3`) and confirm both open fire together. | manual |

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

Pure in-memory F# scenario configurations (`CombatScenarioConfigDto`, `SurvivalScenarioConfigDto`, and `Slice1ScenarioConfigDto`) with deterministic RNG seeds (`Seed: uint32`), `SoldierStance` (`Standing`, `Kneeling`, `Prone`), `CarryingBergen` states, `SquadRoe` modes (`WeaponsHold`, `WeaponsTight`, `WeaponsFree`), and inline `Interop` sensor DTO fixtures (`NavSteerEntryDto[]`, `SightlineEntryDto[]`, `AdjacentCoverEntryDto[]`), plus direct file/resource inspection of `.tscn`, `.tres`, and `.fbx` assets in `StayBehind.Core.Tests`. No database, network access, or running Godot editor required for automated tests.
