# Epic 01 — VHF QRF Lure Core & Interop

**Phase:** 03 OB Corkboard UI & VHF QRF Lure
**Goal:** Unlock, toggle, project, apply (Headworks guard thinning + QRF delay), and consume the one-shot pre-sortie VHF QRF lure end-to-end across `StayBehind.Core` and `OperationSession.Parish.cs`.
**Done criteria covered:** DC-1, DC-2

## Behaviour

Once the squad extracts radio or cipher leverage in a parish campaign, the hideout unlocks a one-shot **VHF QRF Lure** that can be armed or disarmed before deploying. Launching a sortie with the lure armed thins the mounted Bunker Headworks garrison patrols and delays QRF muster for that single night, then marks the lure consumed on sortie fold (or preserves it armed if the squad scrubs untouched at the woodland hatch).

## Acceptance criteria

- **AC-1** — Given a fresh parish operation on Night 1, when no radio/cipher leverage has been prepared, then `VhfLureAvailable` is `false`, `VhfLureArmedForNextSortie` is `false`, `VhfLureConsumed` is `false`, and calling `Interop.SetVhfLureArmed(op, true)` leaves `VhfLureArmedForNextSortie = false`.
- **AC-2** — Given a parish raid that prepares radio/cipher leverage (`intel-cipher-clue`, `access-cipher-book`, or `sys-feeder-power`, or sabotages the roadside relay), when the raid folds into the campaign, then `VhfLureAvailable` becomes `true`, and `Interop.SetVhfLureArmed(op, true)` / `Interop.SetVhfLureArmed(op, false)` toggles `VhfLureArmedForNextSortie` while `VhfLureConsumed` is `false`.
- **AC-3** — Given a parish operation with `VhfLureArmedForNextSortie = true`, when a sortie begins (`OperationRaidFold.beginRaidWithMap`), then `SimulationState.ParishModifiers.VhfLureActiveTonight` is `true`, mounted `russian_garrison_poi` patrol spawns are thinned by 2 guards (preserving at least 1 guard) compared to an unarmed sortie on the same seed, and `ParishGarrison.qrfMusterBaseSeconds` / `expectedQrfSeconds` adds `+25.0f` seconds of QRF delay.
- **AC-4** — Given a sortie launched with `VhfLureActiveTonight = true`, when the sortie folds with any non-scrubbed outcome (`Extracted`, `ExtractedEarly`, `Withdrawn`, `SquadWiped`, `Defeat`), then `VhfLureConsumed` becomes `true`, `VhfLureArmedForNextSortie` becomes `false`, `VhfLureAvailable` becomes `false`, and subsequent `Interop.SetVhfLureArmed(op, true)` calls remain ignored.
- **AC-5** — Given a sortie launched with `VhfLureActiveTonight = true`, when the squad scrubs untouched at `BaseEntranceZone` (same-night untouched scrub), then the VHF lure is not consumed and remains available and armed for the next sortie.
- **AC-6** — Given an `OperationSessionCoordinator` running a parish operation, when `SetVhfLureArmed(true)` is called after lure unlock, then `GetSabotageGraphSnapshot()` reflects `VhfLureArmedForNextSortie = true`, and `GetSabotageGraphStateForTest()` includes `vhf_lure_available`, `vhf_lure_armed`, and `vhf_lure_consumed` keys.

## Tests

- `VhfLureAndInteropTests.Radio_cipher_leverage_unlocks_VHF_lure_and_SetVhfLureArmed_enforces_availability_and_consumption` — proves AC-1, AC-2, and post-consumption lock in AC-4.
- `VhfLureAndInteropTests.Armed_VHF_lure_thins_Headworks_guards_delays_QRF_and_consumes_only_on_non_scrubbed_sortie` — proves AC-3, AC-4, and AC-5 across `beginRaidWithMap`, `deploySentriesForSortie`, `qrfMusterBaseSeconds`, and `ParishFold.foldParishAfterRaid`.
- `VhfLureAndInteropTests.OperationSessionCoordinator_exposes_SetVhfLureArmed_and_VHF_test_dictionary_keys` — proves AC-6 via `StayBehindAssemblyContext` reflection against `StayBehind.dll`.

## Files

- `src/StayBehind.Core/SabotageGraph.fs` — add `setVhfLureArmed` pure helper.
- `src/StayBehind.Core/SabotageGraphRuntime.fs` — unlock `VhfLureAvailable` on radio/cipher leverage preparation in `applyRaidOutcome`; add `consumeVhfLureIfActive` helper.
- `src/StayBehind.Core/ParishGarrison.fs` — add `VhfLureQrfDelaySeconds = 25.0f` and `VhfLureHeadworksThinCount = 2`; apply thinning in `deploySentriesForSortie` and delay in `qrfMusterBaseSeconds` / `expectedQrfSeconds`.
- `src/StayBehind.Core/ParishFold.fs` — consume armed VHF lure on non-scrubbed raid fold, preserve on untouched scrub.
- `src/StayBehind.Core/OperationRaidFold.fs` — delegate `expectedQrfSeconds` to `ParishGarrison` (do not grow file).
- `src/StayBehind.Core/InteropOperation.fs` & `src/StayBehind.Core/Interop.fs` — expose `SetVhfLureArmed (op: OperationState) (armed: bool) : OperationState` with explicit parameters.
- `src/StayBehind/Scripts/CoreBridge/OperationSession.Parish.cs` — add `SetVhfLureArmed` on `OperationSessionCoordinator` / `OperationSession` and add VHF keys to `GetSabotageGraphStateForTest()`.
- `tests/StayBehind.Core.Tests/VhfLureAndInteropTests.fs` — new xUnit suite registered in `StayBehind.Core.Tests.fsproj`.

