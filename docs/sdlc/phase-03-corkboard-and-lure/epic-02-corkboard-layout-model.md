# Epic 02 — Pure C# Corkboard Layout & Interaction Model

**Phase:** 03 OB Corkboard UI & VHF QRF Lure
**Goal:** Build the Godot-free deterministic 4-column `CorkboardLayoutModel` for card placement, `AND`/`OR` yarn geometry, brass pin states, sector hardening badges, countdown header, and hover/select hit-testing.
**Done criteria covered:** DC-3, DC-4

## Behaviour

Given any immutable `SabotageGraphSnapshotDto` and canvas dimensions, `CorkboardLayoutModel` computes a deterministic 4-column investigation board layout (`Intel Sources → Access & Sub-systems → Headworks Vectors → Bunker Headworks`), routes `AND` and `OR` yarn segments between visible cards, assigns distinct brass pin styles for `Rumoured`, `Verified`, `Prepared`, and `Burned`, attaches sector hardening badges, and resolves hover/selection into a concise intel note and shared-POI sector highlight set.

## Acceptance criteria

- **AC-1** — Given a seeded `SabotageGraphSnapshotDto` and a canvas size of `960×420` (and a compact `720×360`), when `CorkboardLayoutModel.ComputeLayout` runs, then every node with status other than `Hidden` receives a card rectangle inside the canvas bounds placed in its tier column (`Tier 0..3`, strictly increasing column X by tier), `Hidden` nodes are excluded, and no two card rectangles overlap.
- **AC-2** — Given a snapshot containing `AndGate` and `OrGate` edges between visible nodes (plus an edge touching a `Hidden` node), when `ComputeLayout` runs, then visible edges produce yarn connector segments anchored from the source card's right pin/edge to the destination card's left pin/edge with distinct `YarnStyle` (`SolidAnd` vs. `DashedOr`), while edges touching a `Hidden` node are omitted.
- **AC-3** — Given a snapshot containing nodes in `Rumoured`, `Verified`, `Prepared`, and `Burned` states and `SectorHardeningEntryDto` records (hardening levels `0..2`, powered floodlights, buddy pairs), when `ComputeLayout` runs, then each card carries a distinct `PinState` (`Rumoured`, `Verified`, `Prepared`, `Burned`) and its POI's hardening badge flags (`HardeningLevel`, `FloodlightsActive`, `BuddyPairsEnabled`), plus a countdown header summary reflecting `NightsRemaining` / `OperationalClockTotalNights` and Headworks vulnerability.
- **AC-4** — Given a computed layout, when `CorkboardLayoutModel.HitTestCard(layout, x, y)` is called inside a card's bounds, then it returns that card's `NodeId` (and `null` outside all cards); calling `CorkboardLayoutModel.BuildInspectorState(layout, hoveredId, selectedId)` prioritises hovered over selected (or selected when not hovering) to return the concise intel note (`Title`, `BriefNote`, pin status label, POI label, hardening summary) and the set of all visible card IDs sharing that card's `PoiInstanceId`.
- **AC-5** — Given identical `SabotageGraphSnapshotDto` and canvas dimensions, when `ComputeLayout` is called twice, then every card rect, yarn endpoint, and ordering is bit-for-bit deterministic, and `CorkboardLayoutModel.cs` stays under `400` lines with zero `Godot` namespace or `BoxMesh` references.

## Tests

- `CorkboardLayoutModelTests.ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening` — proves AC-1, AC-2, AC-3, and determinism in AC-5 across multiple seeds and canvas sizes via `StayBehindAssemblyContext`.
- `CorkboardLayoutModelTests.HitTestCard_and_inspector_note_surface_brief_intel_and_highlight_shared_POI_sector_cards` — proves AC-4 for hover priority, selection fallback, outside-card miss, concise intel note text, and shared-POI highlight set.
- `CorkboardLayoutModelTests.CorkboardLayoutModel_source_is_godot_free_under_soft_cap_and_free_of_BoxMesh` — proves AC-5 source invariants.

## Files

- `src/StayBehind/Scripts/Presentation/CorkboardLayoutModel.cs` — pure C# layout data types (`CorkboardRect`, `CorkboardPoint`, `CorkboardCardLayout`, `CorkboardYarnLayout`, `CorkboardInspectorState`, `CorkboardLayoutResult`) and static `ComputeLayout`, `HitTestCard`, `BuildInspectorState`, `FormatVhfLureButtonState` helpers.
- `tests/StayBehind.Core.Tests/CorkboardLayoutModelTests.fs` — new xUnit suite registered in `StayBehind.Core.Tests.fsproj`.

