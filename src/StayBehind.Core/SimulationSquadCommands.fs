namespace StayBehind.Core

module internal SimulationSquadCommands =
    open SimulationPresets

    type CommandState =
        Map<ActorId, SoldierState> *
        DroneState option *
        BergenCacheState *
        SupplyBundle list *
        WeatherCondition *
        SquadRoe *
        SimEvent list

    let isLivingPatrolTarget (patrol: Map<ActorId, PatrolMemberState>) (targetId: ActorId) : bool =
        match Map.tryFind targetId patrol with
        | Some target -> target.Hp > 0 && target.Posture <> EscapedOffMap
        | None -> false

    let isPilotDroneOrder (order: ActiveOrder) : bool =
        match order with
        | PilotDrone _ -> true
        | _ -> false

    let hoverLockIfPilotedBy (actorId: ActorId) (droneOpt: DroneState option) : DroneState option =
        droneOpt
        |> Option.map (fun drone ->
            if drone.OperatorId = actorId && drone.FlightMode = DroneFlightMode.Piloted then
                { drone with
                    FlightMode = DroneFlightMode.HoverLocked
                    TargetPosition = drone.Position }
            else
                drone)

    let releasePilotOrderIfGrounded
        (droneOpt: DroneState option)
        (soldiers: Map<ActorId, SoldierState>)
        : Map<ActorId, SoldierState> =
        match droneOpt with
        | Some drone when drone.FlightMode = DroneFlightMode.Grounded ->
            match Map.tryFind drone.OperatorId soldiers with
            | Some op when isPilotDroneOrder op.ActiveOrder ->
                Map.add
                    drone.OperatorId
                    { op with
                        ActiveOrder = Hold
                        Stance = SoldierStance.Standing
                        IsSprinting = false }
                    soldiers
            | _ -> soldiers
        | _ -> soldiers

    let groundDronePreservingBattery
        (soldiers: Map<ActorId, SoldierState>)
        (drone: DroneState)
        : DroneState =
        let syncedPos =
            match Map.tryFind drone.OperatorId soldiers with
            | Some op when op.Hp > 0 -> op.Position
            | _ -> drone.Position
        { drone with
            FlightMode = DroneFlightMode.Grounded
            Position = syncedPos
            TargetPosition = syncedPos }

    let preservedMoveStance (soldier: SoldierState) : SoldierStance =
        if isPilotDroneOrder soldier.ActiveOrder then
            SoldierStance.Standing
        else
            soldier.Stance

    let holdDownedSoldier (soldier: SoldierState) : SoldierState =
        { soldier with
            ActiveOrder = Hold
            Stance = SoldierStance.Standing
            IsSprinting = false
            Cover = None
            ActiveInteraction = None }

    let cancelActiveInteraction (soldier: SoldierState) : SoldierState =
        let nextOrder =
            match soldier.ActiveOrder with
            | Interact _ -> Hold
            | other -> other
        { soldier with
            ActiveOrder = nextOrder
            ActiveInteraction = None }

    let private startExtract (soldier: SoldierState) : SoldierState =
        { soldier with
            ActiveOrder = Extract
            Stance = SoldierStance.Standing
            IsSprinting = true
            Cover = None }

    let private startRetreatMapEdge (soldier: SoldierState) : SoldierState =
        { soldier with
            CarryingBergen = false
            CarriedBergenLoot = []
            ActiveInteraction = None
            ActiveOrder = RetreatMapEdge
            Stance = SoldierStance.Standing
            IsSprinting = true
            Cover = None }

    let private hoverLockOperatorDrone
        (soldiers: Map<ActorId, SoldierState>)
        (droneOpt: DroneState option)
        : DroneState option =
        match droneOpt with
        | Some drone ->
            match Map.tryFind drone.OperatorId soldiers with
            | Some op when op.Hp > 0 -> hoverLockIfPilotedBy drone.OperatorId droneOpt
            | _ -> droneOpt
        | None -> None

    let applyCacheBergens
        (actorId: ActorId)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        match bergenCache, Map.tryFind actorId soldiers with
        | Uncached, Some soldier when soldier.Hp > 0 ->
            let clearedLootSoldiers, nextCachedLoot =
                Logistics.cacheSoldiersBergenLoot soldiers cachedLoot
            let clearedSoldiers =
                clearedLootSoldiers
                |> Map.map (fun id s ->
                    if id = actorId then
                        let nextOrder =
                            if isPilotDroneOrder s.ActiveOrder || (match s.ActiveOrder with | Interact _ -> true | _ -> false) then
                                Hold
                            else
                                s.ActiveOrder
                        { s with
                            CarryingBergen = false
                            ActiveOrder = nextOrder
                            ActiveInteraction = None
                            Stance = preservedMoveStance s }
                    else
                        { s with CarryingBergen = false })
            let cachePos = soldier.Position
            clearedSoldiers, hoverLockIfPilotedBy actorId droneOpt, CachedAt cachePos, nextCachedLoot, weather, roe, BergensCached(actorId, cachePos) :: revEvents
        | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applyRetrieveBergens
        (actorId: ActorId)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        match bergenCache, Map.tryFind actorId soldiers with
        | CachedAt cachePos, Some soldier when
            soldier.Hp > 0
            && Vec3.distance soldier.Position cachePos <= DefaultExtractionRadius ->
            let retrievedSoldiers, nextCachedLoot, nextCacheState, _depositedCount, reShouldered =
                Logistics.retrieveOrDepositAtCache
                    actorId
                    cachePos
                    DefaultExtractionRadius
                    soldiers
                    cachedLoot
            let nextSoldiers =
                retrievedSoldiers
                |> Map.map (fun id s ->
                    let sanitizedStance =
                        if s.CarryingBergen && s.Stance = SoldierStance.Prone then
                            SoldierStance.Kneeling
                        else
                            s.Stance
                    if id = actorId then
                        let nextOrder =
                            if isPilotDroneOrder s.ActiveOrder || (match s.ActiveOrder with | Interact _ -> true | _ -> false) then
                                Hold
                            else
                                s.ActiveOrder
                        { s with
                            ActiveOrder = nextOrder
                            ActiveInteraction = None
                            Stance = sanitizedStance }
                    else
                        { s with Stance = sanitizedStance })
            let nextEvents =
                if reShouldered then
                    BergensRetrieved(actorId, cachePos) :: revEvents
                else
                    revEvents
            nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, nextCacheState, nextCachedLoot, weather, roe, nextEvents
        | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applyPilotDrone
        (actorId: ActorId)
        (destination: Vec3)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        match droneOpt, Map.tryFind actorId soldiers with
        | Some drone, Some soldier when
            Weather.canFlyDrone weather
            && drone.OperatorId = actorId
            && soldier.Hp > 0
            && drone.Battery > 0.0f ->
            let maxRange = Weather.droneMaxRange weather DefaultDroneMaxRange
            let clampedTarget =
                clampDroneTarget soldier.Position maxRange DefaultDroneMapBounds destination
            let nextSoldiers =
                Map.add
                    actorId
                    { soldier with
                        ActiveOrder = PilotDrone clampedTarget
                        Stance = SoldierStance.Kneeling
                        IsSprinting = false
                        ActiveInteraction = None }
                    soldiers
            let nextDrone =
                { drone with
                    FlightMode = DroneFlightMode.Piloted
                    TargetPosition = clampedTarget }
            nextSoldiers, Some nextDrone, bergenCache, cachedLoot, weather, roe, revEvents
        | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applyGroundDrone
        (maybeActorId: ActorId option)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        match droneOpt with
        | Some drone ->
            let authorized =
                match maybeActorId with
                | Some actorId -> drone.OperatorId = actorId
                | None -> true
            if authorized then
                let groundedDrone = groundDronePreservingBattery soldiers drone
                let nextSoldiers = releasePilotOrderIfGrounded (Some groundedDrone) soldiers
                nextSoldiers, Some groundedDrone, bergenCache, cachedLoot, weather, roe, revEvents
            else
                soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | None -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applySetWeather
        (nextWeather: WeatherCondition)
        ((soldiers, droneOpt, bergenCache, cachedLoot, _weather, roe, revEvents): CommandState)
        : CommandState =
        if Weather.canFlyDrone nextWeather then
            soldiers, droneOpt, bergenCache, cachedLoot, nextWeather, roe, revEvents
        else
            let groundedDroneOpt =
                droneOpt |> Option.map (groundDronePreservingBattery soldiers)
            let nextSoldiers = releasePilotOrderIfGrounded groundedDroneOpt soldiers
            nextSoldiers, groundedDroneOpt, bergenCache, cachedLoot, nextWeather, roe, revEvents

    let applySetSquadRoe
        (nextRoe: SquadRoe)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        let validRoe =
            if System.Enum.IsDefined(typeof<SquadRoe>, nextRoe) then nextRoe else roe
        soldiers, droneOpt, bergenCache, cachedLoot, weather, validRoe, revEvents

    let applyExtract
        (allowExtractGate: bool)
        (hasWoodlandBase: bool)
        (actorId: ActorId)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        let canUseExtractTarget =
            hasWoodlandBase
            || match bergenCache with
               | CachedAt _ -> true
               | Uncached -> false
        match allowExtractGate, canUseExtractTarget, Map.tryFind actorId soldiers with
        | true, true, Some soldier when soldier.Hp > 0 ->
            let nextSoldiers = Map.add actorId ({ startExtract soldier with ActiveInteraction = None }) soldiers
            nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applyExtractSquad
        (allowExtractGate: bool)
        (hasWoodlandBase: bool)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        let canUseExtractTarget =
            hasWoodlandBase
            || match bergenCache with
               | CachedAt _ -> true
               | Uncached -> false
        match allowExtractGate, canUseExtractTarget with
        | true, true ->
            let nextSoldiers =
                soldiers
                |> Map.map (fun _ soldier ->
                    if soldier.Hp > 0 then { startExtract soldier with ActiveInteraction = None } else soldier)
            let nextDrone = hoverLockOperatorDrone soldiers droneOpt
            nextSoldiers, nextDrone, bergenCache, cachedLoot, weather, roe, revEvents
        | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applyRetreatMapEdge
        (allowMapEdgeRetreat: bool)
        (actorId: ActorId)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        match allowMapEdgeRetreat, Map.tryFind actorId soldiers with
        | true, Some soldier when soldier.Hp > 0 ->
            let nextSoldiers = Map.add actorId (startRetreatMapEdge soldier) soldiers
            nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applyRetreatSquad
        (allowMapEdgeRetreat: bool)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents): CommandState)
        : CommandState =
        if allowMapEdgeRetreat then
            let nextSoldiers =
                soldiers
                |> Map.map (fun _ soldier ->
                    if soldier.Hp > 0 then startRetreatMapEdge soldier else soldier)
            let nextDrone = hoverLockOperatorDrone soldiers droneOpt
            nextSoldiers, nextDrone, bergenCache, cachedLoot, weather, roe, revEvents
        else
            soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
