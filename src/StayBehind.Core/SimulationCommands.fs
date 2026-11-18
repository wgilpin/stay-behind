namespace StayBehind.Core

module internal SimulationCommands =
    open SimulationSquadCommands

    let isLivingPatrolTarget = SimulationSquadCommands.isLivingPatrolTarget
    let isPilotDroneOrder = SimulationSquadCommands.isPilotDroneOrder
    let releasePilotOrderIfGrounded = SimulationSquadCommands.releasePilotOrderIfGrounded
    let groundDronePreservingBattery = SimulationSquadCommands.groundDronePreservingBattery

    let private applyStandardCommand
        (arrivalRadius: float32)
        (patrol: Map<ActorId, PatrolMemberState>)
        (firstAidKits: int)
        (allowExtractGate: bool)
        (allowMapEdgeRetreat: bool)
        (hasWoodlandBase: bool)
        (lootNodes: Map<NodeId, LootNode>)
        (tacticalFixtures: Map<NodeId, TacticalFixture>)
        ((soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents) as state: CommandState)
        (command: PlayerCommand)
        : CommandState =
        match command with
        | MoveSoldier(actorId, destination) ->
            match Map.tryFind actorId soldiers with
            | Some soldier ->
                let nextStance = preservedMoveStance soldier
                let nextSoldiers =
                    if soldier.Hp <= 0 then
                        Map.add actorId (holdDownedSoldier soldier) soldiers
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
            | None -> state
        | OrderAttackTarget(actorId, targetId) ->
            match Map.tryFind actorId soldiers with
            | Some soldier ->
                if soldier.Hp <= 0 then
                    let nextSoldiers = Map.add actorId (holdDownedSoldier soldier) soldiers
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
                    state
            | None -> state
        | OrderCacheBergens actorId -> applyCacheBergens actorId state
        | OrderRetrieveBergens actorId -> applyRetrieveBergens actorId state
        | OrderInteract(actorId, nodeId) ->
            match Map.tryFind actorId soldiers, Map.tryFind nodeId lootNodes with
            | Some soldier, Some node when not (List.isEmpty node.Contents) ->
                if soldier.Hp <= 0 then
                    let nextSoldiers = Map.add actorId (holdDownedSoldier soldier) soldiers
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
            | Some soldier, None ->
                match Map.tryFind nodeId tacticalFixtures with
                | Some _ when soldier.Hp <= 0 ->
                    let nextSoldiers = Map.add actorId (holdDownedSoldier soldier) soldiers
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
                | _ -> state
            | _ -> state
        | OrderReviveAlly(actorId, allyId) ->
            if firstAidKits <= 0 || actorId = allyId then
                state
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
                    let nextSoldiers = Map.add actorId (holdDownedSoldier rescuer) soldiers
                    nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
                | _ -> state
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
        | OrderPilotDrone(actorId, destination) -> applyPilotDrone actorId destination state
        | OrderGroundDrone maybeActorId -> applyGroundDrone maybeActorId state
        | SetWeather nextWeather -> applySetWeather nextWeather state
        | SetSquadRoe nextRoe -> applySetSquadRoe nextRoe state
        | OrderExtract actorId -> applyExtract allowExtractGate hasWoodlandBase actorId state
        | OrderExtractSquad -> applyExtractSquad allowExtractGate hasWoodlandBase state
        | OrderRetreatMapEdge actorId -> applyRetreatMapEdge allowMapEdgeRetreat actorId state
        | OrderRetreatSquad -> applyRetreatSquad allowMapEdgeRetreat state
        | ThrowGrenade _
        | UseKitItemAt _
        | UseKitItemAimed _ -> state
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
