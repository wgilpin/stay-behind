namespace StayBehind.Core

module internal SimulationCommands =
    open SimulationPresets

    let isLivingPatrolTarget (patrol: Map<ActorId, PatrolMemberState>) (targetId: ActorId) : bool =
        match Map.tryFind targetId patrol with
        | Some target -> target.Hp > 0 && target.Posture <> EscapedOffMap
        | None -> false

    let isPilotDroneOrder (order: ActiveOrder) : bool =
        match order with
        | PilotDrone _ -> true
        | _ -> false

    let private hoverLockIfPilotedBy (actorId: ActorId) (droneOpt: DroneState option) : DroneState option =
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

    let private preservedMoveStance (soldier: SoldierState) : SoldierStance =
        if isPilotDroneOrder soldier.ActiveOrder then
            SoldierStance.Standing
        else
            soldier.Stance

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

    let private cancelActiveInteraction (soldier: SoldierState) : SoldierState =
        let nextOrder =
            match soldier.ActiveOrder with
            | Interact _ -> Hold
            | other -> other
        { soldier with
            ActiveOrder = nextOrder
            ActiveInteraction = None }

    let private countSupplyAvailable
        (kind: SupplyKind)
        (soldiers: Map<ActorId, SoldierState>)
        (cachedLoot: SupplyBundle list)
        (stagedCount: int)
        : int =
        let fromCache =
            cachedLoot
            |> List.sumBy (fun b -> if b.Kind = kind then max 0 b.Quantity else 0)
        let fromLivingSoldiers =
            soldiers
            |> Map.toSeq
            |> Seq.sumBy (fun (_, s) ->
                if s.Hp <= 0 then
                    0
                else
                    let fromBergen =
                        s.CarriedBergenLoot
                        |> List.sumBy (fun b -> if b.Kind = kind then max 0 b.Quantity else 0)
                    let fromPocket =
                        match s.PocketItem with
                        | Some item when item.Kind = kind -> max 0 item.Quantity
                        | _ -> 0
                    fromBergen + fromPocket)
        max 0 stagedCount + fromCache + fromLivingSoldiers

    let canRigRelayFrom
        (lootNodes: Map<NodeId, LootNode>)
        (soldiers: Map<ActorId, SoldierState>)
        (cachedLoot: SupplyBundle list)
        (stagedDemoParts: int)
        (stagedRelayCodes: int)
        (isRelayRigged: bool)
        : bool =
        let hasRelayNode =
            lootNodes |> Map.exists (fun _ node -> node.Kind = LootNodeKind.CommsRelay)
        hasRelayNode
        && not isRelayRigged
        && countSupplyAvailable SupplyKind.DemoParts soldiers cachedLoot stagedDemoParts >= 1
        && countSupplyAvailable SupplyKind.RelayCodes soldiers cachedLoot stagedRelayCodes >= 1

    let canRigRelay (state: SimulationState) : bool =
        canRigRelayFrom
            state.LootNodes
            state.Soldiers
            state.CachedBergenLoot
            state.StagedDemolitionParts
            state.StagedRelayCodes
            state.IsRelayRigged

    let private applyStandardCommand
        (arrivalRadius: float32)
        (patrol: Map<ActorId, PatrolMemberState>)
        (firstAidKits: int)
        (allowExtractGate: bool)
        (allowMapEdgeRetreat: bool)
        (hasWoodlandBase: bool)
        (lootNodes: Map<NodeId, LootNode>)
        (tacticalFixtures: Map<NodeId, TacticalFixture>)
        (stagedDemoParts: int)
        (stagedRelayCodes: int)
        (isRelayRigged: bool)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents):
            Map<ActorId, SoldierState> * DroneState option * BergenCacheState * SupplyBundle list * WeatherCondition * SquadRoe * SimEvent list)
        (command: PlayerCommand)
        : Map<ActorId, SoldierState> * DroneState option * BergenCacheState * SupplyBundle list * WeatherCondition * SquadRoe * SimEvent list =
        match command with
        | MoveSoldier(actorId, destination) ->
            match Map.tryFind actorId soldiers with
            | Some soldier ->
                let nextStance = preservedMoveStance soldier
                let nextSoldiers =
                    if soldier.Hp <= 0 then
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Hold
                                Stance = SoldierStance.Standing
                                IsSprinting = false
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                    elif Vec3.distance soldier.Position destination <= arrivalRadius then
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Hold
                                Stance = nextStance
                                IsSprinting = false
                                ActiveInteraction = None }
                            soldiers
                    else
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = MoveTo destination
                                Stance = nextStance
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            | None -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | OrderAttackTarget(actorId, targetId) ->
            match Map.tryFind actorId soldiers with
            | Some soldier ->
                if soldier.Hp <= 0 then
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Hold
                                Stance = SoldierStance.Standing
                                IsSprinting = false
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                elif isLivingPatrolTarget patrol targetId then
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = AttackTarget targetId
                                Stance = preservedMoveStance soldier
                                ActiveInteraction = None }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                else
                    soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            | None -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | OrderCacheBergens actorId ->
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
        | OrderRetrieveBergens actorId ->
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
        | OrderInteract(actorId, nodeId) ->
            match Map.tryFind actorId soldiers, Map.tryFind nodeId lootNodes with
            | Some soldier, Some node when not (List.isEmpty node.Contents) ->
                if soldier.Hp <= 0 then
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Hold
                                Stance = SoldierStance.Standing
                                IsSprinting = false
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                else
                    let keepInteraction =
                        match soldier.ActiveInteraction with
                        | Some(Searching(activeId, _, _)) when activeId = nodeId -> soldier.ActiveInteraction
                        | _ -> None
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Interact nodeId
                                Stance = preservedMoveStance soldier
                                Cover = None
                                ActiveInteraction = keepInteraction }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            | Some soldier, Some node when node.Kind = LootNodeKind.CommsRelay ->
                if soldier.Hp <= 0 then
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Hold
                                Stance = SoldierStance.Standing
                                IsSprinting = false
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                elif canRigRelayFrom lootNodes soldiers cachedLoot stagedDemoParts stagedRelayCodes isRelayRigged then
                    let keepInteraction =
                        match soldier.ActiveInteraction with
                        | Some(RiggingRelay(activeId, _, _)) when activeId = nodeId -> soldier.ActiveInteraction
                        | _ -> None
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Interact nodeId
                                Stance = preservedMoveStance soldier
                                Cover = None
                                ActiveInteraction = keepInteraction }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                else
                    soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            | Some soldier, None ->
                match Map.tryFind nodeId tacticalFixtures with
                | Some _ when soldier.Hp <= 0 ->
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Hold
                                Stance = SoldierStance.Standing
                                IsSprinting = false
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                | Some fixture when Sabotage.canBreachFixture soldier fixture ->
                    let keepInteraction =
                        match soldier.ActiveInteraction with
                        | Some(Breaching(activeId, _, _)) when activeId = nodeId -> soldier.ActiveInteraction
                        | _ -> None
                    let nextSoldiers =
                        Map.add
                            actorId
                            { soldier with
                                ActiveOrder = Interact nodeId
                                Stance = preservedMoveStance soldier
                                Cover = None
                                ActiveInteraction = keepInteraction }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | OrderReviveAlly(actorId, allyId) ->
            if firstAidKits <= 0 || actorId = allyId then
                soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            else
                match Map.tryFind actorId soldiers, Map.tryFind allyId soldiers with
                | Some rescuer, Some ally when rescuer.Hp > 0 && ally.Hp <= 0 ->
                    let nextSoldiers =
                        Map.add
                            actorId
                            { rescuer with
                                ActiveOrder = ReviveAlly allyId
                                Stance = preservedMoveStance rescuer
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                | Some rescuer, _ when rescuer.Hp <= 0 ->
                    let nextSoldiers =
                        Map.add
                            actorId
                            { rescuer with
                                ActiveOrder = Hold
                                Stance = SoldierStance.Standing
                                IsSprinting = false
                                Cover = None
                                ActiveInteraction = None }
                            soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | SetSprint(actorId, isSprinting) ->
            let nextSoldiers =
                match Map.tryFind actorId soldiers with
                | Some soldier ->
                    let maxStam = Readiness.maxStamina soldier.Readiness
                    let clampedStamina = System.Math.Clamp(soldier.Stamina, 0.0f, maxStam)
                    let isPiloting = isPilotDroneOrder soldier.ActiveOrder
                    if soldier.Hp <= 0
                       || not isSprinting
                       || clampedStamina <= 0.0f
                       || isPiloting
                       || Suppression.isPinned soldier.Suppression then
                        Map.add
                            actorId
                            { soldier with
                                Stamina = clampedStamina
                                IsSprinting = false }
                            soldiers
                    else
                        Map.add
                            actorId
                            { soldier with
                                Stamina = clampedStamina
                                Stance = SoldierStance.Standing
                                IsSprinting = true }
                            soldiers
                | None -> soldiers
            nextSoldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | SetStance(actorId, nextStance) ->
            let nextSoldiers =
                match Map.tryFind actorId soldiers with
                | Some soldier when
                    soldier.Hp > 0
                    && not (isPilotDroneOrder soldier.ActiveOrder)
                    && not (nextStance = SoldierStance.Prone && soldier.CarryingBergen) ->
                    let nextIsSprinting =
                        if nextStance <> SoldierStance.Standing then false else soldier.IsSprinting
                    let cancelled = cancelActiveInteraction soldier
                    Map.add
                        actorId
                        { cancelled with
                            Stance = nextStance
                            IsSprinting = nextIsSprinting }
                        soldiers
                | _ -> soldiers
            nextSoldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | OrderPilotDrone(actorId, destination) ->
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
        | OrderGroundDrone maybeActorId ->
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
        | SetWeather nextWeather ->
            if Weather.canFlyDrone nextWeather then
                soldiers, droneOpt, bergenCache, cachedLoot, nextWeather, roe, revEvents
            else
                let groundedDroneOpt =
                    droneOpt |> Option.map (groundDronePreservingBattery soldiers)
                let nextSoldiers = releasePilotOrderIfGrounded groundedDroneOpt soldiers
                nextSoldiers, groundedDroneOpt, bergenCache, cachedLoot, nextWeather, roe, revEvents
        | SetSquadRoe nextRoe ->
            let validRoe =
                if System.Enum.IsDefined(typeof<SquadRoe>, nextRoe) then nextRoe else roe
            soldiers, droneOpt, bergenCache, cachedLoot, weather, validRoe, revEvents
        | OrderExtract actorId ->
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
        | OrderExtractSquad ->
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
                let nextDrone =
                    match droneOpt with
                    | Some drone ->
                        match Map.tryFind drone.OperatorId soldiers with
                        | Some op when op.Hp > 0 -> hoverLockIfPilotedBy drone.OperatorId droneOpt
                        | _ -> droneOpt
                    | None -> None
                nextSoldiers, nextDrone, bergenCache, cachedLoot, weather, roe, revEvents
            | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | OrderRetreatMapEdge actorId ->
            match allowMapEdgeRetreat, Map.tryFind actorId soldiers with
            | true, Some soldier when soldier.Hp > 0 ->
                let nextSoldiers = Map.add actorId (startRetreatMapEdge soldier) soldiers
                nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | OrderRetreatSquad ->
            if allowMapEdgeRetreat then
                let nextSoldiers =
                    soldiers
                    |> Map.map (fun _ soldier ->
                        if soldier.Hp > 0 then startRetreatMapEdge soldier else soldier)
                let nextDrone =
                    match droneOpt with
                    | Some drone ->
                        match Map.tryFind drone.OperatorId soldiers with
                        | Some op when op.Hp > 0 -> hoverLockIfPilotedBy drone.OperatorId droneOpt
                        | _ -> droneOpt
                    | None -> None
                nextSoldiers, nextDrone, bergenCache, cachedLoot, weather, roe, revEvents
            else
                soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | ThrowGrenade _
        | UseKitItemAt _
        | UseKitItemAimed _ ->
            soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | UseKitItem(actorId, itemKey) ->
            let nextSoldiers =
                match Map.tryFind actorId soldiers with
                | Some soldier when soldier.Hp > 0 ->
                    match Loadout.tryResolveWeaponSlotSwitch soldier.Loadout itemKey with
                    | Some slot -> Map.add actorId { soldier with ActiveWeaponSlot = slot } soldiers
                    | None -> soldiers
                | _ -> soldiers
            nextSoldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents

    let applyCommand
        (arrivalRadius: float32)
        (patrol: Map<ActorId, PatrolMemberState>)
        (firstAidKits: int)
        (allowExtractGate: bool)
        (allowMapEdgeRetreat: bool)
        (hasWoodlandBase: bool)
        (lootNodes: Map<NodeId, LootNode>)
        (tacticalFixtures: Map<NodeId, TacticalFixture>)
        (stagedDemoParts: int)
        (stagedRelayCodes: int)
        (isRelayRigged: bool)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, activeGrenades, nextGrenadeId, revEvents):
            Map<ActorId, SoldierState> * DroneState option * BergenCacheState * SupplyBundle list * WeatherCondition * SquadRoe * ActiveGrenade list * int * SimEvent list)
        (command: PlayerCommand)
        : Map<ActorId, SoldierState> * DroneState option * BergenCacheState * SupplyBundle list * WeatherCondition * SquadRoe * ActiveGrenade list * int * SimEvent list =
        match command with
        | ThrowGrenade(actorId, targetPos) ->
            let nextSoldiers, nextGrenades, nextId, nextEvents =
                Grenades.tryThrow actorId targetPos soldiers activeGrenades nextGrenadeId revEvents
            nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, nextGrenades, nextId, nextEvents
        | _ ->
            let nextSoldiers, nextDrone, nextCache, nextLoot, nextWeather, nextRoe, nextEvents =
                applyStandardCommand
                    arrivalRadius
                    patrol
                    firstAidKits
                    allowExtractGate
                    allowMapEdgeRetreat
                    hasWoodlandBase
                    lootNodes
                    tacticalFixtures
                    stagedDemoParts
                    stagedRelayCodes
                    isRelayRigged
                    (soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents)
                    command
            nextSoldiers, nextDrone, nextCache, nextLoot, nextWeather, nextRoe, activeGrenades, nextGrenadeId, nextEvents

    let normalizeSoldierPostCommand (soldier: SoldierState) : SoldierState =
        let maxStam = Readiness.maxStamina soldier.Readiness
        let clampedStamina = System.Math.Clamp(soldier.Stamina, 0.0f, maxStam)
        let shouldClearSprint =
            soldier.Hp <= 0
            || clampedStamina <= 0.0f
            || soldier.Stance <> SoldierStance.Standing
            || Suppression.isPinned soldier.Suppression
            || match soldier.ActiveOrder with
               | Hold
               | PilotDrone _ -> true
               | _ -> false
        { soldier with
            Stamina = clampedStamina
            IsSprinting = if shouldClearSprint then false else soldier.IsSprinting }
