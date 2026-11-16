# Phases — Stay-Behind UK (Slice 2A)

Slice 2A builds vertically from an end-to-end campaign tracer connecting the 2D `HideoutScreen` to `FarmsteadSlice1` with open bergen extraction and persistent squad carryover (Phase 01), into tactical scavenging, bergen bulk hauling, and `5.56mm` → `5.45mm` calibre scarcity (Phase 02), then adds broken-patrol runners, `ParishAlert` escalation, and the `QRF = 0:00` Fighting-Order scatter timer (Phase 03), layers the full "Survival vs. Signature" covert hideout prep and compromise/relocation loop (Phase 04), and closes the 5–7 day operation with the hand-authored `RoadsideRelay` pharmacy/relay map and demolition finale (Phase 05).

## Phase 01 — Campaign Loop and Open Extraction Tracer

**Goal:** Prove the `OperationState` ↔ `OperationSession` ↔ `HideoutScreen` ↔ `FarmsteadSlice1` seam end-to-end with always-open bergen extraction and persistent day/HP/permadeath carryover.

**Works after this phase:** Boot into the 2D `HideoutScreen` on Day 1 of 7, launch a raid on `FarmsteadSlice1`, extract at cached bergens at any time without requiring a full patrol wipe, and return to Day 2 with persistent HP, `25%` revived caps, and permanent death for unrevived `0`-HP casualties—while direct `FarmsteadSlice1` standalone runs keep working.

**Not in this phase:** Container/corpse looting, calibre ammo tracking, map-edge retreats, patrol runners, QRF timers, hideout signature tasks, or `RoadsideRelay.tscn`.

**Depends on:** nothing

## Phase 02 — Scavenging, Bergens, and Calibre Scarcity

**Goal:** Add timed container and corpse looting, Fighting-Order 1-pocket vs. bergen bulk hauling, map-edge emergency retreats, and finite `5.56mm` → captured `5.45mm` rifle/ammo logistics.

**Works after this phase:** Search `FarmsteadSlice1` containers (temporarily seeded with mixed `Rations`, `Fuel`, `Meds`, and `Batteries`) and downed Russian bodies on timed bars, pack bulk haul into worn or cached bergens (or 1 light item in Fighting Order), retreat off the map edge in Fighting Order at the cost of cached bergens, and swap squadmates onto captured `5.45mm` rifles on `HideoutScreen` as `5.56mm` runs dry.

**Not in this phase:** Broken-patrol off-map runners, `ParishAlert`, `QRF` countdown scatter, hideout stove/charger/medical/radio tasks, or `RoadsideRelay.tscn`.

**Depends on:** Phase 01

## Phase 03 — Patrol Runners, Parish Alert, and QRF Scatter

**Goal:** Escalate campaign pressure on loud or messy raids with broken-patrol off-map runners, `ParishAlert` patrol scaling, and a visible `QRF` timer that scatters slow squads in Fighting Order at `0:00`.

**Works after this phase:** Trigger a `~90–120s` QRF HUD countdown on loud contact, stop broken patrol survivors before they flee off-map via `PatrolRetreatExit` (`RunnerEscaped`) to spike `ParishAlert` and `HideoutCompromise`, face tougher patrols at higher `ParishAlert`, and suffer immediate Fighting-Order scatter (forfeiting cached bergens, bulk loot, and `0`-HP downed teammates) when `QRF` hits `0:00`.

**Not in this phase:** Hideout stove, battery charger, medical healing, radio forecasts, voluntary relocation, `100%` bug-outs, or `RoadsideRelay.tscn`.

**Depends on:** Phase 01, Phase 02

## Phase 04 — Covert Hideout Signature and Relocation

**Goal:** Deliver the "Survival vs. Signature" shelter loop with cold-and-dark rest, fuel-burning stove and charger tasks, 1–2 day medical healing, radio forecasts, relocation, and `100%`-compromise bug-outs.

**Works after this phase:** Spend scavenged `Fuel`, `Rations`, and `Meds` between raids to cook hot stamina buffs, dry soaked kit for accuracy, recharge drone batteries, heal wounded fighters past `25%` HP over 1–2 days, and preview weather/patrols—relocating within carry limits before rising `HideoutCompromise` hits `100%` and forces an exhausting midnight bug-out.

**Not in this phase:** `RoadsideRelay.tscn` map authoring, split site loot tables, demolition parts/codes, or comms relay rigging and operation victory.

**Depends on:** Phase 01, Phase 02, Phase 03

## Phase 05 — Roadside Pharmacy and Comms Relay Finale

**Goal:** Author `RoadsideRelay.tscn`, split site loot pools across both maps, and wire demolition parts/codes plus comms relay rigging to complete the 5–7 day operation win/loss arc.

**Works after this phase:** Raid either `FarmsteadSlice1` (food/fuel/codes) or `RoadsideRelay.tscn` (cutaway pharmacy meds/batteries and fenced comms relay with `>= 2.35m` navmesh-safe doorways), collect demolition parts and recognition codes across raids, rig the comms relay (starting the QRF timer immediately), and extract at cached bergens before `0:00` to win Slice 2A.

**Not in this phase:** Stitched terrain chunks, regional OS map, cell seeding, civilian stealth, EW jammers, night/thermals, grenades, or disk save files.

**Depends on:** Phase 01, Phase 02, Phase 03, Phase 04
