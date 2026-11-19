# Stay-Behind UK (Slice 2E: Realistic Enemy Awareness & Patrol Behaviour)

## Problem

Enemies currently act as if they share an omniscient view of the map instead of reacting only to what they see and hear. Silent kills still attach an invisible 40-second missed check-in timer that triggers an unavoidable alarm without anyone finding the body; one alerted guard locks out unseen ambush lethality across the entire parish; non-campfire `Bivouac` sentries pace waypoint loops nonstop; wide cones and fast awareness gain expose prone operators too quickly; corpses are spotted at full standing sight range; and distant body sightings start a global radio countdown immediately.

## Who it is for

Me — solo-developing and playtesting Stay-Behind UK for my own enjoyment. Right now I have to skip quiet sentry picks or accept an unavoidable QRF alarm ~46 seconds after a clean stealth kill. If stealth still feels rigged or conversely lets one operator solo-plink a tight huddle unchallenged, the tactical loop fails before expanding to regional play.

## The smallest thing that proves it

Enemy awareness and reaction feel grounded in what each sentry actually perceives:

- **Static POI discipline**: Only `VillageSweep` patrols walk sweeping loops; in `Bivouac`, all static POI sentries stay still and warm at their posts until alerted.
- **Narrower vision, slower spotting, and ground concealment**: Narrower spotting cones and slower awareness buildup make lying prone genuinely hard to detect, and downed corpses on the ground share prone-class short visibility rather than standing sight range.
- **Physical discovery-to-alarm chain with audible radio tell**: Missed check-in timers are removed completely. Spotting a corpse or suspicious sign triggers *walk over → inspect → realise → move to cover/hide → radio alarm* with an audible radio call cue; killing the caller before transmission finishes means the call was never made.
- **Per-target unseen first-shot lethality & close-huddle protection**: Any deliberate unseen shot against an unalerted or `Investigating` (`Awareness < 1.0`) enemy—armoured or unarmoured—kills in one hit, scoped locally rather than map-wide. However, if a comrade is shot or drops within `~5–6m` of a mate or inside a mate's vision cone, that mate snaps straight to full alert (`Awareness = 1.0`, cover + radio), requiring coordinated squad volleys against tight groups.

## Out of scope

- POI map layouts and initial patrol spawn counts.
- Dawn/daylight mechanics beyond existing sight-range scaling.
- QRF wave spawning and behaviour once a radio alarm completes.
- Open-firefight gunplay after an enemy reaches full combat alert (`Awareness = 1.0`) and sees you.
- Future-slice systems: civilian/grey-man disguises, enemy thermals, and enemy drones.

## Open questions

None.

## Decisions made while we explored

- **Scope unseen lethality locally, including `Investigating` and armoured targets**: Alerting one POI must not revoke stealth across the parish, and armour should matter in stand-up fights rather than turning unseen head/vital ambush shots into chip damage.
- **Remove corpse check-in timers completely**: Invisible 40-second `CheckInMissed` timers caused phantom QRF alarms on hidden bodies and violated physical perception rules.
- **Cancel incomplete radio calls cleanly and add an audio cue**: Killing the radioing witness before completion leaves zero alarm progress, and a radio squelch/call SFX makes the intercept window readable in the dark without UI clutter.
- **Keep all `Bivouac` sentries stationary at their posts**: Only `VillageSweep` patrols pace routes; low-alert POI guards stay still and warm.
- **Snap close mates (`~5–6m` or cone LOS) straight to `Awareness = 1.0`**: Prevents solo chain-plinking of huddles while rewarding multi-operator sync-shots.
- **Keep cone/stance/corpse multipliers independent of dawn**: Dawn continues scaling sight range only.

## Risks

- **Existing stealth & acoustic test suite churn**: Existing xUnit suites explicitly assert the 40-second corpse check-in timer, `.22 LR` armour chip damage on `Investigating` guards, `Bivouac` outer-sentry waypoint pacing, and map-wide `AmbushVolleyWindowSeconds`; those tests must be deliberately updated rather than preserved by accident.
- **Sentries stuck without nearby cover during the radio step**: If a sentry discovers a body in an open yard with no aligned cover within search radius, the *move to cover → radio* step needs a clean crouch-in-place fallback so the radio call never deadlocks.

## Feasibility flags

- **Multi-stage corpse/radio state machine in pure F# (`SimulationCorpseAlert` / `SimulationPatrolModes`)**: Medium — replaces global `SiteRadioConfirmRemainingSeconds` witness ticking with per-sentry inspect → cover → radio progression while staying under the 400-line module soft cap.
- **Procedural radio call audio cue**: Small — follows existing managed PCM synthesis rules in `ThreatAudioPresenter` / `CombatAudioPresenter` without requiring external `.wav` assets.
