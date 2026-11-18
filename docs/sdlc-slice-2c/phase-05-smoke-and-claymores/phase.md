# Phase 05 — Visual Smoke & Claymore Ambush Ordnance

**Goal:** Add visual break-contact smoke grenades (masking `SensorSnapshot.Sightlines` in F# and clearing C# pursuit holds) and emplaced command/tripwire Claymores (`60°` directional shrapnel/suppression cones) with VFX and audio cues.

> Built before Phase 04 (two-mode sabotage). Phase 05 takes `SimEventKind` values from `22` upward; Phase 04 appends its PE8/thermite events after the last Phase 05 value.

## Scope

- Pure F# `AmbushOrdnance.fs` (new): `ActiveSmokeCloud` throw/fuse/dissipate, the sightline mask applied once at the top of `Simulation.step`, `ClaymoreTriggerMode` + `EmplacedClaymore` emplacement, arming, tripwire and clacker triggers, and the `60°` / `14m` cone resolution. New `SimEvent` cases, `SimulationState.ActiveSmokeClouds` / `EmplacedClaymores` / id counters, and in-raid decrements of `SoldierLoadout.SmokeGrenades` / `ClaymoreMines` (persisted by the existing raid fold).
- Kit-item key parsing in `Loadout.fs` widened from `weapon:*` to `smoke`, `claymore:tripwire`, `claymore:command`, `claymore:detonate`, leaving room for Phase 04's PE8/thermite keys.
- Thin bridge: a positioned `PlayerCommandDto.UseKitItemAt(actorId, itemKey, target)` factory (`PlayerCommandKind` stays at `16` cases), `ActiveSmokeCloudDto` / `EmplacedClaymoreDto` snapshot arrays, and `SimEventKind` cases `22+`, kept in a new `InteropOrdnanceDtos.fs` where possible.
- C#: `SpatialSensorService.Sightlines.cs` pursuit-hold clear through smoke; kit bar `SMOKE` / `CLAY TRIP` / `CLAY CMD` / `CLACKER` buttons (`TacticalHud.KitBar.cs`, `TacticalHud.tscn`); generalised ordnance world-targeting in `CommandController.Grenades.cs` / `CommandController.KitActions.cs`; `ActorPresenter.CovertOrdnance.cs` (new) smoke and Claymore visuals; procedural `byte[]` cues in `CombatAudioPresenter.CovertCues.cs`.

## Done criteria

- **DC-1** — A living soldier whose `Loadout.SmokeGrenades >= 1` given `UseKitItemAt(actorId, "smoke", target)` within `16m` holds position, emits `SmokeThrown`, loses one smoke grenade, and after a `1.0s` fuse spawns an `ActiveSmokeCloud` (`5.5m` radius) that lasts `14s`, then emits `SmokeDissipated` and is removed. Out-of-range, zero-count, or dead throwers change nothing. `PlayerCommandKind` keeps `16` cases, and the decrement survives the raid fold.
- **DC-2** — While a cloud is active, every sightline whose horizontal (XZ) segment between two known positions (soldiers, patrol members, the `drone` observer, corpse nodes) crosses the cloud circle reports no LOS before soldier combat, patrol detection, drone spotting, corpse discovery, and `BaseExposure` checks run. When the cloud dissipates, the sightlines return. A patrol that would have spotted a soldier through the cloud does not spot them.
- **DC-3** — `SimulationSnapshotDto` exposes active smoke clouds, and `SpatialSensorService` drops (and does not re-grant) a patrol's `4.0s` pursuit hold on a soldier when the patrol→soldier segment crosses an active cloud.
- **DC-4** — A living soldier whose `Loadout.ClaymoreMines >= 1` given `UseKitItemAt(actorId, "claymore:tripwire" | "claymore:command", target)` within `3.0m` emplaces a Claymore at `target`, facing from the soldier toward `target`, loses one mine, emits `ClaymoreEmplaced`, and the mine arms after `1.5s`. Out-of-range, zero-count, or dead emplacers change nothing.
- **DC-5** — An armed `Tripwire` Claymore detonates when any patrol or QRF member comes within `5m`. `UseKitItem(actorId, "claymore:detonate")` from a living owner detonates every armed `Command` Claymore that owner placed and ignores tripwire, unarmed, and other soldiers' mines. Each detonation emits `ClaymoreDetonated` and removes the mine.
- **DC-6** — A detonation kills (`100` damage) every actor inside the `60°` forward arc within `8m`, deals `60` damage and pins actors inside the arc between `8m` and `14m`, leaves actors outside the arc or beyond `14m` untouched (friendly soldiers included), and raises the same loud alert and QRF trigger as a frag `GrenadeDetonated`.
- **DC-7** — Selecting a soldier who carries smoke or Claymores shows `SMOKE xN`, `CLAY TRIP`, `CLAY CMD` kit buttons (`mouse_filter = 0`), and a `CLACKER` button only when they own an armed command mine. Smoke and Claymore buttons enter world-targeting (`16m` / `3m` range, out-of-range slash cursor as in `ISS-5`). A left-click in range dispatches `UseKitItemAt`, `CLACKER` dispatches `UseKitItem(actorId, "claymore:detonate")` at once, and right-click / `Esc` cancels. The `G` key behaviour from `ISS-2` is unchanged.
- **DC-8** — `ActorPresenter.CovertOrdnance.cs` renders each smoke cloud as a soft volume sized to its radius that fades out on dissipation, each emplaced Claymore as a small facing-oriented mesh (plus a tripwire line in `Tripwire` mode), and a directional flash on detonation. `CombatAudioPresenter.CovertCues.cs` returns `byte[]` cues `"sfx_smoke_pop"`, `"sfx_claymore_arm"`, `"sfx_claymore_blast"` mapped to the new events. Zero `BoxMesh`, and partial counts stay `3` / `2`.
- **DC-9** — In the desktop game on a stitched `Farmstead` raid, a player can throw smoke between a pursuing patrol and the squad and see the patrol lose track, emplace a tripwire Claymore on the withdrawal lane and see a pursuer trigger it, and fire a command Claymore with the clacker.

## Not in this phase

- Delay-fuzed PE8 ghost timers and silent thermite burns (Phase 04, built after this phase).
- Physics (Jolt) smoke colliders, wind drift, thermal sightlines through smoke, and enemy use of smoke or Claymores.
- Claymore pickup/recovery after emplacement, and anti-armour effects.
- Line-of-sight occlusion of Claymore shrapnel by walls (the cone is geometric only).

## Epics

- `epic-01-smoke-sightline-tracer.md` — Smoke from kit-bar click to F# sightline mask and C# pursuit-hold clear: `AmbushOrdnance.fs` smoke, `UseKitItemAt`, smoke DTOs/events, `SMOKE` button + targeting.
- `epic-02-claymore-core-bridge.md` — F# Claymore emplacement, arming, tripwire/clacker triggers, cone damage, loud alert + QRF, and the Claymore DTOs/events.
- `epic-03-claymore-kit-targeting.md` — `CLAY TRIP` / `CLAY CMD` / `CLACKER` kit buttons and `3m` Claymore world-targeting.
- `epic-04-ordnance-vfx-audio.md` — Smoke cloud and Claymore visuals in `ActorPresenter.CovertOrdnance.cs`, procedural smoke/Claymore cues, and the manual desktop playtest.

Build order: 01 → 02 → then 03 and 04 are independent of each other (either can go first).

## Risks

- **Over-cap files (AGENTS.md 400 / 600):** `SimulationCommands.fs` (618), `InteropSimulationDtos.fs` (622), `SpatialSensorService.cs` (725), `ActorPresenter.cs` (710), `CommandController.cs` (683), `CombatAudioPresenter.cs` (684), `SimulationHost.cs` (642) are already over the hard cap. Put new logic in new files (`AmbushOrdnance.fs`, `InteropOrdnanceDtos.fs`, `ActorPresenter.CovertOrdnance.cs`) and existing partials under 400. Any file over 600 that must change gets a cohesive split first (check tests that read exact `.cs` paths). No touched file ends above 600 lines.
- **`SimulationSnapshotDto` overload chain (~22 `new(...)` overloads):** Adding two arrays means one more overload. Keep the prior overloads intact so reflection tests that build snapshots still bind.
- **No ambiguous reflection overloads:** Name the positioned factory `UseKitItemAt` rather than overloading `UseKitItem`.
- **Mask needs positions:** `SightlineSample` carries no positions. Pairs whose ids cannot be resolved to a position stay unmasked. Clouds created this tick mask from the next tick.
- **Phase 04 ordering:** Phase 04 must append its `SimEventKind` values after Phase 05's and add its kit keys to the same parser.
