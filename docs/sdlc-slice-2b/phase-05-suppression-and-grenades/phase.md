# Phase 05 — Suppression & Grenades

**Goal:** Split `AmbienceAndUiAudioPresenter.cs` (`< 750` lines), add pure-F# `Suppression.fs` and `Grenades.fs`, and widen `PlayerCommandKind` (`14 → 15` for `ThrowGrenade`) with HUD, VFX, and audio cues.

## Scope

Decomposes `AmbienceAndUiAudioPresenter.cs` (`1,440` lines—the final `> 750`-line file in the repo) into cohesive `< 750`-line `partial` files; adds pure-F# `Suppression.fs` (`0.0..1.0` suppression gauge and `>= 0.70` pinning on soldiers and patrol/QRF units, degrading aim/speed, halting pinned AI advances/fire, and surfacing `[SUPP]` / `[PINNED]` on HUD and 3D labels); and adds `Grenades.fs` (`ActiveGrenade` flight/fuse, `5.5m` cover-mitigated shrapnel blast, `9.5m` heavy blast suppression, finite campaign/scavenged grenade stock) bundled with the `PlayerCommandKind` `14 → 15` (`ThrowGrenade = 14`) widening across `CommandController` (`G` targeting mode), parabolic 3D projectile/explosion VFX (`ActorPresenter.Grenades.cs`), `CombatAudioPresenter` (`sfx_grenade_explode.wav`), `AmbienceAndUiAudioPresenter`, `TacticalHud`, `HideoutScreen`, and contract tests.

## Done criteria

1. **DC-1** — `AmbienceAndUiAudioPresenter.cs` (`1,440` lines) is split into `< 750`-line `partial` files preserving 100% of `AmbienceAndUiSfxTests` source-scan and reflection contracts, bringing every `.cs` file under `src/StayBehind/Scripts/` and every `.fs` file under `src/StayBehind.Core/` strictly `< 750` lines. *(Epic 01)*
2. **DC-2** — `Suppression.fs` computes deterministic `Suppression` (`0.0..1.0`) and `IsPinned` (`>= 0.70`) on `SoldierState` and `PatrolMemberState` from direct and `4.5m`-splash `ShotFired` events (mitigated by `CoverGrade`) with cover-scaled decay and zero `DeterministicRng` consumption—degrading suppressed (`>= 0.35`) accuracy and move speed, pinning (`>= 0.70`) patrol/QRF AI into cover while halting offensive movement and return fire, blocking pinned player sprint/interactions, and displaying `[SUPP]` / `[PINNED]` on `TacticalHud` and 3D actor labels. *(Epic 02)*
3. **DC-3** — `Grenades.fs` tracks finite grenade counts (`OperationState.Grenades` defaulting to `4`, `SoldierState.Grenades`, and `SupplyKind.Grenades = 9` scavenged from corpses/containers without altering `SupplyStock` record fields), ticks `ActiveGrenade` throws (`<= 16.0m` range, `1.6s` fuse), applies cover-mitigated shrapnel damage (`5.5m` blast radius) plus heavy blast suppression (`+0.85` inside `5.5m`, tapering to `9.5m`), and triggers QRF from covert on detonation. *(Epic 03)*
4. **DC-4** — `PlayerCommandKind` widens cleanly from `14` to `15` cases (`ThrowGrenade = 14`), bundling `CommandController` `G`-key targeting + right-click throw orders, `AmbienceAndUiAudioPresenter.ResolveCommandUiCueKey` (`sfx_ui_order_attack`), `CombatAudioPresenter` 3D explosion SFX (`sfx_grenade_explode.wav`), `ActorPresenter.Grenades.cs` parabolic projectile + detonation burst VFX (zero `BoxMesh`), `TacticalHud` / `HideoutScreen` grenade readouts, and updated `15`-case contract assertions across `StayBehind.Core.Tests`. *(Epic 03)*
5. **DC-5** — On stitched `RaidHost.tscn` campaign routes (`farmstead_route.json` and `roadside_relay_route.json`), ordering `ThrowGrenade` spawns an arcing 3D grenade that detonates after `1.6s`, damages/downs enemies in cover, pins surviving QRF/patrol pursuers (`IsPinned = true`), and persists remaining/scavenged grenades across `OperationSession` hideout days. *(Epic 03)*
6. **DC-6** — Launching the desktop game and playing a stitched Slice 2B campaign raid—using sustained rifle fire and `G` grenades to clear cover and pin pursuing QRF waves down `HedgerowLane` before extracting at `WOODLAND BASE`—completes the full Slice 2B loop into `OPERATION COMPLETE — RELAY DESTROYED`. *(Epic 03)*
7. **DC-7** — Standalone `FarmsteadSlice1.tscn` and `RoadsideRelay.tscn` fallbacks, `StayBehind.Core` engine-free purity (`zero` `"Godot"` substrings), zero `BoxMesh`, zero ambiguous reflection overloads, and `< 750` lines across **every** `.fs` and `.cs` source file in `src/` remain green across the entire `StayBehind.Core.Tests` suite. *(Epic 01, Epic 02, Epic 03)*

