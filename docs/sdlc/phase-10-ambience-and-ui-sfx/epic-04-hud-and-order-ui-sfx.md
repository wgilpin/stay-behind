# Epic 04 — HUD, Selection, Order-Confirmation, and Toggle UI SFX

**Phase:** 10 Movement, Drone, Ambience, and UI SFX
**Goal:** Wire `SimulationHost.CommandEnqueued` and `CommandController.SelectionChanged` into `AmbienceAndUiAudioPresenter.cs` to play crisp, unpaused non-positional `UiSfx` feedback for soldier selection, move/attack/action orders, spacebar pause, stance toggles, and squad ROE changes without modifying `StayBehind.Core` or `Interop.fs`.
**Done criteria covered:** DC-7, DC-8

## Behaviour

After this epic, tactical player inputs produce immediate, crisp non-positional audio feedback on the `UiSfx` bus—both during live play and while `Space` tactical pause is active: left-clicking a living squadmate plays a clean selection click (`sfx_ui_select.wav`), issuing movement or support orders (`MoveSoldier`, `SetSprint`, `CacheBergens`, `Revive`, `Extract`, `PilotDrone`, `GroundDrone`) plays a tactical order acknowledgement (`sfx_ui_order_move.wav`), right-clicking a spotted enemy for focus fire (`AttackTarget`) plays a sharper target-lock confirmation (`sfx_ui_order_attack.wav`), cycling stance (`C` / `X` -> `SetStance`) plays a gear posture-shift click (`sfx_ui_stance.wav`), changing squad ROE (`1` / `2` / `3` or clicking HUD `HOLD` / `TIGHT` / `FREE` buttons -> `SetSquadRoe`) plays a selector detent click (`sfx_ui_roe.wav`), and pressing `Space` plays distinct pause-engage (`sfx_ui_pause_on.wav`) and pause-resume (`sfx_ui_pause_off.wav`) pips while freezing/resuming all world and ambience streams cleanly.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Audio/`, when inspected by automated tests, then valid non-silent 16-bit PCM UI `.wav` files exist (`sfx_ui_select.wav`, `sfx_ui_order_move.wav`, `sfx_ui_order_attack.wav`, `sfx_ui_stance.wav`, `sfx_ui_roe.wav`, `sfx_ui_pause_on.wav`, `sfx_ui_pause_off.wav`, each `0.05s..0.60s` with `.wav.import` metadata and `PROVENANCE.md` entries), `TacticalHud.tscn` preserves `mouse_filter = 2` on all non-button `Control` nodes and `mouse_filter = 0` / `focus_mode = 0` on ROE buttons, and every file in `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-2** — Given `SimulationHost.cs` and `AmbienceAndUiAudioPresenter.cs` compiled into `StayBehind.dll`, when `SimulationHost.EnqueueCommand(PlayerCommandDto)` runs, then `SimulationHost` invokes `CommandEnqueued`, and `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey` maps `MoveSoldier`/`SetSprint`/`CacheBergens`/`Revive`/`Extract`/`PilotDrone`/`GroundDrone` to `sfx_ui_order_move`, `AttackTarget` to `sfx_ui_order_attack`, `SetStance` to `sfx_ui_stance`, `SetSquadRoe` to `sfx_ui_roe`, and `SetWeather` to empty (so `V` lets the new weather loop speak without an extra order pip).
- **AC-3** — Given `AmbienceAndUiAudioPresenter` handling `CommandController.SelectionChanged` and `SimulationHost.PauseChanged`, when a living soldier is newly selected, then `ResolveSelectionUiCueKey` returns `sfx_ui_select` (returning empty on redundant re-selects, empty-ground clicks with no prior selection, or auto-deselection of a `0`-HP downed soldier); when `PauseChanged(true)` vs `PauseChanged(false)` fires after `_Ready`, then `sfx_ui_pause_on` vs `sfx_ui_pause_off` plays on the 2D `UiSfx` player pool; and `UiSfx` players always maintain `StreamPaused == false` even while `AreWorldStreamsPaused == true`.
- **AC-4** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player completes an end-to-end Slice 1 run exercising soldier selection, spacebar pause/unpause, paused and unpaused move/attack/revive/cache/extract orders, stance toggles (`C`/`X`), ROE hotkeys (`1`/`2`/`3`) and HUD ROE buttons, drone recon (`Q`/`G`), and weather cycling (`V`), then all Phase 10 UI, ambience, movement, and drone cues play cleanly alongside Phase 08 combat SFX and Phase 09 threat cues.

