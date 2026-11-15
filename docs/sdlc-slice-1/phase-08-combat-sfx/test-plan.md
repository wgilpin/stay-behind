# Test plan — Phase 08 Combat and Action SFX

## Coverage

| Done criterion | Proved by | Kind |
|---|---|---|
| DC-1 | `CombatSfxTests.StayBehind_Core_and_Interop_remain_unmodified_in_Phase_08` and `CombatSfxTests.Audio_bus_listener_wav_assets_and_CombatAudioPresenter_wire_ShotFired_gunshots_impacts_and_pause_sync` | automated |
| DC-2 | Manual step: 1. Run `dotnet build StayBehind.sln`, then run `godot --path src/StayBehind`. 2. Move the four squadmates north from the sunken lane to spot and engage the northern patrol; confirm UK squadmates emit crisp spatialized 3D service-rifle cracks from their positions, spotted on-screen patrol shooters emit distinct lower-timbre AK barks panned left/right with screen position, and hits vs misses produce distinct flesh-thud vs dirt/stone-ricochet impacts at the target position. 3. Pan the camera completely away from an active patrol shooter (or test in `Fog` via `V` against an unspotted shooter) and confirm unseen/off-screen patrol gunshots do not play as off-screen cues. 4. Press `Space` mid-volley and confirm all active gunshot/impact streams immediately pause (`StreamPaused = true`) with zero new shots while paused, then press `Space` again and confirm playback resumes cleanly. | manual |
| DC-3 | `CombatSfxTests.CombatAudioPresenter_routes_ActorDamaged_grunts_ActorDowned_screams_and_AllyRevived_without_lethal_double_stack` | automated |
| DC-4 | Manual step: 1. Run `godot --path src/StayBehind` and engage the patrol so both squadmates and spotted on-screen patrol troops take non-lethal and lethal hits. 2. Confirm non-lethal hits (`Hp > 0`) play spatialized 3D hit grunts at the struck actor's position, while a lethal blow (`Hp == 0`) plays a distinct downed scream without stacking a simultaneous hit grunt. 3. Allow one squadmate to drop to `0` HP (`[DOWN]`), select a living teammate with first-aid kits remaining, and right-click the downed ally to complete `ReviveAlly`; confirm the spatialized field-dressing revival SFX plays at the revived ally's position as they return to `25/25` HP, and confirm pressing `Space` mid-cue pauses and resumes the stream cleanly. | manual |
| DC-5 | `CombatSfxTests.CombatAudioPresenter_routes_3D_BergensCached_and_2D_PatrolRouted_SquadExtracted_SquadDefeated_stings` | automated |
| DC-6 | Manual step: 1. Run `godot --path src/StayBehind`, select `soldier-1` in the southern sunken lane, and press `B` (`CacheBergens`); confirm a spatialized 3D heavy rucksack/webbing drop thud plays at `BergenStashActor` (`BERGENS [CACHED]`). 2. Advance north, engage the Russian patrol until >50% (`4/6`) patrol casualties fall, and confirm the non-positional `PATROL ROUTED` sting plays clearly at balanced stereo regardless of camera pan, pausing and resuming cleanly if `Space` is pressed mid-sting. 3. Rally surviving squadmates back to `BergenStashActor` and press `E` (`Extract`); confirm the `MISSION COMPLETE — EXTRACTED` victory sting plays clearly. 4. In a second short run, expose the four squadmates in the open until all four reach `0` HP (`SQUAD WIPED`) and confirm the sombre defeat sting plays once on `SquadDefeated`. | manual |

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

Headless automated tests in `tests/StayBehind.Core.Tests/CombatSfxTests.fs` inspect repository files and compiled assemblies directly without launching Godot: SHA-256 digests of all 9 files in `src/StayBehind.Core/` and zero `GodotSharp` assembly references; binary RIFF/WAVE PCM16 header parsing, duration bounds, and non-silent RMS/peak waveform checks on every `.wav` file under `src/StayBehind/Assets/Audio/` plus `.wav.import` and `PROVENANCE.md` checks; `default_bus_layout.tres`, `project.godot`, and `FarmsteadSlice1.tscn` inspection (`AudioListener3D` under `IsometricCameraRig`, `CombatAudioPresenter` outside `NavigationRegion3D`, zero `BoxMesh` additions, untouched `NavigationMesh_farmstead`); and reflection-driven verification of `CombatAudioPresenter` pure event-to-cue routing against real `Interop.Step` `SimEventDto[]` outputs (`ShotFired`, `ActorDamaged`, `ActorDowned`, `AllyRevived`, `BergensCached`, `PatrolRouted`, `SquadExtracted`, `SquadDefeated`).
