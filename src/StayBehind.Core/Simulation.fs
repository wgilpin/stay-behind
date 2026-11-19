namespace StayBehind.Core

module Simulation =
    open SimulationPresets
    open SimulationCommands
    open SimulationInteractions
    open SimulationSoldiers
    open SimulationPatrolAlert
    open SimulationPatrolFallback
    open SimulationRadioAlarm
    open SimulationPatrol

    let DefaultBaseMoveSpeed = SimulationPresets.DefaultBaseMoveSpeed
    let DefaultArrivalRadius = SimulationPresets.DefaultArrivalRadius
    let DefaultMaxSightRange = SimulationPresets.DefaultMaxSightRange
    let DefaultPatrolRetreatExit = SimulationPresets.DefaultPatrolRetreatExit
    let RoadsideRelayRetreatExit = SimulationPresets.RoadsideRelayRetreatExit
    let DefaultCampfirePosition = SimulationPresets.DefaultCampfirePosition
    let RoadsideRelayCampfirePosition = SimulationPresets.RoadsideRelayCampfirePosition
    let DefaultWaypointDwellSeconds = SimulationPresets.DefaultWaypointDwellSeconds
    let DefaultPatrolFacing = SimulationPresets.DefaultPatrolFacing
    let FarmsteadSoldierSlots = SimulationPresets.FarmsteadSoldierSlots
    let FarmsteadBivouacPatrolSpawns = SimulationPresets.FarmsteadBivouacPatrolSpawns
    let FarmsteadVillageSweepPatrolSpawns = SimulationPresets.FarmsteadVillageSweepPatrolSpawns
    let FarmsteadReinforcementPatrol7 = SimulationPresets.FarmsteadReinforcementPatrol7
    let FarmsteadReinforcementPatrol8 = SimulationPresets.FarmsteadReinforcementPatrol8
    let RoadsideRelaySoldierSlots = SimulationPresets.RoadsideRelaySoldierSlots
    let RoadsideRelayBivouacPatrolSpawns = SimulationPresets.RoadsideRelayBivouacPatrolSpawns
    let RoadsideRelayVillageSweepPatrolSpawns = SimulationPresets.RoadsideRelayVillageSweepPatrolSpawns
    let RoadsideRelayPatrolSpawns = SimulationPresets.RoadsideRelayPatrolSpawns
    let RoadsideRelayReinforcementPatrol7 = SimulationPresets.RoadsideRelayReinforcementPatrol7
    let RoadsideRelayReinforcementPatrol8 = SimulationPresets.RoadsideRelayReinforcementPatrol8
    let BergenMoveSpeedMultiplier = SimulationPresets.BergenMoveSpeedMultiplier
    let KneelingMoveSpeedMultiplier = SimulationPresets.KneelingMoveSpeedMultiplier
    let ProneMoveSpeedMultiplier = SimulationPresets.ProneMoveSpeedMultiplier
    let DefaultRevivalRange = SimulationPresets.DefaultRevivalRange
    let DefaultExtractionRadius = SimulationPresets.DefaultExtractionRadius
    let DefaultRunnerEscapeRadius = SimulationPresets.DefaultRunnerEscapeRadius
    let MinQrfDurationSeconds = SimulationPresets.MinQrfDurationSeconds
    let MaxQrfDurationSeconds = SimulationPresets.MaxQrfDurationSeconds
    let DefaultQrfDurationSeconds = SimulationPresets.DefaultQrfDurationSeconds
    let DefaultMapEdgeRetreatTarget = SimulationPresets.DefaultMapEdgeRetreatTarget
    let DefaultMapEdgeRetreatMinZ = SimulationPresets.DefaultMapEdgeRetreatMinZ
    let DefaultMapEdgeRetreatRadius = SimulationPresets.DefaultMapEdgeRetreatRadius
    let DroneObserverId = SimulationPresets.DroneObserverId
    let DefaultDroneMoveSpeed = SimulationPresets.DefaultDroneMoveSpeed
    let DefaultDroneMaxRange = SimulationPresets.DefaultDroneMaxRange
    let DefaultDroneReconRadius = SimulationPresets.DefaultDroneReconRadius
    let DefaultDroneBatteryDrainPerSecond = SimulationPresets.DefaultDroneBatteryDrainPerSecond
    let DefaultDroneMapBounds = SimulationPresets.DefaultDroneMapBounds
    let directionXZ (fromPos: Vec3) (toPos: Vec3) (fallback: Vec3) : Vec3 = SimulationPresets.directionXZ fromPos toPos fallback
    let clampQrfDuration (seconds: float32) : float32 = SimulationPresets.clampQrfDuration seconds
    let isInMapEdgeRetreatZone (position: Vec3) : bool = SimulationPresets.isInMapEdgeRetreatZone position
    let hasWoodlandBaseEntrance (baseEntrance: BaseEntranceZone option) : bool = SimulationPresets.hasWoodlandBaseEntrance baseEntrance

    let computeBaseExposureSummary
        (zone: BaseEntranceZone)
        (extractedIds: ActorId list)
        (patrol: Map<ActorId, PatrolMemberState>)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        : BaseExposureSummary =
        let activePatrol =
            patrol
            |> Map.toList
            |> List.choose (fun (id, m) ->
                if m.Hp > 0 && m.Posture <> EscapedOffMap then Some(id, m) else None)
        if List.isEmpty activePatrol then
            BaseExposureSummary.Empty
        else
            let anyInLos =
                activePatrol
                |> List.exists (fun (patrolId, _) ->
                    extractedIds
                    |> List.exists (fun soldierId ->
                        match Map.tryFind (patrolId, soldierId) sightlines with
                        | Some sample -> sample.HasLineOfSight
                        | None -> false))
            let zoneFlat = Vec3.flattenXZ zone.Center
            let nearestEnemyDist =
                activePatrol
                |> List.map (fun (_, m) -> Vec3.distance (Vec3.flattenXZ m.Position) zoneFlat)
                |> List.min
            let losDelta = if anyInLos then 35 else 0
            let proximityDelta =
                if nearestEnemyDist <= 15.0f then 25
                elif nearestEnemyDist <= 30.0f then 12
                else 0
            { AnySquadmateInEnemyLos = anyInLos
              NearestEnemyDistance = nearestEnemyDist
              CompromiseDelta = losDelta + proximityDelta }
    let createScenario (config: ScenarioConfig) : SimulationState = SimulationPresets.createScenario config
    let createFromMapDefinition (def: RaidMapDefinition) : SimulationState = SimulationPresets.createFromMapDefinition def
    let tunePatrolForGoal (arrivalRadius: float32) (patrolGoal: PatrolGoalKind) (campfirePosition: Vec3 option) (patrolHp: int) (patrol: Map<ActorId, PatrolMemberState>) : Map<ActorId, PatrolMemberState> =
        SimulationPresets.tunePatrolForGoal arrivalRadius patrolGoal campfirePosition patrolHp patrol
    let canRigRelay (state: SimulationState) : bool = SabotageFixtures.canRigRelay state

    let private stepInProgress (state: SimulationState) (revPreEvents: SimEvent list) (input: StepInput) : SimulationState * SimEvent list =
        let hasWoodlandBase = hasWoodlandBaseEntrance state.BaseEntrance
        let rawSoldiersAfterStandard, droneAfterCommands, bergenCacheAfterCommands, cachedLootAfterCommands, weatherAfterCommands, roeAfterCommands, activeGrenadesAfterCommands, nextGrenadeIdAfterCommands, revStandardCommandEvents =
            input.Commands
            |> List.fold
                (applyCommand
                    state.ArrivalRadius
                    state.Patrol
                    state.FirstAidKits
                    (state.AllowOpenExtraction || state.IsPatrolRouted)
                    (state.AllowOpenExtraction && not hasWoodlandBase)
                    hasWoodlandBase
                    state.LootNodes
                    state.TacticalFixtures)
                (state.Soldiers, state.Drone, state.BergenCache, state.CachedBergenLoot, state.Weather, state.Roe, state.ActiveGrenades, state.NextGrenadeId, revPreEvents)

        let rawSoldiersWithCommands, cloudsAfterCommands, nextSmokeCloudIdAfterCommands, revCommandEvents =
            AmbushOrdnance.applyPositionedKitCommands
                input.Commands
                rawSoldiersAfterStandard
                state.ActiveSmokeClouds
                state.NextSmokeCloudId
                revStandardCommandEvents

        let soldiersWithCommands =
            rawSoldiersWithCommands |> Map.map (fun _ s -> normalizeSoldierPostCommand s)

        if input.DeltaSeconds <= 0.0f then
            { state with
                Weather = weatherAfterCommands
                Roe = roeAfterCommands
                Soldiers = soldiersWithCommands
                Drone = droneAfterCommands
                BergenCache = bergenCacheAfterCommands
                CachedBergenLoot = cachedLootAfterCommands
                ActiveGrenades = activeGrenadesAfterCommands
                NextGrenadeId = nextGrenadeIdAfterCommands
                ActiveSmokeClouds = cloudsAfterCommands
                NextSmokeCloudId = nextSmokeCloudIdAfterCommands },
            List.rev revCommandEvents
        else
            let soldiersBeforeStep =
                soldiersWithCommands |> Suppression.applyDecayToSoldiers input.DeltaSeconds
            let nextNightMinutes = NightClock.advanceMinutes input.DeltaSeconds state.NightMinutes
            let dawnLightLevel = NightClock.dawnLightLevel nextNightMinutes
            let stateAfterCommands =
                { state with
                    Weather = weatherAfterCommands
                    Roe = roeAfterCommands
                    Drone = droneAfterCommands
                    BergenCache = bergenCacheAfterCommands
                    CachedBergenLoot = cachedLootAfterCommands
                    NightMinutes = nextNightMinutes }
            let effectiveSightRange =
                Weather.effectiveSightRangeWithLight weatherAfterCommands dawnLightLevel stateAfterCommands.MaxSightRange
            let droneReconRadius =
                Weather.droneReconRadius weatherAfterCommands DefaultDroneReconRadius
            let rawMovedSoldiers, revMoveEvents =
                soldiersBeforeStep
                |> Map.fold
                    (fun (accSoldiers, accEvents) id soldier ->
                        let updated, maybeEvent =
                            stepSoldier stateAfterCommands soldiersBeforeStep input.DeltaSeconds input.Sensors soldier

                        let nextEvents =
                            match maybeEvent with
                            | Some ev -> ev :: accEvents
                            | None -> accEvents

                        Map.add id updated accSoldiers, nextEvents)
                    (Map.empty, revCommandEvents)

            let revivedSoldiers, kitsAfterRevival, revEventsAfterRevival =
                resolveRevivals rawMovedSoldiers state.FirstAidKits revMoveEvents

            let lootSteppedSoldiers, lootNodesAfterInteractions, tacticalFixturesAfterInteractions, kitsAfterLoot, lootedMedsAfterLoot, isRelayRiggedAfterLoot, revEventsAfterLoot =
                resolveLootInteractions
                    input.DeltaSeconds
                    stateAfterCommands.TrackAmmo
                    stateAfterCommands.IsRelayRigged
                    revivedSoldiers
                    state.LootNodes
                    state.TacticalFixtures
                    kitsAfterRevival
                    state.LootedMedsIntoKits
                    revEventsAfterRevival

            let movedSoldiers =
                lootSteppedSoldiers
                |> Map.map (fun _ soldier ->
                    soldier
                    |> snapSoldierCover stateAfterCommands input.Sensors state.Patrol
                    |> fun s ->
                        { s with
                            WeaponCooldown = max 0.0f (s.WeaponCooldown - input.DeltaSeconds) })

            let cloudsAfterStep, revSmokeEvents =
                AmbushOrdnance.stepSmokeClouds input.DeltaSeconds cloudsAfterCommands []

            let steppedDrone =
                stepDrone input.DeltaSeconds weatherAfterCommands movedSoldiers droneAfterCommands

            let movedSoldiersAfterDrone =
                releasePilotOrderIfGrounded steppedDrone movedSoldiers

            let rawSpottedPatrol =
                state.Patrol
                |> Map.map (fun patrolId memberState ->
                    if memberState.Posture = EscapedOffMap then
                        { memberState with
                            IsSpotted = false
                            Cover = None }
                    else
                        { memberState with
                            IsSpotted =
                                isPatrolMemberSpottedWithLight
                                    stateAfterCommands.MaxSightRange
                                    weatherAfterCommands
                                    dawnLightLevel
                                    droneReconRadius
                                    steppedDrone
                                    movedSoldiersAfterDrone
                                    input.Sensors.Sightlines
                                    patrolId
                            Cover =
                                if memberState.Hp > 0 then
                                    Map.tryFind patrolId input.Sensors.AdjacentCover
                                else
                                    None })

            let spottedPatrol =
                (if Ai.usesTacticalAwareness stateAfterCommands.PatrolGoal then
                     stepPatrolAwareness
                         input.DeltaSeconds
                         effectiveSightRange
                         weatherAfterCommands
                         input.Sensors.Sightlines
                         movedSoldiersAfterDrone
                         rawSpottedPatrol
                 else
                     rawSpottedPatrol)
                |> Suppression.applyDecayToPatrol input.DeltaSeconds

            let isSquadCompromised =
                if stateAfterCommands.Roe = SquadRoe.WeaponsTight then
                    Ai.isSquadCompromisedForGoal
                        stateAfterCommands.PatrolGoal
                        effectiveSightRange
                        weatherAfterCommands
                        input.Sensors.Sightlines
                        movedSoldiersAfterDrone
                        spottedPatrol
                else
                    false

            let firedSoldiers, patrolAfterSoldierFireRaw, lootNodesAfterShots, rngAfterSoldierFireRaw, revAfterSoldierFire =
                movedSoldiersAfterDrone
                |> Map.fold
                    (fun (accSoldiers, accPatrol, accLootNodes, accRng, accEvents) id soldier ->
                        let maybeTarget =
                            if soldier.Hp <= 0
                               || soldier.WeaponCooldown > 0.0f
                               || not (Acoustics.canSoldierAttackWithActiveWeapon stateAfterCommands.TrackAmmo soldier) then
                                None
                            else
                                let weaponRange = Acoustics.effectiveWeaponRange stateAfterCommands.WeaponRange weatherAfterCommands soldier
                                let soldierSightRange = Acoustics.effectiveSoldierSightRangeWithLight stateAfterCommands.MaxSightRange weatherAfterCommands dawnLightLevel soldier
                                match soldier.ActiveOrder with
                                | Hold ->
                                    Ai.selectAutonomousPatrolTarget
                                        stateAfterCommands.Roe
                                        isSquadCompromised
                                        soldier
                                        weaponRange
                                        soldierSightRange
                                        input.Sensors.Sightlines
                                        accPatrol
                                | AttackTarget targetId ->
                                    Ai.tryGetEngageableTarget
                                        id
                                        targetId
                                        weaponRange
                                        soldierSightRange
                                        input.Sensors.Sightlines
                                        accPatrol
                                | _ -> None

                        match maybeTarget with
                        | Some(target, sightline) ->
                            let wasSprinting =
                                soldiersBeforeStep |> Map.tryFind id |> Option.exists (fun s -> s.IsSprinting)
                            let updatedSoldier, nextPatrol, nextLootNodes, rngAfterShot, eventsAfterHit =
                                resolveSoldierShot stateAfterCommands effectiveSightRange input.Sensors.Sightlines wasSprinting soldier target sightline accPatrol accLootNodes accRng accEvents
                            Map.add id updatedSoldier accSoldiers, nextPatrol, nextLootNodes, rngAfterShot, eventsAfterHit
                        | None -> Map.add id soldier accSoldiers, accPatrol, accLootNodes, accRng, accEvents)
                    (Map.empty, spottedPatrol, lootNodesAfterInteractions, state.Rng, revEventsAfterLoot)

            let newSoldierShots = Suppression.collectNewShots revEventsAfterLoot revAfterSoldierFire
            let categorizedShots =
                newSoldierShots
                |> List.map (fun (sid, tid, spos, tpos, hit) ->
                    let tier =
                        match Map.tryFind sid firedSoldiers with
                        | Some s -> Acoustics.tierForSoldier s
                        | None -> AcousticTier.LoudUnsuppressed
                    sid, tid, spos, tpos, hit, tier)
            let suppressiveShots =
                categorizedShots
                |> List.choose (fun (sid, tid, spos, tpos, hit, tier) ->
                    if tier = AcousticTier.LoudUnsuppressed || tier = AcousticTier.SuppressedSupersonic then
                        Some(sid, tid, spos, tpos, hit)
                    else
                        None)
            let patrolAfterSoldierSuppression =
                patrolAfterSoldierFireRaw
                |> Suppression.applySoldierShotsToPatrol input.Sensors.Sightlines suppressiveShots

            let isParishRaid = ParishIds.isParishSiteId stateAfterCommands.SiteId
            let isTacticalGoal = Ai.usesTacticalAwareness stateAfterCommands.PatrolGoal
            let patrolAfterAcousticEvents, rngAfterSoldierFire =
                applyAcousticEvents
                    isParishRaid
                    isTacticalGoal
                    effectiveSightRange
                    input.Sensors.Sightlines
                    categorizedShots
                    patrolAfterSoldierSuppression
                    rngAfterSoldierFireRaw

            let patrolAfterSoldierFireRaw2 =
                SimulationAmbush.applyCloseHuddleWitnessEscalation
                    isTacticalGoal
                    effectiveSightRange
                    weatherAfterCommands
                    input.Sensors.Sightlines
                    firedSoldiers
                    newSoldierShots
                    patrolAfterAcousticEvents

            let activeGrenadesAfterStep, patrolAfterGrenadesRaw, lootNodesAfterGrenades, revEventsAfterGrenades =
                Grenades.stepActiveGrenades
                    input.DeltaSeconds
                    input.Sensors.Sightlines
                    activeGrenadesAfterCommands
                    patrolAfterSoldierFireRaw2
                    lootNodesAfterShots
                    revAfterSoldierFire

            let patrolAfterSoldierFire =
                applyBlastInvestigation isParishRaid revEventsAfterGrenades patrolAfterGrenadesRaw

            let soldiersAfterAttackClear =
                firedSoldiers
                |> Map.map (fun _ soldier ->
                    match soldier.ActiveOrder with
                    | AttackTarget targetId when not (isLivingPatrolTarget patrolAfterSoldierFire targetId) ->
                        { soldier with
                            ActiveOrder = Hold
                            IsSprinting = false }
                        |> snapSoldierCover stateAfterCommands input.Sensors patrolAfterSoldierFire
                    | _ -> soldier)

            let patrolPreparedForFallback, activeFallbackState, fallbackElapsedBeforeStep, _ =
                prepareRunnersAndFallback stateAfterCommands state.IsPatrolRouted patrolAfterSoldierFire

            let patrolPreparedForAlarm =
                prepareAlarmPhases
                    stateAfterCommands.EnableQrfTimer
                    (QrfWave.effectiveState stateAfterCommands)
                    effectiveSightRange
                    input.Sensors
                    lootNodesAfterGrenades
                    patrolPreparedForFallback

            let stateForPatrolStep = QrfWave.withLiveDispatchOrigin stateAfterCommands effectiveSightRange weatherAfterCommands input.Sensors.Sightlines soldiersAfterAttackClear patrolPreparedForAlarm
            let steppedPatrolRaw =
                patrolPreparedForAlarm
                |> Map.map (fun _ memberState ->
                    stepPatrolMember stateForPatrolStep state.IsPatrolRouted activeFallbackState input.DeltaSeconds input.Sensors soldiersAfterAttackClear memberState)

            let steppedPatrol, nextFallbackState, nextFallbackElapsed, escapedRunnerIdsAfterStep, isPatrolRouted, revEventsAfterRout =
                resolveFallbackRegroupAndRout
                    stateAfterCommands
                    state.IsPatrolRouted
                    activeFallbackState
                    fallbackElapsedBeforeStep
                    input.DeltaSeconds
                    input.Sensors
                    steppedPatrolRaw
                    revEventsAfterGrenades

            let soldiersAfterEscapedTargetClear =
                soldiersAfterAttackClear
                |> Map.map (fun _ soldier ->
                    match soldier.ActiveOrder with
                    | AttackTarget targetId when not (isLivingPatrolTarget steppedPatrol targetId) ->
                        { soldier with
                            ActiveOrder = Hold
                            IsSprinting = false }
                        |> snapSoldierCover stateAfterCommands input.Sensors steppedPatrol
                    | _ -> soldier)

            let effectiveWeaponRange = min stateAfterCommands.WeaponRange effectiveSightRange

            let finalSoldiersRaw, finalPatrol, nextRng, revEventsAfterPatrolFire =
                steppedPatrol
                |> Map.fold
                    (fun (accSoldiers, accPatrol, accRng, accEvents) id memberState ->
                        let maybeTarget =
                            if (isPatrolRouted && not memberState.IsQrfMember)
                               || memberState.Hp <= 0
                               || memberState.Posture <> Engaging
                               || memberState.ShockRemainingSeconds > 0.0f
                               || Suppression.isPinned memberState.Suppression
                               || memberState.WeaponCooldown > 0.0f then
                                None
                            else
                                match selectPatrolVisibleTarget
                                        stateAfterCommands
                                        effectiveSightRange
                                        input.Sensors.Sightlines
                                        accSoldiers
                                        memberState with
                                | Some(target, sightline) when sightline.Distance <= effectiveWeaponRange ->
                                    Some(target, sightline)
                                | _ -> None

                        match maybeTarget with
                        | Some(target, sightline) ->
                            let updatedPatrolMember, nextSoldiers, rngAfterShot, eventsAfterHit =
                                resolvePatrolShot stateAfterCommands memberState target sightline accSoldiers accRng accEvents
                            nextSoldiers, Map.add id updatedPatrolMember accPatrol, rngAfterShot, eventsAfterHit
                        | None -> accSoldiers, Map.add id memberState accPatrol, accRng, accEvents)
                    (soldiersAfterEscapedTargetClear, Map.empty, rngAfterSoldierFire, revEventsAfterRout)

            let finalSoldiers =
                let newPatrolShots = Suppression.collectNewShots revEventsAfterRout revEventsAfterPatrolFire
                finalSoldiersRaw |> Suppression.applyPatrolShotsToSoldiers input.Sensors.Sightlines newPatrolShots

            let allSoldiersDowned =
                not (Map.isEmpty finalSoldiers)
                && (finalSoldiers |> Map.forall (fun _ s -> s.Hp <= 0))

            let outcome, finalSoldiersAfterOutcome, finalBergenCache, finalCachedLoot, abandonedCacheAfterOutcome, baseExposureAfterOutcome, revAllEvents =
                if state.Outcome = InProgress && allSoldiersDowned then
                    Defeat, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.AbandonedFieldCache, state.BaseExposure, SquadDefeated :: revEventsAfterPatrolFire
                elif state.Outcome = InProgress && (stateAfterCommands.AllowOpenExtraction || isPatrolRouted) then
                    let livingSoldiers =
                        finalSoldiers
                        |> Map.toList
                        |> List.choose (fun (id, s) -> if s.Hp > 0 then Some(id, s) else None)
                    let lostSoldiers =
                        finalSoldiers
                        |> Map.toList
                        |> List.choose (fun (id, s) -> if s.Hp <= 0 then Some id else None)
                    let hasRetreatingSoldier =
                        livingSoldiers |> List.exists (fun (_, s) -> s.ActiveOrder = RetreatMapEdge)
                    let allLivingInRetreatZone =
                        not (List.isEmpty livingSoldiers)
                        && (livingSoldiers |> List.forall (fun (_, s) -> isInMapEdgeRetreatZone s.Position))

                    if stateAfterCommands.AllowOpenExtraction && not hasWoodlandBase && hasRetreatingSoldier && allLivingInRetreatZone then
                        let retreated = livingSoldiers |> List.map fst
                        let cleared = finalSoldiers |> Map.map (fun _ s -> { s with CarryingBergen = false; CarriedBergenLoot = [] })
                        RetreatedMapEdge(retreated, lostSoldiers), cleared, Uncached, [], state.AbandonedFieldCache, state.BaseExposure,
                        SquadRetreatedMapEdge(retreated, lostSoldiers) :: revEventsAfterPatrolFire
                    else
                        match stateAfterCommands.BaseEntrance with
                        | Some zone when zone.IsWoodland && zone.Radius > 0.0f ->
                            let hasExtracting = livingSoldiers |> List.exists (fun (_, s) -> s.ActiveOrder = Extract)
                            let allInZone =
                                not (List.isEmpty livingSoldiers)
                                && (livingSoldiers |> List.forall (fun (_, s) -> Vec3.distance (Vec3.flattenXZ s.Position) (Vec3.flattenXZ zone.Center) <= zone.Radius))
                            if hasExtracting && allInZone then
                                let extracted = livingSoldiers |> List.map fst
                                let nextCache, nextLoot, nextAbandoned =
                                    match bergenCacheAfterCommands with
                                    | CachedAt cachePos when Vec3.distance (Vec3.flattenXZ cachePos) (Vec3.flattenXZ zone.Center) > zone.Radius ->
                                        let abandoned = if List.isEmpty cachedLootAfterCommands then None else Some(cachePos, cachedLootAfterCommands)
                                        Uncached, [], abandoned
                                    | _ -> bergenCacheAfterCommands, cachedLootAfterCommands, state.AbandonedFieldCache
                                let exposure = computeBaseExposureSummary zone extracted finalPatrol input.Sensors.Sightlines
                                Victory(extracted, lostSoldiers), finalSoldiers, nextCache, nextLoot, nextAbandoned, Some exposure,
                                SquadExtracted(extracted, lostSoldiers) :: revEventsAfterPatrolFire
                            else
                                state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.AbandonedFieldCache, state.BaseExposure, revEventsAfterPatrolFire
                        | _ ->
                            match bergenCacheAfterCommands with
                            | CachedAt cachePos ->
                                let hasExtracting = livingSoldiers |> List.exists (fun (_, s) -> s.ActiveOrder = Extract)
                                let allInRadius =
                                    not (List.isEmpty livingSoldiers)
                                    && (livingSoldiers |> List.forall (fun (_, s) -> Vec3.distance s.Position cachePos <= DefaultExtractionRadius))
                                if hasExtracting && allInRadius then
                                    let extracted = livingSoldiers |> List.map fst
                                    Victory(extracted, lostSoldiers), finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.AbandonedFieldCache, state.BaseExposure,
                                    SquadExtracted(extracted, lostSoldiers) :: revEventsAfterPatrolFire
                                else
                                    state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.AbandonedFieldCache, state.BaseExposure, revEventsAfterPatrolFire
                            | Uncached ->
                                state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.AbandonedFieldCache, state.BaseExposure, revEventsAfterPatrolFire
                else
                    state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.AbandonedFieldCache, state.BaseExposure, revEventsAfterPatrolFire

            let patrolAfterDiscovery, lootNodesAfterDiscovery, radioOriginOpt, revEventsAfterDiscovery =
                if outcome = InProgress then
                    stepAlarmPhases
                        stateAfterCommands
                        input.DeltaSeconds
                        stateAfterCommands.EnableQrfTimer
                        (QrfWave.effectiveState stateAfterCommands)
                        input.Sensors
                        finalPatrol
                        lootNodesAfterGrenades
                        revAllEvents
                else
                    finalPatrol, lootNodesAfterGrenades, None, revAllEvents

            let liveSpotterAfterStep =
                QrfPursuer.tryFindLiveSpotterThreatPos effectiveSightRange weatherAfterCommands input.Sensors.Sightlines finalSoldiersAfterOutcome patrolAfterDiscovery

            let qrfStep =
                QrfWave.stepQrf
                    stateForPatrolStep
                    input.DeltaSeconds
                    outcome
                    finalSoldiersAfterOutcome
                    patrolAfterDiscovery
                    isPatrolRouted
                    finalBergenCache
                    finalCachedLoot
                    isRelayRiggedAfterLoot
                    radioOriginOpt
                    liveSpotterAfterStep
                    nextRng
                    revEventsAfterPatrolFire
                    revEventsAfterDiscovery

            let finalPatrolAfterQrf =
                clearActiveRadioCallsIfQrfActive qrfStep.QrfWaveState qrfStep.Patrol

            let finalDrone =
                steppedDrone
                |> Option.map (fun d ->
                    if d.FlightMode = DroneFlightMode.Piloted then
                        match Map.tryFind d.OperatorId qrfStep.Soldiers with
                        | Some op when op.Hp > 0 && isPilotDroneOrder op.ActiveOrder -> d
                        | _ ->
                            { d with
                                FlightMode = DroneFlightMode.HoverLocked
                                TargetPosition = d.Position }
                    else
                        d)

            { state with
                ElapsedSeconds = state.ElapsedSeconds + input.DeltaSeconds
                NightMinutes = nextNightMinutes
                Rng = qrfStep.Rng
                Weather = weatherAfterCommands
                Roe = roeAfterCommands
                Soldiers = qrfStep.Soldiers
                Patrol = finalPatrolAfterQrf
                IsPatrolRouted = qrfStep.IsPatrolRouted
                QrfRemainingSeconds = qrfStep.QrfRemainingSeconds
                QrfWaveState = qrfStep.QrfWaveState
                QrfWaveCount = qrfStep.QrfWaveCount
                QrfDispatchOrigin = qrfStep.QrfDispatchOrigin
                RemainingGarrisonReserve = qrfStep.RemainingGarrisonReserve
                SiteRadioConfirmRemainingSeconds = None
                AmbushAlertElapsedSeconds = None
                EscapedRunnerIds = escapedRunnerIdsAfterStep
                PatrolFallbackState = nextFallbackState
                FallbackElapsedSeconds = nextFallbackElapsed
                Drone = finalDrone
                BergenCache = qrfStep.BergenCache
                CachedBergenLoot = qrfStep.CachedBergenLoot
                LootNodes = lootNodesAfterDiscovery
                TacticalFixtures = tacticalFixturesAfterInteractions
                FirstAidKits = kitsAfterLoot
                LootedMedsIntoKits = lootedMedsAfterLoot
                IsRelayRigged = isRelayRiggedAfterLoot
                ActiveGrenades = activeGrenadesAfterStep
                NextGrenadeId = nextGrenadeIdAfterCommands
                ActiveSmokeClouds = cloudsAfterStep
                NextSmokeCloudId = nextSmokeCloudIdAfterCommands
                BaseExposure = baseExposureAfterOutcome
                AbandonedFieldCache = abandonedCacheAfterOutcome
                Outcome = qrfStep.Outcome },
            List.rev qrfStep.ReversedEvents @ List.rev revSmokeEvents

    let step (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list =
        if state.Outcome <> InProgress then
            state, []
        else
            let stateAfterScrub = SortieResolution.applyScrubCommand state input.Commands
            let maskedInput = { input with Sensors = AmbushOrdnance.maskSightlines stateAfterScrub input.Sensors }
            let stateAfterClaymores, revClaymoreEvents = AmbushClaymores.step stateAfterScrub input.Commands input.DeltaSeconds
            let stateAfterSabotage, revSabotageEvents = SabotageFixtures.step stateAfterClaymores input.Commands input.DeltaSeconds
            let stateAfterGarrisonSync = ParishGarrison.syncSabotageAndHqCollapse stateAfterSabotage
            let stateAfterStep, events = stepInProgress stateAfterGarrisonSync (revSabotageEvents @ revClaymoreEvents) maskedInput
            let spottedState = SabotageFixtures.spotBurning maskedInput.Sensors.Sightlines stateAfterStep
            SortieResolution.finalizeStepActivity spottedState events, events
