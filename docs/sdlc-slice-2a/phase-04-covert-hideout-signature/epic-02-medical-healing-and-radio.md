# Epic 02 — Multi-Day Medical Healing and Radio Recon

**Phase:** 04 Covert Hideout Signature and Relocation
**Goal:** Add 1–2 day `Meds`-driven healing past `25%` `RevivedCap` (`MedicalRestDays`) and passive `RadioListen` vs. RF-signature `RadioTransmit` forecasts on `Operation` and `HideoutScreen`.
**Done criteria covered:** DC-3, DC-4, DC-7

## Behaviour

After this epic, squadmates revived on the battlefield at the `25%` HP ceiling (`25/25`) or wounded during a firefight can recover in the hideout by spending scavenged `Meds` (`FirstAidKits`) over `1–2` days (`+0%` signature): one day of medical rest lifts a `25/25` casualty to `65/65` HP (and heals lightly wounded soldiers up to `+40` HP), and a second day restores full `100/100` fighting fitness. Alongside medical care, the player can operate the hideout radio: passive **Radio Listen** (`+0%` signature) previews tomorrow's `Weather` so the squad knows whether rain/fog will ground the drone, while **Radio Transmit** (`+20%` RF `HideoutCompromise`) exchanges a SitRep to unlock both tomorrow's `Weather` and exact patrol intel (`PATROL` count, `Bivouac` vs. `VillageSweep` goal, patrol HP, and `QRF` window).

## Acceptance criteria

- **AC-1** — Given `PersistentSoldier` with `MedicalRestDays: int` and `HideoutDayPlan.TreatSoldierIds`, assigning a living (`IsDead = false`) injured or revived-capped soldier (`Hp < 100 || RevivedCap < 100`) when `Supplies.Meds >= 1` spends `1` `Meds` per treated soldier, emits `+0` `HideoutCompromise`, increments `MedicalRestDays`, lifts `RevivedCap` (`< 65 -> 65` on first treated day, `>= 65 -> 100` on second treated day), and heals `Hp = min nextCap (Hp + 40)` (resetting `MedicalRestDays = 0` once `Hp = 100 && RevivedCap = 100`); untreated days leave `RevivedCap` and `Hp` unchanged.
- **AC-2** — Given `RadioMode` (`RadioOff = 0 | RadioListen = 1 | RadioTransmit = 2`) in `HideoutDayPlan`, `RadioOff` adds `+0` `HideoutCompromise` and leaves next-day `HasRadioWeatherIntel = false` and `HasRadioPatrolIntel = false`; `RadioListen` adds `+0` `HideoutCompromise` and sets `HasRadioWeatherIntel = true` (`HasRadioPatrolIntel = false`) for the resulting day; and `RadioTransmit` adds `+20` `HideoutCompromise` and sets both `HasRadioWeatherIntel = true` and `HasRadioPatrolIntel = true` (with Day 1 starting with initial insertion briefing `HasRadioWeatherIntel = true` and `HasRadioPatrolIntel = true`).
- **AC-3** — Given `Interop.fs`, `OperationSession.cs`, `HideoutScreen.tscn`, and `HideoutScreenController.cs`, `HideoutScreen` exposes per-soldier `TreatSoldierButton` toggles (enabled only for living soldiers with `Hp < 100 || RevivedCap < 100` while unallocated `Meds` remain), `RadioMode` selection controls (`OFF` / `LISTEN` / `TRANSMIT`), live `Meds` and `+20%` RF signature preview updates in `SignaturePreviewLabel`, and conditional intel formatting (`PATROL: UNCONFIRMED [USE RADIO TRANSMIT]` when `HasRadioPatrolIntel = false` vs. full count/goal/HP/QRF readout when `true`).

## Tests

