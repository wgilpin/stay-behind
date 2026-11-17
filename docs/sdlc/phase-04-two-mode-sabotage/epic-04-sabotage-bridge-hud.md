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
