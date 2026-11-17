namespace StayBehind.Core

module internal SimulationInteractions =
    open SimulationPresets
    open SimulationCommands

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
        (tacticalFixtures: Map<NodeId, TacticalFixture>)
        (initialKits: int)
        (initialLootedMeds: int)
        (initialRevEvents: SimEvent list)
        : Map<ActorId, SoldierState> * Map<NodeId, LootNode> * Map<NodeId, TacticalFixture> * int * int * bool * SimEvent list =
        soldiers
        |> Map.fold
            (fun (accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents) soldierId _ ->
                match Map.tryFind soldierId accSoldiers with
                | Some soldier when soldier.Hp > 0 && Suppression.isPinned soldier.Suppression ->
                    Map.add soldierId (Suppression.enforceSoldierPinning soldier) accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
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
                                    Map.add soldierId completedSoldier accSoldiers, updatedNodes, accFixtures, accKits + medsDelta, accLootedMeds + medsDelta, accIsRelayRigged, nextEvents
                                else
                                    let searchingSoldier =
                                        { soldier with
                                            ActiveInteraction = Some(Searching(nodeId, nextRemaining, total))
                                            IsSprinting = false }
                                    Map.add soldierId searchingSoldier accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                            else
                                Map.add soldierId { soldier with ActiveInteraction = None } accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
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
                                    Map.add soldierId completedSoldier accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, true, nextEvents
                                else
                                    let riggingSoldier =
                                        { soldier with
                                            ActiveInteraction = Some(RiggingRelay(nodeId, nextRemaining, total))
                                            IsSprinting = false }
                                    Map.add soldierId riggingSoldier accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                            else
                                Map.add soldierId { soldier with ActiveInteraction = None } accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                        | _ ->
                            match Map.tryFind nodeId accFixtures with
                            | Some fixture when Sabotage.canBreachFixture soldier fixture ->
                                if Vec3.distance soldier.Position fixture.Position <= Sabotage.DefaultBreachInteractRadius then
                                    let total = max 0.01f Sabotage.DefaultBreachDurationSeconds
                                    let currentRemaining =
                                        match soldier.ActiveInteraction with
                                        | Some(Breaching(activeId, rem, _)) when activeId = nodeId -> rem
                                        | _ -> total
                                    let nextRemaining = max 0.0f (currentRemaining - dt)
                                    if nextRemaining <= 1e-5f then
                                        let completedSoldier =
                                            { soldier with
                                                ActiveOrder = Hold
                                                ActiveInteraction = None
                                                IsSprinting = false }
                                        let updatedFixtures =
                                            Map.add nodeId { fixture with State = TacticalFixtureState.Open } accFixtures
                                        let nextEvents = BreachOpened(soldierId, nodeId, fixture.Position) :: accEvents
                                        Map.add soldierId completedSoldier accSoldiers, accNodes, updatedFixtures, accKits, accLootedMeds, accIsRelayRigged, nextEvents
                                    else
                                        let breachingSoldier =
                                            { soldier with
                                                ActiveInteraction = Some(Breaching(nodeId, nextRemaining, total))
                                                IsSprinting = false }
                                        Map.add soldierId breachingSoldier accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                                else
                                    Map.add soldierId { soldier with ActiveInteraction = None } accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                            | _ ->
                                let cleared =
                                    { soldier with
                                        ActiveOrder = Hold
                                        ActiveInteraction = None }
                                Map.add soldierId cleared accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                    | _ ->
                        if soldier.ActiveInteraction.IsSome then
                            Map.add soldierId { soldier with ActiveInteraction = None } accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                        else
                            accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents
                | _ -> accSoldiers, accNodes, accFixtures, accKits, accLootedMeds, accIsRelayRigged, accEvents)
            (soldiers, lootNodes, tacticalFixtures, initialKits, initialLootedMeds, initialIsRelayRigged, initialRevEvents)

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
