# Epic 02 — Loud-Contact QRF Timer and 0:00 Scatter

**Phase:** 03 Patrol Runners, Parish Alert, and QRF Scatter
**Goal:** Add covert-vs.-loud `QRF` countdown (`EnableQrfTimer`, `QrfRemainingSeconds`, `TacticalHud` `QRF: MM:SS` readout) and deterministic `0:00` Fighting-Order scatter (`ScatteredByQrf`, pocket-only survival, bergen/`0`-HP forfeiture, and scatter outcome banner).
**Done criteria covered:** DC-3, DC-4, DC-7

## Behaviour

After this epic, campaign raids (`EnableQrfTimer = true`) stay covert (`QRF: COVERT` on `TacticalHud`) for as long as the squad avoids gunfire and full patrol visual detection, letting ghost raids search containers and extract at cached bergens without time pressure. The instant the first shot is fired (`ShotFired`) or any living patrol member reaches confirmed visual contact (`Awareness >= 1.0` or `Engaging`), a visible `QRF: MM:SS` countdown (`~90–120s`, defaulting to `120s` at `0` `ParishAlert`) starts ticking on `TacticalHud`. If the squad fails to extract or retreat before `QRF` hits `0:00`, `Simulation.step` immediately resolves `ScatteredByQrf(scattered, lost)`—every mobile (`Hp > 0`) soldier scatters off-map in Fighting Order (`PocketItem` + equipped rifle + personal rounds only), forfeiting cached/worn bergens, all bulk bergen loot, and any unrevived `0`-HP squadmates (`KIA`), and `TacticalHud` shows the scatter banner with a `RETURN TO HIDEOUT` button.

## Acceptance criteria

- **AC-1** — Given a `SimulationState` with `EnableQrfTimer = true` and `QrfRemainingSeconds = None`, stepping covert movement, bergen caching, timed container searches (`OrderInteract`), and open bergen extraction without any `ShotFired` or patrol `Awareness >= 1.0` keeps `QrfRemainingSeconds = None` (`HasQrfTimer = false` on `SimulationSnapshotDto`).
- **AC-2** — Given `EnableQrfTimer = true` and `QrfRemainingSeconds = None` during an `InProgress` raid, on the first step where either a soldier/patrol `ShotFired` occurs or any living (`Hp > 0 && Posture <> EscapedOffMap`) patrol member reaches `Awareness >= 1.0` or `Posture = Engaging`, `QrfRemainingSeconds` initializes to `Some state.QrfTriggerDurationSeconds` (clamped within `75.0f..120.0f`, default `120.0f`) and emits `SimEvent.QrfTriggered(durationSeconds)` once; subsequent `InProgress` steps decrement `QrfRemainingSeconds` by `DeltaSeconds`.
- **AC-3** — Given `EnableQrfTimer = true` and `QrfRemainingSeconds = Some remaining`, if `Victory`, `RetreatedMapEdge`, or `Defeat` resolves before `remaining - DeltaSeconds <= 0.0f`, that outcome takes precedence; otherwise when `remaining - DeltaSeconds <= 0.0f` while `InProgress`, `Simulation.step` sets `QrfRemainingSeconds = Some 0.0f`, strips mobile (`Hp > 0`) soldiers to Fighting Order (`CarryingBergen = false`, `CarriedBergenLoot = []`, `ActiveInteraction = None`), resolves `Outcome = ScatteredByQrf(scattered, lost)` (`MissionOutcomeKind.Scattered`), and emits `SquadScatteredByQrf(scattered, lost)`.
- **AC-4** — Given `Operation.resolveRaid` handling `ScatteredByQrf(scattered, lost)`, `lost` (`0`-HP) soldiers become `IsDead = true` (decrementing `Rifles545` if carrying `Ru545`), `scattered` survivors carry over their end-of-raid `Hp`, `RevivedCap`, `PocketItem`s, and unspent personal rounds, and all `CachedBergenLoot`, `CarriedBergenLoot`, and shared bergen medkits are permanently forfeited.
- **AC-5** — Given `TacticalHud.tscn` and `TacticalHud.cs`, `QrfStatusLabel` (`mouse_filter = 2`) renders `QRF: COVERT` while `HasQrfTimer = false` (when `IsQrfEnabled = true`) and `QRF: MM:SS` while counting down, and `MissionOutcomeKind.Scattered` displays a scatter banner (`QRF OVERRUN — SCATTERED`) with a working `RETURN TO HIDEOUT` button on campaign raids while keeping `mouse_filter = 2` on all non-button controls and `EnableQrfTimer = false` on legacy Slice 1 constructors.

## Tests

