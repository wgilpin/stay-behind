# Epic 03 — Voluntary Relocation and 100% Compromise Midnight Bug-Out

**Phase:** 04 Covert Hideout Signature and Relocation
**Goal:** Add carry-limited voluntary `RelocateHideout` and `100%`-compromise forced midnight bug-out penalties + `BugOutBanner` on `Operation` and `HideoutScreen`.
**Done criteria covered:** DC-5, DC-6, DC-7

## Behaviour

After this epic, rising `HideoutCompromise` becomes a real operational clock. Before Russian search teams triangulate the shelter, the player can click **Relocate Hideout** on `HideoutScreen` to spend `1` day shifting to a fresh hide: `HideoutCompromise` resets cleanly to `0%`, each living soldier keeps their equipped rifle and personal combat ammo load (`60` rounds), and the squad hauls up to `4` supply bundle units per living soldier in their bergens—leaving any surplus stockpile behind. If the player pushes their luck and `HideoutCompromise` reaches `100%` (from stove/charger/radio use or post-raid runner/scatter spikes), a **Forced Midnight Bug-Out** triggers automatically: the squad scrambles out in Fighting Order (`1` light supply unit and `30` rounds per living soldier, losing all heavy `Fuel`, `Rations`, spare `5.45mm` rifles, and excess stores), `DroneCharge` drops to `0%`, every living soldier starts the next day cold, wet, and hungry (low stamina and `~0.61x` accuracy), `HideoutCompromise` resets to `15%`, and `HideoutScreen` flashes the **Midnight Bug-Out** warning banner.

## Acceptance criteria

- **AC-1** — Given `Logistics.hideoutRelocationCarryLimit` and `Operation.relocateHideout` (exposed via `Interop.RelocateHideout`), relocating on an active operation advances `Day` by `1` (triggering `OperationDefeat` if `Day > MaxDays`), resets `HideoutCompromise` to `0` (`WasForcedBugOut = false`), preserves each living soldier's `Hp`, `RevivedCap`, `EquippedCalibre`, and up to `60` matching rounds, trims non-personal `SupplyStock` items down to `4 * livingSoldierCount` total bundle units (prioritizing mission-critical `DemolitionParts`/`RelayCodes`, then `Meds`, `DroneBatteries`, `Fuel`, `Rations`, spare `Rifles545`, and surplus `30`-round ammo packs), and applies march fatigue (`Food` `-0.15` floor `0.25`, `Warmth` `-0.10` floor `0.25`).
- **AC-2** — Given any `Operation.stepHideoutDay` or `Operation.resolveRaid` transition where `OperationOutcome` remains `OperationActive` and `HideoutCompromise >= 100`, `Operation` immediately resolves a forced midnight bug-out: sets `WasForcedBugOut = true` and `HideoutCompromise = 15`, sets `DroneCharge = 0.0`, strips `SupplyStock` to Fighting-Order scramble limits (`0` `Fuel`, `0` `Rations`, `0` unassigned spare `Rifles545`, at most `30` matching rounds per living soldier, and at most `1` light item per living soldier across `RelayCodes`/`Meds`/`DroneBatteries`), and sets every living soldier's `Readiness` to cold/exhausted (`Food = 0.25`, `Hydration = 0.35`, `Warmth = 0.20`, `Dryness = 0.25`).
- **AC-3** — Given `OperationSnapshotDto`, `OperationSession.cs`, `HideoutScreen.tscn`, and `HideoutScreenController.cs`, snapshots expose `RelocationCarryCap`, `CurrentBulkSupplyUnits`, and `WasForcedBugOut`; `HideoutScreen` renders `RelocateHideoutButton` (`RELOCATE HIDEOUT [1 DAY]`) with carry-limit status (`CARRY: X / Y` and overflow warning when `X > Y`), warns in `SignaturePreviewLabel` when a planned day will hit `>= 100%` (`BUG-OUT!`), and displays `BugOutBanner` (`MIDNIGHT BUG-OUT — STORES LOST`) whenever `WasForcedBugOut = true` (clearing `WasForcedBugOut` on the next day/raid transition).
- **AC-4** — Given a multi-day campaign roundtrip through `OperationSession`, running stove/charger/radio tasks to `>= 100%` compromise triggers `WasForcedBugOut = true` and spawns the next `BeginRaid` `SimulationState` with cold/exhausted soldier `maxStamina` / `accuracyMultiplier` and `0.0` `Drone.Battery`, whereas calling `RelocateHideout` at `80%` compromise resets `HideoutCompromise` to `0%` while preserving carried supplies.

## Tests

- `HideoutRelocationBugOutTests.RelocateHideout_spends_one_day_resets_compromise_to_zero_and_trims_supplies_to_squad_bergen_carry_limit` — proves `AC-1`.
- `HideoutRelocationBugOutTests.Reaching_100pct_HideoutCompromise_forces_midnight_bugout_losing_bulk_stores_draining_drone_and_leaving_squad_cold_and_exhausted` — proves `AC-2`.
- `HideoutRelocationBugOutTests.HideoutScreen_renders_Relocate_carry_cap_and_MidnightBugOut_banner` — proves `AC-3`.
- `HideoutRelocationBugOutTests.Multi_day_survival_vs_signature_relocation_and_bugout_roundtrip` — proves `AC-4` and backs manual verification of `DC-7`.

