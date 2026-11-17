# Epic 03 — Off-map resolution in the raid fold

**Phase:** 04 Delay-Fuzed PE8 & Silent Thermite Sabotage
**Goal:** Extracting with an armed PE8 or a destroyed relay rack wins the campaign, with the post-blast Parish Alert only for the PE8 path.
**Done criteria covered:** DC-7

## Behaviour

When the raid folds after extraction, an armed relay-mast PE8 is treated as detonated off-map. The campaign ends in `OperationVictory` if a living soldier survived, and Parish Alert rises by the post-blast bonus. A silently destroyed relay rack also wins but adds no alert. The raid never needs an in-raid QRF fight. A wiped squad does not win, and kit left on KIA soldiers is forfeited.

## Acceptance criteria

- **AC-1** — Given a raid with `relay-mast-pe8` in `DelayArmed` and a living extracted soldier, when `Operation.foldRaid` runs, then `Outcome = OperationVictory` and `ParishAlert` rises by the post-blast bonus.
- **AC-2** — Given `relay-rack-thermite` in `DestroyedSilent` and a living extracted soldier, when the raid folds, then `Outcome = OperationVictory` and the alert bonus from sabotage is 0.
- **AC-3** — Given a wiped squad, or a raid where the relay was never sabotaged, when the raid folds, then the outcome is not victory.
- **AC-4** — Given a charge carried by a KIA soldier outside `BaseEntranceZone`, when the raid folds, then the charge is forfeited and the Armoury is unchanged. The campaign stays playable.

## Tests

- `SabotageResolutionTests.Extract_with_armed_relay_pe8_resolves_blast_off_map_to_victory_with_post_blast_alert` — AC-1.
- `SabotageResolutionTests.Extract_with_thermited_relay_rack_wins_with_no_alert_bonus` — AC-2.
- `SabotageResolutionTests.Wiped_squad_never_wins_and_unrecovered_charges_are_forfeited` — AC-3, AC-4.
- Existing `ExtractionVictoryTests`, `OperationLoopTests`, `ParishAlertEscalationTests` must still pass.

## Files

- Split first: `src/StayBehind.Core/OperationRaidFold.fs` (714, over cap). Move the outcome and alert resolution (`computeAlertAndCompromise`, the win and outcome logic near line 540–660) into new `src/StayBehind.Core/OperationRaidResolution.fs` (compile before `OperationRaidFold.fs`). Check `tests/StayBehind.Core.Tests/` for source-text scans of `OperationRaidFold.fs` first.
- Change `src/StayBehind.Core/OperationRaidResolution.fs`: victory condition uses `IsRelayRigged` from the fixtures, and adds the post-blast alert (`Sabotage.PostBlastAlertBonus`).
- Change `src/StayBehind.Core/Sabotage.fs`: `PostBlastAlertBonus` constant.
- Change `src/StayBehind.Core/StayBehind.Core.fsproj`: compile order.
- Add `tests/StayBehind.Core.Tests/SabotageResolutionTests.fs` and register it in the test `.fsproj`.

## Out of scope

HUD, DTOs, scenes. Changing campaign victory rules beyond the relay.

## Notes

- `wonOperation` currently reads `raid.IsRelayRigged`. Keep the `isVictory` and `hasLivingSurvivor` guards. A mast PE8 still `DelayArmed` at fold counts as blasted. An in-raid `DestroyedBlast` mast counts too, and its loud alert already comes through the normal blast path.
- The fold currently subtracts 1 `DemolitionParts` and 1 `RelayCodes` on a win. Leave this unchanged.
- Raid fold must not mutate `IsRelayRigged = false` ordering at lines near 328 (new raid init).
- Split step must leave every moved function with the same name and module path or update all call sites, tests included.
