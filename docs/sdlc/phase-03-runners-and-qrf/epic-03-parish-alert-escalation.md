# Epic 03 — Parish Alert Escalation, Patrol Scaling, and Hideout Threat Readouts

**Phase:** 03 Patrol Runners, Parish Alert, and QRF Scatter
**Goal:** Add persistent `ParishAlert` & `HideoutCompromise` spikes from runners/QRF scatter in `Operation.fs`, `ParishAlert`-scaled patrol spawns/durability/QRF windows in `Operation.beginRaid`, and threat/patrol readouts on `HideoutScreen`.
**Done criteria covered:** DC-5, DC-6, DC-7

## Behaviour

After this epic, loud raids and escaped witnesses reshape the rest of the 7-day operation. Ghosting a raid leaves `ParishAlert` (`0%`) and `HideoutCompromise` (`0%`) untouched, and wiping an alerted patrol before any runner escapes causes only a small local alert bump. Letting broken patrol runners escape off-map—or getting caught on the field when `QRF` hits `0:00`—sharply spikes both `ParishAlert` and `HideoutCompromise`. On `HideoutScreen`, the player sees `PARISH ALERT`, `HIDEOUT COMPROMISE`, and forecasted site pressure (`PATROL` count and `QRF` response window); launching subsequent raids at elevated `ParishAlert` spawns reinforced patrols (`7–8` troopers shifting onto active `VillageSweep` beats with higher HP/damage and a tighter `~90–105s` QRF countdown).

## Acceptance criteria

- **AC-1** — Given `OperationState` initialized with `ParishAlert = 0` and `HideoutCompromise = 0`, `Operation.resolveRaid` applies deterministic deltas clamped to `0..100`: `+0` alert / `+0` compromise on a covert ghost raid (`QrfRemainingSeconds = None`, `0` patrol casualties, `0` escaped runners); modest alert (`+10` base + `+2` per patrol casualty, `+5` compromise) when combat/QRF occurred with `0` escaped runners; `+20` `ParishAlert` and `+15` `HideoutCompromise` per escaped runner in `raid.EscapedRunnerIds`; and an additional `+15` `ParishAlert` / `+20` `HideoutCompromise` when `raid.Outcome = ScatteredByQrf`; while `Operation.stepHideoutColdRest` decays `ParishAlert` by `5` (floor `0`) and leaves `HideoutCompromise` unchanged (`+0`).
- **AC-2** — Given `Operation.beginRaid`, `op.ParishAlert` scales the spawned raid deterministically across three tiers: Low (`0..24`: `6` troopers, `60` HP, `10` damage, `Bivouac`, `120s` QRF), Elevated (`25..59`: `7` troopers adding walkable sentry `patrol-7`, `75` HP, `12` damage, `VillageSweep` from `40+`, `105s` QRF), and High (`60..100`: `8` troopers adding walkable sentries `patrol-7` and `patrol-8`, `90` HP, `14` damage, `VillageSweep`, `90s` QRF), with all reinforcement spawns and waypoints verified within `<= 0.6m` of baked `NavigationMesh_farmstead` triangles and clear of buildings/cover.
- **AC-3** — Given `OperationSnapshotDto`, `HideoutScreen.tscn`, and `HideoutScreenController.cs`, snapshots expose `ParishAlert`, `HideoutCompromise`, `ExpectedPatrolCount`, and `ExpectedQrfSeconds` (preserving earlier constructor overloads), and `HideoutScreen` renders `PARISH ALERT: X%`, `HIDEOUT COMPROMISE: Y%`, and forecasted patrol/QRF pressure (`PATROL: N` and `QRF: ~Zs`) alongside existing Phase 01–02 controls.
- **AC-4** — Given a multi-raid campaign roundtrip through `OperationSession`, letting a runner escape in Raid 1 raises `ParishAlert` and `HideoutCompromise` on `HideoutScreen` and spawns the reinforced patrol tier with the shortened QRF countdown when Raid 2 launches.

## Tests

