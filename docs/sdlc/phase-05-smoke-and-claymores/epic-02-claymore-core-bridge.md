# Epic 02 — Claymore Core & Bridge

**Phase:** 05 Visual Smoke & Claymore Ambush Ordnance
**Goal:** Add F# Claymore emplacement, arming, tripwire and clacker triggers, and `60°` cone resolution with a loud alert, and expose mines and events through `Interop`.
**Done criteria covered:** DC-4, DC-5, DC-6

## Behaviour

A soldier carrying a Claymore given `UseKitItemAt(actorId, "claymore:tripwire" | "claymore:command", target)` within `3m` emplaces it at the target, facing away from the soldier, and it arms after `1.5s`. An armed tripwire mine fires when a patrol or QRF member comes within `5m`. An armed command mine fires when its owner sends `UseKitItem(actorId, "claymore:detonate")`. The blast kills inside `8m` in the `60°` forward arc, wounds and pins out to `14m`, spares everything else, and is as loud as a frag, so QRF starts.

## Acceptance criteria

- **AC-1** — Given a living soldier at the origin with `Loadout.ClaymoreMines = 1`, when `UseKitItemAt(actorId, "claymore:tripwire", (2,0,0))` arrives, then an `EmplacedClaymore` exists at `(2,0,0)` facing `+X` with `Mode = Tripwire` and `ArmingRemainingSeconds = 1.5`, `ClaymoreMines = 0`, and `ClaymoreEmplaced` is emitted. The same holds for `"claymore:command"` with `Mode = Command`.
- **AC-2** — Given a target `3.1m` away, or `ClaymoreMines = 0`, or a dead soldier, when the emplace command arrives, then state is unchanged and no event is emitted.
- **AC-3** — Given an armed tripwire mine, when a patrol member moves to `4.9m` (and in a separate case a QRF member does), then the mine detonates that step. A patrol member at `5.1m` and any member near an unarmed (`< 1.5s`) mine do not set it off.
- **AC-4** — Given two armed command mines owned by `soldier-4`, one armed command mine owned by `soldier-1`, and one armed tripwire mine owned by `soldier-4`, when `UseKitItem("soldier-4", "claymore:detonate")` arrives, then only `soldier-4`'s two command mines detonate. A clacker from a dead owner does nothing.
- **AC-5** — Given a detonation facing `+X` with actors in the arc at `7.9m`, `8.1m`, `13.9m`, `14.1m`, at `61°` off-axis within `8m`, behind the mine, and a friendly soldier in the arc at `5m`, then the `7.9m` actor and the friendly die, the `8.1m` and `13.9m` actors take `60` damage and are pinned, and the rest are untouched.
- **AC-6** — Given any detonation, when the step resolves, then `ClaymoreDetonated` is emitted, the mine is removed, and the alert and QRF countdown match a frag `GrenadeDetonated` (`QrfWave.fs` treats it as a trigger). `SimulationSnapshotDto` exposes `EmplacedClaymoreDto` entries (id, owner, position, facing, mode, armed), and the events map to `SimEventKind` values after epic 01's.

## Tests

- `ClaymoreAmbushTests.UseKitItemAt_claymore_emplaces_within_3m_facing_target_and_arms_after_1_5s` — AC-1.
- `ClaymoreAmbushTests.Claymore_emplace_rejects_out_of_range_zero_count_and_dead` — AC-2.
- `ClaymoreAmbushTests.Armed_tripwire_detonates_on_hostile_within_5m` — AC-3.
- `ClaymoreAmbushTests.Clacker_detonates_only_owners_armed_command_mines` — AC-4.
- `ClaymoreAmbushTests.Detonation_kills_in_8m_arc_wounds_and_pins_to_14m_and_spares_outside_arc` — AC-5.
- `ClaymoreAmbushTests.Detonation_raises_loud_alert_and_QRF_like_frag` — AC-6, including DTO and `SimEventKind` mapping.

## Files

- `src/StayBehind.Core/AmbushOrdnance.fs`: `ClaymoreTriggerMode`, emplace, arm, tripwire and clacker triggers, cone resolution. Keep it under 400 lines; split out `AmbushClaymores.fs` if it grows past that.
- `src/StayBehind.Core/Domain.fs`: `EmplacedClaymore`, `SimulationState.EmplacedClaymores` / `NextClaymoreId`, `SimEvent.ClaymoreEmplaced` / `ClaymoreDetonated`.
- `src/StayBehind.Core/Loadout.fs`: parse the `claymore:tripwire`, `claymore:command`, and `claymore:detonate` keys.
- `src/StayBehind.Core/Simulation.fs`, `SimulationCommands.fs`: step the mines and route the commands (thin calls only).
- `src/StayBehind.Core/QrfWave.fs`: treat `ClaymoreDetonated` like `GrenadeDetonated`.
- `src/StayBehind.Core/InteropOrdnanceDtos.fs`, `InteropSimulationDtos.fs` (`SimEventKind.ClaymoreEmplaced = 24`, `ClaymoreDetonated = 25`), `InteropSnapshotMapping.fs`, `InteropSimulationSnapshotDto.fs`.
- `tests/StayBehind.Core.Tests/ClaymoreAmbushTests.fs` (new).

## Out of scope

- Kit-bar buttons, targeting, and clacker UI (epic 03).
- Visuals and audio (epic 04).
- Wall occlusion of shrapnel, and picking mines back up.

## Notes

- Facing is the normalised XZ vector from the emplacer to the target. If the target is exactly on the soldier, use the soldier's current facing.
- Reuse the existing pin/suppression and damage paths that frag detonation uses (see `Grenades.fs` and `Suppression.fs`) rather than adding a new damage model.
- Use the acoustic tier frag detonations use (loud, map-wide), so the existing alert path applies unchanged.
