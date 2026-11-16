# Phase 03 — Patrol Runners, Parish Alert, and QRF Scatter

**Goal:** Escalate campaign pressure on loud or messy raids with broken-patrol off-map runners, `ParishAlert` patrol scaling, and a visible `QRF` timer that scatters slow squads in Fighting Order at `0:00`.

## Scope

Extends `Ai.fs`, `Domain.fs`, `Simulation.fs`, and `Interop.fs` with broken-patrol off-map runner flight (`EnablePatrolRunners`, `RunningOffMap` → `PatrolRetreatExit` → `EscapedOffMap` / `RunnerEscaped`) and a loud-contact QRF countdown (`EnableQrfTimer`, `QrfRemainingSeconds`, resolving `ScatteredByQrf` at `0:00`); updates `SpatialSensorService.cs`, `ActorPresenter.cs`, and `TacticalHud` (`TacticalHud.tscn` / `TacticalHud.cs`) for runner navigation/status, live `QRF` timer display, and the `ScatteredByQrf` outcome banner; and extends `Operation.fs` and `HideoutScreen` (`HideoutScreen.tscn` / `HideoutScreenController.cs`) with persistent `ParishAlert` and `HideoutCompromise` escalation plus `ParishAlert`-driven patrol scaling.

## Done criteria

1. **DC-1** — In campaign raids (`EnablePatrolRunners = true`), once patrol casualties break active patrol strength (`>= 1` casualty and `<= 1` active survivor or `>= 70%` casualties), remaining living alerted patrol members abandon cover, hold fire, and sprint (`RunningOffMap`) via navmesh steer toward `PatrolRetreatExit` (`[RUNNER!]` in 3D and `[RUNNER FLEEING]` on `TacticalHud`) while remaining targetable so squadmates can eliminate them and spawn their corpse loot before they escape. *(Epic 01)*
2. **DC-2** — When a `RunningOffMap` patrol survivor enters `DefaultRunnerEscapeRadius` (`2.0m`) of `PatrolRetreatExit` with `Hp > 0`, `Simulation.step` transitions them to `EscapedOffMap` (hidden and non-targetable in `ActorPresenter` with no corpse spawned), appends their ID to `EscapedRunnerIds`, emits `RunnerEscaped`, and sets `IsPatrolRouted = true` once zero active (`Hp > 0` and unescaped) patrol fighters remain on the map. *(Epic 01)*
3. **DC-3** — In campaign raids (`EnableQrfTimer = true`), `QrfRemainingSeconds` remains `None` (`QRF: COVERT` on `TacticalHud`) throughout undetected movement, container searches, and ghost extractions, and initializes to `QrfTriggerDurationSeconds` (`~90–120s`) with `QrfTriggered` on the first gunshot (`ShotFired`) or confirmed patrol visual contact (`Awareness >= 1.0` / `Engaging`), counting down as `QRF: MM:SS` on `TacticalHud`. *(Epic 02)*
4. **DC-4** — If `QrfRemainingSeconds` reaches `0.0` while `Outcome = InProgress`, `Simulation.step` immediately resolves `ScatteredByQrf(scattered, lost)` (`SquadScatteredByQrf`): mobile (`Hp > 0`) soldiers escape in Fighting Order keeping only their equipped rifle, unspent personal rounds, and `1` light `PocketItem`, while cached/worn bergens, all `CachedBergenLoot` / `CarriedBergenLoot`, and unrevived `0`-HP casualties (`KIA`) are permanently lost, and `TacticalHud` displays the scatter banner with a `RETURN TO HIDEOUT` button. *(Epic 02)*
5. **DC-5** — `OperationState` tracks `ParishAlert` (`0..100`) and `HideoutCompromise` (`0..100`): `Operation.resolveRaid` adds `0` alert/compromise on ghost raids, adds modest alert on contained firefights with `0` escaped runners, and spikes `ParishAlert` and `HideoutCompromise` per `EscapedRunnerId` and on `ScatteredByQrf`; higher `ParishAlert` scales `Operation.beginRaid` patrols (reinforcement sentries up to `8` troopers on `VillageSweep`, higher patrol HP/damage, and tighter `90–120s` QRF countdowns), and `HideoutScreen` displays `PARISH ALERT`, `HIDEOUT COMPROMISE`, and forecasted patrol/QRF pressure. *(Epic 03)*
6. **DC-6** — Launching `godot --path src/StayBehind` verifies `QRF: COVERT` ghost extraction, loud-contact `QRF: MM:SS` countdown, broken-patrol runner escape spiking `PARISH ALERT` and `HIDEOUT COMPROMISE` on `HideoutScreen`, tougher patrol spawns on the next raid, and `QRF = 0:00` Fighting-Order scatter forfeiting cached bergens. *(Epic 03)*
7. **DC-7** — Standalone `FarmsteadSlice1` (`DefaultSlice1Config`) and legacy Slice 1 constructors keep `EnablePatrolRunners = false` and `EnableQrfTimer = false`, keeping `PatrolAiRoutTests`, `PatrolFallbackWipeTests`, and all existing Slice 1 and Phase 01–02 automated suites green. *(Epic 01, Epic 02, Epic 03)*