## Out of scope

- Godot `Control._Draw()` rendering and `HideoutScreen` mounting (Epic 03).
- F# VHF lure simulation wiring (Epic 01; this epic is independent of Epic 01).

## Notes

- Do **not** import `Godot` in `CorkboardLayoutModel.cs`; use plain `readonly record struct` / `struct` float coordinates (`X`, `Y`, `Width`, `Height`) so `StayBehindAssemblyContext` reflection tests run cleanly on .NET 10 without native Godot runtime crashes.
- Keep `CorkboardLayoutModel.cs` under `400` lines and avoid overloaded public method names that break `Type.GetMethod(name, flags)` reflection lookups (`AGENTS.md`).
- Format human-readable POI names from `PoiInstanceId` (e.g., `russian_garrison_poi` → `Bunker Headworks`, `roadside_relay_poi` → `Roadside Relay`, `farmstead_poi` → `Farmstead`, `scavenge_cottage_*` → `Cottage`).

---

## Build note — 2026-11-24

**Result:** green

### Tasks done

- Implemented Godot-free pure-C# layout and data types (`CorkboardPoint`, `CorkboardRect`, `CorkboardPinState`, `CorkboardYarnStyle`, `CorkboardYarnLayout`, `CorkboardVhfLureButtonState`, `CorkboardCardLayout`, `CorkboardInspectorState`, `CorkboardLayoutResult`) and static `CorkboardLayoutModel` (`ComputeLayout`, `HitTestCard`, `BuildInspectorState`, `FormatPoiLabel`, `FormatVhfLureButtonState`) in `src/StayBehind/Scripts/Presentation/CorkboardLayoutModel.cs` (`346` lines, zero `Godot` namespace references, zero `BoxMesh` references, zero overloaded public methods).
- Wired deterministic 4-tier column placement (`Tier 0..3`, strictly increasing column X, non-overlapping bounds inside `960×420` and `720×360` canvases, excluding `Hidden` nodes), `SolidAnd` / `DashedOr` yarn connector routing anchored right-pin to left-pin, distinct pin states (`Rumoured`, `Verified`, `Prepared`, `Burned`), sector hardening badges (`HardeningLevel`, `FloodlightsActive`, `BuddyPairsEnabled`), operational countdown summary, pointer hit-testing, hover-over-selected inspector intel notes with shared-POI highlight sets, and VHF lure button state formatting.
- Added `tests/StayBehind.Core.Tests/CorkboardLayoutModelTests.fs` and registered it in `tests/StayBehind.Core.Tests/StayBehind.Core.Tests.fsproj`.

### Tests added

- `tests/StayBehind.Core.Tests/CorkboardLayoutModelTests.fs`:
  - `ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening`
  - `HitTestCard_and_inspector_note_surface_brief_intel_and_highlight_shared_POI_sector_cards`
  - `CorkboardLayoutModel_source_is_godot_free_under_soft_cap_and_free_of_BoxMesh`

### Suite result

- `/usr/local/share/dotnet/dotnet build StayBehind.sln && /usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`
- `Passed!  - Failed:     0, Passed:   413, Skipped:     0, Total:   413, Duration: 20 s - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- None.

### Follow-ups

- None (Godot `ObCorkboardControl._Draw()` rendering and `HideoutScreenController.Corkboard.cs` mounting belong to Epic 03).

### Tooling / Invariant candidates

- None.

---

## Review — 2026-11-24

**Verdict:** pass

### Acceptance criteria

| AC | Met | Proved by |
|---|---|---|
| AC-1 | yes | `CorkboardLayoutModelTests.ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening` |
| AC-2 | yes | `CorkboardLayoutModelTests.ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening` |
| AC-3 | yes | `CorkboardLayoutModelTests.ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening` |
| AC-4 | yes | `CorkboardLayoutModelTests.HitTestCard_and_inspector_note_surface_brief_intel_and_highlight_shared_POI_sector_cards` |
| AC-5 | yes | `CorkboardLayoutModelTests.ComputeLayout_places_discovered_cards_in_four_non_overlapping_tiers_with_AND_OR_yarn_pins_and_hardening`, `CorkboardLayoutModelTests.CorkboardLayoutModel_source_is_godot_free_under_soft_cap_and_free_of_BoxMesh` |

### Drift

None.

### Findings

None.

### Follow-ups

None.
