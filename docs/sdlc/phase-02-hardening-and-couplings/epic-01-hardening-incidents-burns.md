# Epic 01 — Per-POI Alert-Hardening, Lead Burning & Anti-Attrition Fold

**Phase:** 02 Sector Alert-Hardening & Systemic Couplings
**Goal:** Fold per-POI raid incidents (dead sentries, loud fixture blasts, completed radio/QRF alarms) into `SectorHardeningState`, burn compromised stealth leads at lock-down while preserving `isGraphSolvable`, and stop free `GarrisonReserve` drain on sloppy aborts.
**Done criteria covered:** DC-1, DC-2

## Behaviour

After every non-scrubbed parish raid, a new pure-F# `ParishAlertHardening` module inspects per-POI incidents: dead non-QRF sentries (`Hp <= 0`, grouped by POI prefix), newly blasted fixtures (`DestroyedBlast` / resolved `DelayArmed`), and completed radio/QRF alarms (attributed via `QrfDispatchOrigin` or nearest alerted POI). Any POI with incidents increments `HardeningLevel` (`0 -> 1 -> 2`, capped at `2`), sets `BuddyPairsEnabled = true`, `FloodlightsActive = true`, and `LastIncidentNight = Some op.Day`. When a POI reaches `HardeningLevel >= 2`, `ParishAlertHardening.burnCompromisedLeads` marks burnable (`IsBurnable = true`) `IntelLead` and `PhysicalAccess` nodes bound to that POI as `Burned` while leaving non-burnable fallback nodes untouched so `SabotageGraph.isGraphSolvable` always remains `true`. Additionally, when a raid ends in a sloppy abort/retreat (`RetreatedMapEdge`, `ScatteredByQrf`, or `Defeat`) with alerted POI incidents, `ParishGarrison.foldGarrisonAfterRaid` restores alerted-POI dead sentry counts back into `GarrisonReserve` instead of granting free permanent troop attrition.

## Acceptance criteria

- **AC-1** — Given a parish raid where a non-QRF sentry is killed at `farmstead_poi`, or a fixture is blasted at `roadside_relay_poi`, or QRF triggers at `farmstead_poi`, when `Operation.resolveRaid` folds the raid, then `op.Parish.Value.SectorHardening.[poi]` increments `HardeningLevel` (`0 -> 1`, then `1 -> 2` on a second incident sortie), sets `BuddyPairsEnabled = true`, `FloodlightsActive = true`, and `LastIncidentNight = Some op.Day`; an untouched scrub or clean zero-incident sortie leaves `SectorHardening` unchanged.
- **AC-2** — Given a POI reaching `HardeningLevel >= 2` that holds a burnable `IntelLead` or `PhysicalAccess` node (`IsBurnable = true`, not yet `Prepared`), when `Operation.resolveRaid` folds the raid, then that node's status becomes `SabotageNodeStatus.Burned`, any downstream burnable `HeadworksVector` with a burned `AND` prerequisite cannot open, and `SabotageGraph.isGraphSolvable` remains `true`.
- **AC-3** — Given a non-burnable node (`IsBurnable = false`, e.g., `intel-heavy-ordnance` or `sys-heavy-comms`), when its POI reaches `HardeningLevel = 2`, then that node is never marked `Burned`.
- **AC-4** — Given a sloppy raid that kills sentries and triggers a POI alert/incident before ending in `RetreatedMapEdge` / `ScatteredByQrf` / `Defeat` (without destroying the Headworks or cleanly extracting), when `Operation.resolveRaid` folds the raid, then `GarrisonReserve` is not permanently drained by those aborted-raid kills (while clean living `Victory` extractions still apply normal garrison fold rules).

## Tests

- `ParishAlertHardeningTests.Per_POI_incidents_escalate_SectorHardening_while_clean_and_scrubbed_sorties_leave_hardening_unchanged` — proves AC-1.
- `ParishAlertHardeningTests.Lockdown_burns_compromised_leads_preserving_solvability_and_sloppy_aborts_stop_free_reserve_drain` — proves AC-2, AC-3, and AC-4.

## Files