- `HideoutMedicalRadioTests.Medical_rest_spends_meds_with_zero_signature_and_heals_25pct_revived_soldier_to_full_over_two_days` — proves `AC-1`.
- `HideoutMedicalRadioTests.RadioListen_previews_next_day_weather_for_free_while_RadioTransmit_adds_RF_compromise_for_full_patrol_intel` — proves `AC-2`.
- `HideoutMedicalRadioTests.HideoutScreen_wires_per_soldier_Treat_and_RadioMode_controls` — proves `AC-3`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/HideoutMedicalRadioTests.fs`

## Out of scope

Voluntary hideout relocation within carry limits and `100%`-compromise forced midnight bug-outs (`Epic 03`).

## Notes

- Keep `OperationSnapshotDto.Weather`, `ExpectedPatrolCount`, and `ExpectedQrfSeconds` populated on the underlying DTO (gating detailed patrol-intel display via `HasRadioPatrolIntel` / `HasRadioWeatherIntel` on `HideoutViewModel`) so earlier Phase 01 and Phase 03 snapshot tests remain 100% compatible.

---

## Build note — 2026-11-15

**Result:** green

### Tasks done

- Added `MedicalRestDays: int` to `PersistentSoldier`, `RadioMode` (`RadioOff = 0 | RadioListen = 1 | RadioTransmit = 2`), `HasRadioWeatherIntel: bool` / `HasRadioPatrolIntel: bool` to `OperationState` (starting `true` on Day 1), and `TreatSoldierIds: ActorId list` / `RadioMode: RadioMode` to `HideoutDayPlan` in `src/StayBehind.Core/Domain.fs`.
- Implemented 1–2 day `Meds`-driven medical rest (`+0` compromise, `< 65 -> 65 -> 100` `RevivedCap`, `+40` HP healing, `MedicalRestDays` tracking/reset on full recovery) and `RadioOff` / `RadioListen` (`+0` compromise, weather intel) / `RadioTransmit` (`+20` compromise, weather + patrol intel) transitions across `stepHideoutDay` and `resolveRaid` in `src/StayBehind.Core/Operation.fs`.
- Extended `Interop.fs`, `OperationSession.cs`, `HideoutScreen.tscn`, and `HideoutScreenController.cs` with `TreatSoldierButton0..3` toggles, `RadioOffButton` / `RadioListenButton` / `RadioTransmitButton` controls, live `Meds` and `+20%` RF preview updates in `SignaturePreviewLabel`, and conditional `WeatherLabel` / `SitePressureLabel` intel formatting while preserving all existing constructor/method overloads and node names.

### Tests added

- `tests/StayBehind.Core.Tests/HideoutMedicalRadioTests.fs`:
  - `Medical_rest_spends_meds_with_zero_signature_and_heals_25pct_revived_soldier_to_full_over_two_days`
  - `RadioListen_previews_next_day_weather_for_free_while_RadioTransmit_adds_RF_compromise_for_full_patrol_intel`
  - `HideoutScreen_wires_per_soldier_Treat_and_RadioMode_controls`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln` — `Build succeeded. 0 Warning(s) 0 Error(s)`
`/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests` — `Passed!  - Failed:     0, Passed:   159, Skipped:     0, Total:   159, Duration: 149 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Updated 3 bare `HideoutDayPlan` record literals in `tests/StayBehind.Core.Tests/HideoutStoveChargerTests.fs` (lines 155, 224, 329) to `{ HideoutDayPlan.Empty with ... }` because F# requires all record fields when extending `HideoutDayPlan` with `TreatSoldierIds` and `RadioMode`; all test assertions remain unchanged.
- Kept `HideoutViewModel.PatrolForecastText` and `QrfForecastText` formatted from `OperationSnapshotDto.ExpectedPatrolCount` / `ExpectedQrfSeconds` while gating `SitePressureText` (`SitePressureLabel`) and `WeatherText` (`WeatherLabel`) via `HasRadioPatrolIntel` / `HasRadioWeatherIntel`, preserving `ParishAlertEscalationTests` Day 2 compatibility untouched.

### Follow-ups

- Epic 03 (`epic-03-relocation-and-bugout`): voluntary `RelocateHideout` within carry capacity and `100%`-compromise forced midnight bug-out resolution across `StepHideoutDay` and `ResolveRaid`.

---

## Review — 2026-11-15

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `HideoutMedicalRadioTests.Medical_rest_spends_meds_with_zero_signature_and_heals_25pct_revived_soldier_to_full_over_two_days` |
| AC-2 | yes | `HideoutMedicalRadioTests.RadioListen_previews_next_day_weather_for_free_while_RadioTransmit_adds_RF_compromise_for_full_patrol_intel` |
| AC-3 | yes | `HideoutMedicalRadioTests.HideoutScreen_wires_per_soldier_Treat_and_RadioMode_controls` |

### Drift

None.

### Findings

None.

### Follow-ups

- None.
