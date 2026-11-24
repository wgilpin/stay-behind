# SDLC state

Project: Stay-Behind UK (Slice 3: Causal Sabotage Graph, OB Corkboard & Sector Alert-Hardening)
Updated: 2026-11-24

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0`, SDK `10.0.404` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState`, `ParishSectorState`, `SabotageGraphState`, and `SimulationState`)
- Tests: xUnit via .NET CLI, build with `/usr/local/share/dotnet/dotnet build StayBehind.sln` and run with `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Deploy: Local macOS Arm64 desktop run (`/Applications/Godot_mono.app/Contents/MacOS/Godot --path src/StayBehind`)

## Stages

- concept: approved 2026-11-23
- explore: skipped
- architecture: approved 2026-11-23
- design: skipped
- phases: approved 2026-11-23

## Phases

- [x] 01-graph-and-gate — done
  - [x] epic-01-seeded-dag-clock — merged 2026-11-23
  - [x] epic-02-headworks-gate-victory — merged 2026-11-23
  - [x] epic-03-graph-interop-hud — merged 2026-11-23

- [x] 02-hardening-and-couplings — done
  - [x] epic-01-hardening-incidents-burns — merged 2026-11-23
  - [x] epic-02-buddy-pairs-floodlights-couplings — merged 2026-11-23
  - [x] epic-03-world-mutations-headless — merged 2026-11-23

- [x] 03-corkboard-and-lure — done
  - [x] epic-01-vhf-lure-core-interop — merged 2026-11-24
  - [x] epic-02-corkboard-layout-model — merged 2026-11-24
  - [x] epic-03-hideout-corkboard-ui — merged 2026-11-24

- [ ] 04-dormant-prep — in progress
  - [x] epic-01-dormant-prep-core-fold — merged 2026-11-24
  - [x] epic-02-dormant-prep-bridge-corkboard — merged 2026-11-24
  - [x] epic-03-campaign-e2e-verification — reviewed 2026-11-24

## Notes for a fresh session

- Completed Slice 1, 2A, 2B, 2C, 2D, and 2E artifacts are archived in `docs/sdlc-slice-1/` through `docs/sdlc-slice-2e/`.
- `docs/sdlc/issues.md` retains `ISS-1` and `ISS-2` (fixed); both are asserted by xUnit tests and must stay in `docs/sdlc/`.
- Full north-star design lives in `docs/stay-behind full concept.md`; prior exploration notes live in `docs/causal_sabotage_campaign_exploration.md`.