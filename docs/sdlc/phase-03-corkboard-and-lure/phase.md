# Phase 03 — OB Corkboard UI & VHF QRF Lure

**Goal:** Render the editor-free OB Corkboard inside `HideoutScreen` from immutable F# graph snapshots using a deterministic 4-column layout (`CorkboardLayoutModel` + custom `_Draw()` `ObCorkboardControl`) and wire the pre-sortie **Arm VHF QRF Lure** toggle.

## Scope

- **Core & Bridge (`StayBehind.Core` + `OperationSession.Parish.cs`):**
  - Unlock `VhfLureAvailable` when radio/cipher leverage is prepared during a parish campaign (`SabotageGraphRuntime.fs`), and add `SabotageGraph.setVhfLureArmed` + `InteropOperation.SetVhfLureArmed` + `Interop.SetVhfLureArmed` + `OperationSession.SetVhfLureArmed`.
  - Wire `ParishRuntimeModifiers.VhfLureActiveTonight` into `ParishGarrison.deploySentriesForSortie` (thinning mounted `russian_garrison_poi` sentries while keeping at least 1 guard) and `ParishGarrison.qrfMusterBaseSeconds` (adding the VHF lure QRF delay bonus).
  - Consume the armed lure (`VhfLureConsumed = true`, `VhfLureArmedForNextSortie = false`, `VhfLureAvailable = false`) on non-scrubbed sortie fold in `ParishFold.fs`, preserving it if the sortie is scrubbed untouched.
- **Pure C# Corkboard Layout (`CorkboardLayoutModel.cs`, `< 400L`, Godot-free):**
  - Deterministic 4-column (`Tier 0..3`) card layout with non-overlapping rects, `AND`/`OR` yarn connector geometry, brass pin status styling (`Rumoured`, `Verified`, `Prepared`, `Burned`), sector hardening indicators, countdown banner summary, and pointer hit-testing / POI sector highlight resolution.
- **Hideout UI (`ObCorkboardControl.cs` + `HideoutScreenController.Corkboard.cs`, each `< 400L`):**
  - Custom `_Draw()` `Control` rendering the OB Corkboard inside `HideoutScreen` for parish operations (hidden for legacy `Parish = None` runs), with hover/select intel notes, sector highlights, and the **Arm VHF QRF Lure** toggle wired to `OperationSession`.
  - Live headless Godot `SceneTree` verification of `HideoutScreen.tscn` with a seeded parish campaign.

## Done criteria

1. **DC-1** — Completing a parish raid that prepares radio/cipher leverage unlocks the one-shot VHF QRF lure (`VhfLureAvailable = true`), and toggling **Arm VHF QRF Lure** arms or disarms `VhfLureArmedForNextSortie` while refusing to arm when unavailable or already consumed.
2. **DC-2** — Deploying a parish sortie with the VHF QRF lure armed thins mounted Bunker Headworks (`russian_garrison_poi`) sentries and adds a QRF muster delay for that sortie only, consuming the lure when the sortie folds (and preserving it armed if the sortie is scrubbed untouched).
3. **DC-3** — Given any seeded parish `SabotageGraphSnapshotDto` and viewport size, the corkboard layout places every discovered (`Rumoured`, `Verified`, `Prepared`, `Burned`) card into its 4-column tier with zero overlapping cards, connects visible prerequisites with distinct `AND` and `OR` yarn paths, assigns distinct brass pin states per status, and attaches sector hardening indicators and the operational countdown.
4. **DC-4** — Hovering or selecting a card on the OB Corkboard displays its concise intel note (title, brief note, pin status, and sector hardening status) and highlights every card linked to the same POI sector.
5. **DC-5** — Opening `HideoutScreen` during a parish campaign displays the editor-free OB Corkboard and the **Arm VHF QRF Lure** button with live state updates (`LOCKED`, `ARM VHF QRF LURE`, `VHF LURE ARMED`, `VHF LURE EXPENDED`), while keeping the corkboard hidden during legacy non-parish campaigns.
6. **DC-6** — In a live headless Godot `HideoutScreen` run, the corkboard mounts cleanly on a seeded parish campaign, updates its intel note and sector highlight on card selection, toggles **Arm VHF QRF Lure** through `OperationSession` into `SabotageGraphState`, and reflects lure consumption and updated graph state after a sortie fold.

## Not in this phase

- Persistent multi-night dormant staged charges and covert perimeter prep survival rules (Phase 04).
- Full 7-night multi-seed campaign playthrough verification (Phase 04).
- Hand-authored `.tscn` corkboard layouts, real-world Ordnance Survey GIS ingestion, or subterranean quarry dungeon maps.

## Epics

1. `epic-01-vhf-lure-core-interop.md` — Unlock, toggle, project, apply (Headworks guard thinning + QRF delay), and consume the one-shot VHF QRF lure across `StayBehind.Core` and `OperationSession.Parish.cs` (`DC-1`, `DC-2`).
2. `epic-02-corkboard-layout-model.md` — Build the pure-C# deterministic 4-column `CorkboardLayoutModel` for cards, `AND`/`OR` yarn geometry, brass pins, sector hardening badges, and hover/select hit-testing (`DC-3`, `DC-4`; independent of Epic 01).
3. `epic-03-hideout-corkboard-ui.md` — Render `ObCorkboardControl` via custom `_Draw()`, mount it with the **Arm VHF QRF Lure** toggle in `HideoutScreenController.Corkboard.cs`, and verify the live `HideoutScreen` flow in headless Godot (`DC-5`, `DC-6`; depends on Epics 01 and 02).

## Risks

- **`HideoutScreenController*.cs` and `OperationRaidFold.fs` file-size budgets:** `HideoutScreenController.cs` (`414L`), `.Bindings.cs` (`402L`), `.Formatting.cs` (`479L`), and `OperationRaidFold.fs` (`495L`) are already over the `400`-line soft cap. All new corkboard UI logic must live in `CorkboardLayoutModel.cs`, `ObCorkboardControl.cs`, and `HideoutScreenController.Corkboard.cs` (`< 400L` each), with only minimal 1–2 line delegation hooks in existing partials.
- **`StayBehindAssemblyContext` reflection safety:** `CorkboardLayoutModel.cs` must use pure C# value types (no `Godot.Vector2` / `Godot.Rect2` / `Godot.Color` native calls that fail outside Godot) so xUnit reflection tests can run layout and hit-testing cleanly without launching Godot.
- **Headless GDScript `_Ready()` & `Variant` interop:** The headless `HideoutScreen` verification script must attach the scene in `_initialize()`, defer assertions with `call_deferred`, and drive C# state via button `pressed` signals or `Variant`-returning `*ForTest` methods.
