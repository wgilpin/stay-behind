# SDLC state

Project: Stay-Behind UK (Slice 2D)
Updated: 2026-11-19

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState`, `ParishSectorState`, and `SimulationState`)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Stages

- concept: approved 2026-11-18
- explore: skipped
- architecture: approved 2026-11-18
- design: pending
- phases: approved 2026-11-18

## Phases

- [x] 01-seeded-parish-canvas — done
  - [x] epic-01-parish-blueprint-core — merged 2026-11-19
  - [x] epic-02-parish-session-planner — merged 2026-11-19
  - [x] epic-03-parish-canvas-assembly — merged 2026-11-19

- [x] 02-fog-and-recce — done
  - [x] epic-01-parish-persistence-stashes — merged 2026-11-19
  - [x] epic-02-prewar-fog-recce — merged 2026-11-19
  - [x] epic-03-scavenge-cottage-scenes — merged 2026-11-19

- [x] 03-garrison-and-qrf — done
  - [x] epic-01-local-alerts-qrf — merged 2026-11-19
  - [x] epic-02-garrison-planner-bridge — merged 2026-11-19
  - [x] epic-03-russian-garrison-scene — merged 2026-11-19

- [x] 04-attrition-and-ob — done
  - [x] epic-01-garrison-attrition-core — merged 2026-11-19
  - [x] epic-02-parish-hideout-hud — merged 2026-11-19
  - [x] epic-03-parish-finale-e2e — merged 2026-11-19

- [ ] 05-night-clock-and-dawn — in progress
  - [x] epic-01-night-clock-dawn-and-moonlight — reviewed 2026-11-19

## Notes for a fresh session

- Completed Slice 1, 2A, 2B, and 2C artifacts are archived in `docs/sdlc-slice-1/`, `docs/sdlc-slice-2a/`, `docs/sdlc-slice-2b/`, and `docs/sdlc-slice-2c/`.
- `docs/sdlc/issues.md` retains `ISS-1` and `ISS-2` (fixed); both are asserted by tests.
- Pre-slice product exploration lives in `.exploration/seeded-persistent-parish-sector.md`; full north-star design lives in `docs/stay-behind full concept.md`.
