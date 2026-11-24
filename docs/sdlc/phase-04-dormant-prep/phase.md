# Phase 04 — Dormant Prep & Campaign Verification

**Goal:** Add persistent multi-night dormant prep (quiet perimeter breaches, forward caches, and staged charges that survive overnight unless that POI suffers an alert) and verify the complete 7-night campaign loop end to end across multiple seeds.

## Scope

- **Core Dormant Prep & Survival Rules (`StayBehind.Core`, new `ParishDormantPrep.fs` `< 400L`):**
  - Add `DormantPe8` and `DormantThermite` states to `TacticalFixtureState` (`Domain.fs`), positioned kit keys `dormant_pe8` / `dormant_thermite` and remote trigger `detonate_dormant` (`Loadout.fs`), and dormant staging/triggering handlers in `SabotageFixtures.fs` (honouring the Night 1 Bunker Headworks state gate, keeping `PlayerCommandKind = 16`).
  - Track quiet perimeter breaches (`WireFenceBreach` / `LockedDoorBreach` in `Open` state), POI-footprint forward caches (`FieldStashes`), and dormant staged charges in `SabotageGraphState.DormantPrepByPoi` via `ParishDormantPrep.fs`.
  - Enforce POI-scoped overnight survival in `ParishFold.fs`: unalerted POIs retain their dormant prep across nights, while any POI in `ParishAlertHardening.incidentPoisForRaid` has its dormant prep swept (open breaches re-secured to `Locked`, dormant charges disarmed to `Intact`, POI-scoped forward caches confiscated, and `DormantPrepByPoi` cleared for that POI only).
- **Bridge DTOs, Corkboard & World Hydration (`InteropSabotageGraphDtos.fs`, `CorkboardLayoutModel.cs`, `ObCorkboardControl.cs`, `ParishSceneAssembler.cs`):**
  - Expose `DormantPrepEntries` on `SabotageGraphSnapshotDto` (with backward-compatible constructor overloads) and `DormantPrepFixtureIds` on `ParishRuntimeModifiers`.
  - Surface surviving dormant-prep counts and concise summaries on the OB Corkboard per POI sector (`CorkboardLayoutModel.cs` + `ObCorkboardControl.cs`).
  - Ensure `ParishSceneAssembler` opens surviving breaches, keeps swept breaches closed/collidable after a POI alert, and hydrates dormant staged charges without premature detonation.
- **End-to-End 7-Night Campaign Verification (`tests/StayBehind.Core.Tests/`):**
  - Multi-seed (`101u`, `202u`, `303u`, `404u`, `505u`) pure-F# end-to-end campaign tests proving stealth + dormant prep + systemic coupling + VHF lure victory, alert-hardening + swept prep + burned-lead pivot victory, and 7-night clock expiry defeat.
  - Live headless Godot `SceneTree` end-to-end verification across `OperationSession`, `HideoutScreen` (OB Corkboard), and `ParishSceneAssembler`.

## Done criteria