- `ParishAlertEscalationTests.ResolveRaid_spikes_ParishAlert_and_HideoutCompromise_on_escaped_runners_and_Qrf_scatter_while_ghost_raid_adds_zero` — proves `AC-1`.
- `ParishAlertEscalationTests.BeginRaid_scales_patrol_count_durability_sweep_goal_and_Qrf_window_with_walkable_Farmstead_spawns` — proves `AC-2`.
- `ParishAlertEscalationTests.HideoutScreen_renders_ParishAlert_HideoutCompromise_and_forecasted_patrol_qrf_pressure` — proves `AC-3`.
- `ParishAlertEscalationTests.Multi_raid_runner_escape_alert_scaling_and_qrf_scatter_roundtrip` — proves `AC-4` and backs manual verification of `DC-6`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/ParishAlertEscalationTests.fs`

## Out of scope

Hideout fuel-burning stove/charger signature tasks, voluntary relocation, and `100%`-compromise forced midnight bug-out resolution (`Phase 04`), plus `RoadsideRelay.tscn` site selection (`Phase 05`).

## Notes

- Keep `HideoutCompromise` clamped to `0..100` in Phase 03 without triggering a forced bug-out day reset yet—`phases.md` explicitly scopes voluntary relocation and `100%` bug-outs into Phase 04.
- Place `patrol-7` and `patrol-8` spawns and waypoints on open walkable `NavigationMesh_farmstead` yard/field approaches (e.g. west yard approach `(-10.0, 0.0, -6.0)` and east yard approach `(10.0, 0.0, -5.0)`) clear of `FarmShed` (`[-6..0] x [-12.25..-7.75]`), `BarnOutbuilding` (`[5..12] x [-18..-13]`), and `CoverGridMap` cells.

## Build note — 2026-11-15

- Tasks done:
  - Extended `Domain.fs` (`OperationState`) with `HideoutCompromise: int` and `ParishAlert: int`.
  - Extended `Simulation.fs` with shared `FarmsteadVillageSweepPatrolSpawns` plus walkable yard/field reinforcement spawns `FarmsteadReinforcementPatrol7` (`(-10.0, 0.0, -6.0)`) and `FarmsteadReinforcementPatrol8` (`(10.0, 0.0, -5.0)`).
  - Updated `Operation.fs` (`createNewWithSeed` initializes `ParishAlert = 0` and `HideoutCompromise = 0`; `beginRaid`, `expectedPatrolCount`, and `expectedQrfSeconds` scale across Low `0..24`, Elevated `25..59` with `VillageSweep` from `40+`, and High `60..100` tiers; `resolveRaid` applies clamped `0..100` deltas for ghost raids, combat/QRF with `0` escaped runners, `EscapedRunnerIds`, and `ScatteredByQrf` without Phase 04 bug-out resets; `stepHideoutColdRest` decays `ParishAlert` by `5` down to `0` while keeping `HideoutCompromise` unchanged).
  - Updated `Interop.fs` (`OperationSnapshotDto` exposes `ParishAlert`, `HideoutCompromise`, `ExpectedPatrolCount`, and `ExpectedQrfSeconds` while preserving 7-arg, 8-arg, and 9-arg constructors; `ToOperationSnapshot` populates forecasted patrol/QRF pressure; `CreateSlice1ConfigForGoal` reuses `Simulation.FarmsteadVillageSweepPatrolSpawns`).
  - Updated `HideoutScreen.tscn`, `OperationSession.cs`, and `HideoutScreenController.cs` to add `ThreatPanel` (`ParishAlertLabel`, `HideoutCompromiseLabel`, `SitePressureLabel` with `mouse_filter = 2`), coordinator/session threat accessors, and `HideoutViewModel` threat/forecast formatting.
- Tests added:
  - 4 tests in `tests/StayBehind.Core.Tests/ParishAlertEscalationTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
    - `ParishAlertEscalationTests.ResolveRaid_spikes_ParishAlert_and_HideoutCompromise_on_escaped_runners_and_Qrf_scatter_while_ghost_raid_adds_zero`
    - `ParishAlertEscalationTests.BeginRaid_scales_patrol_count_durability_sweep_goal_and_Qrf_window_with_walkable_Farmstead_spawns`
    - `ParishAlertEscalationTests.HideoutScreen_renders_ParishAlert_HideoutCompromise_and_forecasted_patrol_qrf_pressure`
    - `ParishAlertEscalationTests.Multi_raid_runner_escape_alert_scaling_and_qrf_scatter_roundtrip`
- Suite result:
  - `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> Build succeeded (0 Warning(s), 0 Error(s)).
  - `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` -> Passed: 153, Failed: 0, Skipped: 0, Total: 153.
- Deviations: None.
- Follow-ups: None.

---

## Review — 2026-11-15

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishAlertEscalationTests.ResolveRaid_spikes_ParishAlert_and_HideoutCompromise_on_escaped_runners_and_Qrf_scatter_while_ghost_raid_adds_zero` |
| AC-2 | yes | `ParishAlertEscalationTests.BeginRaid_scales_patrol_count_durability_sweep_goal_and_Qrf_window_with_walkable_Farmstead_spawns` |
| AC-3 | yes | `ParishAlertEscalationTests.HideoutScreen_renders_ParishAlert_HideoutCompromise_and_forecasted_patrol_qrf_pressure` |
| AC-4 | yes | `ParishAlertEscalationTests.Multi_raid_runner_escape_alert_scaling_and_qrf_scatter_roundtrip` |

### Drift

None.

### Findings

- **Follow-up (`DC-6`):** `docs/sdlc/phase-03-runners-and-qrf/test-plan.md` marks `DC-6` as `manual` desktop Godot walkthrough (`godot --path src/StayBehind`) alongside the automated `ParishAlertEscalationTests.Multi_raid_runner_escape_alert_scaling_and_qrf_scatter_roundtrip` test; logged to `docs/sdlc/issues.md` as `ISS-18`.

### Follow-ups

- `ISS-18` — Run manual Godot desktop walkthrough (`DC-6`) for covert `QRF: COVERT` extraction, loud-contact `QRF: MM:SS` countdown, runner escape `PARISH ALERT` / `HIDEOUT COMPROMISE` spikes, scaled patrols, and `QRF = 0:00` scatter.
