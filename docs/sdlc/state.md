# SDLC state

Project: Stay-Behind UK (Slice 2E: Realistic Enemy Awareness & Patrol Behaviour)
Updated: 2026-11-19

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState`, `ParishSectorState`, and `SimulationState`)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Stages

- concept: approved 2026-11-19
- explore: approved 2026-11-19
- architecture: approved 2026-11-19
- design: skipped
- phases: approved 2026-11-19

## Phases

- [x] 01-posts-and-cones — done
  - [x] epic-01-static-bivouac-posts — merged 2026-11-19
  - [x] epic-02-cones-and-concealment — merged 2026-11-19

- [x] 02-radio-and-qrf — done
  - [x] epic-01-physical-radio-alarm — merged 2026-11-19
  - [x] epic-02-qrf-incident-routing — merged 2026-11-19
  - [x] epic-03-cover-sensor-and-radio-audio — merged 2026-11-19

- [ ] 03-lethality-and-huddles — in progress
  - [x] epic-01-local-unseen-lethality — merged 2026-11-19
  - [x] epic-02-close-huddle-witness-escalation — reviewed 2026-11-19

## Notes for a fresh session

- Completed Slice 1, 2A, 2B, 2C, and 2D artifacts are archived in `docs/sdlc-slice-1/`, `docs/sdlc-slice-2a/`, `docs/sdlc-slice-2b/`, `docs/sdlc-slice-2c/`, and `docs/sdlc-slice-2d/`.
- `docs/sdlc/issues.md` retains `ISS-1` and `ISS-2` (fixed); both are asserted by xUnit tests and must stay in `docs/sdlc/`.
- Full north-star design lives in `docs/stay-behind full concept.md`.
