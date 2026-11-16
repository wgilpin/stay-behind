# Epic 02 — Pure-F# Firefight Suppression & AI Cover-Pinning

**Phase:** 05 Suppression & Grenades
**Goal:** Add pure-F# `Suppression.fs` (`0.0..1.0` suppression, `>= 0.70` AI cover-pinning, accuracy/move penalties) and `[SUPP]` / `[PINNED]` HUD & 3D actor readouts.
**Done criteria covered:** DC-2, DC-7

## Behaviour

After this epic, incoming gunfire exerts real fire-and-manoeuvre pressure across both squads and Russian patrols/QRF waves via `src/StayBehind.Core/Suppression.fs`. Each `ShotFired` event adds cover-mitigated suppression (`0.0..1.0`) to the target and nearby allies within `4.5m`, decaying steadily (`0.18/s` in the open, `0.26/s` in cover) without consuming `DeterministicRng`. Suppressed units (`>= 0.35`) suffer accuracy (`1.0 → 0.45`) and movement-speed (`1.0 → 0.65`) penalties; pinned units (`>= 0.70`, `IsPinned = true`) force patrol and QRF AI to halt offensive movement, drop into `Kneeling` / cover, and cease return fire until suppression subsides, while pinned player soldiers cancel active interactions and cannot sprint (still obeying move/extract orders at reduced speed). `TacticalHud` and 3D actor labels surface `[SUPP]` and `[PINNED]` clearly.

## Acceptance criteria

- **AC-1** — Given `Suppression.fs` wired into `SoldierState`, `PatrolMemberState`, and `Simulation.step`, when a single rifle shot targets an unsuppressed unit (`0.0`), then `Suppression` rises into `0.10..0.30` (mitigated by `Partial` / `High` `CoverGrade`, below `SuppressedThreshold = 0.35`) without altering first-shot `WeaponCooldown` or `DeterministicRng` state; when sustained squad fire (`3+` shots) lands on or within `4.5m` of an enemy group, then target/nearby enemy `Suppression` crosses `>= 0.35` (suppressed) and `>= 0.70` (`IsPinned = true`), decaying faster in cover than in the open when fire stops.
- **AC-2** — Given a patrol or QRF member with `Suppression >= 0.35`, when firing or moving, then hit probability scales by `Suppression.accuracyMultiplier` and movement speed scales by `Suppression.moveSpeedMultiplier`; when `Suppression >= 0.70` (`IsPinned = true`), then the patrol/QRF member adopts at least `Kneeling` stance, halts offensive `MoveTarget` advances (unless seeking adjacent/nearby cover), and cannot fire until `Suppression < 0.70`.
- **AC-3** — Given a player `SoldierState` reaching `Suppression >= 0.70` (`IsPinned = true`), when `Simulation.step` runs, then any active `Searching` / `RiggingRelay` interaction cancels, `IsSprinting` clears to `false`, and accuracy/move speed reflect pinned penalties while `MoveTo` and `Extract` orders continue to steer the soldier out of the kill zone.
- **AC-4** — Given `SoldierSnapshotDto` and `PatrolMemberSnapshotDto` exposing `Suppression: float32` and `IsPinned: bool`, when `TacticalHud.Formatting` / `TacticalHud.Panels` and `ActorPresenter.PatrolAndProps` format unit labels, then suppressed (`>= 0.35`) units display `[SUPP]` and pinned (`>= 0.70`) units display `[PINNED]`, and every `.fs` and `.cs` file stays `< 750` lines with `PlayerCommandKind` still at `14` cases.

## Tests

- `SuppressionAndPinningTests.Sustained_fire_builds_cover_mitigated_suppression_degrades_aim_and_speed_and_pins_patrol_and_Qrf_AI_without_breaking_single_shot_return_fire` — proves `AC-1`, `AC-2`, and `AC-3`.
- `SuppressionAndPinningTests.TacticalHud_and_ActorPresenter_surface_SUPP_and_PINNED_indicators` — proves `AC-4`.

## Files

- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Suppression.fs`
- `src/StayBehind.Core/SimulationPresets.fs`
- `src/StayBehind.Core/SimulationSoldiers.fs`
- `src/StayBehind.Core/SimulationPatrol.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/InteropSimulationDtos.fs`
- `src/StayBehind.Core/InteropSnapshotMapping.fs`
- `src/StayBehind/Scripts/Presentation/ActorPresenter.PatrolAndProps.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Formatting.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.Panels.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/SuppressionAndPinningTests.fs`

## Out of scope

Thrown grenades and widening `PlayerCommandKind` (`Epic 03`), and splitting `AmbienceAndUiAudioPresenter.cs` (`Epic 01`).

## Notes

- **Keep `ActorPresenter.cs` (`735` lines) and `SimulationPatrol.fs` (`710` lines) strictly `< 750` lines:** Put all patrol/soldier `[SUPP]` / `[PINNED]` label suffix formatting in `ActorPresenter.PatrolAndProps.cs` (`453` lines) rather than `ActorPresenter.cs`, and put all patrol suppression/pinning logic inside `Suppression.fs` with a 2–3 line call from `SimulationPatrol.fs` / `Simulation.fs`.
- Preserve existing `SoldierSnapshotDto` and `PatrolMemberSnapshotDto` constructors (or optional/chained constructors) if any existing reflection/unit tests construct them directly, and never write `"Godot"` anywhere in `src/StayBehind.Core/*.fs`.
