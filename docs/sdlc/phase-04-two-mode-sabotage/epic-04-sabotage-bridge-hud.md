# Epic 04 — Sabotage bridge, kit bar and presenters

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** The player can select PE8 or thermite on the kit bar, target a fixture, see timers and wrecks, and hear cues.
**Done criteria covered:** DC-8

## Behaviour

The selected soldier's kit bar shows `PE8` and `THERMITE` buttons when they carry charges. A button enters targeting mode, and a world click dispatches `UseKitItemAt`. The HUD relay line shows the PE8 countdown, a burn in progress, or the wreck. Fixtures show an armed, burning or wrecked look. New events play cues.

## Acceptance criteria

- **AC-1** — Given a state with armed, burning and destroyed fixtures, when `ToSnapshot` runs, then `TacticalFixtures` carry the right `State` and `TimerRemainingSeconds`, soldiers carry charge counts, and `IsRelayRigged` and `CanRigRelay` match the core.
- **AC-2** — Given sabotage events, when mapped, then `SimEventKind` values `Pe8Armed = 26`, `ThermiteStarted = 27`, `FixtureDestroyed = 28` come after `ClaymoreDetonated = 25`, and the DTO carries the fixture id, position, and acoustic tier.
- **AC-3** — Given a selected soldier with `DelayPe8Charges > 0` or `ThermiteCharges > 0`, when the kit bar state is built, then the matching button is visible. Pressing it enters 3 m targeting. A world click dispatches `UseKitItemAt` with key `pe8` or `thermite`. Cancel and the `G` key behave as before.
- **AC-4** — Given each relay state, when `FormatRelayObjectiveText` runs, then it returns distinct text for ready, PE8 armed with seconds, burning, destroyed, and no charge carried.
- **AC-5** — Given the new events, when the presenter and audio cue resolvers run, then they return byte cues and visuals without `BoxMesh`, and existing partial and cue counts are kept.

## Tests

- `SabotageBridgeHudTests.Snapshot_exposes_fixture_states_timers_and_soldier_charges` — AC-1.
- `SabotageBridgeHudTests.SimEventKind_appends_26_to_28_after_ClaymoreDetonated_and_events_map` — AC-2.
- `SabotageBridgeHudTests.Kit_bar_shows_pe8_and_thermite_buttons_and_dispatches_UseKitItemAt` — AC-3.
- `SabotageBridgeHudTests.Relay_objective_text_covers_both_modes` — AC-4.
- `SabotageBridgeHudTests.Sabotage_presenter_and_audio_cues_build_without_BoxMesh` — AC-5.
- Existing `TacticalKitBarTests`, `OrdnanceKitTargetingTests`, `AmbienceAndUiSfxTests`, `CombatSfxTests`, `BreachSensorsAndHudTests` must pass.

## Files

- Change `src/StayBehind.Core/InteropFixtureMapping.fs` (epic 01): event and fixture mapping. Do not grow `InteropSnapshotMapping.fs` or `InteropSimulationDtos.fs`; put any new DTO in `src/StayBehind.Core/InteropOrdnanceDtos.fs` or a new file.
- Change `src/StayBehind.Core/Interop.fs` / `InteropSimulationConfigs.fs` only if command routing needs it (the `UseKitItemAt` route already follows `isPositionedKitKey`).
- Add `src/StayBehind/Scripts/Input/CommandController.Sabotage.cs`: `HandleUseKitPe8`, `HandleUseKitThermite`, targeting state. Do not edit `CommandController.cs` (576) beyond one-line hooks; do not grow `CommandController.RaycastAndSelection.cs` (586).
- Add `src/StayBehind/Scripts/Presentation/TacticalHud.KitBarSabotage.cs` and edit `TacticalHud.Scene` bindings in `src/StayBehind/Scenes/Ui/TacticalHud.tscn` (non-button controls need `mouse_filter = 2`).
- Change `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`: `FormatRelayObjectiveText`.
- Add `src/StayBehind/Scripts/Presentation/ActorPresenter.Sabotage.cs` (do not grow `ActorPresenter.cs` 502; no `BoxMesh` text in any `ActorPresenter*.cs`, comments included).
- Change `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.CovertCues.cs`: sabotage cues as managed `byte[]` buffers; wrap in `AudioStreamWav` only in `LoadStreams`.
- Change `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs` (642, over cap): do not edit. Add a signal bridge in a new partial `SimulationHost.Sabotage.cs` only if the class is `partial`; otherwise make the split a first task.
- Add `tests/StayBehind.Core.Tests/SabotageBridgeHudTests.fs` and register it in the test `.fsproj`.