- `src/StayBehind.Core/ParishAlertHardening.fs` (new, `< 400L`, placed right after `ParishGarrison.fs` in `StayBehind.Core.fsproj`)
- `src/StayBehind.Core/ParishGarrison.fs` (expose/share alerted-POI attribution helper and sloppy-abort reserve guard; keep `< 400L`)
- `src/StayBehind.Core/ParishFold.fs` (call `ParishAlertHardening.foldIncidents` and `burnCompromisedLeads` inside `foldParishAfterRaid`)
- `src/StayBehind.Core/StayBehind.Core.fsproj`
- `tests/StayBehind.Core.Tests/ParishAlertHardeningTests.fs` (new)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`

## Out of scope

- Buddy-pair patrol spawning, floodlight `AiVision` boost, systemic couplings (`FeederPowerCut` / `DieselLouvresOpen`), and `InteropSabotageGraphDtos` extensions (Epic 02).
- `ParishSceneAssembler.Mutations.cs` procedural 3D floodlights and Headworks louvre visuals (Epic 03).

## Notes

- Keep `ParishAlertHardening.fs` 100% pure F# with zero Godot references (`CONTEXT.md`).
- Check `GarrisonAttritionAndObCoreTests.fs` to ensure existing clean-extraction (`Victory`) garrison attrition tests stay green while sloppy-abort (`RetreatedMapEdge` / `ScatteredByQrf` / `Defeat` with POI alerts) no longer drains `GarrisonReserve`.
- `ParishGarrison.fs` is currently `358L`; keep all incident-scoring and lead-burning logic in `ParishAlertHardening.fs` so `ParishGarrison.fs` stays under `400L`.

---

## Build note — 2026-11-23

**Result:** green

### Tasks done

- Added pure-F# `ParishAlertHardening.fs` (`113L`) after `ParishGarrison.fs` in `StayBehind.Core.fsproj` implementing `incidentPoisForRaid`, `foldIncidents` (per-POI dead non-QRF sentries, newly blasted fixtures, and completed radio/QRF alarms via `QrfDispatchOrigin`/nearest alerted POI -> `HardeningLevel` `0 -> 1 -> 2`, `BuddyPairsEnabled = true`, `FloodlightsActive = true`, `LastIncidentNight = Some day`), and `burnCompromisedLeads` (marking unprepared burnable `IntelLead` / `PhysicalAccess` nodes `Burned` at `HardeningLevel >= 2` while guarding `SabotageGraph.isGraphSolvable` and leaving `IsBurnable = false` nodes untouched).
- Updated `SabotageGraphRuntime.allAndPrerequisitesPrepared` with `hasBurnedAndAncestor` so any downstream burnable `HeadworksVector` with a burned direct or transitive `AND` prerequisite cannot open.
- Updated `ParishGarrison.fs` (`397L`) to expose `resolveAlertedPoiPrefixesForSortie`, share `newlyBlastedPoiPrefixes`, and guard `foldGarrisonAfterRaid` with `restoredAlertedAbortKills` so sloppy aborts (`RetreatedMapEdge`, `ScatteredByQrf`, `Defeat`) with alerted POI incidents restore dead alerted-POI sentry counts instead of draining `GarrisonReserve`.
- Wired `ParishAlertHardening.foldIncidents` and `ParishAlertHardening.burnCompromisedLeads` into `ParishFold.foldParishAfterRaid`.
- Added `tests/StayBehind.Core.Tests/ParishAlertHardeningTests.fs` to `StayBehind.Core.Tests.fsproj`.

### Tests added

- `tests/StayBehind.Core.Tests/ParishAlertHardeningTests.fs`:
  - `Per_POI_incidents_escalate_SectorHardening_while_clean_and_scrubbed_sorties_leave_hardening_unchanged` (AC-1)
  - `Lockdown_burns_compromised_leads_preserving_solvability_and_sloppy_aborts_stop_free_reserve_drain` (AC-2, AC-3, AC-4)

### Suite result

```sh
/usr/local/share/dotnet/dotnet build StayBehind.sln
/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build
```

`Passed!  - Failed:     0, Passed:   402, Skipped:     0, Total:   402, Duration: 16 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Also added `hasBurnedAndAncestor` in `src/StayBehind.Core/SabotageGraphRuntime.fs` (`135L`) alongside `ParishAlertHardening.burnCompromisedLeads` so that burning a Tier-0 `IntelLead` (`AND` ancestor) prevents its downstream burnable `HeadworksVector` from opening even if Tier-1 nodes were later marked `Prepared`.

### Follow-ups

None.

### Tooling / Invariant candidates

None.

---

## Review — 2026-11-23

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishAlertHardeningTests.Per_POI_incidents_escalate_SectorHardening_while_clean_and_scrubbed_sorties_leave_hardening_unchanged` |
| AC-2 | yes | `ParishAlertHardeningTests.Lockdown_burns_compromised_leads_preserving_solvability_and_sloppy_aborts_stop_free_reserve_drain` |
| AC-3 | yes | `ParishAlertHardeningTests.Lockdown_burns_compromised_leads_preserving_solvability_and_sloppy_aborts_stop_free_reserve_drain` |
| AC-4 | yes | `ParishAlertHardeningTests.Lockdown_burns_compromised_leads_preserving_solvability_and_sloppy_aborts_stop_free_reserve_drain` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