## Out of scope

- Corkboard layout computation and `HideoutScreen` UI rendering (Epics 02 and 03).
- In-field radio diversion commands (`PlayerCommandKind` stays at `16`).
- Persistent dormant staged charges (Phase 04).

## Notes

- Keep `OperationRaidFold.fs` (`495L`) and `OperationSession.cs` (`396L`) from growing; place bridge methods in `OperationSession.Parish.cs` (`215L`).
- Expose `Interop.SetVhfLureArmed` with explicit parameters (`let SetVhfLureArmed (op: OperationState) (armed: bool) = ...`) rather than a point-free alias so C# callers compile cleanly (`AGENTS.md`).
- Legacy non-parish operations (`Parish = None`) must treat `SetVhfLureArmed` as a safe no-op returning `op` unchanged.

---

## Build note — 2026-11-24

**Result:** green

### Tasks done

- Added `SabotageGraphRuntime.setVhfLureArmed` and `SabotageGraphRuntime.consumeVhfLureIfActive` (re-exported from `SabotageGraph`), unlocked `VhfLureAvailable` in `SabotageGraphRuntime.applyRaidOutcome` on radio/cipher leverage (`intel-cipher-clue`, `access-cipher-book`, `sys-feeder-power`, `sys-heavy-comms`, or roadside relay fixture sabotage), and kept `VhfLureAvailable` locked `false` once `VhfLureConsumed = true`.
- Added `VhfLureQrfDelaySeconds = 25.0f` and `VhfLureHeadworksThinCount = 2` in `ParishGarrison`, thinned mounted `russian_garrison_poi` spawns by 2 (preserving >= 1 guard) in `deploySentriesForSortie`, added `+25.0f` to `qrfMusterBaseSeconds`, added `expectedQrfSecondsForParish`, and delegated `OperationRaidFold.expectedQrfSeconds` to `ParishGarrison`.
- Wired `ParishFold.foldParishAfterRaid` to pass relay sabotage (`Logistics.CommsRelayNodeId` when `nextRelay` is true) and consume the armed VHF lure on non-scrubbed outcomes while leaving untouched scrubs unchanged.
- Exposed `InteropOperation.SetVhfLureArmed` and `Interop.SetVhfLureArmed (op: OperationState) (armed: bool) : OperationState`, plus `GetSabotageGraphSnapshot()`, `SetVhfLureArmed(bool)`, `SetVhfLureArmedForTest(bool)`, and `vhf_lure_available` / `vhf_lure_armed` / `vhf_lure_consumed` keys in `GetSabotageGraphStateForTest()` on `OperationSession.Parish.cs`.

### Tests added

- `tests/StayBehind.Core.Tests/VhfLureAndInteropTests.fs`:
  - `Radio_cipher_leverage_unlocks_VHF_lure_and_SetVhfLureArmed_enforces_availability_and_consumption`
  - `Armed_VHF_lure_thins_Headworks_guards_delays_QRF_and_consumes_only_on_non_scrubbed_sortie`
  - `OperationSessionCoordinator_exposes_SetVhfLureArmed_and_VHF_test_dictionary_keys`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- `Passed!  - Failed:     0, Passed:   410, Skipped:     0, Total:   410, Duration: 18 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- None.

### Follow-ups

- None (corkboard layout and `HideoutScreen` VHF toggle UI belong to Epics 02 and 03).

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-24

**Verdict:** pass with follow-ups

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `VhfLureAndInteropTests.Radio_cipher_leverage_unlocks_VHF_lure_and_SetVhfLureArmed_enforces_availability_and_consumption` |
| AC-2 | yes | `VhfLureAndInteropTests.Radio_cipher_leverage_unlocks_VHF_lure_and_SetVhfLureArmed_enforces_availability_and_consumption` |
| AC-3 | yes | `VhfLureAndInteropTests.Armed_VHF_lure_thins_Headworks_guards_delays_QRF_and_consumes_only_on_non_scrubbed_sortie` |
| AC-4 | yes | `VhfLureAndInteropTests.Armed_VHF_lure_thins_Headworks_guards_delays_QRF_and_consumes_only_on_non_scrubbed_sortie`, `VhfLureAndInteropTests.Radio_cipher_leverage_unlocks_VHF_lure_and_SetVhfLureArmed_enforces_availability_and_consumption` |
| AC-5 | yes | `VhfLureAndInteropTests.Armed_VHF_lure_thins_Headworks_guards_delays_QRF_and_consumes_only_on_non_scrubbed_sortie` |
| AC-6 | yes | `VhfLureAndInteropTests.OperationSessionCoordinator_exposes_SetVhfLureArmed_and_VHF_test_dictionary_keys` |

### Drift

- `docs/sdlc/architecture.md` line 73 (`OperationHideout.fs # Tick 7-night operational clock, consume armed VHF lure`) — `ParishFold.fs` consumes the armed VHF lure on non-scrubbed sortie fold via `SabotageGraph.consumeVhfLureIfActive` (matching `phase.md` and `epic-01-vhf-lure-core-interop.md`), whereas `OperationHideout.fs` only ticks the operational clock (`doc out of date`).

### Findings

- None beyond the non-blocking `architecture.md` line 73 doc drift above.

### Follow-ups

- Update `docs/sdlc/architecture.md` line 73 to note that `ParishFold.fs` consumes the armed VHF lure on non-scrubbed sortie fold (`OperationHideout.fs` ticks the 7-night operational clock).