## Out of scope

Chunk scene fixtures (epic 05). Core rules.

## Notes

- Positioned keys: `Loadout.isPositionedKitKey` already covers `pe8` and `thermite` after epics 01–02. `PlayerCommandKind` stays 16.
- `SimulationSnapshotDto` appends new arrays as trailing ctor args and keeps older arities as overloads. `TacticalFixtureSnapshotDto` already has state and timer; probably no new array is needed.
- Reflection tests avoid `AmbiguousMatchException`: no public overloads on tested C# methods.
- Rebuild `StayBehind.sln` before `dotnet test` so `StayBehind.dll` is current.


## Build note

Built on branch `epic-04-sabotage-bridge-hud` (2026-11-18).

### Tasks done

1. AC-1/AC-2: verified the core mapping already in place (`InteropFixtureMapping`, `SimEventKind` 26–28, soldier charge counts, `IsRelayRigged`/`CanRigRelay`) with new tests. No core change needed.
2. AC-3: added `OrdnanceTargetKind.Pe8 = 4` / `Thermite = 5` and new `CommandController.Sabotage.cs` (`HandleUseKitPe8`, `HandleUseKitThermite`, `IsSabotageTargetingMode`, key/count helpers). One-line hooks in `Claymores.cs` (key, carried count, right-click cancel) and `Grenades.cs` (3 m range via `Sabotage.PlantRangeMeters`). Clicks reuse the existing `UseKitItemAt` dispatch.
3. AC-3 HUD: new `TacticalHud.KitBarSabotage.cs` (buttons, visibility, text, bind/unbind/update) hooked from `KitBarOrdnance.cs`; `KitPe8Button` / `KitThermiteButton` added to `TacticalHud.tscn` (`mouse_filter = 0`); Frag button no longer shows pressed during sabotage targeting.
4. AC-4: `FormatRelayObjectiveText` now delegates to `ResolveRelayObjectiveText` (in `KitBarSabotage.cs`): ready, PE8 armed with seconds, burning, destroyed, no charge. The stale "NEED DEMO + CODES" / "RIG CHARGES" text is gone from the HUD, scene default and loot label.
5. AC-5: `ActorPresenter.Sabotage.cs` (armed pulse, burning glow, wreck, blast flash; cylinders/spheres only) hooked from `PresentCovertOrdnance`/`ResetCovertOrdnanceCaches`; `CombatAudioPresenter.CovertCues.cs` gains `sfx_pe8_arm`, `sfx_thermite_hiss`, `sfx_fixture_blast`, `sfx_fixture_collapse` as managed `byte[]` plus `TryResolveSabotageCue`, wired into `TryResolveActionOrStingCue` and the event switch.
6. Relay follow-up: `CanInteractWithLootNode` returns false for the relay node (Interact no longer rigs it); relay loot label reads `[PLANT PE8 / THERMITE]` or `[NEED PE8 OR THERMITE]`.

### Tests added (5, all in `SabotageBridgeHudTests.fs`)

- `Snapshot_exposes_fixture_states_timers_and_soldier_charges`
- `SimEventKind_appends_26_to_28_after_ClaymoreDetonated_and_events_map`
- `Kit_bar_shows_pe8_and_thermite_buttons_and_dispatches_UseKitItemAt`
- `Relay_objective_text_covers_both_modes`
- `Sabotage_presenter_and_audio_cues_build_without_BoxMesh`