## Tests

- `AmbienceAndUiSfxTests.SimulationHost_CommandEnqueued_and_AmbienceAndUiAudioPresenter_route_unpaused_UiSfx_for_selection_orders_pause_stance_and_roe` — verifies RIFF/WAVE PCM16 non-silent `sfx_ui_*.wav` + `.wav.import` + `PROVENANCE.md`, unchanged `StayBehind.Core` digests, untouched `TacticalHud.tscn` `mouse_filter` / `focus_mode` contracts, `SimulationHost.CommandEnqueued` event wiring, pure selection/command/pause UI cue resolution across all `PlayerCommandKind` cases (including `0`-HP auto-deselect suppression), and `UiSfx` unpaused playback invariants (`AC-1`, `AC-2`, `AC-3`).
- `Manual: DC-8 walkthrough (test-plan.md)` — launches `godot --path src/StayBehind` and verifies live and paused selection, order confirmation, pause/resume pips, stance/ROE toggles (hotkeys + HUD buttons), and a full Slice 1 tactical run to extraction (`AC-4`).

## Files

- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_ui_select.wav`
- `src/StayBehind/Assets/Audio/sfx_ui_select.wav.import`
- `src/StayBehind/Assets/Audio/sfx_ui_order_move.wav`
- `src/StayBehind/Assets/Audio/sfx_ui_order_move.wav.import`
- `src/StayBehind/Assets/Audio/sfx_ui_order_attack.wav`
- `src/StayBehind/Assets/Audio/sfx_ui_order_attack.wav.import`
- `src/StayBehind/Assets/Audio/sfx_ui_stance.wav`
- `src/StayBehind/Assets/Audio/sfx_ui_stance.wav.import`
- `src/StayBehind/Assets/Audio/sfx_ui_roe.wav`
- `src/StayBehind/Assets/Audio/sfx_ui_roe.wav.import`
- `src/StayBehind/Assets/Audio/sfx_ui_pause_on.wav`
- `src/StayBehind/Assets/Audio/sfx_ui_pause_on.wav.import`
- `src/StayBehind/Assets/Audio/sfx_ui_pause_off.wav`
- `src/StayBehind/Assets/Audio/sfx_ui_pause_off.wav.import`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/AmbienceAndUiAudioPresenter.cs`
- `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs`

## Out of scope

Adding `Control` nodes to `TacticalHud.tscn`, voice-acted unit acknowledgements or radio dialogue trees, adaptive music, and any edits to `src/StayBehind.Core/`.

## Notes

- **Single command seam (`SimulationHost.CommandEnqueued`):** Both `CommandController` (mouse/keyboard orders, `1`/`2`/`3` ROE hotkeys, `C`/`X` stance keys, `B` bergens, `E` extract, `Q`/`G` drone) and `TacticalHud` (`HOLD` / `TIGHT` / `FREE` buttons -> `HandleSetSquadRoe` / `SetSquadRoe`) funnel validated commands into `SimulationHost.EnqueueCommand(PlayerCommandDto)`. Invoking `CommandEnqueued?.Invoke(command)` inside `EnqueueCommand` guarantees rejected no-op inputs stay silent while every accepted hotkey, mouse order, or HUD button click triggers its exact `UiSfx` cue once.
- **Unpaused `UiSfx` pool:** Pool 2D `AudioStreamPlayer` nodes (`UiPoolSize = 6`, `Bus = "UiSfx"`) inside `AmbienceAndUiAudioPresenter` and explicitly exclude `_uiPool` from `ApplyWorldPauseState(bool isPaused)` so `UiSfx` players always stay `StreamPaused = false` while `_isPaused == true`. Guard `_Ready` initialization so initial `OnPauseChanged(_simulationHost.IsPaused)` syncs state without firing a startup `sfx_ui_pause_off` pip.
- **Downed-soldier auto-deselect guard:** `CommandController._Process` calls `ClearSelection()` when a selected soldier hits `0` HP; check `IsSoldierAlive(snapshot, previousSelectedId)` in `ResolveSelectionUiCueKey` so casualty knockdowns play only the Phase 08 `ActorDowned` scream without a UI click.
