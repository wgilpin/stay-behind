# Phases — Stay-Behind UK (Slice 2D: Seeded Persistent Parish & Garrison Attrition)

Slice 2D starts with an end-to-end tracer generating a frozen `180m × 240m` parish blueprint (`WoodlandBase`, roads, BUA closed shells, and namespaced `Farmstead` + `RoadsideRelay` POIs) onto one unified navigation canvas (Phase 01), layers Day-1 pre-war town fog, hidden occupation discovery, persistent breaches/wreckage/`FieldStashes`, and scavenge cottages (Phase 02), adds the far-side `RussianGarrison` compound with localised alerts and physical `8`-man armoured QRF columns (Phase 03), and finishes with the `28`-troop `GarrisonReserve`, Comms/Fuel/HQ sabotage multipliers, `0`-troop sector victory, and `100%` OB destruction (Phase 04).

## Phase 01 — Seeded Parish Canvas & Multi-POI Village Tracer

**Goal:** Split `OperationSession.cs` and `SimulationHost.cs`, generate a deterministic `180m × 240m` `ParishBlueprint` (`OperationState.Parish = Some ...`, `MaxDays = 14`), and assemble roads, BUA closed shells/hedges, `WoodlandBase`, and namespaced `Farmstead` + `RoadsideRelay` POIs under one unified `NavigationRegion3D`.

**Works after this phase:** Launch a 14-day Parish campaign from `HideoutScreen`, climb out of the woodland hatch onto a consistent seeded village-and-lanes map whose buildings and roads stay frozen across sorties, and pathfind/fight/extract across both POIs without breaking legacy `Operation.createNew()` tests.

**Not in this phase:** Pre-filled Day-1 town fog, hidden occupation prop gating, `FieldStashes`, `ScavengeCottageChunk`, `RussianGarrisonPoiChunk`, `8`-man QRF, or `GarrisonReserve` attrition.

**Depends on:** nothing

## Phase 02 — Pre-War Town Fog, Occupation Recce & Field Stashes

**Goal:** Split `FogOfWarRenderer.cs`, pre-fill `_exploredGrid = 1.0f` on parish maps while gating `occupation_only` props/crates behind live LOS and persistent `DiscoveredOccupationIds`, persist open breaches/wrecked fixtures and Fighting-Order `FieldStashes`, and add enterable `ScavengeCottageChunk`s.

**Works after this phase:** Walk out into a visible dimmed pre-war parish to recce unknown Russian fortifications and scavenge `2–3` village cottages (remembering spotted fixed installations tomorrow), reuse previously cut wire/pried doors, and leave forward `FieldStashes` on the map when extracting in Fighting Order.

**Not in this phase:** `RussianGarrisonPoiChunk`, localised POI alert scoping, `8`-man armoured QRF waves, `28`-troop `GarrisonReserve` attrition, or `100%` OB bunker destruction.

**Depends on:** Phase 01

## Phase 03 — Russian Garrison Compound, Localised Alerts & 8-Man QRF

**Goal:** Split `QrfWave.fs`, author `RussianGarrisonPoiChunk.tscn` on the opposite parish fringe (`>= 150m` from `WoodlandBase`), scope gunfire/blast alerts locally by distance, and march `8`-man body-armoured QRF waves (`MaxLivingActiveEnemies = 20`) physically down the roads from the Garrison gate.

**Works after this phase:** Hit outlying cottages or the farmstead without psychically alerting sentries `200m` away, scout the fortified Russian Garrison across town, and face lethal `8`-man armoured QRF detachments marching physically from the Garrison gate with real geographic transit time.

**Not in this phase:** Finite `28`-troop `GarrisonReserve` depletion, Comms/Fuel/HQ sabotage multipliers, `0`-troop sector victory, or `100%` OB compromise destruction.

**Depends on:** Phase 01, Phase 02

## Phase 04 — Garrison Reserve Attrition, Sabotage Multipliers & OB Destruction

**Goal:** Wire the shared `28`-troop `GarrisonReserve`, Comms (`+35s` delay) / Fuel (`8 → 4`, slower) / Garrison HQ (`-10` reserve) sabotage modifiers, `0`-troop sector victory, overnight vs. hot-extraction `100%` OB bunker blow-up, and `HideoutScreen` parish intel and lethal compromise warnings.

**Works after this phase:** Play the complete 14-day Slice 2D parish tour—bleed a Day-1-suicidal garrison down through recce, forward stashes, Comms/Fuel/HQ sabotage, and ambushes until `0` remaining troops wins the sector, or lose the OB and its stockpile at `100%` compromise.

**Not in this phase:** Godot `EditorPlugin` UI (`ISS-7`), walkable BUA shell interiors, Slice 5 day/night/NVG/thermals, or Slice 3–4 multi-district OS travel and grey-man crowds.

**Depends on:** Phase 01, Phase 02, Phase 03

## Phase 05 — Multi-Sortie Nights, Full-Moon Lighting & Dawn Clock

**Goal:** Decouple Parish sorties from forced `Day + 1` advancement so the squad can launch multiple sorties in one night (`22:00` onward), scale all LOS and detection ranges upward as dawn rises (`05:30–06:30`), render full-moon night lighting that brightens smoothly into dawn, and display the live clock in both `TacticalHud` and `HideoutScreen`.

**Works after this phase:** Step out of the woodland OB hatch under cool full-moon lighting at `22:00`, run a quick recce or loot haul, return to the OB on the same night to drop supplies and re-kit, and launch a second sortie before dawn breaks—watching the live clock tick in the HUD and hideout while rising pre-dawn light stretches both squad fog-of-war and Russian patrol detection ranges until you choose to bed down and advance the day.

**Not in this phase:** NVGs, thermals, daytime civilian crowds, artificial mission-fail dawn timers, or changes to legacy non-Parish `Operation.createNew()` day-advance rules.

**Depends on:** Phase 01, Phase 02, Phase 03, Phase 04
