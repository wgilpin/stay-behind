namespace StayBehind.Core

module internal SimulationSoldiers =
    open SimulationPresets
    open SimulationCommands

    let private canEngageTarget
        (state: SimulationState)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (soldier: SoldierState)
        (targetId: ActorId)
        : bool =
        let weaponRange = Acoustics.effectiveWeaponRange state.WeaponRange state.Weather soldier
        let soldierSightRange = Acoustics.effectiveSoldierSightRange state.MaxSightRange state.Weather soldier
        Ai.tryGetEngageableTarget soldier.Id targetId weaponRange soldierSightRange sightlines patrol
        |> Option.isSome

    let normalizedSteer (navSteers: Map<ActorId, Vec3>) (actorId: ActorId) : Vec3 * bool =
        let rawSteer = navSteers |> Map.tryFind actorId |> Option.defaultValue Vec3.zero
        let steer = Vec3.normalize rawSteer
        steer, Vec3.lengthSq steer > 1e-6f

    let advanceTowardDestination
        (position: Vec3)
        (destination: Vec3)
        (stepDistance: float32)
        (arrivalRadius: float32)
        (steer: Vec3)
        (hasSteer: bool)
        : Vec3 * bool =
        let distToDest = Vec3.distance position destination
        let dirToDest = Vec3.normalize (Vec3.sub destination position)
        let steerAlignsWithTarget = hasSteer && Vec3.dot steer dirToDest > 0.7f

        if distToDest <= arrivalRadius || (steerAlignsWithTarget && distToDest <= stepDistance) then
            destination, true
        elif hasSteer then
            let nextPos = Vec3.add position (Vec3.scale stepDistance steer)
            if Vec3.distance nextPos destination <= arrivalRadius then
                destination, true
            else
                nextPos, false
        else
            position, false

    let private stepMovementStamina
        (dt: float32)
        (isSprinting: bool)
        (maxStam: float32)
        (availStamina: float32)
        : float32 * float32 * bool =
        if isSprinting && availStamina > 0.0f then
            Readiness.consumeSprintStamina dt true availStamina
        else
            1.0f, Readiness.regenerateStamina dt maxStam availStamina, false

    let stepSoldier
        (state: SimulationState)
        (soldiers: Map<ActorId, SoldierState>)
        (dt: float32)
        (sensors: SensorSnapshot)
        (soldier: SoldierState)
        : SoldierState * SimEvent option =
        if soldier.Hp <= 0 then
            let nextReadiness = Readiness.stepDecay 0.0f soldier.Readiness
            let maxStam = Readiness.maxStamina nextReadiness
            { soldier with
                Readiness = nextReadiness
                Stamina = System.Math.Clamp(soldier.Stamina, 0.0f, maxStam)
                IsSprinting = false
                Stance = SoldierStance.Standing
                ActiveOrder = Hold
                Cover = None
                ActiveInteraction = None
                Suppression = 0.0f },
            None
        else
            let nextReadiness = Readiness.stepDecay dt soldier.Readiness
            let maxStam = Readiness.maxStamina nextReadiness
            let availStamina = System.Math.Clamp(soldier.Stamina, 0.0f, maxStam)
            let bergenMultiplier =
                if soldier.CarryingBergen then
                    BergenMoveSpeedMultiplier
                else
                    1.0f
            let stanceMultiplier =
                match soldier.Stance with
                | SoldierStance.Kneeling -> KneelingMoveSpeedMultiplier
                | SoldierStance.Prone -> ProneMoveSpeedMultiplier
                | _ -> 1.0f
            let isPinned = Suppression.isPinned soldier.Suppression
            let canSprint = not isPinned && soldier.IsSprinting && soldier.Stance = SoldierStance.Standing
            let baseEffectiveMoveSpeed =
                state.BaseMoveSpeed
                * bergenMultiplier
                * stanceMultiplier
                * Combat.moveSpeedMultiplier soldier.Hp
                * Suppression.moveSpeedMultiplier soldier.Suppression
            let steer, hasSteer = normalizedSteer sensors.NavSteer soldier.Id

            match soldier.ActiveOrder with
            | MoveTo dest ->
                let distToDest = Vec3.distance soldier.Position dest
                if distToDest <= state.ArrivalRadius then
                    { soldier with
                        Position = dest
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false
                        ActiveOrder = Hold },
                    Some(SoldierArrived(soldier.Id, dest))
                elif hasSteer then
                    let sprintFactor, nextStamina, stillSprinting =
                        stepMovementStamina dt canSprint maxStam availStamina
                    let stepDistance = baseEffectiveMoveSpeed * sprintFactor * dt
                    let nextPos, arrived =
                        advanceTowardDestination
                            soldier.Position
                            dest
                            stepDistance
                            state.ArrivalRadius
                            steer
                            hasSteer

                    if arrived then
                        { soldier with
                            Position = nextPos
                            Readiness = nextReadiness
                            Stamina = nextStamina
                            IsSprinting = false
                            ActiveOrder = Hold },
                        Some(SoldierArrived(soldier.Id, dest))
                    else
                        { soldier with
                            Position = nextPos
                            Readiness = nextReadiness
                            Stamina = nextStamina
                            IsSprinting = stillSprinting },
                        None
                else
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false },
                    None
            | AttackTarget targetId ->
                if canEngageTarget state sensors.Sightlines state.Patrol soldier targetId then
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false },
                    None
                else
                    match Map.tryFind targetId state.Patrol with
                    | Some target when target.Hp > 0 && target.Posture <> EscapedOffMap ->
                        if hasSteer && Vec3.distance soldier.Position target.Position > state.ArrivalRadius then
                            let sprintFactor, nextStamina, stillSprinting =
                                stepMovementStamina dt canSprint maxStam availStamina
                            let stepDistance = baseEffectiveMoveSpeed * sprintFactor * dt
                            let distToTarget = Vec3.distance soldier.Position target.Position
                            let desiredStop =
                                max state.ArrivalRadius (Acoustics.effectiveWeaponRange state.WeaponRange state.Weather soldier * 0.5f)
                            let moveDist =
                                if distToTarget > desiredStop && stepDistance > distToTarget - desiredStop then
                                    distToTarget - desiredStop
                                else
                                    stepDistance
                            let nextPos = Vec3.add soldier.Position (Vec3.scale moveDist steer)
                            { soldier with
                                Position = nextPos
                                Readiness = nextReadiness
                                Stamina = nextStamina
                                IsSprinting = stillSprinting },
                            None
                        else
                            { soldier with
                                Readiness = nextReadiness
                                Stamina = Readiness.regenerateStamina dt maxStam availStamina
                                IsSprinting = false },
                            None
                    | _ ->
                        { soldier with
                            Readiness = nextReadiness
                            Stamina = Readiness.regenerateStamina dt maxStam availStamina
                            IsSprinting = false
                            ActiveOrder = Hold },
                        None
            | ReviveAlly allyId ->
                if state.FirstAidKits <= 0 || allyId = soldier.Id then
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false
                        ActiveOrder = Hold },
                    None
                else
                    match Map.tryFind allyId soldiers with
                    | Some ally when ally.Hp <= 0 ->
                        let dist = Vec3.distance soldier.Position ally.Position
                        if dist <= DefaultRevivalRange then
                            { soldier with
                                Readiness = nextReadiness
                                Stamina = Readiness.regenerateStamina dt maxStam availStamina
                                IsSprinting = false },
                            None
                        elif hasSteer then
                            let sprintFactor, nextStamina, stillSprinting =
                                stepMovementStamina dt canSprint maxStam availStamina
                            let stepDistance = baseEffectiveMoveSpeed * sprintFactor * dt
                            let dirToAlly = Vec3.normalize (Vec3.sub ally.Position soldier.Position)
                            let steerAligns = Vec3.dot steer dirToAlly > 0.9f
                            let moveDist =
                                if steerAligns && stepDistance >= dist then
                                    max 0.0f (dist - DefaultRevivalRange * 0.5f)
                                else
                                    stepDistance
                            let nextPos = Vec3.add soldier.Position (Vec3.scale moveDist steer)
                            { soldier with
                                Position = nextPos
                                Readiness = nextReadiness
                                Stamina = nextStamina
                                IsSprinting = stillSprinting },
                            None
                        else
                            { soldier with
                                Readiness = nextReadiness
                                Stamina = Readiness.regenerateStamina dt maxStam availStamina
                                IsSprinting = false },
                            None
                    | _ ->
                        { soldier with
                            Readiness = nextReadiness
                            Stamina = Readiness.regenerateStamina dt maxStam availStamina
                            IsSprinting = false
                            ActiveOrder = Hold },
                        None
            | Extract ->
                let extractTargetOpt =
                    match state.BaseEntrance with
                    | Some zone when zone.IsWoodland && zone.Radius > 0.0f ->
                        Some(zone.Center, zone.Radius, true)
                    | _ ->
                        match state.BergenCache with
                        | CachedAt cachePos -> Some(cachePos, DefaultExtractionRadius, false)
                        | Uncached -> None
                match extractTargetOpt with
                | Some(targetPos, targetRadius, flattenXz) ->
                    let dist =
                        if flattenXz then
                            Vec3.distance (Vec3.flattenXZ soldier.Position) (Vec3.flattenXZ targetPos)
                        else
                            Vec3.distance soldier.Position targetPos
                    if dist <= targetRadius then
                        { soldier with
                            Readiness = nextReadiness
                            Stamina = Readiness.regenerateStamina dt maxStam availStamina
                            IsSprinting = false },
                        None
                    elif hasSteer then
                        let sprintFactor, nextStamina, stillSprinting =
                            stepMovementStamina dt canSprint maxStam availStamina
                        let stepDistance = baseEffectiveMoveSpeed * sprintFactor * dt
                        let dirToTarget =
                            if flattenXz then
                                Vec3.normalize (Vec3.flattenXZ (Vec3.sub targetPos soldier.Position))
                            else
                                Vec3.normalize (Vec3.sub targetPos soldier.Position)
                        let steerCheck = if flattenXz then Vec3.flattenXZ steer else steer
                        let steerAligns = Vec3.dot steerCheck dirToTarget > 0.7f
                        let candidatePos = Vec3.add soldier.Position (Vec3.scale stepDistance steer)
                        let candDist =
                            if flattenXz then
                                Vec3.distance (Vec3.flattenXZ candidatePos) (Vec3.flattenXZ targetPos)
                            else
                                Vec3.distance candidatePos targetPos
                        let nextPos =
                            if candDist <= targetRadius then
                                candidatePos
                            elif steerAligns && stepDistance >= dist then
                                let moveDist = max 0.0f (dist - targetRadius * 0.5f)
                                Vec3.add soldier.Position (Vec3.scale moveDist steer)
                            else
                                candidatePos
                        let nextDist =
                            if flattenXz then
                                Vec3.distance (Vec3.flattenXZ nextPos) (Vec3.flattenXZ targetPos)
                            else
                                Vec3.distance nextPos targetPos
                        let insideNow = nextDist <= targetRadius
                        { soldier with
                            Position = nextPos
                            Readiness = nextReadiness
                            Stamina = nextStamina
                            IsSprinting = if insideNow then false else stillSprinting },
                        None
                    else
                        { soldier with
                            Readiness = nextReadiness
                            Stamina = Readiness.regenerateStamina dt maxStam availStamina
                            IsSprinting = false },
                        None
                | None ->
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false
                        ActiveOrder = Hold },
                    None
            | RetreatMapEdge ->
                if isInMapEdgeRetreatZone soldier.Position then
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false },
                    None
                elif hasSteer then
                    let sprintFactor, nextStamina, stillSprinting =
                        stepMovementStamina dt canSprint maxStam availStamina
                    let stepDistance = baseEffectiveMoveSpeed * sprintFactor * dt
                    let dist = Vec3.distance (Vec3.flattenXZ soldier.Position) (Vec3.flattenXZ DefaultMapEdgeRetreatTarget)
                    let dirToTarget = Vec3.normalize (Vec3.flattenXZ (Vec3.sub DefaultMapEdgeRetreatTarget soldier.Position))
                    let steerAligns = Vec3.dot (Vec3.flattenXZ steer) dirToTarget > 0.7f
                    let candidatePos = Vec3.add soldier.Position (Vec3.scale stepDistance steer)
                    let nextPos =
                        if isInMapEdgeRetreatZone candidatePos then
                            candidatePos
                        elif steerAligns && stepDistance >= dist then
                            Vec3.create DefaultMapEdgeRetreatTarget.X soldier.Position.Y DefaultMapEdgeRetreatTarget.Z
                        else
                            candidatePos
                    let insideNow = isInMapEdgeRetreatZone nextPos
                    { soldier with
                        Position = nextPos
                        Readiness = nextReadiness
                        Stamina = nextStamina
                        IsSprinting = if insideNow then false else stillSprinting },
                    None
                else
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false },
                    None
            | Interact nodeId ->
                if isPinned then
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false
                        ActiveOrder = Hold
                        ActiveInteraction = None },
                    None
                else
                let interactTargetOpt =
                    match Map.tryFind nodeId state.LootNodes with
                    | Some node when not (List.isEmpty node.Contents) ->
                        Some node.Position
                    | _ ->
                        match Map.tryFind nodeId state.TacticalFixtures with
                        | Some fixture when Sabotage.canBreachFixture soldier fixture ->
                            Some fixture.Position
                        | _ -> None
                match interactTargetOpt with
                | Some targetPos ->
                    let dist = Vec3.distance soldier.Position targetPos
                    if dist <= Logistics.DefaultInteractRadius then
                        { soldier with
                            Readiness = nextReadiness
                            Stamina = Readiness.regenerateStamina dt maxStam availStamina
                            IsSprinting = false },
                        None
                    elif hasSteer then
                        let sprintFactor, nextStamina, stillSprinting =
                            stepMovementStamina dt canSprint maxStam availStamina
                        let stepDistance = baseEffectiveMoveSpeed * sprintFactor * dt
                        let dirToNode = Vec3.normalize (Vec3.sub targetPos soldier.Position)
                        let steerAligns = Vec3.dot steer dirToNode > 0.9f
                        let moveDist =
                            if steerAligns && stepDistance >= dist then
                                max 0.0f (dist - Logistics.DefaultInteractRadius * 0.5f)
                            else
                                stepDistance
                        let nextPos = Vec3.add soldier.Position (Vec3.scale moveDist steer)
                        { soldier with
                            Position = nextPos
                            Readiness = nextReadiness
                            Stamina = nextStamina
                            IsSprinting = stillSprinting
                            ActiveInteraction = None },
                        None
                    else
                        { soldier with
                            Readiness = nextReadiness
                            Stamina = Readiness.regenerateStamina dt maxStam availStamina
                            IsSprinting = false
                            ActiveInteraction = None },
                        None
                | None ->
                    { soldier with
                        Readiness = nextReadiness
                        Stamina = Readiness.regenerateStamina dt maxStam availStamina
                        IsSprinting = false
                        ActiveOrder = Hold
                        ActiveInteraction = None },
                    None
            | PilotDrone _ ->
                { soldier with
                    Readiness = nextReadiness
                    Stamina = Readiness.regenerateStamina dt maxStam availStamina
                    Stance = SoldierStance.Kneeling
                    IsSprinting = false },
                None
            | _ ->
                { soldier with
                    Readiness = nextReadiness
                    Stamina = Readiness.regenerateStamina dt maxStam availStamina
                    IsSprinting = false },
                None

    let isPatrolMemberSpottedWithLight
        (maxSightRange: float32)
        (weather: WeatherCondition)
        (dawnLightLevel: float32)
        (droneReconRadius: float32)
        (drone: DroneState option)
        (soldiers: Map<ActorId, SoldierState>)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrolId: ActorId)
        : bool =
        let effectiveSightRange = Weather.effectiveSightRangeWithLight weather dawnLightLevel maxSightRange
        let spottedBySoldier =
            soldiers
            |> Map.exists (fun soldierId soldier ->
                if soldier.Hp <= 0 then
                    false
                else
                    match Map.tryFind (soldierId, patrolId) sightlines with
                    | Some sample -> sample.HasLineOfSight && sample.Distance >= 0.0f && sample.Distance <= effectiveSightRange
                    | None -> false)

        let spottedByDrone =
            match drone with
            | Some d when d.FlightMode <> DroneFlightMode.Grounded && d.Battery > 0.0f ->
                match Map.tryFind (ActorId DroneObserverId, patrolId) sightlines with
                | Some sample -> sample.HasLineOfSight && sample.Distance >= 0.0f && sample.Distance <= droneReconRadius
                | None -> false
            | _ -> false

        spottedBySoldier || spottedByDrone

    let isPatrolMemberSpotted
        (maxSightRange: float32)
        (weather: WeatherCondition)
        (droneReconRadius: float32)
        (drone: DroneState option)
        (soldiers: Map<ActorId, SoldierState>)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrolId: ActorId)
        : bool =
        isPatrolMemberSpottedWithLight maxSightRange weather 0.0f droneReconRadius drone soldiers sightlines patrolId

    let snapSoldierCover
        (state: SimulationState)
        (sensors: SensorSnapshot)
        (patrol: Map<ActorId, PatrolMemberState>)
        (soldier: SoldierState)
        : SoldierState =
        if soldier.Hp <= 0 then
            { soldier with Cover = None }
        else
            match soldier.ActiveOrder with
            | Hold -> { soldier with Cover = Map.tryFind soldier.Id sensors.AdjacentCover }
            | PilotDrone _ -> { soldier with Cover = Map.tryFind soldier.Id sensors.AdjacentCover }
            | AttackTarget targetId when canEngageTarget state sensors.Sightlines patrol soldier targetId ->
                { soldier with Cover = Map.tryFind soldier.Id sensors.AdjacentCover }
            | _ -> { soldier with Cover = None }

    let private usesCovertOrRaidAmbushRules (state: SimulationState) (soldier: SoldierState) : bool =
        state.TrackAmmo
        || state.EnableQrfTimer
        || Option.isSome state.BaseEntrance
        || soldier.ActiveWeaponSlot <> ActiveWeaponSlot.Primary
        || soldier.Loadout.PrimaryWeapon <> PrimaryWeaponKind.Unsuppressed556

    let isUnseenAmbushStrike
        (state: SimulationState)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrolEligibleForAmbush: bool)
        (wasSprintingBeforeStep: bool)
        (soldier: SoldierState)
        (target: PatrolMemberState)
        : bool =
        let isDeliberate =
            not wasSprintingBeforeStep
            && not soldier.IsSprinting
            && not (Suppression.isPinned soldier.Suppression)
        if not isDeliberate || not patrolEligibleForAmbush || not (Acoustics.isTargetUnsuspecting target) then
            false
        elif Ai.usesTacticalAwareness state.PatrolGoal && usesCovertOrRaidAmbushRules state soldier then
            not (Ai.canPatrolMemberSeeSoldier effectiveSightRange state.Weather sightlines target soldier)
        else
            Acoustics.isGuaranteedStealthStrike soldier target

    let resolveSoldierShot
        (state: SimulationState)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrolEligibleForAmbush: bool)
        (wasSprintingBeforeStep: bool)
        (soldier: SoldierState)
        (target: PatrolMemberState)
        (sightline: SightlineSample)
        (accPatrol: Map<ActorId, PatrolMemberState>)
        (accLootNodes: Map<NodeId, LootNode>)
        (accRng: DeterministicRng)
        (accEvents: SimEvent list)
        : SoldierState * Map<ActorId, PatrolMemberState> * Map<NodeId, LootNode> * DeterministicRng * SimEvent list =
        let weaponRange = Acoustics.effectiveWeaponRange state.WeaponRange state.Weather soldier
        let isDeliberate =
            not wasSprintingBeforeStep
            && not soldier.IsSprinting
            && not (Suppression.isPinned soldier.Suppression)
        let isAmbushStrike =
            isUnseenAmbushStrike
                state
                effectiveSightRange
                sightlines
                patrolEligibleForAmbush
                wasSprintingBeforeStep
                soldier
                target
        let canSubsonicSilenceWitness =
            soldier.ActiveWeaponSlot = ActiveWeaponSlot.Sidearm9mm
            || (soldier.ActiveWeaponSlot = ActiveWeaponSlot.Primary
                && soldier.Loadout.PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr
                && not target.IsArmoured)
        let isSubsonicWitnessSilencing =
            isDeliberate
            && patrolEligibleForAmbush
            && canSubsonicSilenceWitness
            && target.Posture = Investigating
            && Acoustics.isTargetUnalerted target
            && not (Ai.canPatrolMemberSeeSoldier effectiveSightRange state.Weather sightlines target soldier)
        let isGuaranteedMelee =
            soldier.ActiveWeaponSlot = ActiveWeaponSlot.DaggerFs
            && isDeliberate
        let hit, rngAfterShot =
            if isAmbushStrike || isSubsonicWitnessSilencing || isGuaranteedMelee then
                true, accRng
            else
                Combat.resolveShotWithAccuracyForStance
                    soldier.Position
                    target.Position
                    target.Cover
                    sightline.TargetCover
                    target.Stance
                    sightline.Distance
                    weaponRange
                    (Readiness.accuracyMultiplier soldier.Readiness * Suppression.accuracyMultiplier soldier.Suppression)
                    accRng

        let shotEv = ShotFired(soldier.Id, target.Id, soldier.Position, target.Position, hit)

        let nextPatrol, nextLootNodes, eventsAfterHit =
            if hit then
                let damage = Acoustics.resolveShotDamage isAmbushStrike isSubsonicWitnessSilencing state.WeaponDamage soldier target
                let nextHp, appliedDamage, downedNow = Combat.applyDamage target.Hp damage
                let updatedTarget =
                    { target with
                        Hp = nextHp
                        Cover = if nextHp <= 0 then None else target.Cover }
                let dmgEv = ActorDamaged(target.Id, soldier.Id, appliedDamage, nextHp, target.Position)
                let baseEvents = dmgEv :: shotEv :: accEvents
                let allHitEvents, lootAfterDown =
                    if downedNow then
                        let tier = Acoustics.tierForSoldier soldier
                        let isSilentKill = Acoustics.isSilentElimination tier target
                        let corpseNode =
                            Logistics.createCorpseLootNodeForKill isSilentKill target.IsQrfMember target.Id target.Position
                        ActorDowned(target.Id, target.Position) :: baseEvents,
                        Map.add corpseNode.Id corpseNode accLootNodes
                    else
                        baseEvents, accLootNodes
                Map.add target.Id updatedTarget accPatrol, lootAfterDown, allHitEvents
            else
                accPatrol, accLootNodes, shotEv :: accEvents

        let ammoUpdatedSoldier = Acoustics.consumeActiveWeaponAmmo state.TrackAmmo soldier
        let updatedSoldier =
            { ammoUpdatedSoldier with
                WeaponCooldown = state.SoldierWeaponCooldownSeconds }
        updatedSoldier, nextPatrol, nextLootNodes, rngAfterShot, eventsAfterHit