## Files

- `src/StayBehind.Core/Domain.fs`
- `src/StayBehind.Core/Logistics.fs`
- `src/StayBehind.Core/Operation.fs`
- `src/StayBehind.Core/Interop.fs`
- `src/StayBehind/Scenes/Ui/HideoutScreen.tscn`
- `src/StayBehind/Scripts/CoreBridge/OperationSession.cs`
- `src/StayBehind/Scripts/Presentation/HideoutScreenController.cs`
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`
- `tests/StayBehind.Core.Tests/HideoutRelocationBugOutTests.fs`

## Out of scope

`RoadsideRelay.tscn` authoring, split site loot pools, demolition parts/codes collection, and comms relay rigging for `OperationVictory` (`Phase 05`).

## Notes

- Ensure assigned `Ru545` rifles carried in the hands of living squadmates survive both voluntary relocation and forced midnight bug-outs (only *unassigned* spare `Rifles545` sitting in hideout storage are subject to carry-limit trimming or bug-out loss).

---

## Build note — 2026-11-15

**Result:** green

### Tasks done

- Added `WasForcedBugOut: bool` to `OperationState` (`Domain.fs`), `Readiness.ColdExhaustedBugOutReadiness`, and `Readiness.applyRelocationMarchFatigue` (`Readiness.fs`).
- Implemented `Logistics.hideoutRelocationCarryLimit`, `Logistics.countBulkSupplyUnitsForCounts`, `Logistics.trimStockForRelocationWithCounts`, and `Logistics.trimStockForForcedBugOutWithCounts` (`Logistics.fs`), preserving assigned `Ru545` rifles in living squadmates' hands and personal ammo loads while trimming bulk/spare stores by priority.
- Implemented `Operation.relocateHideout`, `Operation.relocationCarryLimit`, `Operation.currentBulkSupplyUnits`, and `Operation.resolveForcedBugOutIfNeeded` across `Operation.stepHideoutDay` and `Operation.resolveRaid` (`Operation.fs`) with `OperationDefeat` precedence and `WasForcedBugOut` reset on subsequent non-bug-out transitions.
- Extended `OperationSnapshotDto` (preserving backwards-compatible overloads) and exposed `Interop.RelocateHideout` (`Interop.fs`), wired `OperationSessionCoordinator.RelocateHideout` / `OperationSession.RelocateHideout` / `WasForcedBugOut` (`OperationSession.cs`), and added `RelocateHideoutButton`, `RelocationStatusLabel`, `BugOutBanner`, `SignaturePreviewLabel` `BUG-OUT!` warning, and `HideoutViewModel` properties (`HideoutScreen.tscn`, `HideoutScreenController.cs`).

### Tests added

- `tests/StayBehind.Core.Tests/HideoutRelocationBugOutTests.fs`:
  - `RelocateHideout_spends_one_day_resets_compromise_to_zero_and_trims_supplies_to_squad_bergen_carry_limit`
  - `Reaching_100pct_HideoutCompromise_forces_midnight_bugout_losing_bulk_stores_draining_drone_and_leaving_squad_cold_and_exhausted`
  - `HideoutScreen_renders_Relocate_carry_cap_and_MidnightBugOut_banner`
  - `Multi_day_survival_vs_signature_relocation_and_bugout_roundtrip`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln`: `Build succeeded. 0 Warning(s) 0 Error(s)`
- `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests`: `Passed!  - Failed:     0, Passed:   163, Skipped:     0, Total:   163, Duration: 157 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Updated `ParishAlertEscalationTests.ResolveRaid_spikes_ParishAlert_and_HideoutCompromise_on_escaped_runners_and_Qrf_scatter_while_ghost_raid_adds_zero` (Phase 03 pre-bug-out assertion) so that reaching `100` `HideoutCompromise` on an active `Day = 2` raid reflects Phase 04 AC-2's forced midnight bug-out reset (`HideoutCompromise = 15`, `WasForcedBugOut = true`) while asserting `HideoutCompromise = 100` clamping on `Day = MaxDays` (`OperationDefeat`).
- Also added `Readiness.applyRelocationMarchFatigue` and `Readiness.ColdExhaustedBugOutReadiness` in `src/StayBehind.Core/Readiness.fs` to keep readiness transitions cohesive with `Readiness.applyColdAndDarkOvernight`.

### Follow-ups

- None.

---

## Review — 2026-11-15

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `HideoutRelocationBugOutTests.RelocateHideout_spends_one_day_resets_compromise_to_zero_and_trims_supplies_to_squad_bergen_carry_limit` |
| AC-2 | yes | `HideoutRelocationBugOutTests.Reaching_100pct_HideoutCompromise_forces_midnight_bugout_losing_bulk_stores_draining_drone_and_leaving_squad_cold_and_exhausted` |
| AC-3 | yes | `HideoutRelocationBugOutTests.HideoutScreen_renders_Relocate_carry_cap_and_MidnightBugOut_banner` |
| AC-4 | yes | `HideoutRelocationBugOutTests.Multi_day_survival_vs_signature_relocation_and_bugout_roundtrip` |

### Drift

None.

### Findings

None.

### Follow-ups

- None.
