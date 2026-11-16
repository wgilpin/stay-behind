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

---

## Build note — 2026-11-16

### Tasks done

- Added pure-F# `Grenades.fs` (`MaxThrowRangeMeters = 16.0f`, `FuseDurationSeconds = 1.6f`, `ShrapnelRadiusMeters = 5.5f`, `SuppressionRadiusMeters = 9.5f`, cover-mitigated shrapnel damage + corpse loot spawning, `+0.85` / `+0.45..0.85` blast suppression, and QRF covert trigger on `GrenadeDetonated`), wired `ActiveGrenade` / `SoldierState.Grenades` / `OperationState.Grenades` (`4` default) / `SupplyKind.Grenades = 9` (`SupplyWeightClass.Light`) across `Domain.fs`, `Logistics.fs`, `SimulationCommands.fs`, `SimulationSoldiers.fs`, `SimulationPresets.fs`, `QrfWave.fs`, and `Simulation.fs` while keeping `[<Struct>] SupplyStock` at 9 fields.
- Implemented campaign grenade allocation (`<= 2` per living soldier) and `resolveRaid` / relocation / forced bug-out carryover folding in `Operation.fs`, `OperationHideout.fs`, and `OperationRaidFold.fs`, plus `SupplyKind.Grenades` drops in Farmstead (`loot-east-yard`), RoadsideRelay (`loot-pharmacy-backroom`), and QRF corpses (`Logistics.createCorpseLootNodeForMember`).
- Widened `PlayerCommandKind` from `14` to `15` (`ThrowGrenade = 14`), added `ActiveGrenadeDto`, `SoldierSnapshotDto.Grenades`, `SimulationSnapshotDto.ActiveGrenades`, `OperationSnapshotDto.Grenades`, and `SimEventKind.GrenadeThrown` / `GrenadeDetonated` across `Interop*.fs`, and updated `CONTEXT.md` plus all `PlayerCommandKind` count assertions across `StayBehind.Core.Tests`.
- Wired `throw_grenade` (`G`) in `project.godot`, `CommandController.Grenades.cs` / `CommandController.cs` / `CommandController.RaycastAndSelection.cs`, parabolic 3D projectile & blast flash/ring VFX in `ActorPresenter.Grenades.cs` / `ActorPresenter.cs` / `ActorPresenter.PatrolAndProps.cs` (zero `BoxMesh`), 3D detonation audio (`sfx_grenade_explode.wav` + `.import` + `PROVENANCE.md`) in `CombatAudioPresenter.cs`, `ThrowGrenade => "sfx_ui_order_attack"` in `AmbienceAndUiAudioPresenter.DroneAndUi.cs`, and `GRENADES` / `[G: AIM GRENADE]` HUD & hideout readouts in `TacticalHud*.cs`, `HideoutScreenViewModel.cs`, and `HideoutScreenController.Formatting.cs` (plus `SimulationHost.cs` Variant-friendly test helpers `EnqueueThrowGrenadeCommand`, `GetSoldierGrenades`, `GetActiveGrenadeCount`).

### Tests added

- `tests/StayBehind.Core.Tests/GrenadesAndFinaleTests.fs`
  - `GrenadesAndFinaleTests.ThrowGrenade_consumes_finite_stock_ticks_fuse_applies_cover_mitigated_shrapnel_and_heavy_pinning_suppression_and_triggers_Qrf`
  - `GrenadesAndFinaleTests.PlayerCommandKind_widens_to_15_with_G_targeting_CommandController_UI_and_explosion_audio_arc_VFX_zero_BoxMesh_and_hideout_readout`
  - `GrenadesAndFinaleTests.OperationSession_carries_over_expended_and_scavenged_grenades_and_RaidHost_executes_grenade_pin_and_extract`
  - `GrenadesAndFinaleTests.Standalone_fallbacks_engine_free_Core_zero_BoxMesh_and_750_line_ceiling_hold_across_entire_solution`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Output: `Passed!  - Failed:     0, Passed:   243, Skipped:     0, Total:   243, Duration: 363 ms - StayBehind.Core.Tests.dll (net10.0)`
- Headless Godot 4.7 verification (`RaidHost.tscn` via `HideoutScreen.tscn` launch on `roadside_relay_route.json`):
  - Command: `HOME=/tmp/godot_home /Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path src/StayBehind --script /tmp/verify_phase05_grenades.gd`
  - Output: `VERIFY_PASS: HideoutScreen GRENADES: 4 -> RaidHost roadside_relay_route.json -> G targeting -> 3D grenade arc -> 1.6s detonation VFX + sfx_grenade_explode + QRF triggered` (exit code `0`).

