# SDLC state

Project: Stay-Behind UK (Slice 2B)
Updated: 2026-11-16

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState` and `SimulationState`; static JSON/Resource `MapRecipe` files)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Stages

- concept: approved 2026-11-16
- explore: skipped
- architecture: approved 2026-11-16
- design: pending
- phases: approved 2026-11-16

## Phases

- [x] 01-nav-stitch-spike — done
  - [x] epic-01-raid-map-contracts-and-recipe — merged 2026-11-16
  - [x] epic-02-dynamic-bounds-sensor-fog-split — merged 2026-11-16
  - [x] epic-03-nav-stitch-spike-and-raidhost — merged 2026-11-16

- [x] 02-woodland-base-extraction — done
  - [x] epic-01-woodland-extraction-and-exposure — merged 2026-11-16
  - [x] epic-02-operation-split-and-site-manifest — merged 2026-11-16
  - [x] epic-03-raidhost-base-roundtrip-flow — merged 2026-11-16

- [x] 03-stitched-rural-routes — done
  - [x] epic-01-presenter-input-split — merged 2026-11-16
  - [x] epic-02-multi-chunk-occlusion-and-planner — merged 2026-11-16
  - [x] epic-03-stitched-farmstead-and-relay-routes — merged 2026-11-16

- [x] 04-spawned-qrf-waves — done
  - [x] epic-01-qrf-wave-spawning-and-pursuit — merged 2026-11-16
  - [x] epic-02-threat-audio-split-and-qrf-hud — merged 2026-11-16
  - [x] epic-03-corridor-qrf-anchors-and-verification — merged 2026-11-16

- [ ] 05-suppression-and-grenades — in progress
  - [x] epic-01-ambience-audio-split — merged 2026-11-16
  - [x] epic-02-pure-suppression-and-pinning — merged 2026-11-16
  - [x] epic-03-grenades-command-vfx-and-finale — reviewed 2026-11-16

## Notes for a fresh session

- Completed Slice 1 artifacts are archived in `docs/sdlc-slice-1/`; completed Slice 2A artifacts are archived in `docs/sdlc-slice-2a/`.
- Full north-star design lives in `docs/stay-behind full concept.md`.
