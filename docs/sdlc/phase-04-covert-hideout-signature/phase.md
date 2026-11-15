# Phase 04 — Covert Hideout Signature and Relocation

**Goal:** Deliver the "Survival vs. Signature" shelter loop with cold-and-dark rest, fuel-burning stove and charger tasks, 1–2 day medical healing, radio forecasts, relocation, and `100%`-compromise bug-outs.

## Scope

Extends `Logistics.fs`, `Operation.fs`, and `Interop.fs` with persistent wet/cold `Readiness` weather exposure and `DroneCharge` carryover across raids, configurable daily hideout plans (`StepHideoutDay`: Cold & Dark vs. fuel-burning `CookHotMeal`, `DryKit`, `ChargeDrone`, 1–2 day `Meds` medical rest past `25%` `RevivedCap`, and `RadioListen` / `RadioTransmit` forecasts), carry-limited voluntary relocation (`RelocateHideout`), and automatic `100%`-compromise forced midnight bug-outs; and upgrades `OperationSession.cs`, `HideoutScreen.tscn`, and `HideoutScreenController.cs` with interactive prep toggles, live fuel/signature previews, medical/radio controls, relocation carry warnings, and bug-out alert banners.

## Done criteria

1. **DC-1** — Raid weather exposure (`Rain`, `Snow`, `Fog`) and end-of-raid drone battery (`DroneCharge`) persist through `Operation.resolveRaid` into `Operation.beginRaid`, and resting Cold & Dark (`0` active signature tasks) emits `+0%` `HideoutCompromise` while leaving wet kit wet, flat drone batteries flat, and living soldiers' `Hp` and `RevivedCap` unchanged. *(Epic 01)*
2. **DC-2** — Executing hideout stove and charger tasks (`CookHotMeal`, `DryKit`, `ChargeDrone`) via `StepHideoutDay` spends required `Fuel` (and `Rations` for hot meals), restores squad stamina (`Food = 1.0`, `Hydration = 1.0`), accuracy (`Dryness = 1.0`, `Warmth = 1.0`), and `DroneCharge = 1.0` for the next raid, raises `HideoutCompromise`, and updates live resource/signature previews and readiness readouts on `HideoutScreen`. *(Epic 01)*
3. **DC-3** — Assigning wounded or `25%`-revived-capped living squadmates to medical rest spends `1` `Meds` per treated soldier per day (`+0%` signature) to heal past `25%` HP to `100/100` over `1–2` days (`25/25 -> 65/65` after Day 1, `100/100` after Day 2), wired through per-soldier treatment controls on `HideoutScreen`. *(Epic 02)*
4. **DC-4** — Running `RadioListen` (`+0%` signature) previews next-day `Weather` on `HideoutScreen`, while `RadioTransmit` adds `+20%` RF `HideoutCompromise` to reveal both next-day `Weather` and detailed patrol strength, goal, durability, and QRF window intel (`HasRadioWeatherIntel` / `HasRadioPatrolIntel`). *(Epic 02)*
5. **DC-5** — Invoking `RelocateHideout` spends `1` day, resets `HideoutCompromise` to `0%`, preserves equipped rifles and personal combat ammo loads, and trims excess stockpile supplies down to squad bergen carry capacity (`4` supply bundle slots per living soldier), surfaced with a carry-limit readout on `HideoutScreen`. *(Epic 03)*
6. **DC-6** — Pushing `HideoutCompromise` to `>= 100%` (via hideout tasks or post-raid escalation) triggers an immediate forced midnight bug-out: forfeiting uncarried bulk `Fuel`, `Rations`, spare `5.45mm` rifles, and excess stores down to Fighting-Order pockets (`1` light unit + `30` rounds per living soldier), resetting `DroneCharge` to `0%`, leaving living squadmates cold, wet, and hungry (penalizing next-raid max stamina and accuracy), resetting `HideoutCompromise` to `15%`, and displaying the `MIDNIGHT BUG-OUT` banner on `HideoutScreen`. *(Epic 03)*
7. **DC-7** — Launching `godot --path src/StayBehind` verifies wet-kit/flat-drone raid carryover, stove/charger fuel-vs.-signature prep, 2-day medical healing past `25%` HP, radio forecasts, carry-limited relocation, and a `100%`-compromise midnight bug-out—while keeping `RestDayColdAndDark()` and all existing Slice 1 and Phase 01–03 suites green. *(Epic 01, Epic 02, Epic 03)*

## Not in this phase

`RoadsideRelay.tscn` map authoring, split site loot tables, demolition parts/codes, or comms relay rigging and operation victory.

## Epics

1. `epic-01-stove-charger-signature.md` — Add raid weather kit-soaking & persistent `DroneCharge`, Cold-and-Dark vs. fuel-burning `CookHotMeal` / `DryKit` / `ChargeDrone` day plans, and `HideoutScreen` stove/charger toggles + signature preview (`DC-1`, `DC-2`, `DC-7`).
2. `epic-02-medical-healing-and-radio.md` — Add 1–2 day `Meds`-driven healing past `25%` `RevivedCap` (`MedicalRestDays`) and passive `RadioListen` vs. RF-signature `RadioTransmit` forecasts on `Operation` and `HideoutScreen` (`DC-3`, `DC-4`, `DC-7`).
3. `epic-03-relocation-and-bugout.md` — Add carry-limited voluntary `RelocateHideout` and `100%`-compromise forced midnight bug-out penalties + `BugOutBanner` on `Operation` and `HideoutScreen` (`DC-5`, `DC-6`, `DC-7`).

Independence: Epics run sequentially (`epic-01` → `epic-02` → `epic-03`) because `epic-01` establishes `HideoutDayPlan` and `Interop.StepHideoutDay` / `HideoutScreen` prep controls, `epic-02` extends `HideoutDayPlan` with medical assignments and radio modes, and `epic-03` hooks `>= 100%` forced bug-out resolution across all `StepHideoutDay` and `ResolveRaid` compromise increases alongside voluntary relocation.

## Risks

- **`HideoutScreenTests` node & `RestDayColdAndDark` invariants:** Phase 01's `HideoutScreenTests` asserts exact node names (`DayHeaderLabel`, `RosterRow0`..`3`, `FirstAidLabel`, `TargetSiteLabel`, `WeatherLabel`, `RestDayButton` with `"REST DAY (COLD & DARK)"`, `LaunchRaidButton`, `OperationFailedBanner`, `NewOperationButton`) and asserts `RestDayColdAndDark()` preserves `Hp = 100, RevivedCap = 100` across Days `1..7`. Keep `RestDayButton` wired as a one-click Cold & Dark shortcut and ensure Cold & Dark rest never alters `Hp` or `RevivedCap`.
- **Order of operations on `100%` bug-out vs. `MaxDays` defeat:** When a day step or raid return exceeds `MaxDays` (`Day > MaxDays`) or wipes the squad, `OperationDefeat` must still win cleanly; when `Day <= MaxDays` and `HideoutCompromise >= 100`, apply the midnight bug-out penalty deterministically so the player wakes up on the new day cold, exhausted, and stripped to Fighting-Order stores.
- **Raw `.fs` purity check:** Keep `"GodotSharp"` and `"open Godot"` completely absent from all `src/StayBehind.Core/*.fs` files (including comments).