### Deviations from the plan

- Audio provenance file in the repository is `src/StayBehind/Assets/Audio/PROVENANCE.md` (not `AUDIO_PROVENANCE.md`), so the `sfx_grenade_explode.wav` entry was appended to `PROVENANCE.md`.
- Updated 10 `PlayerCommandKind` count assertions (`14 -> 15`) instead of 8 because Epics 01 and 02 of Phase 05 had also added `14`-case assertions in `AmbienceAudioSplitTests.fs` and `SuppressionAndPinningTests.fs`.
- Also touched `CommandController.RaycastAndSelection.cs`, `ActorPresenter.PatrolAndProps.cs`, `SimulationHost.cs`, `SimulationSoldiers.fs`, `SimulationPresets.fs`, `TacticalHud.cs`, and `TacticalHud.BannersAndWiring.cs` for clean partial-class cache/signal wiring and GDScript `Variant`-friendly test accessors; kept `Logistics.createCorpseLootNode` unchanged (`[Ammo545; Rifle545]`) and added `createCorpseLootNodeForMember` for QRF grenade drops so `CalibreScarcityTests` stays green.
- Legacy actor prefabs (`DroneActor.tscn`, `SoldierActor.tscn`, `PatrolActor.tscn`) retain their existing `BoxMesh` sub-resources; all map scenes (`Maps/`), chunks (`Chunks/`), UI scenes (`Ui/`), `BergenStashActor.tscn`, and all `Scripts/**/*.cs` have zero `BoxMesh`.

### Follow-ups

- Manual DC-6 desktop walkthrough in Godot GUI (`HideoutScreen` -> `Farmstead` -> `Roadside Relay` -> `OPERATION COMPLETE — RELAY DESTROYED`).

### Tooling / Invariant candidates

- Newly added `.wav` audio files under `src/StayBehind/Assets/Audio/` require a `Godot --headless --path src/StayBehind --import` pass before `ResourceLoader.Load<AudioStream>` can open the `.godot/imported/*.sample` artifact in headless `--script` verification.

---

## Review — 2026-11-16

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `GrenadesAndFinaleTests.ThrowGrenade_consumes_finite_stock_ticks_fuse_applies_cover_mitigated_shrapnel_and_heavy_pinning_suppression_and_triggers_Qrf` |
| AC-2 | yes | `GrenadesAndFinaleTests.OperationSession_carries_over_expended_and_scavenged_grenades_and_RaidHost_executes_grenade_pin_and_extract` & `GrenadesAndFinaleTests.PlayerCommandKind_widens_to_15_with_G_targeting_CommandController_UI_and_explosion_audio_arc_VFX_zero_BoxMesh_and_hideout_readout` |
| AC-3 | yes | `GrenadesAndFinaleTests.PlayerCommandKind_widens_to_15_with_G_targeting_CommandController_UI_and_explosion_audio_arc_VFX_zero_BoxMesh_and_hideout_readout` + 10 updated `15`-case `PlayerCommandKind` contract tests |
| AC-4 | yes | `GrenadesAndFinaleTests.OperationSession_carries_over_expended_and_scavenged_grenades_and_RaidHost_executes_grenade_pin_and_extract` & `GrenadesAndFinaleTests.Standalone_fallbacks_engine_free_Core_zero_BoxMesh_and_750_line_ceiling_hold_across_entire_solution` + headless Godot 4.7 `--script` `VERIFY_PASS` |

### Drift

- `docs/sdlc/architecture.md` line 82 mentions `SupplyStock` for finite grenade counts, whereas `Domain.fs` keeps `SupplyStock` at 9 fields and stores campaign grenade stock on `OperationState.Grenades` + `SupplyKind.Grenades = 9` (`doc out of date`, intentionally superseded by `phase.md` and `epic-03` Notes).

### Findings

1. `src/StayBehind/Scripts/Input/CommandController.cs:127-136` (low): `G` is shared by `throw_grenade` and `ground_drone`. While `_isDroneControlMode` grounds the drone first, a `HoverLocked` drone (`_isDroneControlMode == false`) loses `G` priority to `HandleToggleGrenadeTargeting()` whenever the selected soldier holds grenades.

### Follow-ups

1. `ISS-2` — Separate or prioritize `G` grounding for `HoverLocked` drones vs. `throw_grenade` targeting when the selected soldier holds grenades (`CommandController.cs:127-136`).
