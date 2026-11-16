namespace StayBehind.Core

module Simulation =
    open SimulationPresets
    open SimulationCommands
    open SimulationSoldiers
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
    let canRigRelay (state: SimulationState) : bool = SimulationCommands.canRigRelay state

    let private stepInProgress (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list =
        let hasWoodlandBase = hasWoodlandBaseEntrance state.BaseEntrance
        let rawSoldiersWithCommands, droneAfterCommands, bergenCacheAfterCommands, cachedLootAfterCommands, weatherAfterCommands, roeAfterCommands, revCommandEvents =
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
                    state.StagedDemolitionParts
                    state.StagedRelayCodes
                    state.IsRelayRigged)
                (state.Soldiers, state.Drone, state.BergenCache, state.CachedBergenLoot, state.Weather, state.Roe, [])

        let soldiersWithCommands =
            rawSoldiersWithCommands |> Map.map (fun _ s -> normalizeSoldierPostCommand s)

        if input.DeltaSeconds <= 0.0f then
            { state with
                Weather = weatherAfterCommands
                Roe = roeAfterCommands
                Soldiers = soldiersWithCommands
                Drone = droneAfterCommands
                BergenCache = bergenCacheAfterCommands
                CachedBergenLoot = cachedLootAfterCommands },
            []
        else
            let stateAfterCommands =
                { state with
                    Weather = weatherAfterCommands
                    Roe = roeAfterCommands
                    Drone = droneAfterCommands
                    BergenCache = bergenCacheAfterCommands
                    CachedBergenLoot = cachedLootAfterCommands }
            let effectiveSightRange =
                Weather.effectiveSightRange weatherAfterCommands stateAfterCommands.MaxSightRange
            let droneReconRadius =
                Weather.droneReconRadius weatherAfterCommands DefaultDroneReconRadius
            let rawMovedSoldiers, revMoveEvents =
                soldiersWithCommands
                |> Map.fold
                    (fun (accSoldiers, accEvents) id soldier ->
                        let updated, maybeEvent =
                            stepSoldier stateAfterCommands soldiersWithCommands input.DeltaSeconds input.Sensors soldier

                        let nextEvents =
                            match maybeEvent with
                            | Some ev -> ev :: accEvents
                            | None -> accEvents

                        Map.add id updated accSoldiers, nextEvents)
                    (Map.empty, revCommandEvents)

            let revivedSoldiers, kitsAfterRevival, revEventsAfterRevival =
                resolveRevivals rawMovedSoldiers state.FirstAidKits revMoveEvents

            let lootSteppedSoldiers, lootNodesAfterInteractions, kitsAfterLoot, lootedMedsAfterLoot, isRelayRiggedAfterLoot, revEventsAfterLoot =
                resolveLootInteractions
                    input.DeltaSeconds
                    stateAfterCommands.TrackAmmo
                    stateAfterCommands.CachedBergenLoot
                    stateAfterCommands.StagedDemolitionParts
                    stateAfterCommands.StagedRelayCodes
                    stateAfterCommands.IsRelayRigged
                    revivedSoldiers
                    state.LootNodes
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
                                isPatrolMemberSpotted
                                    effectiveSightRange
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
                if Ai.usesTacticalAwareness stateAfterCommands.PatrolGoal then
                    stepPatrolAwareness
                        input.DeltaSeconds
                        effectiveSightRange
                        weatherAfterCommands
                        input.Sensors.Sightlines
                        movedSoldiersAfterDrone
                        rawSpottedPatrol
                else
                    rawSpottedPatrol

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
                               || not (Combat.canSoldierFire stateAfterCommands.TrackAmmo soldier.AmmoRounds) then
                                None
                            else
                                match soldier.ActiveOrder with
                                | Hold ->
                                    Ai.selectAutonomousPatrolTarget
                                        stateAfterCommands.Roe
                                        isSquadCompromised
                                        soldier
                                        stateAfterCommands.WeaponRange
                                        effectiveSightRange
                                        input.Sensors.Sightlines
                                        accPatrol
                                | AttackTarget targetId ->
                                    Ai.tryGetEngageableTarget
                                        id
                                        targetId
                                        stateAfterCommands.WeaponRange
                                        effectiveSightRange
                                        input.Sensors.Sightlines
                                        accPatrol
                                | _ -> None

                        match maybeTarget with
                        | Some(target, sightline) ->
                            let updatedSoldier, nextPatrol, nextLootNodes, rngAfterShot, eventsAfterHit =
                                resolveSoldierShot stateAfterCommands soldier target sightline accPatrol accLootNodes accRng accEvents
                            Map.add id updatedSoldier accSoldiers, nextPatrol, nextLootNodes, rngAfterShot, eventsAfterHit
                        | None -> Map.add id soldier accSoldiers, accPatrol, accLootNodes, accRng, accEvents)
                    (Map.empty, spottedPatrol, lootNodesAfterInteractions, state.Rng, revEventsAfterLoot)

            let patrolAfterSoldierFire, rngAfterSoldierFire =
                if Ai.usesTacticalAwareness stateAfterCommands.PatrolGoal then
                    let newEventCount = List.length revAfterSoldierFire - List.length revEventsAfterLoot
                    let soldierShots =
                        if newEventCount <= 0 then
                            []
                        else
                            revAfterSoldierFire
                            |> List.take newEventCount
                            |> List.choose (function
                                | ShotFired(shooterId, targetId, shooterPos, _, hit) ->
                                    Some(shooterId, targetId, shooterPos, hit)
                                | _ -> None)
                    applyAmbushContactShock soldierShots patrolAfterSoldierFireRaw rngAfterSoldierFireRaw
                else
                    patrolAfterSoldierFireRaw, rngAfterSoldierFireRaw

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

            let downedPatrolCount =
                patrolAfterSoldierFire
                |> Map.filter (fun _ m -> m.Hp <= 0)
                |> Map.count

            let escapedBeforeStepCount =
                patrolAfterSoldierFire
                |> Map.filter (fun _ m -> m.Hp > 0 && m.Posture = EscapedOffMap)
                |> Map.count

            let activePatrolIdsBeforeStep =
                patrolAfterSoldierFire
                |> Map.toList
                |> List.choose (fun (id, m) ->
                    if m.Hp > 0 && m.Posture <> EscapedOffMap then Some id else None)

            let activePatrolCountBeforeStep = List.length activePatrolIdsBeforeStep
            let brokenPatrolCount = downedPatrolCount + escapedBeforeStepCount

            let runnersBreakTriggered =
                stateAfterCommands.EnablePatrolRunners
                && not state.IsPatrolRouted
                && stateAfterCommands.InitialPatrolCount >= 2
                && downedPatrolCount >= 1
                && activePatrolCountBeforeStep > 0
                && (activePatrolCountBeforeStep <= 1
                    || brokenPatrolCount * 10 >= stateAfterCommands.InitialPatrolCount * 7)

            let patrolPreparedForRunners =
                if runnersBreakTriggered then
                    patrolAfterSoldierFire
                    |> Map.map (fun _ memberState ->
                        let isAlerted =
                            memberState.Awareness >= 1.0f
                            || memberState.Posture = Engaging
                            || memberState.Posture = FallingBack
                            || memberState.Posture = RunningOffMap
                        if memberState.Hp > 0 && memberState.Posture <> EscapedOffMap && isAlerted then
                            { memberState with
                                Posture = RunningOffMap
                                Cover = None
                                Stance = SoldierStance.Standing
                                DwellRemainingSeconds = 0.0f
                                FallbackTarget = None
                                MoveTarget = Some stateAfterCommands.PatrolRetreatExit
                                ShockRemainingSeconds = 0.0f
                                ShockFlinchRemainingSeconds = 0.0f
                                Facing =
                                    directionXZ
                                        memberState.Position
                                        stateAfterCommands.PatrolRetreatExit
                                        memberState.Facing }
                        else
                            memberState)
                else
                    patrolAfterSoldierFire

            let fallbackEligibleIds =
                patrolPreparedForRunners
                |> Map.toList
                |> List.choose (fun (id, m) ->
                    if m.Hp > 0 && m.Posture <> EscapedOffMap && m.Posture <> RunningOffMap then
                        Some id
                    else
                        None)

            let fallbackTriggeredNow =
                not state.IsPatrolRouted
                && not runnersBreakTriggered
                && stateAfterCommands.PatrolFallbackState = PatrolFallbackState.NotTriggered
                && stateAfterCommands.InitialPatrolCount >= 3
                && downedPatrolCount >= 2
                && not (List.isEmpty fallbackEligibleIds)

            let sharedThreatPos =
                patrolPreparedForRunners
                |> Map.tryPick (fun _ m -> m.KnownThreatPosition)

            let patrolPreparedForFallback, activeFallbackState, fallbackElapsedBeforeStep =
                if fallbackTriggeredNow then
                    let assignedTargets = Ai.assignFallbackRallyPoints fallbackEligibleIds
                    let updated =
                        patrolPreparedForRunners
                        |> Map.map (fun id memberState ->
                            if memberState.Hp <= 0
                               || memberState.Posture = EscapedOffMap
                               || memberState.Posture = RunningOffMap then
                                memberState
                            else
                                let rally =
                                    Map.tryFind id assignedTargets
                                    |> Option.defaultValue stateAfterCommands.PatrolRetreatExit
                                let knownThreat = memberState.KnownThreatPosition |> Option.orElse sharedThreatPos
                                { memberState with
                                    Posture = FallingBack
                                    Cover = None
                                    Stance = SoldierStance.Standing
                                    DwellRemainingSeconds = 0.0f
                                    FallbackTarget = Some rally
                                    MoveTarget = Some rally
                                    Awareness = max memberState.Awareness 1.0f
                                    ShockRemainingSeconds = 0.0f
                                    ShockFlinchRemainingSeconds = 0.0f
                                    KnownThreatPosition = knownThreat
                                    Facing = directionXZ memberState.Position rally memberState.Facing })
                    updated, PatrolFallbackState.FallingBack, 0.0f
                else
                    patrolPreparedForRunners, stateAfterCommands.PatrolFallbackState, stateAfterCommands.FallbackElapsedSeconds

            let steppedPatrolRaw =
                patrolPreparedForFallback
                |> Map.map (fun _ memberState ->
                    stepPatrolMember
                        stateAfterCommands
                        state.IsPatrolRouted
                        activeFallbackState
                        input.DeltaSeconds
                        input.Sensors
                        soldiersAfterAttackClear
                        memberState)

            let steppedPatrol, nextFallbackState, nextFallbackElapsed =
                if not state.IsPatrolRouted && activeFallbackState = PatrolFallbackState.FallingBack then
                    let elapsed = fallbackElapsedBeforeStep + input.DeltaSeconds
                    let allLivingArrived =
                        steppedPatrolRaw
                        |> Map.forall (fun _ m ->
                            m.Hp <= 0
                            || m.Posture = EscapedOffMap
                            || m.Posture = RunningOffMap
                            || match m.FallbackTarget with
                               | Some target ->
                                   Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ target) <= Ai.FallbackArrivalRadius
                               | None -> true)
                    if allLivingArrived || elapsed >= Ai.FallbackMaxSeconds then
                        let regroupedPatrol =
                            steppedPatrolRaw
                            |> Map.map (fun id m ->
                                if m.Hp <= 0 || m.Posture = EscapedOffMap || m.Posture = RunningOffMap then
                                    m
                                else
                                    let adjCover = Map.tryFind id input.Sensors.AdjacentCover
                                    let facing =
                                        match m.KnownThreatPosition with
                                        | Some tp -> directionXZ m.Position tp m.Facing
                                        | None -> directionXZ m.Position (Vec3.add m.Position (Vec3.create 0.0f 0.0f 1.0f)) m.Facing
                                    { m with
                                        Posture = Engaging
                                        Cover = adjCover
                                        MoveTarget = None
                                        FallbackTarget = None
                                        Awareness = max m.Awareness 1.0f
                                        Facing = facing
                                        Stance =
                                            if Option.isSome adjCover then
                                                SoldierStance.Standing
                                            else
                                                SoldierStance.Kneeling })
                        regroupedPatrol, PatrolFallbackState.Regrouped, elapsed
                    else
                        steppedPatrolRaw, PatrolFallbackState.FallingBack, elapsed
                else
                    steppedPatrolRaw, activeFallbackState, fallbackElapsedBeforeStep

            let existingEscapedSet = Set.ofList stateAfterCommands.EscapedRunnerIds

            let newlyEscapedRunners =
                steppedPatrol
                |> Map.toList
                |> List.choose (fun (id, m) ->
                    if m.Posture = EscapedOffMap && not (Set.contains id existingEscapedSet) then
                        Some(id, m.Position)
                    else
                        None)

            let escapedRunnerIdsAfterStep =
                stateAfterCommands.EscapedRunnerIds @ (newlyEscapedRunners |> List.map fst)

            let revEventsAfterRunnerEscapes =
                newlyEscapedRunners
                |> List.fold (fun acc (id, pos) -> RunnerEscaped(id, pos) :: acc) revAfterSoldierFire

            let activePatrolRemaining =
                steppedPatrol
                |> Map.exists (fun _ m -> m.Hp > 0 && m.Posture <> EscapedOffMap)

            let routTriggeredNow =
                not state.IsPatrolRouted
                && stateAfterCommands.InitialPatrolCount > 0
                && not activePatrolRemaining

            let isPatrolRouted = state.IsPatrolRouted || routTriggeredNow

            let revEventsAfterRout =
                if routTriggeredNow then
                    PatrolRouted :: revEventsAfterRunnerEscapes
                else
                    revEventsAfterRunnerEscapes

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

            let finalSoldiers, finalPatrol, nextRng, revEventsAfterPatrolFire =
                steppedPatrol
                |> Map.fold
                    (fun (accSoldiers, accPatrol, accRng, accEvents) id memberState ->
                        let maybeTarget =
                            if isPatrolRouted
                               || memberState.Hp <= 0
                               || memberState.Posture <> Engaging
                               || memberState.ShockRemainingSeconds > 0.0f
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

            let allSoldiersDowned =
                not (Map.isEmpty finalSoldiers)
                && (finalSoldiers |> Map.forall (fun _ s -> s.Hp <= 0))

            let outcome, finalSoldiersAfterOutcome, finalBergenCache, finalCachedLoot, baseExposureAfterOutcome, revAllEvents =
                if state.Outcome = InProgress && allSoldiersDowned then
                    Defeat, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.BaseExposure, SquadDefeated :: revEventsAfterPatrolFire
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
                        let clearedSoldiers =
                            finalSoldiers
                            |> Map.map (fun _ s ->
                                { s with
                                    CarryingBergen = false
                                    CarriedBergenLoot = [] })
                        RetreatedMapEdge(retreated, lostSoldiers),
                        clearedSoldiers,
                        Uncached,
                        [],
                        state.BaseExposure,
                        SquadRetreatedMapEdge(retreated, lostSoldiers) :: revEventsAfterPatrolFire
                    else
                        match stateAfterCommands.BaseEntrance with
                        | Some zone when zone.IsWoodland && zone.Radius > 0.0f ->
                            let hasExtractingSoldier =
                                livingSoldiers |> List.exists (fun (_, s) -> s.ActiveOrder = Extract)
                            let allLivingInZone =
                                not (List.isEmpty livingSoldiers)
                                && (livingSoldiers
                                    |> List.forall (fun (_, s) ->
                                        Vec3.distance (Vec3.flattenXZ s.Position) (Vec3.flattenXZ zone.Center) <= zone.Radius))
                            if hasExtractingSoldier && allLivingInZone then
                                let extracted = livingSoldiers |> List.map fst
                                let nextCacheState, nextCachedLoot =
                                    match bergenCacheAfterCommands with
                                    | CachedAt cachePos when
                                        Vec3.distance (Vec3.flattenXZ cachePos) (Vec3.flattenXZ zone.Center) > zone.Radius ->
                                        Uncached, []
                                    | _ ->
                                        bergenCacheAfterCommands, cachedLootAfterCommands
                                let exposureSummary =
                                    computeBaseExposureSummary zone extracted finalPatrol input.Sensors.Sightlines
                                Victory(extracted, lostSoldiers),
                                finalSoldiers,
                                nextCacheState,
                                nextCachedLoot,
                                Some exposureSummary,
                                SquadExtracted(extracted, lostSoldiers) :: revEventsAfterPatrolFire
                            else
                                state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.BaseExposure, revEventsAfterPatrolFire
                        | _ ->
                            match bergenCacheAfterCommands with
                            | CachedAt cachePos ->
                                let hasExtractingSoldier =
                                    livingSoldiers |> List.exists (fun (_, s) -> s.ActiveOrder = Extract)
                                let allLivingInRadius =
                                    not (List.isEmpty livingSoldiers)
                                    && (livingSoldiers
                                        |> List.forall (fun (_, s) -> Vec3.distance s.Position cachePos <= DefaultExtractionRadius))
                                if hasExtractingSoldier && allLivingInRadius then
                                    let extracted = livingSoldiers |> List.map fst
                                    Victory(extracted, lostSoldiers),
                                    finalSoldiers,
                                    bergenCacheAfterCommands,
                                    cachedLootAfterCommands,
                                    state.BaseExposure,
                                    SquadExtracted(extracted, lostSoldiers) :: revEventsAfterPatrolFire
                                else
                                    state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.BaseExposure, revEventsAfterPatrolFire
                            | Uncached ->
                                state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.BaseExposure, revEventsAfterPatrolFire
                else
                    state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, state.BaseExposure, revEventsAfterPatrolFire

            let finalOutcome, finalSoldiersAfterQrf, finalBergenCacheAfterQrf, finalCachedLootAfterQrf, nextQrfRemaining, revAllEventsWithQrf =
                if not stateAfterCommands.EnableQrfTimer then
                    outcome, finalSoldiersAfterOutcome, finalBergenCache, finalCachedLoot, stateAfterCommands.QrfRemainingSeconds, revAllEvents
                elif outcome <> InProgress then
                    let decremented =
                        stateAfterCommands.QrfRemainingSeconds
                        |> Option.map (fun rem -> max 0.0f (rem - input.DeltaSeconds))
                    outcome, finalSoldiersAfterOutcome, finalBergenCache, finalCachedLoot, decremented, revAllEvents
                else
                    match stateAfterCommands.QrfRemainingSeconds with
                    | Some remaining ->
                        let nextRemaining = remaining - input.DeltaSeconds
                        if nextRemaining <= 0.0f then
                            let scattered =
                                finalSoldiersAfterOutcome
                                |> Map.toList
                                |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)
                            let lost =
                                finalSoldiersAfterOutcome
                                |> Map.toList
                                |> List.choose (fun (id, s) -> if s.Hp <= 0 then Some id else None)
                            let strippedSoldiers =
                                finalSoldiersAfterOutcome
                                |> Map.map (fun _ s ->
                                    if s.Hp > 0 then
                                        let nextOrder =
                                            match s.ActiveOrder with
                                            | Interact _ -> Hold
                                            | other -> other
                                        { s with
                                            CarryingBergen = false
                                            CarriedBergenLoot = []
                                            ActiveOrder = nextOrder
                                            ActiveInteraction = None }
                                    else
                                        { s with ActiveInteraction = None })
                            ScatteredByQrf(scattered, lost),
                            strippedSoldiers,
                            Uncached,
                            [],
                            Some 0.0f,
                            SquadScatteredByQrf(scattered, lost) :: revAllEvents
                        else
                            outcome,
                            finalSoldiersAfterOutcome,
                            finalBergenCache,
                            finalCachedLoot,
                            Some nextRemaining,
                            revAllEvents
                    | None ->
                        let shotFiredThisStep =
                            revEventsAfterPatrolFire
                            |> List.exists (function
                                | ShotFired _ -> true
                                | _ -> false)
                        let patrolConfirmedThisStep =
                            finalPatrol
                            |> Map.exists (fun _ m ->
                                m.Hp > 0
                                && m.Posture <> EscapedOffMap
                                && (m.Awareness >= 1.0f || m.Posture = Engaging))
                        let relayRiggedThisStep =
                            isRelayRiggedAfterLoot && not state.IsRelayRigged
                        if shotFiredThisStep || patrolConfirmedThisStep || relayRiggedThisStep then
                            let duration =
                                if stateAfterCommands.QrfTriggerDurationSeconds <= 0.0f then
                                    DefaultQrfDurationSeconds
                                else
                                    clampQrfDuration stateAfterCommands.QrfTriggerDurationSeconds
                            outcome,
                            finalSoldiersAfterOutcome,
                            finalBergenCache,
                            finalCachedLoot,
                            Some duration,
                            QrfTriggered duration :: revAllEvents
                        else
                            outcome,
                            finalSoldiersAfterOutcome,
                            finalBergenCache,
                            finalCachedLoot,
                            None,
                            revAllEvents

            let finalDrone =
                steppedDrone
                |> Option.map (fun d ->
                    if d.FlightMode = DroneFlightMode.Piloted then
                        match Map.tryFind d.OperatorId finalSoldiersAfterQrf with
                        | Some op when op.Hp > 0 && isPilotDroneOrder op.ActiveOrder -> d
                        | _ ->
                            { d with
                                FlightMode = DroneFlightMode.HoverLocked
                                TargetPosition = d.Position }
                    else
                        d)

            { state with
                ElapsedSeconds = state.ElapsedSeconds + input.DeltaSeconds
                Rng = nextRng
                Weather = weatherAfterCommands
                Roe = roeAfterCommands
                Soldiers = finalSoldiersAfterQrf
                Patrol = finalPatrol
                IsPatrolRouted = isPatrolRouted
                QrfRemainingSeconds = nextQrfRemaining
                EscapedRunnerIds = escapedRunnerIdsAfterStep
                PatrolFallbackState = nextFallbackState
                FallbackElapsedSeconds = nextFallbackElapsed
                Drone = finalDrone
                BergenCache = finalBergenCacheAfterQrf
                CachedBergenLoot = finalCachedLootAfterQrf
                LootNodes = lootNodesAfterShots
                FirstAidKits = kitsAfterLoot
                LootedMedsIntoKits = lootedMedsAfterLoot
                IsRelayRigged = isRelayRiggedAfterLoot
                BaseExposure = baseExposureAfterOutcome
                Outcome = finalOutcome },
            List.rev revAllEventsWithQrf

    let step (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list =
        if state.Outcome <> InProgress then
            state, []
        else
            stepInProgress state input