1. **DC-1** — Staging a dormant PE8 (`dormant_pe8`) or dormant Thermite (`dormant_thermite`) charge on an intact sabotage fixture consumes one charge, sets the fixture to a dormant staged state without arming a fuse, burning, or alerting patrols (while still honouring the Night 1 Bunker Headworks state gate), and triggering `detonate_dormant` on a later sortie arms or ignites the staged charge without consuming another charge.
2. **DC-2** — Completing a clean sortie (no alert or incident at a POI) preserves that POI's quiet perimeter breaches (`Open`), POI-located forward caches (`FieldStashes`), and dormant staged charges (`DormantPe8`/`DormantThermite`) overnight in `SabotageGraph.DormantPrepByPoi`, `FixtureStates`, and `FieldStashes`, and hydrates them onto subsequent sorties.
3. **DC-3** — When a specific POI suffers an alert or incident (corpse, blast, or completed radio alarm), folding that sortie sweeps and clears only that alerted POI's dormant prep (removing its `DormantPrepByPoi` entries, resetting its open breach fixtures back to `Locked`, disarming its dormant charges back to `Intact`, and confiscating forward caches inside its bounds) while leaving dormant prep at unalerted POIs and outside-POI woodland caches intact; an untouched scrubbed sortie leaves all dormant prep unchanged.
4. **DC-4** — `Interop.GetSabotageGraphSnapshot` exposes active dormant prep entries per POI (preserving backward-compatible `SabotageGraphSnapshotDto` constructor overloads), and `CorkboardLayoutModel` + `ObCorkboardControl` display a dormant-prep badge and concise tooltip summary for each POI sector that has surviving breaches, forward caches, or staged charges.
5. **DC-5** — On parish sortie load in `ParishSceneAssembler`, surviving quiet breaches open their obstacles and re-bake navmesh while breaches swept by a prior POI alert remain closed and collidable, and dormant staged charges remain hydrated on their fixtures without triggering premature blasts.
6. **DC-6** — Across at least five distinct campaign seeds (`101u`, `202u`, `303u`, `404u`, `505u`), automated end-to-end 7-night campaign runs prove all three outcomes: (a) stealth + dormant prep + systemic coupling + VHF lure culminating in Bunker Headworks destruction (`OperationVictory`), (b) POI alert-hardening + dormant-prep sweep + burned stealth lead forcing a pivot to the non-burnable fallback vector (`OperationVictory`), and (c) 7-night operational clock expiry without Headworks destruction (`OperationDefeat`).
7. **DC-7** — A live headless Godot `SceneTree` campaign check boots a seeded parish run through `OperationSession`, verifies Night 1 Headworks gating, stages and persists dormant prep across a clean night (reflected on `HideoutScreen`'s OB Corkboard and `ParishSceneAssembler`), clears only the alerted POI's prep after an alert, and reaches `OperationVictory` upon Bunker Headworks destruction.

## Not in this phase

- Real-world Ordnance Survey GIS / elevation ingestion and subterranean quarry dungeon maps (deferred to Slice 4).
- New `PlayerCommandKind` enum cases (`PlayerCommandKind = 16` stays fixed).
- Hand-authored `.tscn` scene variants or `BoxMesh` visuals.

## Epics

1. `epic-01-dormant-prep-core-fold.md` — Add dormant staged charges (`dormant_pe8` / `dormant_thermite` / `detonate_dormant`), track quiet breaches, POI forward caches, and staged charges in `ParishDormantPrep.fs`, and enforce POI-scoped overnight survival vs. alert-sweep clearing in `ParishFold.fs` (`DC-1`, `DC-2`, `DC-3`).
2. `epic-02-dormant-prep-bridge-corkboard.md` — Expose dormant prep on `SabotageGraphSnapshotDto` and `ParishRuntimeModifiers`, render per-sector dormant-prep badges/notes on the OB Corkboard, and verify `ParishSceneAssembler` breach re-locking and dormant charge hydration (`DC-4`, `DC-5`; depends on Epic 01).
3. `epic-03-campaign-e2e-verification.md` — Verify the complete 7-night campaign loop across five seeds in `StayBehind.Core.Tests` and in a live headless Godot `SceneTree` end-to-end check (`DC-6`, `DC-7`; depends on Epics 01 and 02).

## Risks

- **File-size budgets (`400L` soft / `600L` hard cap):** `Domain.fs` (`542L`), `OperationRaidFold.fs` (`493L`), `SimulationHost.cs` (`429L`), `ParishSceneAssembler.cs` (`386L`), `ParishGarrison.fs` (`382L`), and `CorkboardLayoutModel.cs` (`360L`) are near or over the soft cap. Put all new dormant-prep core logic in `src/StayBehind.Core/ParishDormantPrep.fs` (`< 300L`) and keep edits to existing files minimal delegation hooks.
- **Backward compatibility of `SabotageGraphSnapshotDto` and `TacticalFixtureStateKind`:** Keep existing `SabotageGraphSnapshotDto` 15-arg and 12-arg constructor overloads intact, and verify all exhaustive pattern matches on `TacticalFixtureState` (`TreatWarningsAsErrors` is enabled on F# projects) and `TacticalFixtureStateKind`.
- **Headless Godot `SceneTree` timing & process pipe safety:** Follow `AGENTS.md` headless rules — batch the full campaign check into one `--script` pass with strict GDScript type annotations, attach scenes in `_initialize()` + `call_deferred`, use `StandardOutput.ReadToEndAsync()` / `StandardError.ReadToEndAsync()` + `WaitForExit` timeout + `Kill(true)`, and run outside the sandbox with `HOME=/tmp/godot_home`.
