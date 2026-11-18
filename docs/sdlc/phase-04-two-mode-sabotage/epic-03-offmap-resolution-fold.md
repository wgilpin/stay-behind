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

## Build note

Built 2026-11-18. Suite: `/usr/local/share/dotnet/dotnet test tests/StayBehind.Core.Tests --no-build` → Passed 300, Failed 0, Skipped 0 (297 before, plus 3 new).

### Tasks done
- Split `OperationRaidFold.fs` (714 → 470 lines). Moved `markSoldierDead`, `countLostRu545Rifles`, `unrecoveredFieldCacheLoot`, `livingSurvivorSoldiers`, `recoveredBundlesForRaid`, `foldSuppliesAfterRaid`, `foldArmouryAfterRaid`, `resolveRosterWithSurvivors` and `computeAlertAndCompromise` into the new `OperationRaidResolution.fs` (249 lines, module `OperationRaidResolution`, compiled before `OperationRaidFold.fs`). Moved helpers are now public. `OperationRaidFold.resolveRaid`, `beginRaid` and `Operation.*` keep their names and paths. The only source-text scan (`OperationSiteManifestTests`) needs `OperationRaidFold.fs` to exist and every file under 750 lines. Both hold.
- `Sabotage.PostBlastAlertBonus = 15`.
- `OperationRaidResolution.isRelayRigged`: the win reads `raid.IsRelayRigged` or the fixtures (mast `DelayArmed`/`DestroyedBlast`, rack `BurningThermite`/`DestroyedSilent`).
- `OperationRaidResolution.postBlastAlertBonus`: bonus only when the mast is still `DelayArmed` at the fold. The `Victory` branch of `resolveRaid` adds it (clamped to 100) only when the fold produced `OperationVictory`.

### Tests added (3)
- `SabotageResolutionTests.Extract_with_armed_relay_pe8_resolves_blast_off_map_to_victory_with_post_blast_alert` (AC-1)
- `SabotageResolutionTests.Extract_with_thermited_relay_rack_wins_with_no_alert_bonus` (AC-2)
- `SabotageResolutionTests.Wiped_squad_never_wins_and_unrecovered_charges_are_forfeited` (AC-3, AC-4)

### Deviations / decisions
- The epic calls the fold `Operation.foldRaid`. The real entry point is `Operation.resolveRaid`, and the tests use it.
- The bonus value 15 is my choice (the spec leaves it open). It is added only at the `Victory` fold, not for retreat or scatter even when the mast is armed.
- An in-raid `DestroyedBlast` mast wins but gets no extra bonus, per the epic notes (its alert comes through the normal blast path).
- AC-4 is covered by existing behaviour: the fold only returns charges and ammo from living survivors, so KIA-carried kit is dropped. The test pins it. The Armoury holds no PE8 or thermite stock, so these charges never come back.

### Follow-ups
- `computeAlertAndCompromise` gives no alert delta for a silent win. If a patrol saw the burn, the alert comes only via the existing QRF paths.
- `OperationRaidFold.fs` is 470 lines. `buildHydratedRaidState` (about 200 lines) is a good next split target.

### Tooling / Invariant candidates
- `OperationRaidFold.fs` is split. Raid outcome, supplies, armoury and alert folding now live in `OperationRaidResolution.fs`. Put new fold rules there.
- Fold tests build a raid with `Operation.beginRaid`, clear `TacticalFixtures` and `IsRelayRigged`, then set `Outcome = Victory(extracted, lost)`. The fold reads fixtures too, so no stepping is needed.
- When splitting files with python, check CRLF versus LF first (`file`) and replace names only after slicing lines.

## Review

Verdict: pass with follow-ups (reviewed 2026-11-18)

| AC | Met | Test |
|---|---|---|
| AC-1 | yes | SabotageResolutionTests.Extract_with_armed_relay_pe8_resolves_blast_off_map_to_victory_with_post_blast_alert |
| AC-2 | yes | SabotageResolutionTests.Extract_with_thermited_relay_rack_wins_with_no_alert_bonus |
| AC-3 | yes | SabotageResolutionTests.Wiped_squad_never_wins_and_unrecovered_charges_are_forfeited |
| AC-4 | yes | same test as AC-3 (KIA-carried charge not returned) |

Suite: Passed 300, Failed 0, Skipped 0.

Drift: None. The split of OperationRaidFold.fs is behaviour-identical.

Follow-ups:
1. Build note line counts are stale: OperationRaidResolution.fs is 271 lines and OperationRaidFold.fs is 476.
2. A rack still BurningThermite at extraction counts as a win. State this in the epic and architecture.
3. PostBlastAlertBonus = 15 is the builder choice. Record it in architecture.
4. PE8 and thermite charges are not decremented in the Armoury when planted, so "forfeited" holds only vacuously. Decide if consumption is intended later.
