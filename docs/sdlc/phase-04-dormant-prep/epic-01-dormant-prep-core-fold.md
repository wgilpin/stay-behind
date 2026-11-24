# Epic 01 — Dormant Prep Core & Alert-Sweep Fold

**Phase:** 04 Dormant Prep & Campaign Verification
**Goal:** Add dormant staged charges (`dormant_pe8` / `dormant_thermite` / `detonate_dormant`), track quiet breaches, POI forward caches, and staged charges in `ParishDormantPrep.fs`, and enforce POI-scoped overnight survival vs. alert-sweep clearing in `ParishFold.fs`.
**Done criteria covered:** DC-1, DC-2, DC-3

## Behaviour

During a parish sortie, a soldier carrying PE8 or Thermite can stage an inert dormant charge (`dormant_pe8` / `dormant_thermite`) on an intact sabotage fixture without arming a fuse, burning, or alerting patrols, and detonate staged charges on a later sortie via `detonate_dormant` without spending a second charge. Quiet perimeter breaches, POI-located forward caches, and dormant staged charges are recorded in `SabotageGraph.DormantPrepByPoi` and survive overnight across clean sorties. When a specific POI suffers an alert or incident (corpse, blast, or completed radio alarm), folding that sortie sweeps only that alerted POI's dormant prep (re-locking its breaches, disarming its dormant charges, confiscating its POI-scoped forward caches, and clearing its `DormantPrepByPoi` entries) while leaving unalerted POIs and outside-POI woodland caches intact.

## Acceptance criteria

- **AC-1** — Given a living soldier within `PlantRangeMeters` carrying PE8 or Thermite and an intact `ExteriorPe8Target` or `InteriorThermiteTarget`, when `UseKitItemAt` is issued with `"dormant_pe8"` or `"dormant_thermite"`, then one charge is consumed, the fixture transitions to `DormantPe8` or `DormantThermite` without ticking a fuse or emitting a blast/burn alert, and staging on a locked Bunker Headworks fixture emits `HeadworksGateBlocked` and leaves the fixture `Intact`.
- **AC-2** — Given a fixture hydrated in `DormantPe8` or `DormantThermite` state on a subsequent sortie (with the Headworks gate open if it is a Headworks fixture), when a living soldier issues `UseKitItem` (or `UseKitItemAt`) with `"detonate_dormant"`, then the staged fixture transitions to `DelayArmed` or `BurningThermite` without consuming another charge from the soldier's loadout.
- **AC-3** — Given a parish sortie in which a quiet perimeter breach (`WireFenceBreach` or `LockedDoorBreach`) is opened, a forward cache (`FieldStash`) is left inside a POI's bounds, and a dormant charge is staged, when the squad extracts cleanly with zero incidents at that POI and advances overnight, then `SabotageGraph.DormantPrepByPoi` records those entries under that POI and the next sortie hydrates the breach as `Open`, the forward cache in `LootNodes`, and the charge as `DormantPe8`/`DormantThermite`.
- **AC-4** — Given surviving dormant prep across two POIs (`POI-A` and `POI-B`) plus a woodland forward cache outside all POI bounds, when a sortie triggers an alert/incident at `POI-A` only and folds, then `POI-A`'s `DormantPrepByPoi` entries are removed, `POI-A`'s open breaches reset to `Locked`, `POI-A`'s dormant charges reset to `Intact`, and `POI-A`'s forward caches are confiscated, while `POI-B`'s dormant prep and the woodland forward cache survive intact.
- **AC-5** — Given surviving dormant prep on a parish campaign, when a sortie is scrubbed untouched at `BaseEntranceZone`, then `DormantPrepByPoi`, `FixtureStates`, and `FieldStashes` remain unchanged.

## Tests

- `ParishDormantPrepTests.Dormant_pe8_and_thermite_stage_silently_respect_headworks_gate_and_detonate_on_later_sortie` — Proves `dormant_pe8` / `dormant_thermite` staging, Headworks gate enforcement, zero immediate blast/alert, and `detonate_dormant` activation without double-consuming charges (`AC-1`, `AC-2`, `DC-1`).
- `ParishDormantPrepTests.Clean_sortie_preserves_quiet_breaches_forward_caches_and_dormant_charges_overnight` — Proves quiet breaches, POI-located forward caches, and dormant charges record into `DormantPrepByPoi` and hydrate intact across clean nights (`AC-3`, `DC-2`).
- `ParishDormantPrepTests.Alerted_poi_sweeps_only_its_own_dormant_prep_while_unalerted_pois_woodland_caches_and_scrubs_survive` — Proves POI-scoped alert sweep clears only the alerted POI's breaches/charges/caches, spares unalerted POIs and outside-POI caches, and leaves untouched scrubs unchanged (`AC-4`, `AC-5`, `DC-3`).

## Files

- `src/StayBehind.Core/ParishDormantPrep.fs` (new, `< 300L`)
- `src/StayBehind.Core/StayBehind.Core.fsproj` (compile order: after `ParishAlertHardening.fs`, before `ParishFold.fs`)
- `src/StayBehind.Core/Domain.fs` (add `DormantPe8 | DormantThermite` to `TacticalFixtureState` and `DormantChargeStaged` to `SimEvent` if needed)
- `src/StayBehind.Core/Loadout.fs` (add `dormant_pe8`, `dormant_thermite` to `isPositionedKitKey` and `detonate_dormant` helper)
- `src/StayBehind.Core/SabotageFixtures.fs` (handle `dormant_pe8`, `dormant_thermite`, and `detonate_dormant`)
- `src/StayBehind.Core/ParishFold.fs` (delegate dormant prep recording and alerted-POI sweep to `ParishDormantPrep`)
- `src/StayBehind.Core/InteropEventDtos.fs` & `src/StayBehind.Core/InteropFixtureMapping.fs` (map `DormantPe8` / `DormantThermite` to `TacticalFixtureStateKind`)
- `tests/StayBehind.Core.Tests/ParishDormantPrepTests.fs` (new)

