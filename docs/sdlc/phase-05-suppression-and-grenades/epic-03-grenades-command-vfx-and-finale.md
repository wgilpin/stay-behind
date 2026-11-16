# Epic 03 — Thrown Grenades, `PlayerCommandKind` (`14 → 15`), VFX/SFX & Slice 2B Finale

**Phase:** 05 Suppression & Grenades
**Goal:** Add `Grenades.fs`, widen `PlayerCommandKind` (`14 → 15` `ThrowGrenade`), wire `G`-key targeting, 3D grenade arc/blast VFX, explosion SFX, hideout stock carryover, and end-to-end Slice 2B verification.
**Done criteria covered:** DC-3, DC-4, DC-5, DC-6, DC-7

## Behaviour

After this epic, Slice 2B is feature-complete. Squads begin an operation with `4` fragmentation grenades (`1` per soldier, plus scavenged `SupplyKind.Grenades` bundles from downed enemies and crates, persisted across days on `OperationState.Grenades`). Pressing `G` enters grenade targeting mode for the selected living soldier (`[G: AIM GRENADE]` on `TacticalHud`), and right-clicking within `16.0m` issues `PlayerCommandDto.ThrowGrenade(actorId, targetPos)` (`PlayerCommandKind.ThrowGrenade = 14`, widening `PlayerCommandKind` to `15` cases). `Grenades.fs` ticks the `1.6s` flight/fuse (`ActiveGrenade`), rendering a parabolic 3D olive grenade projectile and blast ring/flash in `ActorPresenter.Grenades.cs` (zero `BoxMesh`) and playing 3D explosion audio (`sfx_grenade_explode.wav`) in `CombatAudioPresenter`. Detonation deals cover-mitigated shrapnel damage (`5.5m`), inflicts `+0.85` pinning blast suppression out to `9.5m`, and triggers `QRF` from covert—letting squads pin pursuing QRF waves to break contact down `HedgerowLane` into `WOODLAND BASE`.

## Acceptance criteria

