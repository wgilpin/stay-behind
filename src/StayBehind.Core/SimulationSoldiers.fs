namespace StayBehind.Core

module internal SimulationSoldiers =
    open SimulationPresets
    open SimulationCommands

    let private canEngageTarget
        (state: SimulationState)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (soldierId: ActorId)
        (targetId: ActorId)
        : bool =
        let effectiveSightRange = Weather.effectiveSightRange state.Weather state.MaxSightRange
        Ai.tryGetEngageableTarget soldierId targetId state.WeaponRange effectiveSightRange sightlines patrol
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
                * Combat.hpRatio soldier.Hp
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
                if canEngageTarget state sensors.Sightlines state.Patrol soldier.Id targetId then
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
                            let nextPos = Vec3.add soldier.Position (Vec3.scale stepDistance steer)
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
                match Map.tryFind nodeId state.LootNodes with
                | Some node when
                    not (List.isEmpty node.Contents)
                    || (node.Kind = LootNodeKind.CommsRelay && canRigRelay state) ->
                    let dist = Vec3.distance soldier.Position node.Position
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
                        let dirToNode = Vec3.normalize (Vec3.sub node.Position soldier.Position)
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
                | _ ->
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

    let resolveRevivals
        (soldiers: Map<ActorId, SoldierState>)
        (initialKits: int)
        (initialRevEvents: SimEvent list)
        : Map<ActorId, SoldierState> * int * SimEvent list =
        soldiers
        |> Map.fold
            (fun (accSoldiers, accKits, accEvents) rescuerId _ ->
                match Map.tryFind rescuerId accSoldiers with
                | Some rescuer when rescuer.Hp > 0 ->
                    match rescuer.ActiveOrder with
                    | ReviveAlly allyId ->
                        if accKits <= 0 || rescuerId = allyId then
                            Map.add rescuerId { rescuer with ActiveOrder = Hold } accSoldiers, accKits, accEvents
                        else
                            match Map.tryFind allyId accSoldiers with
                            | Some ally when ally.Hp <= 0 ->
                                if Vec3.distance rescuer.Position ally.Position <= DefaultRevivalRange then
                                    let restoredHp = min Combat.DefaultRevivedHpCap ally.RevivedCap
                                    let revivedAlly =
                                        { ally with
                                            Hp = restoredHp
                                            RevivedCap = restoredHp
                                            IsSprinting = false
                                            ActiveOrder = Hold
                                            Cover = None }
                                    let updatedRescuer =
                                        { rescuer with
                                            ActiveOrder = Hold
                                            IsSprinting = false }
                                    let nextSoldiers =
                                        accSoldiers
                                        |> Map.add allyId revivedAlly
                                        |> Map.add rescuerId updatedRescuer
                                    nextSoldiers, accKits - 1, AllyRevived(rescuerId, allyId, restoredHp) :: accEvents
                                else
                                    accSoldiers, accKits, accEvents
                            | _ ->
                                Map.add rescuerId { rescuer with ActiveOrder = Hold } accSoldiers, accKits, accEvents
                    | _ -> accSoldiers, accKits, accEvents
                | _ -> accSoldiers, accKits, accEvents)
            (soldiers, initialKits, initialRevEvents)

    let resolveLootInteractions
        (dt: float32)
        (trackAmmo: bool)
        (cachedLoot: SupplyBundle list)
        (stagedDemoParts: int)
        (stagedRelayCodes: int)
        (initialIsRelayRigged: bool)
        (soldiers: Map<ActorId, SoldierState>)
        (lootNodes: Map<NodeId, LootNode>)
        (initialKits: int)
        (initialLootedMeds: int)
        (initialRevEvents: SimEvent list)
        : Map<ActorId, SoldierState> * Map<NodeId, LootNode> * int * int * bool * SimEvent list =
        soldiers
        |> Map.fold
            (fun (accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents) soldierId _ ->
                match Map.tryFind soldierId accSoldiers with
                | Some soldier when soldier.Hp > 0 && Suppression.isPinned soldier.Suppression ->
                    Map.add soldierId (Suppression.enforceSoldierPinning soldier) accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                | Some soldier when soldier.Hp > 0 ->
                    match soldier.ActiveOrder with
                    | Interact nodeId ->
                        match Map.tryFind nodeId accNodes with
                        | Some node when not (List.isEmpty node.Contents) ->
                            if Vec3.distance soldier.Position node.Position <= Logistics.DefaultInteractRadius then
                                let total = max 0.01f node.SearchDurationSeconds
                                let currentRemaining =
                                    match soldier.ActiveInteraction with
                                    | Some(Searching(activeId, rem, _)) when activeId = nodeId -> rem
                                    | _ -> total
                                let nextRemaining = max 0.0f (currentRemaining - dt)
                                if nextRemaining <= 0.0f then
                                    let lootedSoldier, collected, remaining, medsDelta =
                                        Logistics.transferLootToSoldierWithAmmo trackAmmo soldier node.Contents
                                    let completedSoldier =
                                        { lootedSoldier with
                                            ActiveOrder = Hold
                                            ActiveInteraction = None
                                            IsSprinting = false }
                                    let updatedNodes = Map.add nodeId { node with Contents = remaining } accNodes
                                    let nextEvents = LootCollected(soldierId, nodeId, collected.Length) :: accEvents
                                    Map.add soldierId completedSoldier accSoldiers, updatedNodes, accKits + medsDelta, accLootedMeds + medsDelta, accIsRelayRigged, nextEvents
                                else
                                    let searchingSoldier =
                                        { soldier with
                                            ActiveInteraction = Some(Searching(nodeId, nextRemaining, total))
                                            IsSprinting = false }
                                    Map.add soldierId searchingSoldier accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                            else
                                Map.add soldierId { soldier with ActiveInteraction = None } accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                        | Some node when
                            node.Kind = LootNodeKind.CommsRelay
                            && canRigRelayFrom accNodes accSoldiers cachedLoot stagedDemoParts stagedRelayCodes accIsRelayRigged ->
                            if Vec3.distance soldier.Position node.Position <= Logistics.DefaultInteractRadius then
                                let total = max 0.01f node.SearchDurationSeconds
                                let currentRemaining =
                                    match soldier.ActiveInteraction with
                                    | Some(RiggingRelay(activeId, rem, _)) when activeId = nodeId -> rem
                                    | _ -> total
                                let nextRemaining = max 0.0f (currentRemaining - dt)
                                if nextRemaining <= 0.0f then
                                    let completedSoldier =
                                        { soldier with
                                            ActiveOrder = Hold
                                            ActiveInteraction = None
                                            IsSprinting = false }
                                    let nextEvents = RelayRigged(soldierId, nodeId) :: accEvents
                                    Map.add soldierId completedSoldier accSoldiers, accNodes, accKits, accLootedMeds, true, nextEvents
                                else
                                    let riggingSoldier =
                                        { soldier with
                                            ActiveInteraction = Some(RiggingRelay(nodeId, nextRemaining, total))
                                            IsSprinting = false }
                                    Map.add soldierId riggingSoldier accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                            else
                                Map.add soldierId { soldier with ActiveInteraction = None } accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                        | _ ->
                            let cleared =
                                { soldier with
                                    ActiveOrder = Hold
                                    ActiveInteraction = None }
                            Map.add soldierId cleared accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                    | _ ->
                        if soldier.ActiveInteraction.IsSome then
                            Map.add soldierId { soldier with ActiveInteraction = None } accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                        else
                            accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents
                | _ -> accSoldiers, accNodes, accKits, accLootedMeds, accIsRelayRigged, accEvents)
            (soldiers, lootNodes, initialKits, initialLootedMeds, initialIsRelayRigged, initialRevEvents)

    let isPatrolMemberSpotted
        (maxSightRange: float32)
        (droneReconRadius: float32)
        (drone: DroneState option)
        (soldiers: Map<ActorId, SoldierState>)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrolId: ActorId)
        : bool =
        let spottedBySoldier =
            soldiers
            |> Map.exists (fun soldierId soldier ->
                if soldier.Hp <= 0 then
                    false
                else
                    match Map.tryFind (soldierId, patrolId) sightlines with
                    | Some sample -> sample.HasLineOfSight && sample.Distance >= 0.0f && sample.Distance <= maxSightRange
                    | None -> false)

        let spottedByDrone =
            match drone with
            | Some d when d.FlightMode <> DroneFlightMode.Grounded && d.Battery > 0.0f ->
                match Map.tryFind (ActorId DroneObserverId, patrolId) sightlines with
                | Some sample -> sample.HasLineOfSight && sample.Distance >= 0.0f && sample.Distance <= droneReconRadius
                | None -> false
            | _ -> false

        spottedBySoldier || spottedByDrone

    let stepDrone
        (dt: float32)
        (weather: WeatherCondition)
        (soldiers: Map<ActorId, SoldierState>)
        (droneOpt: DroneState option)
        : DroneState option =
        droneOpt
        |> Option.map (fun drone ->
            let operatorOpt = Map.tryFind drone.OperatorId soldiers
            let groundedAtOperatorOrCurrent (fallbackPos: Vec3) =
                let groundedPos =
                    operatorOpt
                    |> Option.bind (fun op -> if op.Hp > 0 then Some op.Position else None)
                    |> Option.defaultValue fallbackPos
                { drone with
                    Position = groundedPos
                    TargetPosition = groundedPos
                    Battery = 0.0f
                    FlightMode = DroneFlightMode.Grounded }

            if not (Weather.canFlyDrone weather) then
                groundDronePreservingBattery soldiers drone
            else
                let maxRange = Weather.droneMaxRange weather DefaultDroneMaxRange
                let drainRate = DefaultDroneBatteryDrainPerSecond * Weather.droneBatteryDrainMultiplier weather
                match drone.FlightMode with
                | DroneFlightMode.Grounded ->
                    match operatorOpt with
                    | Some op when op.Hp > 0 ->
                        { drone with
                            Position = op.Position
                            TargetPosition = op.Position }
                    | _ -> drone
                | DroneFlightMode.Piloted ->
                    let nextBattery = max 0.0f (drone.Battery - drainRate * dt)
                    match operatorOpt with
                    | Some op when op.Hp > 0 && isPilotDroneOrder op.ActiveOrder ->
                        let clampedTarget =
                            clampDroneTarget op.Position maxRange DefaultDroneMapBounds drone.TargetPosition
                        let currentFlat = Vec3.flattenXZ drone.Position
                        let delta = Vec3.sub clampedTarget currentFlat
                        let dist = Vec3.length delta
                        let stepDist = DefaultDroneMoveSpeed * dt
                        let movedPos =
                            if dist <= stepDist || dist <= 1e-4f then
                                clampedTarget
                            else
                                Vec3.add currentFlat (Vec3.scale (stepDist / dist) delta)
                        let finalPos = clampDroneTarget op.Position maxRange DefaultDroneMapBounds movedPos
                        if nextBattery <= 0.0f then
                            groundedAtOperatorOrCurrent finalPos
                        else
                            { drone with
                                Position = finalPos
                                TargetPosition = clampedTarget
                                Battery = nextBattery }
                    | _ ->
                        if nextBattery <= 0.0f then
                            groundedAtOperatorOrCurrent drone.Position
                        else
                            { drone with
                                FlightMode = DroneFlightMode.HoverLocked
                                TargetPosition = drone.Position
                                Battery = nextBattery }
                | DroneFlightMode.HoverLocked ->
                    let nextBattery = max 0.0f (drone.Battery - drainRate * dt)
                    if nextBattery <= 0.0f then
                        groundedAtOperatorOrCurrent drone.Position
                    else
                        { drone with Battery = nextBattery }
                | _ -> drone)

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
            | AttackTarget targetId when canEngageTarget state sensors.Sightlines patrol soldier.Id targetId ->
                { soldier with Cover = Map.tryFind soldier.Id sensors.AdjacentCover }
            | _ -> { soldier with Cover = None }

    let resolveSoldierShot
        (state: SimulationState)
        (soldier: SoldierState)
        (target: PatrolMemberState)
        (sightline: SightlineSample)
        (accPatrol: Map<ActorId, PatrolMemberState>)
        (accLootNodes: Map<NodeId, LootNode>)
        (accRng: DeterministicRng)
        (accEvents: SimEvent list)
        : SoldierState * Map<ActorId, PatrolMemberState> * Map<NodeId, LootNode> * DeterministicRng * SimEvent list =
        let hit, rngAfterShot =
            Combat.resolveShotWithAccuracyForStance
                soldier.Position
                target.Position
                target.Cover
                sightline.TargetCover
                target.Stance
                sightline.Distance
                state.WeaponRange
                (Readiness.accuracyMultiplier soldier.Readiness * Suppression.accuracyMultiplier soldier.Suppression)
                accRng

        let shotEv = ShotFired(soldier.Id, target.Id, soldier.Position, target.Position, hit)

        let nextPatrol, nextLootNodes, eventsAfterHit =
            if hit then
                let nextHp, appliedDamage, downedNow = Combat.applyDamage target.Hp state.WeaponDamage
                let updatedTarget =
                    { target with
                        Hp = nextHp
                        Cover = if nextHp <= 0 then None else target.Cover }
                let dmgEv = ActorDamaged(target.Id, soldier.Id, appliedDamage, nextHp, target.Position)
                let baseEvents = dmgEv :: shotEv :: accEvents
                let allHitEvents, lootAfterDown =
                    if downedNow then
                        let corpseNode = Logistics.createCorpseLootNodeForMember target.IsQrfMember target.Id target.Position
                        ActorDowned(target.Id, target.Position) :: baseEvents,
                        Map.add corpseNode.Id corpseNode accLootNodes
                    else
                        baseEvents, accLootNodes
                Map.add target.Id updatedTarget accPatrol, lootAfterDown, allHitEvents
            else
                accPatrol, accLootNodes, shotEv :: accEvents

        let updatedSoldier =
            { soldier with
                WeaponCooldown = state.SoldierWeaponCooldownSeconds
                AmmoRounds = Combat.consumeShotAmmo state.TrackAmmo soldier.AmmoRounds }
        updatedSoldier, nextPatrol, nextLootNodes, rngAfterShot, eventsAfterHit