## Not in this phase

Hideout stove, battery charger, medical healing, radio forecasts, voluntary relocation, `100%` bug-outs, or `RoadsideRelay.tscn`.

## Epics

1. `epic-01-patrol-runners.md` — Add broken-patrol off-map runner AI (`EnablePatrolRunners`, `RunningOffMap` → `PatrolRetreatExit` → `EscapedOffMap` / `RunnerEscaped`), runner interception vs. escape, and 3D/HUD runner presentation while preserving Slice 1 last-man-fighting tests (`DC-1`, `DC-2`, `DC-7`).
2. `epic-02-qrf-countdown-scatter.md` — Add covert-vs.-loud `QRF` countdown (`EnableQrfTimer`, `QrfRemainingSeconds`, `TacticalHud` `QRF: MM:SS` readout) and deterministic `0:00` Fighting-Order scatter (`ScatteredByQrf`, pocket-only survival, bergen/`0`-HP forfeiture, and scatter outcome banner) (`DC-3`, `DC-4`, `DC-7`).
3. `epic-03-parish-alert-escalation.md` — Add persistent `ParishAlert` & `HideoutCompromise` spikes from runners/QRF scatter in `Operation.fs`, `ParishAlert`-scaled patrol spawns/durability/QRF windows in `Operation.beginRaid`, and threat/patrol readouts on `HideoutScreen` (`DC-5`, `DC-6`, `DC-7`).

Independence: Epics run sequentially (`epic-01` → `epic-02` → `epic-03`) because `epic-03` folds both `epic-01`'s `EscapedRunnerIds` and `epic-02`'s `ScatteredByQrf` / QRF trigger state into `ParishAlert` and `HideoutCompromise`, and `epic-01` + `epic-02` both extend `Domain.fs`, `Simulation.fs`, `Interop.fs`, and `TacticalHud`.

## Risks

- **Slice 1 last-survivor combat assertions (`PatrolAiRoutTests` & `PatrolFallbackWipeTests`):** Existing Slice 1 tests explicitly assert that at `4/6` and `5/6` casualties (`1` survivor remaining), `patrol-6` stays in `PatrolPostureKind.Engaging` and keeps firing until `6/6` are downed. Gate runner flight strictly on `EnablePatrolRunners = true` (`false` on `DefaultSlice1Config` and all legacy `Create*Scenario` helpers).
- **Slice 1 long-tick firefights vs. QRF expiry:** Slice 1 combat tests step `60–120s` firefights expecting no QRF scatter. Gate QRF initialization strictly on `EnableQrfTimer = true` (`false` on standalone Slice 1 constructors).
- **Walkability of escalated `ParishAlert` patrol spawns:** Any reinforcement patrol spawns (`patrol-7`, `patrol-8`) added at high `ParishAlert` must sit on baked `NavigationMesh_farmstead` triangles clear of `FarmShed`, `BarnOutbuilding`, and `CoverGridMap` cells, verified by automated navmesh geometry assertions.
- **`TacticalHud.tscn` `mouse_filter = 2` & raw `.fs` purity checks:** Every non-button node added to `TacticalHud.tscn` (`QrfStatusLabel`, scatter banner labels) must explicitly include `mouse_filter = 2`, and no `src/StayBehind.Core/*.fs` file may contain `"GodotSharp"` or `"open Godot"` (even in comments).
