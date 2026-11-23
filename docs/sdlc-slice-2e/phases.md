# Phases — Stay-Behind UK (Slice 2E: Realistic Enemy Awareness & Patrol Behaviour)

Slice 2E starts by grounding passive sentry posture and night sightlines—holding `Bivouac` guards still at their posts, tightening vision cones, slowing spotting buildup, shrinking corpse visibility to prone range, and deleting phantom 40-second corpse check-in timers (Phase 01). It then replaces telepathic alarms and woodland-hatch QRF homing with the per-sentry *walk → inspect → cover/crouch → radio* state machine, audible radio call cue, and incident-site QRF routing (Phase 02), and finishes by scoping unseen one-shot lethality locally across `Investigating` and `IsArmoured` targets while snapping close-huddle witnesses straight into the radio-cover chain (Phase 03).

## Phase 01 — Stationary Bivouac Posts, Narrow Cones & Ground Concealment

**Goal:** Extract `AiVision.fs` and `SimulationPatrolTuning.fs`, hold all `Bivouac` POI sentries stationary and warm at their posts while leaving `VillageSweep` patrols walking loops, narrow forward/peripheral cones with slower awareness buildup, apply `0.25x` ground concealment to both prone operators and corpses, and remove passive corpse check-in timers.

**Works after this phase:** Crawl prone past stationary low-alert POI guards in the dark without wide-angle instant spotting, leave downed corpses hard to spot at ground level, and silently drop an isolated sentry without a 40-second phantom check-in alarm firing from an unseen body.

**Not in this phase:** Per-sentry *walk → inspect → cover → radio* progression, `"sfx_radio_call"` audio cue, `QrfDispatchOrigin` routing, local unseen lethality on `Investigating`/armoured targets, or close-huddle instant escalation.

**Depends on:** nothing

## Phase 02 — Physical Discovery-to-Radio Chain, Audio Cue & QRF Routing

**Goal:** Add `PatrolAlarmPhase` and `SimulationRadioAlarm.fs` (*walk to corpse → kneel/inspect → move to aligned cover or crouch → transmit radio*), supply cover candidates via `SpatialSensorService.Cover.cs`, play `"sfx_radio_call"` in `CombatAudioPresenter`, cancel incomplete calls on death, retire instant `Awareness >= 1.0` QRF triggers, and route QRF to `QrfDispatchOrigin` unless the squad is actively spotted.

**Works after this phase:** Watch a suspicious sentry walk up to inspect a body, sprint to cover, and audibly key his radio—silencing him mid-transmission cancels the alarm completely, while completed calls or loud gunfire march QRF to the incident site instead of your hidden woodland OB hatch.

**Not in this phase:** Per-target local unseen lethality overrides for `Investigating` and `IsArmoured` guards, retirement of map-wide `isAmbushVolleyEligible`, or `~5.5m` / cone-LOS close-huddle witness escalation.

**Depends on:** Phase 01

## Phase 03 — Local Unseen First-Shot Lethality & Close-Huddle Protection

**Goal:** Extract `SimulationAmbush.fs`, replace map-wide `isAmbushVolleyEligible` so any deliberate unseen shot against an `Awareness < 1.0` enemy (including `Investigating` and `IsArmoured`) kills in one hit locally, and snap living mates within `~5.5m` or active cone LOS of a shot/dropping comrade straight to `Awareness = 1.0` (`SeekingRadioCover`).

**Works after this phase:** Quietly drop unalerted, suspicious, or armoured sentries in one unseen shot at a fresh POI even if another POI across the parish was alerted earlier, while tight 2–3 man huddles defeat solo chain-plinking and reward coordinated multi-operator sync-shots.

**Not in this phase:** POI map/spawn changes, dawn mechanics beyond sight-range scaling, open-firefight weapon rebalance, grey-man disguises, enemy thermals, or enemy drones.

**Depends on:** Phase 01, Phase 02