- **AC-1** — Given `Grenades.fs`, `SoldierState.Grenades: int`, `OperationState.Grenades: int` (`4` default), and `SupplyKind.Grenades = 9` (`SupplyWeightClass.Light`, leaving `[<Struct>] SupplyStock`'s 9 fields unchanged), when `ThrowGrenade(actorId, targetPos)` executes within `16.0m` (`Grenades > 0`, `Hp > 0`), then `soldier.Grenades` decrements by `1`, an `ActiveGrenade` (`RemainingSeconds = 1.6f`) spawns emitting `GrenadeThrown`, and reaching `0.0f` emits `GrenadeDetonated`, deals cover-mitigated shrapnel damage inside `5.5m` (`ActorDamaged` / `ActorDowned` + corpse loot), applies `+0.85` (`<= 5.5m`) / `+0.45..0.85` (`<= 9.5m`) `Suppression` (`IsPinned = true`), and starts `QRF` countdown if covert.
- **AC-2** — Given an `OperationState` across raids, when `Operation.beginRaidWithMap` / `Operation.beginRaid` allocates grenades across living squadmates (`<= 2` per soldier) and `Operation.resolveRaid` folds survivors' remaining `Grenades` plus scavenged `SupplyKind.Grenades` bundles (carried in pockets or recovered bergens), then `OperationState.Grenades` and `HideoutScreen` (`GRENADES: N`) reflect expended, forfeited, and scavenged grenades accurately across days and bug-outs.
- **AC-3** — Given `PlayerCommandKind` widened from `14` to `15` cases (`ThrowGrenade = 14`), when `CommandController` (`G` / `throw_grenade` input action), `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey` (`ThrowGrenade => "sfx_ui_order_attack"`), `CombatAudioPresenter` (`SimEventKind.GrenadeDetonated` → `sfx_grenade_explode.wav` + `.import` + provenance entry), `ActorPresenter.Grenades.cs` (parabolic projectile + detonation sphere/cylinder VFX, zero `BoxMesh`), and `TacticalHud` (`GRENADES` readout + `[G: AIM GRENADE]` prompt) are wired, then all 8 existing `PlayerCommandKind` contract tests are updated to `15` and pass.
- **AC-4** — Given a live `RaidHost.tscn` stitched campaign raid (`roadside_relay_route.json`) verified in xUnit and headless Godot 4.7 `--script`, when a soldier throws a grenade at pursuing QRF/patrol enemies, then the 3D projectile renders during flight, detonates at `1.6s` pinning/downing enemies without `BoxMesh`, and every `.fs` and `.cs` file in `src/` remains strictly `< 750` lines.

## Tests

- `GrenadesAndFinaleTests.ThrowGrenade_consumes_finite_stock_ticks_fuse_applies_cover_mitigated_shrapnel_and_heavy_pinning_suppression_and_triggers_Qrf` — proves `AC-1`.
- `GrenadesAndFinaleTests.PlayerCommandKind_widens_to_15_with_G_targeting_CommandController_UI_and_explosion_audio_arc_VFX_zero_BoxMesh_and_hideout_readout` — proves `AC-2` and `AC-3`.
- `GrenadesAndFinaleTests.OperationSession_carries_over_expended_and_scavenged_grenades_and_RaidHost_executes_grenade_pin_and_extract` — proves `AC-2` and `AC-4` (paired with one batched headless Godot 4.7 `--script` verification pass).
- `GrenadesAndFinaleTests.Standalone_fallbacks_engine_free_Core_zero_BoxMesh_and_750_line_ceiling_hold_across_entire_solution` — proves `DC-7`.

## Files

- `CONTEXT.md`
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Logistics.fs`
- `src/StayBehind.Core/Grenades.fs`
- `src/StayBehind.Core/QrfWave.fs`
- `src/StayBehind.Core/SimulationCommands.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/OperationRaidFold.fs`
- `src/StayBehind.Core/OperationHideout.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSimulationSnapshotDto.fs`
- `src/StayBehind.Core/InteropOperationDtos.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind/project.godot`
- `src/StayBehind/Assets/Audio/sfx_grenade_explode.wav`
- `src/StayBehind/Assets/Audio/sfx_grenade_explode.wav.import`
- `src/StayBehind/Assets/Audio/AUDIO_PROVENANCE.md`
- `src/StayBehind/Scripts/Input/CommandController.cs`
- `src/StayBehind/Scripts/Input/CommandController.Grenades.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.Grenades.cs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.cs`
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenViewModel.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.Formatting.cs`
- `tests/StayBehind.Core.Tests/CommsRelayFinaleTests.fs`
- `tests/StayBehind.Core.Tests/RaidMapContractsTests.fs`
- `tests/StayBehind.Core.Tests/QrfWaveSpawningTests.fs`
- `tests/StayBehind.Core.Tests/PresenterInputSplitTests.fs`
- `tests/StayBehind.Core.Tests/StitchedRuralRoutesTests.fs`
- `tests/StayBehind.Core.Tests/RoadsideRelayMapTests.fs`
- `tests/StayBehind.Core.Tests/CorridorQrfVerificationTests.fs`
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/GrenadesAndFinaleTests.fs`

## Out of scope

Cooking grenades in hand, smoke/flashbang variants, vehicle armour penetration, and Slice 3/4 regional or town systems.

## Notes

- **Bundle all 8 `PlayerCommandKind` count assertions (`14 → 15`) in this epic (`AGENTS.md`):** Update the exact assertions in `CommsRelayFinaleTests.fs`, `RaidMapContractsTests.fs`, `QrfWaveSpawningTests.fs`, `PresenterInputSplitTests.fs`, `StitchedRuralRoutesTests.fs`, `RoadsideRelayMapTests.fs`, `CorridorQrfVerificationTests.fs`, and `AmbienceAndUiSfxTests.fs` (plus `CONTEXT.md`'s `PlayerCommandKind` note) together with `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey`.
- **Keep `[<Struct>] SupplyStock` at its existing 9 fields:** Track grenades via `OperationState.Grenades: int` (`OperationSnapshotDto.Grenades: int` with chained legacy constructors) and `SupplyKind.Grenades = 9` so existing `SupplyStock` record literals in `HideoutRelocationBugOutTests.fs` and `CorridorQrfVerificationTests.fs` compile unchanged.
- **Line-limit discipline (`< 750` lines everywhere):** `ActorPresenter.cs` is `735` lines and `Simulation.fs` is `689` lines—place 3D projectile/explosion presentation in `ActorPresenter.Grenades.cs` (`partial`), `CommandController` grenade targeting in `CommandController.Grenades.cs` (`partial`), and F# flight/detonation logic in `Grenades.fs` so every `.fs` and `.cs` file stays comfortably `< 750` lines.
