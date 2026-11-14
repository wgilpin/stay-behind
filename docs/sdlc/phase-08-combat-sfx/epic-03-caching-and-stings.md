# Epic 03 — Bergen Caching SFX and Rout, Victory, and Defeat Stings

**Phase:** 08 Combat and Action SFX
**Goal:** Complete Phase 08 by adding spatialized 3D bergen-caching SFX (`BergensCached`) and non-positional `Stings`-bus stings for `PatrolRouted`, `SquadExtracted`, and `SquadDefeated` with spacebar pause synchronization, without modifying `StayBehind.Core` or `Interop.fs`.
**Done criteria covered:** DC-5, DC-6

## Behaviour

After this epic, every key tactical milestone in a Slice 1 mission carries clear audio punctuation alongside combat and wound SFX. Pressing `B` (`CacheBergens`) plays a heavy canvas-and-webbing rucksack drop thud in 3D at the newly spawned `BergenStashActor` extraction rally point. Breaking the Russian patrol past 50% casualties (`SimEventKind.PatrolRouted`) plays a crisp non-positional tactical rout sting on the `Stings` bus, rallying at the cached bergens to extract (`SimEventKind.SquadExtracted`) plays a resolute victory sting alongside `MISSION COMPLETE — EXTRACTED`, and losing all four squadmates (`SimEventKind.SquadDefeated`) plays a sombre defeat sting alongside `SQUAD WIPED`. All 3D action cues and 2D stings pause and resume cleanly when `Space` toggles tactical pause.

## Acceptance criteria

- **AC-1** — Given `src/StayBehind/Assets/Audio/`, when inspected by automated tests, then valid non-silent 16-bit PCM `.wav` files (with `.wav.import` metadata and `PROVENANCE.md` entries) exist for bergen caching, patrol rout, mission victory extraction, and squad defeat, and `src/StayBehind.Core/` remains byte-for-byte unchanged.
- **AC-2** — Given `SimEventDto[]` batches containing `BergensCached`, `PatrolRouted`, `SquadExtracted`, and `SquadDefeated`, when routed through `CombatAudioPresenter` in automated tests, then `BergensCached` resolves to a spatialized 3D cue on `CombatSfx` at the cache `Position`, while `PatrolRouted`, `SquadExtracted`, and `SquadDefeated` resolve to non-positional 2D `AudioStreamPlayer` cues on the `Stings` bus whose `StreamPaused` state follows `SimulationHost.PauseChanged`.
- **AC-3** — Given `FarmsteadSlice1` running in `godot --path src/StayBehind`, when the player caches bergens (`B`), engages the patrol through gunshots/impacts/wounds/revivals to trigger `PATROL ROUTED` (>50% casualties), extracts at the bergen stash (`E` -> `MISSION COMPLETE — EXTRACTED`), and separately triggers `SQUAD WIPED`, then each action and mission sting plays clearly in sync with its HUD banner and pauses/resumes cleanly on `Space`.

## Tests

- `CombatSfxTests.CombatAudioPresenter_routes_3D_BergensCached_and_2D_PatrolRouted_SquadExtracted_SquadDefeated_stings` — verifies non-silent PCM16 `.wav` waveforms + `.wav.import` + `PROVENANCE.md` for bergen-cache and rout/victory/defeat stings, unchanged `StayBehind.Core` SHA-256 baseline, 3D `CombatSfx` routing at `BergensCached.Position`, 2D `Stings`-bus routing for `PatrolRouted` / `SquadExtracted` / `SquadDefeated`, and 2D sting pool `StreamPaused` synchronization (`AC-1`, `AC-2`).
- `Manual: DC-6 walkthrough (test-plan.md)` — runs `godot --path src/StayBehind` through bergen caching (`B`), firefight + wounds/revival, patrol rout sting, extraction victory sting (`E`), `Space` pause/resume during active stings, and squad-wiped defeat sting (`AC-3`).

## Files

- `src/StayBehind/Assets/Audio/PROVENANCE.md`
- `src/StayBehind/Assets/Audio/sfx_bergen_cache.wav`
- `src/StayBehind/Assets/Audio/sting_patrol_routed.wav`
- `src/StayBehind/Assets/Audio/sting_mission_victory.wav`
- `src/StayBehind/Assets/Audio/sting_mission_defeat.wav`
- `src/StayBehind/Scripts/Presentation/CombatAudioPresenter.cs`
- `tests/StayBehind.Core.Tests/CombatSfxTests.fs`

## Out of scope

Off-screen directional patrol footsteps and distant unseen gunfire (Phase 09), on-screen squad footsteps, visible drone rotor hum, weather ambience loops, and HUD/order-confirmation UI SFX (Phase 10), Jolt audio-occlusion raycasts, and any changes to `src/StayBehind.Core/`.

## Notes

- **3D vs 2D player separation:** Play `BergensCached` through the pooled `AudioStreamPlayer3D` emitters on `CombatSfx` snapped to terrain height at `(ev.Position.X, SampleGroundY, ev.Position.Z)` (matching `ActorPresenter.GetBergenStashNode()`), and play `PatrolRouted`, `SquadExtracted`, and `SquadDefeated` through a small non-positional `AudioStreamPlayer` pool on the `Stings` bus so mission-level stings stay centered and audible regardless of where `IsometricCameraRig` is panned.
- **Terminal outcome ticks and pause behavior:** When `SquadExtracted` (`Outcome == Victory`) or `SquadDefeated` (`Outcome == Defeat`) fires on a tick, `SimulationHost._PhysicsProcess` stops stepping further simulation ticks (`MissionOutcome != InProgress`), while Godot's audio server continues playing the triggered victory/defeat sting to completion unless the player explicitly toggles `Space` pause (`PauseChanged`). Ensure `OnPauseChanged(bool isPaused)` updates `StreamPaused` on both the 3D `CombatSfx` pool and the 2D `Stings` pool.
