# Phase 03 — Readiness, Wounds, and Bergen Extraction

**Goal:** Complete the entry-to-extraction ground mission loop with readiness buffs, bergen caching, wound penalties, first-aid revival, and extraction.

## Scope

Extends the pure F# core (`Domain.fs`, new `Readiness.fs`, `Combat.fs`, `Ai.fs`, `Simulation.fs`, `Interop.fs`) with squad bergen encumbrance (`CarryingBergen` speed and patrol-detection penalties), `CacheBergens` pack dropping (`BergenCache = CachedAt`), `Hp / 100.0` movement speed scaling, finite-kit `ReviveAlly` first-aid revival capped at `25%` HP (`RevivedCap = 25`), decaying `Food`+`Hydration` `MaxStamina` with sprint drain/regeneration, `Warmth`+`Dryness` weapon accuracy modifiers, and post-rout `Extract` completion (`Victory(extracted, lost)`). Extends the Godot 4.7.2 C# shell (`project.godot`, `BergenStashActor.tscn`, `FarmsteadSlice1.tscn`, `SpatialSensorService.cs`, `CommandController.cs`, `SimulationHost.cs`, `ActorPresenter.cs`, `TacticalHud.tscn`, `TacticalHud.cs`) with bergen stash placement, downed-ally revival targeting, sprint/cache/extract inputs, selected-soldier readiness/stamina/kit HUD readouts, and mission extraction banners.

## Done criteria

1. **DC-1** — Stepping the headless simulation starts squad soldiers with `CarryingBergen = true` (reducing movement speed and increasing the range at which Russian patrol members can spot them), and executing `CacheBergens` drops the squad's packs at `BergenCache = CachedAt(position)` while clearing `CarryingBergen = false` across the squad so soldiers regain full unencumbered speed and stealth profile. *(Epic 01)*
2. **DC-2** — Launching `godot --path src/StayBehind` shows squadmates carrying bergens on `TacticalHud`, and pressing `B` with a living soldier selected (live or while `Spacebar` paused) spawns a visible `BergenStashActor` marker on `FarmsteadSlice1` and removes the squad's bergen speed penalty. *(Epic 01)*
3. **DC-3** — Stepping the headless simulation scales living soldier movement distance linearly by `Hp / 100.0`, navigates a living soldier ordered with `ReviveAlly` along `NavSteer` to a `0` HP squadmate, consumes one squad first-aid kit to restore that casualty to `25` HP with `RevivedCap = 25` (clamping HP at `25`), and ignores revival orders when `FirstAidKits = 0` or the target already has `Hp > 0`. *(Epic 02)*
4. **DC-4** — In `godot --path src/StayBehind`, wounded soldiers visibly move slower in proportion to remaining HP, right-clicking a downed (`0` HP) squadmate with a selected living teammate walks the rescuer over to revive them to `25/25` HP while decrementing the HUD first-aid kit count, and the revived soldier can be selected again and limps at quarter speed. *(Epic 02)*
5. **DC-5** — Stepping the headless simulation decays `Food` and `Hydration` over elapsed time to lower `MaxStamina` (clamping `Stamina <= MaxStamina`), boosts movement speed while draining `Stamina` when a moving soldier sprints (auto-stopping sprint at `0` stamina and regenerating stamina when not sprinting), and multiplies soldier weapon hit probability by `Warmth` and `Dryness` without reducing HP. *(Epic 03)*
6. **DC-6** — In `godot --path src/StayBehind`, toggling sprint (`Shift`) on a selected soldier visibly increases movement speed while draining their HUD stamina bar down to `0`, `MaxStamina` shrinks gradually as `Food` and `Hydration` fade, and `TacticalHud` displays the selected soldier's HP/cap, stamina/max-stamina, readiness accuracy modifier, bergen status, and remaining first-aid kits. *(Epic 03)*
7. **DC-7** — Stepping the headless simulation rejects `Extract` orders before bergens are cached or before `IsPatrolRouted` is true, navigates living soldiers ordered to `Extract` toward `CachedAt` once the patrol is routed, and transitions `Outcome` to `Victory(extracted, lost)` (emitting `SquadExtracted` once) when all living (`Hp > 0`) squadmates reach extraction range of `CachedAt`, recording any unrevived `0` HP teammates in `lost`. *(Epic 04)*
8. **DC-8** — Playing a complete ground run in `godot --path src/StayBehind` lets the player cache bergens, break the Russian patrol (>50% casualties), right-click `BergenStashActor` (or press `E`) to rally surviving squadmates to the stash, and finish the run with a `MISSION COMPLETE — EXTRACTED` banner on `TacticalHud` showing extracted and lost counts. *(Epic 04)*

## Not in this phase

Quadcopter recon drone (`PilotDrone` / `HoverLocked`), weather sightline and drone limits (`Rain | Fog | Snow`), electronic warfare, calibre-specific ammo, and low-poly `.glb` / rigged animation / shader replacements (Phases 05–07).

## Epics

1. `epic-01-bergen-caching.md` — Seed `CarryingBergen` speed/stealth penalties, implement `CacheBergens` (`CachedAt`), and spawn `BergenStashActor` on `FarmsteadSlice1` (`DC-1`, `DC-2`).
2. `epic-02-wounds-and-revival.md` — Scale movement speed linearly by `Hp / 100.0` and add finite-kit right-click `ReviveAlly` first-aid revival capped at `25%` HP (`DC-3`, `DC-4`).
3. `epic-03-readiness-and-sprint.md` — Add `Readiness.fs` decaying `Food`+`Hydration` `MaxStamina`, `Shift` sprint drain/regen, `Warmth`+`Dryness` accuracy modifiers, and selected-soldier HUD readouts (`DC-5`, `DC-6`).
4. `epic-04-extraction-and-victory.md` — Unlock post-rout `Extract` rally at `CachedAt`, resolve `Victory(extracted, lost)` leaving unrevived `0` HP casualties behind, and display the extraction completion banner (`DC-7`, `DC-8`).

Independence: Once `epic-01-bergen-caching.md` is merged, `epic-02-wounds-and-revival.md` and `epic-03-readiness-and-sprint.md` are independent and can be built in either order. `epic-04-extraction-and-victory.md` depends on `epic-01-bergen-caching.md` and `epic-02-wounds-and-revival.md`.

## Risks

- **Downed-ally raycast vs enemy selection:** `ActorPresenter.cs` currently disables `SelectionBody/CollisionShape3D` on all `0` HP actors. In `Epic 02`, friendly `SoldierActor` colliders must stay enabled when downed so right-click `ReviveAlly` raycasts hit `0` HP teammates, while `CommandController.HandleLeftClickAt` continues rejecting left-click selection on `0` HP soldiers.
- **Backwards-compatible `Interop.fs` contracts:** New snapshot fields (`HpRatio`, `RevivedCap`, `CarryingBergen`, `Stamina`, `MaxStamina`, `BergenCache`, `Victory` lists) must keep existing Phase 01/02 scenario helpers compiling and expose everything Phases 05–07 presenters need without touching `Interop.fs` later.
