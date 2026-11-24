# Epic 03 — Multi-Seed 7-Night Campaign Verification

**Phase:** 04 Dormant Prep & Campaign Verification
**Goal:** Verify the complete 7-night campaign loop end to end across five seeds in `StayBehind.Core.Tests` and in a live headless Godot `SceneTree` end-to-end check.
**Done criteria covered:** DC-6, DC-7

## Behaviour

Automated multi-seed campaign tests exercise the full Slice 3 7-night Corsham sabotage loop end to end — from Night 1 Headworks gating through stealth intel gathering, dormant prep survival, systemic couplings, sector alert-hardening, burned-lead pivots, VHF QRF lure deployment, and Bunker Headworks destruction or clock expiry. A single batched headless Godot `SceneTree` check proves the live `OperationSession` + `HideoutScreen` (OB Corkboard) + `ParishSceneAssembler` integration end to end without regressions.

## Acceptance criteria

- **AC-1** — Given five distinct seeds (`101u`, `202u`, `303u`, `404u`, `505u`), when each seeded campaign runs a stealth-and-prep path (Night 1 Headworks blocked → gather intel/access → stage dormant breach, forward cache, and dormant charge on clean nights → trigger feeder power cut systemic coupling → arm VHF QRF lure → unlock and destroy Bunker Headworks within 7 nights), then every seed reaches `OperationVictory` with dormant prep surviving clean nights and the VHF lure thinning Headworks sentries and delaying QRF on the climax night.
- **AC-2** — Given the same five seeds (`101u`, `202u`, `303u`, `404u`, `505u`), when each campaign suffers repeated alerts at a stealth POI (sweeping that POI's dormant prep, raising hardening to `Level 1` floodlights/buddy pairs and `Level 2` burned stealth lead), then `SabotageGraph.isGraphSolvable` remains `true` on every seed, the non-burnable fallback vector opens Bunker Headworks, and the campaign still reaches `OperationVictory`.
- **AC-3** — Given the same five seeds (`101u`, `202u`, `303u`, `404u`, `505u`), when 7 nights elapse without destroying Bunker Headworks, then every seed terminates in `OperationDefeat` on clock expiry.
- **AC-4** — Given a live headless Godot `SceneTree` run booting a seeded parish campaign through `OperationSession`, when it (1) verifies Night 1 Headworks is blocked, (2) folds a clean sortie with a quiet breach and dormant staged charge, (3) mounts `HideoutScreen.tscn` and asserts the OB Corkboard shows the updated operational clock and dormant-prep badge, (4) loads `ParishSceneAssembler` and asserts the clean breach obstacle is open and navmesh-updated, (5) folds an alerted sortie at that POI and verifies its dormant prep is cleared on the corkboard and its breach stays closed on reload while an unalerted POI's prep survives, and (6) unlocks and destroys Bunker Headworks, then `OperationSession` transitions to `OperationVictory` and Godot exits cleanly with code `0`.

## Tests

- `ParishCampaignVerificationTests.Multi_seed_seven_night_campaigns_prove_stealth_victory_hardening_pivot_victory_and_clock_defeat` — Proves all three full 7-night campaign arcs across seeds `101u`, `202u`, `303u`, `404u`, and `505u` (`AC-1`, `AC-2`, `AC-3`, `DC-6`).
- `ParishCampaignEndToEndHeadlessTests.Headless_godot_seven_night_campaign_verifies_gate_dormant_prep_corkboard_sweep_and_victory` — Runs `verify_phase04_campaign_e2e.gd` in headless `Godot_mono.app` to prove the live `OperationSession` + `HideoutScreen` + `ParishSceneAssembler` campaign loop end to end (`AC-4`, `DC-7`).

## Files

- `tests/StayBehind.Core.Tests/ParishCampaignVerificationTests.fs` (new)
- `tests/StayBehind.Core.Tests/ParishCampaignEndToEndHeadlessTests.fs` (new)
- `tests/StayBehind.Core.Tests/Scripts/verify_phase04_campaign_e2e.gd` (new, strict GDScript type annotations)
- `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj` (add new test files)
- `src/StayBehind/Scripts/CoreBridge/OperationSession.Parish.cs` (only if a small `Variant`-returning `*ForTest` helper is needed for headless GDScript driving; keep `< 400L`)

## Out of scope

- New gameplay mechanics beyond Slice 3 Phases 01–04.
- Slice 4 Ordnance Survey GIS ingestion or subterranean quarry maps.

## Notes

- Follow all `AGENTS.md` headless Godot rules: run `Godot_mono.app --headless --path src/StayBehind --script <abs_path>` with `HOME=/tmp/godot_home`, call `StandardOutput.ReadToEndAsync()` and `StandardError.ReadToEndAsync()` before `WaitForExit(timeoutMs)` with `Kill(true)` on timeout, attach scenes in `_initialize()` and defer assertions via `call_deferred`, validate C# helper availability before calling so errors call `quit(1)` cleanly, and wait for `NavigationServer3D.map_get_iteration_id` to strictly increase on sequential scene loads.
- Batch all headless assertions into the single `verify_phase04_campaign_e2e.gd` script so only one Godot process boots.

---

## Build note — 2026-11-24

**Result:** green

### Tasks done

- Implemented Slice 1 multi-seed 7-night campaign verification in `tests/StayBehind.Core.Tests/ParishCampaignVerificationTests.fs` across seeds `101u`, `202u`, `303u`, `404u`, and `505u`, covering:
  - Stealth-and-prep `OperationVictory` (Night 1 Headworks gate blocking `pe8` without consuming charges, stealth intel/access collection, clean-night dormant quiet breach / forward Bergen cache / dormant thermite survival across `stepHideoutColdRest`, `detonate_dormant` + systemic `FeederPowerCut` / `FuelLineDisrupted` / `DieselLouvresOpen` couplings, armed VHF QRF lure thinning Headworks sentries `4 -> 2` and adding `+25s` QRF delay, and Bunker Headworks destruction).
  - Sector alert-hardening `OperationVictory` pivot (`Level 1` floodlights + buddy pairs within `<= 3.0m` XZ, `Level 2` burned stealth lead with `SabotageGraph.isGraphSolvable` staying `true`, and pivot through non-burnable `HeavyVectorNodeId`).
  - 7-night operational clock expiry `OperationDefeat` across all five seeds.
- Implemented Slice 2 live headless Godot `SceneTree` end-to-end verification across `OperationSession`, `HideoutScreen.tscn` (OB Corkboard), and `RaidHost.tscn` / `ParishSceneAssembler` (`tests/StayBehind.Core.Tests/Scripts/verify_phase04_campaign_e2e.gd`, `tests/StayBehind.Core.Tests/ParishCampaignEndToEndHeadlessTests.fs`, and `src/StayBehind/Scripts/CoreBridge/OperationSession.ParishTestHelpers.cs` with `EquipArmouryPe8ForTest`).
- Registered both new test files in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

### Tests added

- `tests/StayBehind.Core.Tests/ParishCampaignVerificationTests.fs`:
  - `Multi_seed_seven_night_campaigns_prove_stealth_victory_hardening_pivot_victory_and_clock_defeat`
- `tests/StayBehind.Core.Tests/ParishCampaignEndToEndHeadlessTests.fs` (driving `tests/StayBehind.Core.Tests/Scripts/verify_phase04_campaign_e2e.gd`):
  - `Headless_godot_seven_night_campaign_verifies_gate_dormant_prep_corkboard_sweep_and_victory`

### Suite result

- Command: `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- Summary: `Passed!  - Failed:     0, Passed:   422, Skipped:     0, Total:   422, Duration: 18 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Extracted `EquipArmouryPe8ForTest` into a small partial class `src/StayBehind/Scripts/CoreBridge/OperationSession.ParishTestHelpers.cs` (`30L`) instead of adding it to `OperationSession.Parish.cs` (`364L`) so `OperationSession.Parish.cs` remains untouched well under the `400`-line soft cap.

### Follow-ups

- None.

### Tooling / Invariant candidates

- In `FarmsteadPoiChunk.tscn`, `farm-vehicle` (`VehicleThermiteAnchor`) is `InteriorThermiteTarget` (`Kind = 15`), while `roadside_relay_poi:relay-mast-pe8` is `ExteriorPe8Target` (`Kind = 14`); live headless tests must match each anchor's chunk `Kind` when staging `pe8` vs `thermite`.
- `SimulationHost.StageOperatorForBreachTest` and `StageOperatorForCombatTest` clear `_pendingCommands`; headless verification scripts must stage all soldiers before enqueueing simultaneous `EnqueueInteractCommand` calls.

---

## Review — 2026-11-24

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `ParishCampaignVerificationTests.Multi_seed_seven_night_campaigns_prove_stealth_victory_hardening_pivot_victory_and_clock_defeat` |
| AC-2 | yes | `ParishCampaignVerificationTests.Multi_seed_seven_night_campaigns_prove_stealth_victory_hardening_pivot_victory_and_clock_defeat` |
| AC-3 | yes | `ParishCampaignVerificationTests.Multi_seed_seven_night_campaigns_prove_stealth_victory_hardening_pivot_victory_and_clock_defeat` |
| AC-4 | yes | `ParishCampaignEndToEndHeadlessTests.Headless_godot_seven_night_campaign_verifies_gate_dormant_prep_corkboard_sweep_and_victory` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
