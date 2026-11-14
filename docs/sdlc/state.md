# SDLC state

Project: Stay-Behind UK
Updated: 2026-11-14

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# state seeded from scenario config)
- Tests: xUnit via .NET CLI, run with `dotnet test tests/StayBehind.Core.Tests`
- Deploy: Local macOS Arm64 desktop run (`godot --path src/StayBehind`)

## Stages

- concept: approved 2026-11-14
- explore: skipped
- architecture: approved 2026-11-14
- design: pending
- phases: approved 2026-11-14

## Phases

- [x] 01-movement-tracer — done
  - [x] epic-01-movement-tracer — merged 2026-11-12
  - [x] epic-02-isometric-camera — merged 2026-11-12
  - [x] epic-03-selection-and-orders — merged 2026-11-12
  - [x] epic-04-spacebar-pause — merged 2026-11-12
- [x] 02-cover-firefight — done
  - [x] epic-01-sightline-fog — merged 2026-11-13
  - [x] epic-02-cover-autonomous-fire — merged 2026-11-13
  - [x] epic-03-focus-fire-orders — merged 2026-11-13
  - [x] epic-04-patrol-ai-rout — merged 2026-11-13
- [x] 03-survival-extraction — done
  - [x] epic-01-bergen-caching — merged 2026-11-13
  - [x] epic-02-wounds-and-revival — merged 2026-11-13
  - [x] epic-03-readiness-and-sprint — merged 2026-11-13
  - [x] epic-04-extraction-and-victory — merged 2026-11-13
- [x] 04-drone-weather — done
  - [x] epic-01-quadcopter-recon — merged 2026-11-13
  - [x] epic-02-hover-lock-battery — merged 2026-11-13
  - [x] epic-03-uk-weather-modifiers — merged 2026-11-13
  - [x] epic-04-farmstead-layout-hud — merged 2026-11-13
  - [x] epic-05-stance-toggle — merged 2026-11-13
- [x] 05-uk-rural-environment — done
  - [x] epic-01-sculpted-uk-terrain — merged 2026-11-13
  - [x] epic-02-gridmap-hedgerows-walls — merged 2026-11-13
  - [x] epic-03-cutaway-farm-outbuilding — merged 2026-11-13
  - [x] epic-04-rural-farmstead-polish — merged 2026-11-13
- [x] 06-rigged-soldiers-gear — done
  - [x] epic-01-rigged-humanoid-tracer — merged 2026-11-13
  - [x] epic-02-combat-wounds-animation — merged 2026-11-13
  - [x] epic-03-bone-attached-rifles — merged 2026-11-13
  - [x] epic-04-droppable-bergen-meshes — merged 2026-11-13
- [x] 07-shaders-and-atmosphere — done
  - [x] epic-01-fog-terrain-shader — merged 2026-11-14
  - [x] epic-02-weather-atmosphere-particles — merged 2026-11-14
  - [x] epic-03-drone-feed-static — merged 2026-11-14
- [x] 08-combat-sfx — done
  - [x] epic-01-gunshots-and-impacts — merged 2026-11-14
  - [x] epic-02-wounds-and-revivals — merged 2026-11-14
  - [x] epic-03-caching-and-stings — merged 2026-11-14
- [x] 11-stealth-and-roe — done
  - [x] epic-01-crouch-walk-stealth — merged 2026-11-14
  - [x] epic-02-leopard-crawl-prone — merged 2026-11-14
  - [x] epic-03-squad-roe-controls — merged 2026-11-14
- [x] 12-patrol-tactical-ai — done
  - [x] epic-01-patrol-goals-campfire — merged 2026-11-14
  - [x] epic-02-vision-awareness-shock — merged 2026-11-14
  - [x] epic-03-patrol-cover-seeking — merged 2026-11-14
  - [x] epic-04-fallback-full-wipe — merged 2026-11-14
- [x] 09-off-screen-cues — done
  - [x] epic-01-campfire-crackle-tracer — merged 2026-11-14
  - [x] epic-02-patrol-threat-footsteps — merged 2026-11-14
  - [x] epic-03-distant-patrol-gunfire — merged 2026-11-14
- [ ] 10-ambience-and-ui-sfx — in progress
  - [x] epic-01-weather-ambience-loops — merged 2026-11-14
  - [x] epic-02-squad-movement-sfx — merged 2026-11-14
  - [x] epic-03-drone-rotor-hum — merged 2026-11-14
  - [x] epic-04-hud-and-order-ui-sfx — reviewed 2026-11-14

## Notes for a fresh session

- Source exploration notes live in `docs/Stay-behind concept slice 1.md` and `docs/architecture.md`.
