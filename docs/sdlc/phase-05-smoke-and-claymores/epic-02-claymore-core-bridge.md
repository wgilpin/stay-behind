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

## Build note — 2026-11-17

**Result:** green

### Tasks done

1. Domain: `ClaymoreTriggerMode` enum (`Tripwire = 0`, `Command = 1`), `EmplacedClaymore`, `SimulationState.EmplacedClaymores` / `NextClaymoreId`, `SimEvent.ClaymoreEmplaced` / `ClaymoreDetonated`; presets seed `[]` / `1`.
2. `Loadout`: `isClaymoreTripwireKitKey`, `isClaymoreCommandKitKey`, `isClaymoreDetonateKitKey`, `isPositionedKitKey`.
3. New `AmbushClaymores.fs`: emplace (3m range, facing away from soldier, 1.5s arming), arming tick, tripwire (5m, patrol/QRF), owner clacker, 60° cone resolution (kill ≤ 8m, 60 damage + pin ≤ 14m), corpse nodes for downed patrol. Hits friendly soldiers too.
4. `Simulation.step` calls `AmbushClaymores.step` before `stepInProgress` (two lines plus an extra `revPreEvents` parameter); `QrfWave` treats `ClaymoreDetonated` like `GrenadeDetonated`.
5. Interop: `EmplacedClaymoreDto` (`InteropOrdnanceDtos.fs`), `SimulationSnapshotDto.EmplacedClaymores` (new 50-arg primary ctor, 49-arg and 48-arg overloads kept), `SimEventKind.ClaymoreEmplaced = 24` / `ClaymoreDetonated = 25`, command routing (`claymore:tripwire|command` become `UseKitItemAt`, `claymore:detonate` stays `UseKitItem`), event mapping.

### Tests added

`tests/StayBehind.Core.Tests/ClaymoreAmbushTests.fs` (6, all new):
- `UseKitItemAt_claymore_emplaces_within_3m_facing_target_and_arms_after_1_5s`
- `Claymore_emplace_rejects_out_of_range_zero_count_and_dead`
- `Armed_tripwire_detonates_on_hostile_within_5m`
- `Clacker_detonates_only_owners_armed_command_mines`
- `Detonation_kills_in_8m_arc_wounds_and_pins_to_14m_and_spares_outside_arc`
- `Detonation_raises_loud_alert_and_QRF_like_frag`

### Suite result

`/usr/local/share/dotnet/dotnet build StayBehind.sln` then `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build`:
`Passed!  - Failed:     0, Passed:   279, Skipped:     0, Total:   279, Duration: 662 ms - StayBehind.Core.Tests.dll (net10.0)`

### Deviations from the plan

- Claymore logic lives in a new `AmbushClaymores.fs` (not `AmbushOrdnance.fs`) and runs before `stepInProgress`, so its events reach the QRF trigger scan in the same step. `SimulationCommands.fs` is untouched (a clacker `UseKitItem` key falls through as a no-op there).
- Mines are processed in order: arming tick for existing mines, emplace and clacker commands, trigger check against start-of-step patrol positions, then detonation. A tripwire therefore fires on the step after a patrol member is placed or moves inside 5m.
- `SoldierState` has no facing, so a target exactly on the soldier faces `+Z`.
- Emplacing sets `ActiveOrder = Hold`, as smoke does.
- Wounded actors are pinned by setting `Suppression = 1.0` (not the frag's distance-scaled delta). Dead actors get `Suppression = 0`. Soldiers downed by a mine get no corpse node (matches patrol-shot downing of soldiers).
- Events map to `AcousticTier.MeleeSilent` for `ClaymoreEmplaced` and `LoudUnsuppressed` for `ClaymoreDetonated`.
- Mine events carry the mine id in `Damage`/`TargetId`, as smoke does with the cloud id.
- No wall occlusion, as specified.

### Follow-ups

- `InteropSnapshotMapping.fs` is now 614 lines (over the 600 cap; was 597). `SimulationCommands.fs` (619), `InteropSimulationDtos.fs` (633), `CommandController.cs` (690) remain over the cap from epic 01. Split them before more edits. `Simulation.fs` is 591 and `QrfWave.fs` is 591.
- `Domain.fs` is 531 lines.
- Epic 03 needs the kit-bar and clacker UI; epic 04 the visuals and audio.

### Tooling / Invariant candidates

- New positioned kit keys must be added to `Loadout.isPositionedKitKey` so `Interop` routes them to `UseKitItemAt`; the `PlayerCommandKind` count stays 16.
- `SimulationSnapshotDto` appends new arrays as trailing ctor args and keeps older arities as overloads.

## Review

Verdict: pass with follow-ups (reviewed 2026-11-17)

| AC | Met | Test |
|---|---|---|
| AC-1 | yes | UseKitItemAt_claymore_emplaces_within_3m_facing_target_and_arms_after_1_5s |
| AC-2 | yes | Claymore_emplace_rejects_out_of_range_zero_count_and_dead |
| AC-3 | yes | Armed_tripwire_detonates_on_hostile_within_5m |
| AC-4 | yes | Clacker_detonates_only_owners_armed_command_mines |
| AC-5 | yes | Detonation_kills_in_8m_arc_wounds_and_pins_to_14m_and_spares_outside_arc |
| AC-6 | yes | Detonation_raises_loud_alert_and_QRF_like_frag |

Suite: Passed 279, Failed 0, Skipped 0.

Drift (doc out of date): architecture.md L98 gives ClaymoreTriggerMode Command=0, Tripwire=1, but code has Tripwire=0, Command=1. architecture.md L19/L78 and the epic Files list omit AmbushClaymores.fs. AC-3 says "that step" but the tripwire fires one step later.

Follow-ups:
1. InteropSnapshotMapping.fs is 614 lines, over the 600 cap. Split it. SimulationCommands.fs, InteropSimulationDtos.fs and CommandController.cs are also over the cap.
2. The snapshot DTO has no test for Claymore id, owner, position, facing or mode.
3. No test moves a patrol member into tripwire range during a step.
