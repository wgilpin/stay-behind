# SDLC state

Project: Stay-Behind UK (Slice 2A)
Updated: 2026-11-16

## Stack

- Language: F# 9 + C# 14 on .NET 10 (`net10.0` pinned via `global.json`)
- Framework: Godot 4.7.2-stable (.NET edition, macOS Arm64, Jolt Physics 3D)
- Database: None (in-memory immutable F# `OperationState` and `SimulationState`)
- Tests: xUnit via .NET CLI, run with `dotnet test tests/StayBehind.Core.Tests`
- Deploy: Local macOS Arm64 desktop run (`godot --path src/StayBehind`)

## Stages

- concept: approved 2026-11-15
- explore: skipped
- architecture: approved 2026-11-15
- design: pending
- phases: approved 2026-11-15

## Phases

- [x] 01-hideout-raid-tracer — done
  - [x] epic-01-open-bergen-extraction — merged 2026-11-15
  - [x] epic-02-operation-hideout-screen — merged 2026-11-15
  - [x] epic-03-raid-roundtrip-flow — merged 2026-11-15
- [x] 02-scavenge-and-calibre — done
  - [x] epic-01-timed-scavenging-bergens — merged 2026-11-15
  - [x] epic-02-map-edge-retreat — merged 2026-11-15
  - [x] epic-03-calibre-ammo-scarcity — merged 2026-11-15
  - [x] epic-04-hideout-armoury-stockpile — merged 2026-11-15
- [x] 03-runners-and-qrf — done
  - [x] epic-01-patrol-runners — merged 2026-11-15
  - [x] epic-02-qrf-countdown-scatter — merged 2026-11-15
  - [x] epic-03-parish-alert-escalation — merged 2026-11-15
- [x] 04-covert-hideout-signature — done
  - [x] epic-01-stove-charger-signature — merged 2026-11-15
  - [x] epic-02-medical-healing-and-radio — merged 2026-11-15
  - [x] epic-03-relocation-and-bugout — merged 2026-11-15
- [ ] 05-roadside-relay-finale — in progress
  - [x] epic-01-roadside-relay-map — merged 2026-11-15
  - [x] epic-02-site-loot-and-demolition-prep — merged 2026-11-15
  - [x] epic-03-comms-relay-rigging-finale — merged 2026-11-15
  - [x] epic-04-player-weather-clearing — reviewed 2026-11-16

## Notes for a fresh session

- Completed Slice 1 artifacts (`concept.md`, `architecture.md`, `phases.md`, `phase-01`..`phase-12`, and open issues `ISS-4` / `ISS-9`) are archived untouched in `docs/sdlc-slice-1/`.
- Full north-star design lives in `docs/stay-behind full concept.md`.