- `QrfScatterTests.Qrf_stays_None_during_covert_ghost_raid_and_triggers_countdown_on_first_shot_or_confirmed_awareness` — proves `AC-1` and `AC-2`.
- `QrfScatterTests.Qrf_reaching_zero_resolves_ScatteredByQrf_preserving_survivor_PocketItem_while_forfeiting_bergens_bulk_loot_and_downed_casualties` — proves `AC-3` and `AC-4`.
- `QrfScatterTests.TacticalHud_formats_Qrf_covert_countdown_and_scattered_banner_without_mouse_filter_regressions` — proves `AC-5`.
- `QrfScatterTests.Legacy_Slice1_scenarios_keep_EnableQrfTimer_false` — proves `DC-7` alongside existing Slice 1 combat suites.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Simulation.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/TacticalHud.tscn`
- `src/StayBehind/Scripts/CoreBridge/SimulationHost.cs`
- `src/StayBehind/Scripts/Presentation/TacticalHud.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/QrfScatterTests.fs`

## Out of scope

Relay-rigging immediate QRF trigger (`Phase 05`), spawned QRF combat waves (explicitly out of scope for Slice 2A), and `ParishAlert` patrol/QRF scaling (`Epic 03`).

## Notes

- Evaluate extraction (`Victory`), map-edge retreat (`RetreatedMapEdge`), and full squad wipe (`Defeat`) before checking `QrfRemainingSeconds <= 0.0f` on the same tick so a squad stepping into the extraction zone at `0:00` is not unfairly scattered on the exact arrival frame.
- Every new non-button control in `TacticalHud.tscn` MUST include `mouse_filter = 2` (`RaidRoundtripTests` and `AmbienceAndUiSfxTests` scan every node block in `TacticalHud.tscn`).

## Build note — 2026-11-15

- Tasks done:
  - Extended `Domain.fs` with `MissionOutcome.ScatteredByQrf`, `SimulationState` fields (`EnableQrfTimer`, `QrfTriggerDurationSeconds`, `QrfRemainingSeconds`), `ScenarioConfig` fields (`EnableQrfTimer`, `QrfTriggerDurationSeconds`), and `SimEvent` cases (`QrfTriggered`, `SquadScatteredByQrf`).
  - Extended `Simulation.fs` with `MinQrfDurationSeconds` (`75.0f`), `MaxQrfDurationSeconds` (`120.0f`), `DefaultQrfDurationSeconds` (`120.0f`), `clampQrfDuration`, covert `QrfRemainingSeconds = None` preservation during ghost raids, first-shot / confirmed-awareness (`Awareness >= 1.0f` or `Posture = Engaging` on living non-escaped patrol) countdown trigger emitting `QrfTriggered`, per-step countdown decrement, precedence of `Defeat` / `RetreatedMapEdge` / `Victory` before `0:00` scatter, and Fighting-Order `ScatteredByQrf` resolution stripping mobile soldiers (`CarryingBergen = false`, `CarriedBergenLoot = []`, `ActiveInteraction = None`) and clearing cached bergen state.
  - Updated `Operation.fs` (`beginRaid` sets `EnableQrfTimer = true` and `QrfTriggerDurationSeconds = 120.0f`; `resolveRaid` folds `ScatteredByQrf` via `resolveRosterWithSurvivors` with `isVictory = false`, carrying over survivor `Hp`/`RevivedCap`/`PocketItem`/personal rounds while forfeiting bergen loot, shared medkits, and `0`-HP casualties including `Rifles545`).
  - Updated `Interop.fs` (`MissionOutcomeKind.Scattered = 4`, `SimEventKind.QrfTriggered = 13`, `SimEventKind.SquadScatteredByQrf = 14`, `Slice1ScenarioConfigDto` and `SimulationSnapshotDto` with `IsQrfEnabled`/`HasQrfTimer`/`QrfRemainingSeconds`, keeping legacy constructors defaulting `EnableQrfTimer = false`).
  - Updated `TacticalHud.tscn`, `TacticalHud.cs`, `SimulationHost.cs`, and `ActorPresenter.cs` with `QrfStatusLabel` (`QRF: COVERT` / `QRF: MM:SS`, `mouse_filter = 2`), `SquadScatteredBanner` (`QRF OVERRUN — SCATTERED`) + `ScatterReturnToHideoutButton` (`mouse_filter = 0`, `focus_mode = 0`), `QrfTriggered` / `SquadScatteredByQrf` signals, and `BERGENS [LOST]` stash readout on scatter.
- Tests added:
  - 4 tests in `tests/StayBehind.Core.Tests/QrfScatterTests.fs` (registered in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`):
    - `QrfScatterTests.Qrf_stays_None_during_covert_ghost_raid_and_triggers_countdown_on_first_shot_or_confirmed_awareness`
    - `QrfScatterTests.Qrf_reaching_zero_resolves_ScatteredByQrf_preserving_survivor_PocketItem_while_forfeiting_bergens_bulk_loot_and_downed_casualties`
    - `QrfScatterTests.TacticalHud_formats_Qrf_covert_countdown_and_scattered_banner_without_mouse_filter_regressions`
    - `QrfScatterTests.Legacy_Slice1_scenarios_keep_EnableQrfTimer_false`
- Suite result:
  - `/usr/local/share/dotnet/dotnet build StayBehind.sln` -> Build succeeded (0 Warning(s), 0 Error(s)).
  - `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` -> Passed: 149, Failed: 0, Skipped: 0, Total: 149.
- Deviations: Also updated `src/StayBehind/Scripts/Presentation/ActorPresenter.cs` (`FormatBergenStashText`) so `MissionOutcomeKind.Scattered` displays `BERGENS [LOST]` alongside `MissionOutcomeKind.Retreated`.
- Follow-ups: None.

---

## Review — 2026-11-15

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `QrfScatterTests.Qrf_stays_None_during_covert_ghost_raid_and_triggers_countdown_on_first_shot_or_confirmed_awareness` |
| AC-2 | yes | `QrfScatterTests.Qrf_stays_None_during_covert_ghost_raid_and_triggers_countdown_on_first_shot_or_confirmed_awareness` |
| AC-3 | yes | `QrfScatterTests.Qrf_reaching_zero_resolves_ScatteredByQrf_preserving_survivor_PocketItem_while_forfeiting_bergens_bulk_loot_and_downed_casualties` |
| AC-4 | yes | `QrfScatterTests.Qrf_reaching_zero_resolves_ScatteredByQrf_preserving_survivor_PocketItem_while_forfeiting_bergens_bulk_loot_and_downed_casualties` |
| AC-5 | yes | `QrfScatterTests.TacticalHud_formats_Qrf_covert_countdown_and_scattered_banner_without_mouse_filter_regressions` and `QrfScatterTests.Legacy_Slice1_scenarios_keep_EnableQrfTimer_false` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