## Out of scope

- `SabotageGraphSnapshotDto` dormant-prep DTO fields and OB Corkboard UI rendering (Epic 02).
- `ParishSceneAssembler` obstacle re-locking and headless Godot campaign checks (Epics 02 and 03).

## Notes

- Keep `PlayerCommandKind = 16` unchanged (`AGENTS.md` / `CONTEXT.md`): route `dormant_pe8` and `dormant_thermite` via `UseKitItemAt` and `detonate_dormant` via `UseKitItem` / `UseKitItemAt`.
- `Domain.fs` (`542L`) and `OperationRaidFold.fs` (`493L`) are over the `400`-line soft cap; keep edits in `Domain.fs` to the bare union case additions and put all dormant-prep recording, POI-bounds cache ownership, and alert-sweep logic in `ParishDormantPrep.fs`.
- `TreatWarningsAsErrors` is enabled on `StayBehind.Core`: update every exhaustive match on `TacticalFixtureState` (`InteropFixtureMapping.fs`, `ParishFold.fs`, `ParishGarrison.fs`, `ParishAlertHardening.fs`, `SabotageFixtures.fs`, `OperationRaidResolution.fs`).

---

## Build note — 2026-11-24

**Result:** green

### Tasks done

- Added `DormantPe8 | DormantThermite` to `TacticalFixtureState`, `DormantChargeStaged` to `SimEvent` (`SimEventKind.DormantChargeStaged`), `StartingFixtureStates` to `SimulationState`, and `TacticalFixtureStateKind.DormantPe8` / `DormantThermite` DTO mappings in `InteropEventDtos.fs`, `InteropFixtureMapping.fs`, and `InteropStepMapping.fs`.
- Updated `Loadout.fs` (`isDormantPe8KitKey`, `isDormantThermiteKitKey`, `isDetonateDormantKitKey`, `isPositionedKitKey`) and `SabotageFixtures.fs` so `dormant_pe8` / `dormant_thermite` stage inert charges silently while respecting the Bunker Headworks gate (`HeadworksGateBlocked`), and `detonate_dormant` triggers staged charges into `DelayArmed` / `BurningThermite` without spending a second charge.
- Created `src/StayBehind.Core/ParishDormantPrep.fs` (`128L`) and wired it into `StayBehind.Core.fsproj` and `ParishFold.fs` to record quiet breaches, POI-bounded `FieldStashes`, and dormant charges into `SabotageGraph.DormantPrepByPoi` across clean sorties and sweep only alerted POIs (`ParishAlertHardening.incidentPoisForRaid`) while preserving unalerted POIs and outside-POI woodland caches.
- Updated `SortieResolution.isUntouchedSortie` (comparing against `StartingFixtureStates`), `SimulationPresets.fs`, and `OperationRaidFold.fs` so untouched scrubs on sorties with surviving dormant prep remain valid and leave `DormantPrepByPoi`, `FixtureStates`, and `FieldStashes` unchanged.

### Tests added

- `tests/StayBehind.Core.Tests/ParishDormantPrepTests.fs`:
  - `Dormant_pe8_and_thermite_stage_silently_respect_headworks_gate_and_detonate_on_later_sortie`
  - `Clean_sortie_preserves_quiet_breaches_forward_caches_and_dormant_charges_overnight`
  - `Alerted_poi_sweeps_only_its_own_dormant_prep_while_unalerted_pois_woodland_caches_and_scrubs_survive`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Summary: `Passed!  - Failed:     0, Passed:   418, Skipped:     0, Total:   418, Duration: 17 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Also updated `SortieResolution.fs`, `SimulationPresets.fs`, `OperationRaidFold.fs`, and `InteropStepMapping.fs` (beyond the exact list in `## Files`) to snapshot `StartingFixtureStates` on `SimulationState` so `isUntouchedSortie` stays true when a subsequent sortie starts with hydrated `Open` / `DormantPe8` / `DormantThermite` fixtures, and to route `SimEvent.DormantChargeStaged` to `SimEventDto`.

### Follow-ups

- Expose `DormantPrepByPoi` summaries in `SabotageGraphSnapshotDto` / `CorkboardLayoutModel` and re-lock swept breach obstacles in `ParishSceneAssembler` (Epics 02 and 03).

### Tooling / Invariant candidates

- `SimulationState.StartingFixtureStates`: `SortieResolution.isUntouchedSortie` compares fixtures against `StartingFixtureStates` (populated at map hydration) rather than hardcoded `Locked`/`Intact` so untouched scrubs remain valid on later nights with surviving dormant prep.

---

## Review — 2026-11-24

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishDormantPrepTests.Dormant_pe8_and_thermite_stage_silently_respect_headworks_gate_and_detonate_on_later_sortie` |
| AC-2 | yes | `ParishDormantPrepTests.Dormant_pe8_and_thermite_stage_silently_respect_headworks_gate_and_detonate_on_later_sortie` |
| AC-3 | yes | `ParishDormantPrepTests.Clean_sortie_preserves_quiet_breaches_forward_caches_and_dormant_charges_overnight` |
| AC-4 | yes | `ParishDormantPrepTests.Alerted_poi_sweeps_only_its_own_dormant_prep_while_unalerted_pois_woodland_caches_and_scrubs_survive` |
| AC-5 | yes | `ParishDormantPrepTests.Alerted_poi_sweeps_only_its_own_dormant_prep_while_unalerted_pois_woodland_caches_and_scrubs_survive` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