## Not in this phase

Slice 3 regional OS map, Red/Amber/Green cell seeding, buried Churchillian caches, and autonomous national war simulation; Slice 4 grey-man towns and psych-profile dialogue; 3D walkable hideout interiors, enemy drones, EW jammers, night/thermal optics, or disk save files.

## Epics

1. `epic-01-ambience-audio-split.md` — Split `AmbienceAndUiAudioPresenter.cs` (`1,440` lines) below `750` lines via `partial` files and enforce the repo-wide `< 750`-line source ceiling (`DC-1`, `DC-7`).
2. `epic-02-pure-suppression-and-pinning.md` — Add pure-F# `Suppression.fs` (`0.0..1.0` suppression, `>= 0.70` AI cover-pinning, accuracy/move penalties) and `[SUPP]` / `[PINNED]` HUD & 3D actor readouts (`DC-2`, `DC-7`).
3. `epic-03-grenades-command-vfx-and-finale.md` — Add `Grenades.fs`, widen `PlayerCommandKind` (`14 → 15` `ThrowGrenade`), wire `G`-key targeting, 3D grenade arc/blast VFX, explosion SFX, hideout stock carryover, and end-to-end Slice 2B verification (`DC-3`, `DC-4`, `DC-5`, `DC-6`, `DC-7`).

Independence: `epic-01` and `epic-02` are independent (touching disjoint files with `PlayerCommandKind` still at `14`) and can run in either order; `epic-03` depends on both `epic-01` and `epic-02`.

## Risks

- **Single-shot return-fire regression in Slice 1 combat tests:** Keep single-rifle-shot suppression increments moderate (`~0.22..0.28` open, scaled down by cover) and leave `WeaponCooldown` unchanged on the first shot so 1-tick return-fire and cooldown assertions in `CoverCombatTests` pass unchanged while sustained fire (`3+` shots) or grenade blasts (`+0.85`) cross `PinnedThreshold = 0.70`.
- **`[<Struct>] SupplyStock` record-literal compatibility:** `HideoutRelocationBugOutTests` and `CorridorQrfVerificationTests` construct full 9-field `SupplyStock` record literals without `with`. Store campaign grenade stock on `OperationState.Grenades: int` (and `SoldierState.Grenades: int`, plus `SupplyKind.Grenades = 9` for looted bundles) rather than adding a 10th field to `SupplyStock`.
- **Tight line ceilings on `ActorPresenter.cs` (`735` lines) & `SimulationPatrol.fs` (`710` lines):** Put all 3D grenade projectile/blast rendering in a new `ActorPresenter.Grenades.cs` `partial` file and keep suppression/grenade rules inside `Suppression.fs` and `Grenades.fs` so no existing file crosses `750` lines.