Updated for the new relay behaviour: `CommsRelayFinaleTests` (objective text, loot label, relay no longer interactable) and `BreachSensorsAndHudTests` (relay-comms interact now false).

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln` (0 warnings, 0 errors), then `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`: Passed 305, Failed 0, Skipped 0 (was 300).

### Deviations from the plan

- No `SimulationHost.Sabotage.cs` signal bridge: presenters and audio read events from the snapshot step directly, so nothing needed it. `SimulationHost.cs` is untouched.
- No core/F# source change: AC-1 and AC-2 were already satisfied by epics 01–02.
- `FormatRelayObjectiveText` logic lives in `TacticalHud.KitBarSabotage.cs` (not `Formatting.cs`, which stays a one-line delegate) to keep `Formatting.cs` small.
- The old relay-interact click path was closed (see task 6); two older tests were updated, not removed.
- No headless Godot run: new scene nodes are verified by the tscn text check only.

### Follow-ups

- Epic 05 still needs chunk scene fixtures; until then no map carries `relay-mast-pe8`/`relay-rack-thermite`, so the relay line reads "NO CHARGE CARRIED"/"READY" only in tests.
- No visual check of the armed/burning/wreck look in a running scene.
- `TacticalHud.cs` (594), `SimulationHost.cs` (642), `CombatAudioPresenter.cs` (~593) remain at or over the cap.

### Tooling / Invariant candidates

- New `OrdnanceTargetKind` values must be added to `ResolveOrdnanceKitKey`, `ResolveOrdnanceCarriedCount`, `ResolveOrdnanceThrowRangeMeters` and `ShouldCancelOrdnanceTargetingOnInput`, and to the Frag-pressed guard in `TacticalHud.UpdateSelectedKitBar`.
- Shell heredocs inside `bash -c "..."` run backticks (F# ``Test`` names) as command substitution; write patch scripts to a file.

## Review

Verdict: pass with follow-ups (reviewed 2026-11-18)

| AC | Met | Test |
|---|---|---|
| AC-1 | yes | SabotageBridgeHudTests.Snapshot_exposes_fixture_states_timers_and_soldier_charges |
| AC-2 | yes | SabotageBridgeHudTests.SimEventKind_appends_26_to_28_after_ClaymoreDetonated_and_events_map |
| AC-3 | yes | SabotageBridgeHudTests.Kit_bar_shows_pe8_and_thermite_buttons_and_dispatches_UseKitItemAt |
| AC-4 | yes | SabotageBridgeHudTests.Relay_objective_text_covers_both_modes |
| AC-5 | yes | SabotageBridgeHudTests.Sabotage_presenter_and_audio_cues_build_without_BoxMesh |

Suite: Passed 305, Failed 0, Skipped 0.

Drift: None against architecture.md and concept.md.

Follow-ups:
1. LootInteractablePresenter and TacticalHud.Panels use CanRigRelay, which is PE8-only. A thermite-only carrier sees "[NEED PE8 OR THERMITE]" and the red colour. Pass thermiteReady into the label and colour.
2. SpatialSensorService.TryGetInteractTargetPosition still offers the relay node when CanRigRelay, but CanInteractWithLootNode now rejects it. Remove or align the branch.
3. CanInteractWithLootNode rejects the relay unconditionally, and Simulation.fs still has the old Interact rig path. The relay cannot be rigged in game until epic 05 adds fixtures.
4. The epic Files section says relay text logic is in TacticalHud.Formatting.cs, but it is in TacticalHud.KitBarSabotage.cs.
5. Pressing the PE8 button and the G key path have no direct test. No headless Godot run. CombatAudioPresenter.cs (593), RaycastAndSelection.cs (586) and TacticalHud.cs (594) are near the 600 cap.
