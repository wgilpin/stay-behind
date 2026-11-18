# Phase 04 — Delay-Fuzed PE8 & Silent Thermite Sabotage

**Goal:** Replace single-mode instant-QRF relay rigging with two-mode sabotage driven from soldier loadouts: exterior `DelayPe8` ghost timers and interior `SilentThermite` silent burns on breached relay cabinets, generators, and patrol vehicles.

## Scope

- **Core (F#):** new `SabotageFixtures.fs` (after `AmbushClaymores.fs`) owns PE8 plant, 60 s ghost timer, thermite plant, 8 s burn, spotted check, and generator/vehicle QRF degradation. `Loadout.fs` gains `pe8` and `thermite` kit keys in `isPositionedKitKey`. `Domain.fs` gains `SimEvent` cases. The legacy `Interact` relay rig (`RiggingRelay`, instant QRF) is replaced; `IsRelayRigged` stays as the field name and now means "relay sabotaged".
- **Raid fold:** `OperationRaidFold.fs` (714 lines, over cap) is split first, then resolves an armed PE8 off-map (victory plus post-blast Parish Alert) and a silent thermite win (no alert).
- **Bridge (C#):** `Interop` DTO and mapping, `CommandController` PE8/thermite targeting, `TacticalHud` kit bar and relay objective text, presenter and audio cues, reflection tests.
- **Scenes:** `RoadsideRelayPoiChunk.tscn` and `FarmsteadPoiChunk.tscn` gain sabotage fixture anchors and props; headless Godot check.
- **Squad group selection & orders (`ISS-6`):** `SquadFormation.fs` computes staggered group move offsets, while `CommandController.GroupSelection.cs`, `ActorPresenter.Selection.cs`, and `TacticalHud.GroupSelection.cs` (`TacticalHud.tscn`) add `Tab` / `SelectAllSquadButton` whole-squad selection, `Shift+LMB` multi-select toggle, multi-ring highlights, HUD group summary, and group `Move` / `AttackTarget` / stance / sprint dispatch.

## Done criteria

- **DC-1** — A living soldier with `DelayPe8Charges ≥ 1` who sends `UseKitItemAt "pe8"` within 3 m of an `Intact` `ExteriorPe8Target` loses one charge and the fixture becomes `DelayArmed 60 s`. A `PE8_ARMED` event is emitted. No QRF countdown and no alert starts. Out-of-range, zero-charge, dead, interior-fixture and already-armed attempts change nothing. `PlayerCommandKind` still has 16 cases.
- **DC-2** — An armed PE8 fixture counts down in `Simulation.step`. If the squad is still in the raid at 0 s the fixture becomes `DestroyedBlast`, a loud `FIXTURE_DESTROYED` event is emitted, and the QRF countdown starts.
- **DC-3** — Arming the relay mast (`relay-mast-pe8`) sets `IsRelayRigged` and fires no `QrfTriggered` that step. Interacting with the `relay-comms` node no longer rigs the relay or triggers QRF.
- **DC-4** — A living soldier with `ThermiteCharges ≥ 1` who sends `UseKitItemAt "thermite"` within 3 m of an `Intact` `InteriorThermiteTarget` loses one charge and the fixture becomes `BurningThermite 8 s`, then `DestroyedSilent`. No loud event, no QRF and no alert result. Exterior fixtures are rejected.
- **DC-5** — A patrol member with line of sight (`SensorSnapshot.Sightlines`, smoke-masked) to a burning or silently destroyed fixture goes `Investigating` and starts the delayed QRF radio call. With no line of sight, nothing happens.
- **DC-6** — Destroying a site generator or patrol vehicle fixture silently extends the QRF countdown and wave arrival time by 50 % for the rest of the raid.
- **DC-7** — Extracting with an armed relay-mast PE8 (or a destroyed relay rack) ends the campaign in `OperationVictory` without an in-raid QRF fight. The PE8 path adds the post-blast Parish Alert bonus. The silent thermite path adds none. A wiped squad never wins.
- **DC-8** — The snapshot exposes fixture state and timers and per-soldier charges. The kit bar shows `PE8` and `THERMITE` buttons that enter targeting and dispatch `UseKitItemAt`. The relay objective text reflects both modes. `SimEventKind` appends `26..28` after `ClaymoreDetonated = 25`. Presenters and audio add cues without `BoxMesh`.
- **DC-9** — The upgraded Roadside Relay chunk has a mast PE8 fixture, a relay rack thermite fixture behind the backroom door, and a generator fixture. The Farmstead chunk has a patrol vehicle fixture. The assembled raid map definition lists them with the right `TacticalFixtureKind`, and a headless Godot check loads both chunks.
- **DC-10** — Manual playtest: plant PE8 on the relay mast and extract, then plant thermite on the relay rack and generator and extract. The checks are in `test-plan.md`.
- **DC-11** — Pressing `Tab` (`select_all_squad`) or clicking `SelectAllSquadButton` selects all living squadmates (`Shift+LMB` toggles individual squadmates, plain `LMB` selects one, `Esc` / empty-ground `LMB` clears all), renders `SelectionRing` and roster highlights (`>`) across all selected living soldiers, shows a `SQUAD SELECTED` card with `SelectedKitBar` hidden when 2+ soldiers are selected, and dispatches staggered group `MoveSoldier` formation offsets on terrain right-click (plus group `AttackTarget`, nearest-operator `Revive`/`Interact`, and group `C`/`X`/`Shift` stance/sprint) while keeping `PlayerCommandKind` at 16 cases.

## Not in this phase

Changes to smoke grenades or Claymore mines (Phase 05). Regional map, dogs, cameras, floodlights, night vision, thermal. New `PlayerCommandKind` values.

## Epics

1. `epic-01-pe8-ghost-timer-core.md` — branch `epic-01-pe8-ghost-timer-core`. Splits the Interop event types out, adds the `pe8` key, ghost timer, blast, and the relay-rig replacement.
2. `epic-02-silent-thermite-core.md` — branch `epic-02-silent-thermite-core`. Thermite burn, spotted rule, generator and vehicle QRF degradation.
3. `epic-03-offmap-resolution-fold.md` — branch `epic-03-offmap-resolution-fold`. Splits `OperationRaidFold.fs`, resolves victory and post-blast alert off-map.
4. `epic-04-sabotage-bridge-hud.md` — branch `epic-04-sabotage-bridge-hud`. Interop DTO, kit bar, targeting, relay text, presenters, audio.
5. `epic-05-sabotage-fixture-scenes.md` — branch `epic-05-sabotage-fixture-scenes`. Chunk scene authoring and headless check. Independent of epics 03 and 04; needs epic 01 only for fixture IDs.
6. `epic-06-whole-squad-selection.md` — branch `epic-06-whole-squad-selection`. Whole-squad and multi-soldier selection (`ISS-6`), multi-ring presentation, HUD group summary, and staggered formation group `Move` / `AttackTarget` orders. Independent of epic 05.

## Risks

- `SimulationCommands.fs` (619), `InteropSimulationDtos.fs` (633), `InteropSnapshotMapping.fs` (611), `OperationRaidFold.fs` (714), `CommandController.RaycastAndSelection.cs` (586) are at or over the cap. Epic 01 and 03 split them first. No epic grows an over-cap file.
- `Simulation.fs` (591) and `QrfWave.fs` (591) are near the cap. Edits there stay under about 8 lines each; the logic lives in `SabotageFixtures.fs`.
- Replacing the relay rig changes assertions in `CommsRelayFinaleTests`, `GrenadesAndFinaleTests`, `StitchedRuralRoutesTests`, `CorridorQrfVerificationTests`, `BreachSensorsAndHudTests`. Epic 01 updates them deliberately.
- Existing `SimEvent` pattern matches fail under `TreatWarningsAsErrors` when a case is added. Fix every match.
