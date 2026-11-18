# SDLC state

Project: Stay-Behind UK (Slice 2C)
Updated: 2026-11-18

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState` and `SimulationState`; static JSON `MapRecipe` files)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Stages

- concept: approved 2026-11-16
- explore: skipped
- architecture: approved 2026-11-16
- design: pending
- phases: approved 2026-11-16

## Phases

- [x] 01-loadout-kit-bar — done
  - [x] epic-01-loadout-armoury-and-use-kit-item — merged 2026-11-16
  - [x] epic-02-hideout-loadout-assignment-ui — merged 2026-11-16
  - [x] epic-03-tactical-kit-bar-and-iss2-fix — merged 2026-11-16

- [x] 02-acoustics-corpse-discovery — done
  - [x] epic-01-weapon-profiles-acoustics — merged 2026-11-17
  - [x] epic-02-corpse-checkin-windows — merged 2026-11-17
  - [x] epic-03-sensors-audio-hud — merged 2026-11-17
  - [x] epic-04-ambush-lethality-alert — merged 2026-11-18

- [x] 03-quiet-entry-routes — done
  - [x] epic-01-quiet-breach-and-stashes — merged 2026-11-17
  - [x] epic-02-breach-sensors-audio-hud — merged 2026-11-17
  - [x] epic-03-upgraded-poi-chunk-routes — merged 2026-11-17

- [x] 05-smoke-and-claymores — done
  - [x] epic-01-smoke-sightline-tracer — merged 2026-11-17
  - [x] epic-02-claymore-core-bridge — merged 2026-11-17
  - [x] epic-03-claymore-kit-targeting — merged 2026-11-17
  - [x] epic-04-ordnance-vfx-audio — merged 2026-11-17
  - [x] epic-05-claymore-two-click-facing — merged 2026-11-17

- [ ] 04-two-mode-sabotage — in progress
  - [x] epic-01-pe8-ghost-timer-core — merged 2026-11-17
  - [x] epic-02-silent-thermite-core — merged 2026-11-17
  - [x] epic-03-offmap-resolution-fold — merged 2026-11-18
  - [x] epic-04-sabotage-bridge-hud — merged 2026-11-18
  - [x] epic-05-sabotage-fixture-scenes — merged 2026-11-18 (DC-10 partial, user override)
  - [x] epic-06-whole-squad-selection — merged 2026-11-18
  - [x] epic-07-hideout-hatch-entry-exit — merged 2026-11-18
  - [x] epic-08-sortie-scrub-and-extraction-tiers — reviewed 2026-11-18

## Notes for a fresh session

- Completed Slice 1, 2A, and 2B artifacts are archived in `docs/sdlc-slice-1/`, `docs/sdlc-slice-2a/`, and `docs/sdlc-slice-2b/`.
- `docs/sdlc/issues.md` retains `ISS-1` (fixed) and `ISS-2` (fixed in Phase 01); both are asserted by tests.
- Full north-star design lives in `docs/stay-behind full concept.md`.
- Phase 05 is built before Phase 04 (reordered 2026-11-17). Phase 04 appends its `SimEventKind` values after Phase 05's.
