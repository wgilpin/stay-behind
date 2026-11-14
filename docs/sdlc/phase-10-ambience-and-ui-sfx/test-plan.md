# Test plan — Phase 10 Movement, Drone, Ambience, and UI SFX

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `AmbienceAndUiSfxTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10` and `AmbienceAndUiSfxTests.Audio_buses_weather_wav_loops_and_AmbienceAndUiAudioPresenter_wire_Clear_Rain_Fog_Snow_and_pause_sync` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind` (starts in `WEATHER: CLEAR`). 2. Confirm a gentle rural UK pasture breeze/hedgerow ambient loop plays immediately at balanced stereo without masking campfire or UI cues. 3. Press `V` repeatedly to cycle `CLEAR -> RAIN -> FOG -> SNOW -> CLEAR`; confirm each weather state switches immediately to its matching seamless loop (steady rainfall in `Rain`, hushed damp air in `Fog`, cold wintry wind in `Snow`) with only one weather loop playing at a time. 4. Press `Space` and confirm the active weather loop pauses immediately (`StreamPaused = true`), then press `Space` again and confirm it resumes smoothly. | manual |
| DC-3 | `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_emits_staggered_onscreen_3D_squad_movement_matched_to_stance_sprint_bergen_and_limp` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind`, select `soldier-1`..`soldier-4` in the southern sunken lane, and right-click walkable ground in view; confirm staggered 3D boot-and-webbing footsteps play from the moving soldiers and pan left/right across stereo. 2. Press `Shift` while moving to toggle sprint (`[SPR]`) and confirm faster, brisker step cadence; press `B` to cache bergens, press `C` (`[KNEEL]`) and move behind a stone wall to confirm quiet crouched steps, then press `X` (`[PRONE]`) and move to confirm low cloth-and-turf leopard-crawl rustles. 3. Pan `IsometricCameraRig` completely north away from the moving squadmates and confirm on-screen squad movement cues stop while off-screen, resuming when panned back into view; press `Space` mid-move and confirm active movement cues pause and resume cleanly. 4. Allow a squadmate to be wounded or downed and revived to `25/25` HP (`HpRatio = 0.25`), order them to move in view, and confirm a slow, uneven hitch-and-scuff limp cadence. | manual |
| DC-5 | `AmbienceAndUiSfxTests.AmbienceAndUiAudioPresenter_drives_visible_3D_drone_takeoff_land_and_rotor_hum_across_Piloted_HoverLocked_and_Grounded` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind` in `Clear` weather, select `soldier-1 [DRONE]`, and press `Q` (`DRONE: PILOTED`) while keeping the southern lane in view; confirm a 3D rotor spool-up cue plays followed by a continuous quadcopter rotor hum at the visible `DroneActor` that pans and attenuates as the drone flies north/east/west on right-click. 2. Select `soldier-1` or exit drone control (`Q`) and issue a ground move order so the drone enters `DRONE: HOVER-LOCKED`; confirm the rotor hum drops slightly in pitch to a steady hover while `DroneActor` remains in view. 3. Pan the main camera completely away from `DroneActor` and confirm the 3D rotor hum mutes while off-screen, returning when panned back over the drone; press `Space` and confirm rotor audio pauses and resumes cleanly. 4. Press `G` (or press `V` into `Rain`/`Fog` or let battery reach `0%`) and confirm the continuous rotor loop stops immediately with a brief spin-down cue when visible. | manual |
| DC-7 | `AmbienceAndUiSfxTests.SimulationHost_CommandEnqueued_and_AmbienceAndUiAudioPresenter_route_unpaused_UiSfx_for_selection_orders_pause_stance_and_roe` | automated |
| DC-8 | Manual step: 1. Run `godot --path src/StayBehind`, left-click `soldier-1` and `soldier-2`, and press `Esc`; confirm crisp non-positional `UiSfx` selection feedback on soldier select without spurious clicks when clicking empty ground with nobody selected. 2. Press `Space` to pause (`PAUSED`); confirm a crisp pause-on pip plays while weather/world loops freeze, then while still paused select soldiers, right-click a move destination, cycle stance (`C`), and click the HUD `HOLD` / `TIGHT` / `FREE` buttons (or press `1`/`2`/`3`); confirm every UI selection, order confirmation, stance shift, and ROE detent click plays clearly while paused, and pressing `Space` again plays the pause-off resume pip as world audio resumes. 3. Engage a spotted patrol target with right-click focus fire to confirm the distinct `AttackTarget` confirmation cue, eliminate all `6/6` patrol members, rally at the cached bergens, and extract (`E`) to verify the complete Slice 1 audio mix end-to-end. | manual |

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

Headless automated tests in `tests/StayBehind.Core.Tests/AmbienceAndUiSfxTests.fs` inspect repository files and compiled assemblies directly without launching Godot: SHA-256 digests of all 9 files in `src/StayBehind.Core/` against the post-Phase-12 baseline and zero `GodotSharp` assembly references; binary RIFF/WAVE PCM16 header parsing, duration bounds, and non-silent RMS/peak waveform checks on all named Phase 10 `.wav` files (`amb_weather_*.wav`, `sfx_squad_*.wav`, `sfx_drone_*.wav`, `sfx_ui_*.wav`) plus `.wav.import` and `PROVENANCE.md` checks; `default_bus_layout.tres` (`Ambience`, `SquadSfx`, `UiSfx` buses alongside `CombatSfx`, `Stings`, `ThreatCues`), `FarmsteadSlice1.tscn` (`AmbienceAndUiAudioPresenter` outside `NavigationRegion3D`, `AudioListener3D` preserved, zero `BoxMesh` additions, untouched `NavigationMesh_farmstead`), and untouched `TacticalHud.tscn` `Control` `mouse_filter` invariants; and reflection-driven verification of `AmbienceAndUiAudioPresenter` pure state/command-to-cue helpers against real `Interop.CreateSlice1Scenario`, `Interop.PreviewCommands`, and `Interop.Step` snapshots (`Clear`/`Rain`/`Fog`/`Snow` ambience selection, stance/sprint/bergen/`25%`-HP-limp on-screen squad movement stepping, visible `Piloted`/`HoverLocked`/`Grounded` drone rotor routing, and unpaused `UiSfx` selection/order/pause/stance/ROE cue resolution).
