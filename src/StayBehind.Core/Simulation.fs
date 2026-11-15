namespace StayBehind.Core

module Simulation =
    let DefaultBaseMoveSpeed = 4.5f
    let DefaultArrivalRadius = 0.25f
    let DefaultMaxSightRange = 28.0f
    let DefaultPatrolRetreatExit = Vec3.create 0.0f 0.0f -26.0f
    let RoadsideRelayRetreatExit = Vec3.create 0.0f 0.0f -26.0f
    let DefaultCampfirePosition = Vec3.create 0.0f 0.0f -19.0f
    let RoadsideRelayCampfirePosition = Vec3.create 1.5f 0.0f -5.5f
    let DefaultWaypointDwellSeconds = 2.5f
    let DefaultPatrolFacing = Vec3.create 0.0f 0.0f 1.0f

    let FarmsteadSoldierSlots : SoldierSpawnConfig list =
        [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -4.8f 0.0f 19.5f }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create -1.6f 0.0f 20.0f }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create 1.6f 0.0f 20.0f }
          { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create 4.8f 0.0f 19.5f } ]

    let FarmsteadBivouacPatrolSpawns : PatrolSpawnConfig list =
        let warmer1 = Vec3.create -2.0f 0.0f -18.0f
        let warmer2 = Vec3.create 2.0f 0.0f -18.0f
        let warmer3 = Vec3.create 0.0f 0.0f -21.2f
        [ { Id = ActorId "patrol-1"
            SpawnPosition = warmer1
            Waypoints = [ warmer1; warmer1; warmer1 ] }
          { Id = ActorId "patrol-2"
            SpawnPosition = warmer2
            Waypoints = [ warmer2; warmer2; warmer2 ] }
          { Id = ActorId "patrol-3"
            SpawnPosition = warmer3
            Waypoints = [ warmer3; warmer3; warmer3 ] }
          { Id = ActorId "patrol-4"
            SpawnPosition = Vec3.create -8.5f 0.0f -17.5f
            Waypoints =
              [ Vec3.create -11.5f 0.0f -20.5f
                Vec3.create -4.5f 0.0f -21.5f
                Vec3.create -8.5f 0.0f -17.5f ] }
          { Id = ActorId "patrol-5"
            SpawnPosition = Vec3.create 2.5f 0.0f -23.0f
            Waypoints =
              [ Vec3.create 9.0f 0.0f -23.0f
                Vec3.create 5.5f 0.0f -20.0f
                Vec3.create 2.5f 0.0f -23.0f ] }
          { Id = ActorId "patrol-6"
            SpawnPosition = Vec3.create 14.0f 0.0f -20.5f
            Waypoints =
              [ Vec3.create 16.5f 0.0f -17.0f
                Vec3.create 16.5f 0.0f -22.5f
                Vec3.create 14.0f 0.0f -20.5f ] } ]

    let FarmsteadVillageSweepPatrolSpawns : PatrolSpawnConfig list =
        [ { Id = ActorId "patrol-1"
            SpawnPosition = Vec3.create -9.5f 0.0f -19.5f
            Waypoints =
              [ Vec3.create -8.5f 0.0f -13.0f
                Vec3.create -8.5f 0.0f -5.0f
                Vec3.create -10.0f 0.0f 0.5f
                Vec3.create -2.0f 0.0f 1.0f ] }
          { Id = ActorId "patrol-2"
            SpawnPosition = Vec3.create -3.5f 0.0f -20.0f
            Waypoints =
              [ Vec3.create -3.0f 0.0f -13.8f
                Vec3.create 1.5f 0.0f -10.5f
                Vec3.create 2.5f 0.0f -4.5f
                Vec3.create 3.0f 0.0f 1.0f ] }
          { Id = ActorId "patrol-3"
            SpawnPosition = Vec3.create 1.5f 0.0f -20.5f
            Waypoints =
              [ Vec3.create 2.5f 0.0f -14.0f
                Vec3.create 1.8f 0.0f -9.2f
                Vec3.create 0.5f 0.0f -4.0f
                Vec3.create -3.0f 0.0f 4.0f ] }
          { Id = ActorId "patrol-4"
            SpawnPosition = Vec3.create 3.5f 0.0f -22.5f
            Waypoints =
              [ Vec3.create 3.5f 0.0f -15.5f
                Vec3.create 4.0f 0.0f -10.5f
                Vec3.create 3.5f 0.0f -3.5f
                Vec3.create 5.5f 0.0f 1.5f ] }
          { Id = ActorId "patrol-5"
            SpawnPosition = Vec3.create 8.5f 0.0f -21.5f
            Waypoints =
              [ Vec3.create 13.8f 0.0f -16.0f
                Vec3.create 9.5f 0.0f -11.5f
                Vec3.create 10.5f 0.0f -5.0f
                Vec3.create 9.0f 0.0f 1.0f ] }
          { Id = ActorId "patrol-6"
            SpawnPosition = Vec3.create 14.5f 0.0f -20.5f
            Waypoints =
              [ Vec3.create 15.5f 0.0f -13.5f
                Vec3.create 16.0f 0.0f -6.5f
                Vec3.create 14.5f 0.0f 0.5f
                Vec3.create 11.5f 0.0f 3.5f ] } ]

    let FarmsteadReinforcementPatrol7 : PatrolSpawnConfig =
        { Id = ActorId "patrol-7"
          SpawnPosition = Vec3.create -10.0f 0.0f -6.0f
          Waypoints =
            [ Vec3.create -12.5f 0.0f -10.0f
              Vec3.create -10.0f 0.0f -14.5f
              Vec3.create -10.0f 0.0f -6.0f ] }

    let FarmsteadReinforcementPatrol8 : PatrolSpawnConfig =
        { Id = ActorId "patrol-8"
          SpawnPosition = Vec3.create 10.0f 0.0f -5.0f
          Waypoints =
            [ Vec3.create 11.5f 0.0f -10.5f
              Vec3.create 10.0f 0.0f -1.5f
              Vec3.create 10.0f 0.0f -5.0f ] }

    let RoadsideRelaySoldierSlots : SoldierSpawnConfig list =
        [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -5.0f 0.0f 19.5f }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create -1.8f 0.0f 20.0f }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create 1.8f 0.0f 20.0f }
          { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create 5.0f 0.0f 19.5f } ]

    let RoadsideRelayBivouacPatrolSpawns : PatrolSpawnConfig list =
        [ { Id = ActorId "patrol-1"
            SpawnPosition = Vec3.create 8.0f 0.0f -11.5f
            Waypoints =
              [ Vec3.create 8.0f 0.0f -15.0f
                Vec3.create 8.0f 0.0f -6.5f
                Vec3.create 11.5f 0.0f -11.5f ] }
          { Id = ActorId "patrol-2"
            SpawnPosition = Vec3.create -4.5f 0.0f 3.0f
            Waypoints =
              [ Vec3.create -9.5f 0.0f 3.0f
                Vec3.create -9.5f 0.0f 0.0f
                Vec3.create -4.5f 0.0f 3.0f ] }
          { Id = ActorId "patrol-3"
            SpawnPosition = Vec3.create 1.5f 0.0f -5.5f
            Waypoints =
              [ Vec3.create 0.5f 0.0f -12.0f
                Vec3.create 3.0f 0.0f -5.5f
                Vec3.create 1.5f 0.0f -5.5f ] }
          { Id = ActorId "patrol-4"
            SpawnPosition = Vec3.create 2.0f 0.0f 6.0f
            Waypoints =
              [ Vec3.create 2.0f 0.0f 1.0f
                Vec3.create 1.0f 0.0f -3.5f
                Vec3.create 2.0f 0.0f 6.0f ] } ]

    let RoadsideRelayVillageSweepPatrolSpawns : PatrolSpawnConfig list =
        [ { Id = ActorId "patrol-1"
            SpawnPosition = Vec3.create 8.0f 0.0f -11.5f
            Waypoints =
              [ Vec3.create 8.0f 0.0f -15.0f
                Vec3.create 8.0f 0.0f -6.5f
                Vec3.create 11.5f 0.0f -11.5f ] }
          { Id = ActorId "patrol-2"
            SpawnPosition = Vec3.create -4.5f 0.0f 3.0f
            Waypoints =
              [ Vec3.create -9.5f 0.0f 3.0f
                Vec3.create -9.5f 0.0f 0.0f
                Vec3.create -4.5f 0.0f 3.0f
                Vec3.create -4.5f 0.0f 10.5f ] }
          { Id = ActorId "patrol-3"
            SpawnPosition = Vec3.create 0.5f 0.0f -12.0f
            Waypoints =
              [ Vec3.create 0.5f 0.0f -21.0f
                Vec3.create -1.5f 0.0f -4.0f
                Vec3.create 8.0f 0.0f -7.0f ] }
          { Id = ActorId "patrol-4"
            SpawnPosition = Vec3.create 16.5f 0.0f -4.0f
            Waypoints =
              [ Vec3.create 16.5f 0.0f -6.0f
                Vec3.create 16.5f 0.0f 5.0f
                Vec3.create 6.5f 0.0f -5.0f ] }
          { Id = ActorId "patrol-5"
            SpawnPosition = Vec3.create -17.0f 0.0f 2.0f
            Waypoints =
              [ Vec3.create -17.0f 0.0f -8.0f
                Vec3.create -5.0f 0.0f -12.0f
                Vec3.create -16.5f 0.0f 9.0f ] }
          { Id = ActorId "patrol-6"
            SpawnPosition = Vec3.create 2.0f 0.0f 8.0f
            Waypoints =
              [ Vec3.create -3.0f 0.0f 12.0f
                Vec3.create 5.5f 0.0f 11.0f
                Vec3.create 1.5f 0.0f 2.0f ] } ]

    let RoadsideRelayPatrolSpawns : PatrolSpawnConfig list = RoadsideRelayVillageSweepPatrolSpawns

    let RoadsideRelayReinforcementPatrol7 : PatrolSpawnConfig =
        { Id = ActorId "patrol-7"
          SpawnPosition = Vec3.create -1.5f 0.0f -23.0f
          Waypoints =
            [ Vec3.create -1.5f 0.0f -14.0f
              Vec3.create -4.0f 0.0f -4.0f
              Vec3.create -1.5f 0.0f 5.0f ] }

    let RoadsideRelayReinforcementPatrol8 : PatrolSpawnConfig =
        { Id = ActorId "patrol-8"
          SpawnPosition = Vec3.create 17.0f 0.0f -22.5f
          Waypoints =
            [ Vec3.create 11.0f 0.0f -22.5f
              Vec3.create 4.0f 0.0f -16.0f
              Vec3.create 8.0f 0.0f -10.5f ] }

    let directionXZ (fromPos: Vec3) (toPos: Vec3) (fallback: Vec3) : Vec3 =
        let delta = Vec3.flattenXZ (Vec3.sub toPos fromPos)
        if Vec3.lengthSq delta > 1e-6f then
            Vec3.normalize delta
        else
            let flatFallback = Vec3.flattenXZ fallback
            if Vec3.lengthSq flatFallback > 1e-6f then Vec3.normalize flatFallback else DefaultPatrolFacing

    let private rotateXZ (v: Vec3) (radians: float32) : Vec3 =
        let flat = Vec3.flattenXZ v
        if Vec3.lengthSq flat <= 1e-6f then
            DefaultPatrolFacing
        else
            let norm = Vec3.normalize flat
            let c = cos radians
            let s = sin radians
            Vec3.normalize (Vec3.create (norm.X * c - norm.Z * s) 0.0f (norm.X * s + norm.Z * c))
    let BergenMoveSpeedMultiplier = 0.75f
    let KneelingMoveSpeedMultiplier = 0.65f
    let ProneMoveSpeedMultiplier = 0.30f
    let DefaultRevivalRange = 1.25f
    let DefaultExtractionRadius = 1.75f
    let DefaultRunnerEscapeRadius = 2.0f
    let MinQrfDurationSeconds = 75.0f
    let MaxQrfDurationSeconds = 120.0f
    let DefaultQrfDurationSeconds = 120.0f

    let clampQrfDuration (seconds: float32) : float32 =
        System.Math.Clamp(seconds, MinQrfDurationSeconds, MaxQrfDurationSeconds)
    let DefaultMapEdgeRetreatTarget = Vec3.create 0.0f 0.0f 25.5f
    let DefaultMapEdgeRetreatMinZ = 24.5f
    let DefaultMapEdgeRetreatRadius = 4.5f

    let isInMapEdgeRetreatZone (position: Vec3) : bool =
        position.Z >= DefaultMapEdgeRetreatMinZ
        && Vec3.distance (Vec3.flattenXZ position) (Vec3.flattenXZ DefaultMapEdgeRetreatTarget) <= DefaultMapEdgeRetreatRadius
    let DroneObserverId = "drone"
    let DefaultDroneMoveSpeed = 12.0f
    let DefaultDroneMaxRange = 28.0f
    let DefaultDroneReconRadius = 14.0f
    let DefaultDroneBatteryDrainPerSecond = 0.02f
    let DefaultDroneMapBounds = MapBounds.create -28.0f 28.0f -28.0f 28.0f

    let private clampDroneTarget
        (operatorPos: Vec3)
        (maxRange: float32)
        (bounds: MapBounds)
        (targetPos: Vec3)
        : Vec3 =
        let flatOp = Vec3.flattenXZ operatorPos
        let flatDest = Vec3.flattenXZ targetPos
        let offset = Vec3.sub flatDest flatOp
        let dist = Vec3.length offset
        let rangeClamped =
            if dist > maxRange && dist > 1e-6f then
                Vec3.add flatOp (Vec3.scale (maxRange / dist) offset)
            else
                flatDest
        MapBounds.clampXZ bounds rangeClamped

    let createScenario (config: ScenarioConfig) : SimulationState =
        let soldiers =
            config.Spawns
            |> List.map (fun spawn ->
                spawn.Id,
                { Id = spawn.Id
                  Position = spawn.SpawnPosition
                  Hp = 100
                  RevivedCap = 100
                  CarryingBergen = config.StartCarryingBergens
                  PocketItem = None
                  CarriedBergenLoot = []
                  ActiveInteraction = None
                  EquippedCalibre = RifleCalibre.Nato556
                  AmmoRounds = Logistics.StandardCombatLoadRounds
                  Readiness = Readiness.DefaultFullReadiness
                  Stamina = Readiness.maxStamina Readiness.DefaultFullReadiness
                  IsSprinting = false
                  Stance = SoldierStance.Standing
                  ActiveOrder = Hold
                  Cover = None
                  WeaponCooldown = 0.0f })
            |> Map.ofList

        let initialDrone =
            config.DroneOperatorId
            |> Option.bind (fun opId ->
                Map.tryFind opId soldiers
                |> Option.map (fun op ->
                    { OperatorId = opId
                      Position = op.Position
                      TargetPosition = op.Position
                      Battery = 1.0f
                      FlightMode = DroneFlightMode.Grounded }))

        let patrol =
            config.PatrolSpawns
            |> List.map (fun spawn ->
                let initialTarget = List.tryHead spawn.Waypoints
                let initialFacing =
                    match initialTarget with
                    | Some wp -> directionXZ spawn.SpawnPosition wp DefaultPatrolFacing
                    | None -> DefaultPatrolFacing
                spawn.Id,
                { Id = spawn.Id
                  Position = spawn.SpawnPosition
                  Hp = 100
                  IsSpotted = false
                  Cover = None
                  Posture = Patrolling
                  Waypoints = spawn.Waypoints
                  CurrentWaypointIndex = 0
                  WeaponCooldown = 0.0f
                  Facing = initialFacing
                  Stance = SoldierStance.Standing
                  RestStance = SoldierStance.Standing
                  IsCampfireWarmer = false
                  DwellRemainingSeconds = 0.0f
                  MoveTarget = initialTarget
                  Awareness = 0.0f
                  ShockRemainingSeconds = 0.0f
                  ShockFlinchRemainingSeconds = 0.0f
                  KnownThreatPosition = None
                  FallbackTarget = None })
            |> Map.ofList

        { ElapsedSeconds = 0.0f
          BaseMoveSpeed =
            if config.BaseMoveSpeed > 0.0f then
                config.BaseMoveSpeed
            else
                DefaultBaseMoveSpeed
          ArrivalRadius =
            if config.ArrivalRadius > 0.0f then
                config.ArrivalRadius
            else
                DefaultArrivalRadius
          MaxSightRange =
            if config.MaxSightRange > 0.0f then
                config.MaxSightRange
            else
                DefaultMaxSightRange
          WeaponRange =
            if config.WeaponRange > 0.0f then
                config.WeaponRange
            else
                Combat.DefaultWeaponRange
          WeaponCooldownSeconds =
            if config.WeaponCooldownSeconds > 0.0f then
                config.WeaponCooldownSeconds
            else
                Combat.DefaultWeaponCooldownSeconds
          SoldierWeaponCooldownSeconds =
            if config.WeaponCooldownSeconds > 0.0f then
                config.WeaponCooldownSeconds
            else
                Combat.DefaultWeaponCooldownSeconds
          WeaponDamage =
            if config.WeaponDamage > 0 then
                config.WeaponDamage
            else
                Combat.DefaultWeaponDamage
          PatrolWeaponDamage =
            if config.WeaponDamage > 0 then
                config.WeaponDamage
            else
                Combat.DefaultWeaponDamage
          Rng = DeterministicRng.create config.Seed
          Weather = WeatherCondition.Clear
          Roe = SquadRoe.WeaponsFree
          Soldiers = soldiers
          Patrol = patrol
          InitialPatrolCount = patrol.Count
          PatrolRetreatExit = config.PatrolRetreatExit
          IsPatrolRouted = false
          AllowOpenExtraction = config.AllowOpenExtraction
          EnablePatrolRunners = config.EnablePatrolRunners
          EnableQrfTimer = config.EnableQrfTimer
          QrfTriggerDurationSeconds =
            if config.QrfTriggerDurationSeconds <= 0.0f then
                DefaultQrfDurationSeconds
            else
                clampQrfDuration config.QrfTriggerDurationSeconds
          QrfRemainingSeconds = None
          EscapedRunnerIds = []
          PatrolFallbackState = PatrolFallbackState.NotTriggered
          FallbackElapsedSeconds = 0.0f
          PatrolGoal = PatrolGoalKind.WaypointPatrol
          CampfirePosition = None
          WaypointDwellSeconds = 0.0f
          Drone = initialDrone
          BergenCache = Uncached
          CachedBergenLoot = []
          LootNodes =
            if config.SeedRaidLoot then
                Logistics.seedFarmsteadContainers config.Seed
            else
                Map.empty
          FirstAidKits = max 0 config.FirstAidKits
          TrackAmmo = config.TrackAmmo
          AllocatedAmmo556 = 0
          AllocatedAmmo545 = 0
          AllocatedMeds = 0
          AllocatedDroneBatteries = 0
          LootedMedsIntoKits = 0
          CarriedInPocketSupplies = Logistics.emptySupplyStock
          StartingCalibres = Map.empty
          RaidSite = Farmstead
          StagedDemolitionParts = 0
          StagedRelayCodes = 0
          IsRelayRigged = false
          Outcome = InProgress }

    let tunePatrolForGoal
        (arrivalRadius: float32)
        (patrolGoal: PatrolGoalKind)
        (campfirePositionOpt: Vec3 option)
        (patrolHp: int)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        let safeHp = max 1 patrolHp
        patrol
        |> Map.map (fun actorId memberState ->
            let idStr = ActorId.value actorId
            let isStationedWarmer =
                match patrolGoal, campfirePositionOpt with
                | PatrolGoalKind.Bivouac, Some campfirePos ->
                    (idStr = "patrol-1" || idStr = "patrol-2" || idStr = "patrol-3")
                    && Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ campfirePos) <= 8.0f
                    && (memberState.Waypoints
                        |> List.forall (fun wp ->
                            Vec3.distance (Vec3.flattenXZ wp) (Vec3.flattenXZ memberState.Position) <= max 0.35f arrivalRadius))
                | _ -> false
            if isStationedWarmer then
                let restStance =
                    if idStr = "patrol-3" then SoldierStance.Standing else SoldierStance.Kneeling
                let facing =
                    directionXZ memberState.Position campfirePositionOpt.Value memberState.Facing
                { memberState with
                    Hp = safeHp
                    IsCampfireWarmer = true
                    RestStance = restStance
                    Stance = restStance
                    Facing = facing
                    MoveTarget = None }
            else
                { memberState with Hp = safeHp })

    let private isLivingPatrolTarget (patrol: Map<ActorId, PatrolMemberState>) (targetId: ActorId) : bool =
        match Map.tryFind targetId patrol with
        | Some target -> target.Hp > 0 && target.Posture <> EscapedOffMap
        | None -> false

    let private isPilotDroneOrder (order: ActiveOrder) : bool =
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

    let private releasePilotOrderIfGrounded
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

    let private groundDronePreservingBattery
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

    let private canRigRelayFrom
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

    let private applyCommand
        (arrivalRadius: float32)
        (patrol: Map<ActorId, PatrolMemberState>)
        (firstAidKits: int)
        (allowExtractGate: bool)
        (allowMapEdgeRetreat: bool)
        (lootNodes: Map<NodeId, LootNode>)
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
                    if soldier.Hp <= 0 || not isSprinting || clampedStamina <= 0.0f || isPiloting then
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
            match bergenCache, allowExtractGate, Map.tryFind actorId soldiers with
            | CachedAt _, true, Some soldier when soldier.Hp > 0 ->
                let nextSoldiers = Map.add actorId ({ startExtract soldier with ActiveInteraction = None }) soldiers
                nextSoldiers, hoverLockIfPilotedBy actorId droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
            | _ -> soldiers, droneOpt, bergenCache, cachedLoot, weather, roe, revEvents
        | OrderExtractSquad ->
            match bergenCache, allowExtractGate with
            | CachedAt _, true ->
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

    let private normalizeSoldierPostCommand (soldier: SoldierState) : SoldierState =
        let maxStam = Readiness.maxStamina soldier.Readiness
        let clampedStamina = System.Math.Clamp(soldier.Stamina, 0.0f, maxStam)
        let shouldClearSprint =
            soldier.Hp <= 0
            || clampedStamina <= 0.0f
            || soldier.Stance <> SoldierStance.Standing
            || match soldier.ActiveOrder with
               | Hold
               | PilotDrone _ -> true
               | _ -> false
        { soldier with
            Stamina = clampedStamina
            IsSprinting = if shouldClearSprint then false else soldier.IsSprinting }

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

    let private normalizedSteer (navSteers: Map<ActorId, Vec3>) (actorId: ActorId) : Vec3 * bool =
        let rawSteer = navSteers |> Map.tryFind actorId |> Option.defaultValue Vec3.zero
        let steer = Vec3.normalize rawSteer
        steer, Vec3.lengthSq steer > 1e-6f

    let private advanceTowardDestination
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

    let private stepSoldier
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
                ActiveInteraction = None },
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
            let canSprint = soldier.IsSprinting && soldier.Stance = SoldierStance.Standing
            let baseEffectiveMoveSpeed =
                state.BaseMoveSpeed * bergenMultiplier * stanceMultiplier * Combat.hpRatio soldier.Hp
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
                match state.BergenCache with
                | CachedAt cachePos ->
                    let dist = Vec3.distance soldier.Position cachePos
                    if dist <= DefaultExtractionRadius then
                        { soldier with
                            Readiness = nextReadiness
                            Stamina = Readiness.regenerateStamina dt maxStam availStamina
                            IsSprinting = false },
                        None
                    elif hasSteer then
                        let sprintFactor, nextStamina, stillSprinting =
                            stepMovementStamina dt canSprint maxStam availStamina
                        let stepDistance = baseEffectiveMoveSpeed * sprintFactor * dt
                        let dirToCache = Vec3.normalize (Vec3.sub cachePos soldier.Position)
                        let steerAligns = Vec3.dot steer dirToCache > 0.7f
                        let candidatePos = Vec3.add soldier.Position (Vec3.scale stepDistance steer)
                        let nextPos =
                            if Vec3.distance candidatePos cachePos <= DefaultExtractionRadius then
                                candidatePos
                            elif steerAligns && stepDistance >= dist then
                                let moveDist = max 0.0f (dist - DefaultExtractionRadius * 0.5f)
                                Vec3.add soldier.Position (Vec3.scale moveDist steer)
                            else
                                candidatePos
                        let insideNow = Vec3.distance nextPos cachePos <= DefaultExtractionRadius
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
                | Uncached ->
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

    let private resolveRevivals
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

    let private resolveLootInteractions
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

    let private isPatrolMemberSpotted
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

    let private stepDrone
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

    let private snapSoldierCover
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

    let private resolveSoldierShot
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
                (Readiness.accuracyMultiplier soldier.Readiness)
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
                        let corpseNode = Logistics.createCorpseLootNode target.Id target.Position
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

    let private selectPatrolVisibleTarget
        (state: SimulationState)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (memberState: PatrolMemberState)
        : (SoldierState * SightlineSample) option =
        if Ai.usesTacticalAwareness state.PatrolGoal then
            if memberState.Awareness < 1.0f then
                None
            else
                Ai.selectNearestConeVisibleSoldierTarget
                    memberState
                    effectiveSightRange
                    state.Weather
                    sightlines
                    soldiers
                |> Option.map (fun (soldier, sample, _) -> soldier, sample)
        else
            Ai.selectNearestVisibleSoldierTarget
                memberState.Id
                effectiveSightRange
                state.Weather
                sightlines
                soldiers

    let private stepPatrolAwareness
        (dt: float32)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        let newlyAlerted = ResizeArray<ActorId * Vec3 * Vec3>()

        let stepped =
            patrol
            |> Map.map (fun patrolId memberState ->
                if memberState.Hp <= 0 || memberState.Posture = EscapedOffMap then
                    { memberState with
                        Awareness = 0.0f
                        ShockRemainingSeconds = 0.0f
                        ShockFlinchRemainingSeconds = 0.0f
                        KnownThreatPosition = None }
                else
                    let cooledShock = max 0.0f (memberState.ShockRemainingSeconds - dt)
                    let cooledFlinch = max 0.0f (memberState.ShockFlinchRemainingSeconds - dt)
                    match Ai.selectNearestConeVisibleSoldierTarget
                              memberState
                              effectiveSightRange
                              weather
                              sightlines
                              soldiers with
                    | Some(target, sample, band) ->
                        if memberState.Awareness >= 1.0f then
                            { memberState with
                                Awareness = 1.0f
                                ShockRemainingSeconds = cooledShock
                                ShockFlinchRemainingSeconds = cooledFlinch
                                KnownThreatPosition = Some target.Position }
                        else
                            let gain = Ai.awarenessGainRatePerSecond band sample.Distance target.Stance * dt
                            let nextAwareness = min 1.0f (memberState.Awareness + gain)
                            if nextAwareness >= 1.0f then
                                newlyAlerted.Add(patrolId, memberState.Position, target.Position)
                                { memberState with
                                    Awareness = 1.0f
                                    ShockRemainingSeconds = cooledShock
                                    ShockFlinchRemainingSeconds = cooledFlinch
                                    KnownThreatPosition = Some target.Position }
                            else
                                { memberState with
                                    Awareness = nextAwareness
                                    ShockRemainingSeconds = cooledShock
                                    ShockFlinchRemainingSeconds = cooledFlinch }
                    | None ->
                        let nextAwareness =
                            if memberState.Awareness >= 1.0f then
                                1.0f
                            else
                                max 0.0f (memberState.Awareness - Ai.AwarenessDecayPerSecond * dt)
                        { memberState with
                            Awareness = nextAwareness
                            ShockRemainingSeconds = cooledShock
                            ShockFlinchRemainingSeconds = cooledFlinch })

        if newlyAlerted.Count = 0 then
            stepped
        else
            stepped
            |> Map.map (fun mateId mateState ->
                if mateState.Hp <= 0 || mateState.Posture = EscapedOffMap || mateState.Awareness >= 1.0f then
                    mateState
                else
                    let nearbyAlert =
                        newlyAlerted
                        |> Seq.tryPick (fun (alerterId, alerterPos, threatPos) ->
                            if alerterId <> mateId
                               && Vec3.distance (Vec3.flattenXZ mateState.Position) (Vec3.flattenXZ alerterPos) <= Ai.MateAlertRadius then
                                Some threatPos
                            else
                                None)
                    match nearbyAlert with
                    | Some threatPos ->
                        { mateState with
                            Awareness = 1.0f
                            KnownThreatPosition = Some threatPos
                            Facing = directionXZ mateState.Position threatPos mateState.Facing }
                    | None -> mateState)

    let private applyAmbushContactShock
        (soldierShots: (ActorId * ActorId * Vec3 * bool) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        (rng: DeterministicRng)
        : Map<ActorId, PatrolMemberState> * DeterministicRng =
        if List.isEmpty soldierShots then
            patrol, rng
        else
            let hitTargets =
                soldierShots
                |> List.choose (fun (_, targetId, _, hit) -> if hit then Some targetId else None)
                |> Set.ofList

            patrol
            |> Map.fold
                (fun (accPatrol, accRng) patrolId memberState ->
                    if memberState.Hp <= 0
                       || memberState.Posture = EscapedOffMap
                       || memberState.Posture = RunningOffMap
                       || memberState.Awareness >= 1.0f then
                        Map.add patrolId memberState accPatrol, accRng
                    else
                        let shooterPos =
                            match soldierShots |> List.tryFind (fun (_, targetId, _, _) -> targetId = patrolId) with
                            | Some(_, _, pos, _) -> pos
                            | None ->
                                soldierShots
                                |> List.minBy (fun (_, _, pos, _) ->
                                    Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ pos))
                                |> fun (_, _, pos, _) -> pos

                        let uShock, rng1 = DeterministicRng.nextFloat01 accRng
                        let uAngle, rng2 = DeterministicRng.nextFloat01 rng1
                        let uRadius, rng3 = DeterministicRng.nextFloat01 rng2

                        let baseShock = Ai.ContactShockMinSeconds + uShock * Ai.ContactShockRangeSeconds
                        let hitFlinch =
                            if Set.contains patrolId hitTargets then
                                Ai.ContactShockHitFlinchSeconds
                            else
                                0.0f
                        let distToShooter = Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ shooterPos)
                        let rawRadius = Ai.GunshotOriginJitterMinRadius + uRadius * Ai.GunshotOriginJitterRangeRadius
                        let jitterRadius =
                            if distToShooter > 0.5f then
                                min rawRadius (0.45f * distToShooter)
                            else
                                0.0f
                        let angle = uAngle * 2.0f * System.MathF.PI
                        let roughOrigin =
                            Vec3.add
                                shooterPos
                                (Vec3.create (cos angle * jitterRadius) 0.0f (sin angle * jitterRadius))
                        let facing = directionXZ memberState.Position roughOrigin memberState.Facing

                        let shocked =
                            { memberState with
                                Awareness = 1.0f
                                Posture = Engaging
                                ShockRemainingSeconds = baseShock + hitFlinch
                                ShockFlinchRemainingSeconds = Ai.ContactShockInitialFlinchSeconds
                                KnownThreatPosition = Some roughOrigin
                                Facing = facing
                                Stance = SoldierStance.Kneeling
                                MoveTarget = None }
                        Map.add patrolId shocked accPatrol, rng3)
                (Map.empty, rng)

    let private stepPatrolMember
        (state: SimulationState)
        (isPatrolRouted: bool)
        (fallbackState: PatrolFallbackState)
        (dt: float32)
        (sensors: SensorSnapshot)
        (soldiers: Map<ActorId, SoldierState>)
        (memberState: PatrolMemberState)
        : PatrolMemberState =
        if memberState.Posture = EscapedOffMap then
            { memberState with
                IsSpotted = false
                Cover = None
                WeaponCooldown = 0.0f
                DwellRemainingSeconds = 0.0f
                MoveTarget = None
                Awareness = 0.0f
                ShockRemainingSeconds = 0.0f
                ShockFlinchRemainingSeconds = 0.0f
                KnownThreatPosition = None
                FallbackTarget = None }
        elif memberState.Hp <= 0 then
            { memberState with
                Cover = None
                WeaponCooldown = 0.0f
                DwellRemainingSeconds = 0.0f
                MoveTarget = None
                Awareness = 0.0f
                ShockRemainingSeconds = 0.0f
                ShockFlinchRemainingSeconds = 0.0f
                KnownThreatPosition = None
                FallbackTarget = None }
        else
            let cooledCooldown = max 0.0f (memberState.WeaponCooldown - dt)
            let stepDistance = state.BaseMoveSpeed * dt
            let steer, hasSteer = normalizedSteer sensors.NavSteer memberState.Id
            let effectiveSightRange = Weather.effectiveSightRange state.Weather state.MaxSightRange
            let effectiveWeaponRange = min state.WeaponRange effectiveSightRange
            let isTactical = Ai.usesTacticalAwareness state.PatrolGoal
            let adjacentCoverOpt = Map.tryFind memberState.Id sensors.AdjacentCover

            if memberState.Posture = RunningOffMap then
                let runnerStepDistance = stepDistance * Ai.RunnerSpeedMultiplier
                let nextPos, _ =
                    advanceTowardDestination
                        memberState.Position
                        state.PatrolRetreatExit
                        runnerStepDistance
                        state.ArrivalRadius
                        steer
                        hasSteer
                let distanceToExit =
                    Vec3.distance (Vec3.flattenXZ nextPos) (Vec3.flattenXZ state.PatrolRetreatExit)
                if distanceToExit <= DefaultRunnerEscapeRadius then
                    { memberState with
                        Position = nextPos
                        Posture = EscapedOffMap
                        IsSpotted = false
                        Cover = None
                        WeaponCooldown = 0.0f
                        DwellRemainingSeconds = 0.0f
                        MoveTarget = None
                        Awareness = 0.0f
                        ShockRemainingSeconds = 0.0f
                        ShockFlinchRemainingSeconds = 0.0f
                        KnownThreatPosition = None
                        FallbackTarget = None }
                else
                    let facing =
                        directionXZ
                            memberState.Position
                            nextPos
                            (directionXZ memberState.Position state.PatrolRetreatExit memberState.Facing)
                    { memberState with
                        Position = nextPos
                        Posture = RunningOffMap
                        Cover = None
                        WeaponCooldown = cooledCooldown
                        Facing = facing
                        Stance = SoldierStance.Standing
                        DwellRemainingSeconds = 0.0f
                        MoveTarget = Some state.PatrolRetreatExit
                        ShockRemainingSeconds = 0.0f
                        ShockFlinchRemainingSeconds = 0.0f
                        FallbackTarget = None }
            elif isPatrolRouted then
                let nextPos, _ =
                    advanceTowardDestination
                        memberState.Position
                        state.PatrolRetreatExit
                        stepDistance
                        state.ArrivalRadius
                        steer
                        hasSteer
                let facing =
                    directionXZ
                        memberState.Position
                        nextPos
                        (directionXZ memberState.Position state.PatrolRetreatExit memberState.Facing)

                { memberState with
                    Position = nextPos
                    Posture = Routing
                    Cover = None
                    WeaponCooldown = cooledCooldown
                    Facing = facing
                    Stance = SoldierStance.Standing
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = Some state.PatrolRetreatExit
                    ShockRemainingSeconds = 0.0f
                    ShockFlinchRemainingSeconds = 0.0f
                    FallbackTarget = None }
            elif fallbackState = PatrolFallbackState.FallingBack then
                let target = memberState.FallbackTarget |> Option.defaultValue state.PatrolRetreatExit
                let fallbackStepDistance = stepDistance * Ai.FallbackSpeedMultiplier
                let nextPos, arrived =
                    advanceTowardDestination
                        memberState.Position
                        target
                        fallbackStepDistance
                        state.ArrivalRadius
                        steer
                        hasSteer
                let facing =
                    if arrived then
                        match memberState.KnownThreatPosition with
                        | Some threatPos -> directionXZ nextPos threatPos memberState.Facing
                        | None -> Vec3.create 0.0f 0.0f 1.0f
                    else
                        directionXZ
                            memberState.Position
                            nextPos
                            (directionXZ memberState.Position target memberState.Facing)

                { memberState with
                    Position = nextPos
                    Posture = FallingBack
                    Cover = None
                    WeaponCooldown = cooledCooldown
                    Facing = facing
                    Stance = SoldierStance.Standing
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = if arrived then None else Some target
                    Awareness = max memberState.Awareness 1.0f
                    ShockRemainingSeconds = 0.0f
                    ShockFlinchRemainingSeconds = 0.0f }
            elif isTactical && memberState.ShockFlinchRemainingSeconds > 0.0f then
                let facing =
                    match memberState.KnownThreatPosition with
                    | Some threatPos -> directionXZ memberState.Position threatPos memberState.Facing
                    | None -> memberState.Facing
                { memberState with
                    Posture = Engaging
                    Cover = adjacentCoverOpt
                    WeaponCooldown = cooledCooldown
                    Facing = facing
                    Stance = SoldierStance.Kneeling
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = None }
            else
                let visibleTargetOpt =
                    selectPatrolVisibleTarget state effectiveSightRange sensors.Sightlines soldiers memberState
                let threatPosOpt =
                    match visibleTargetOpt with
                    | Some(target, _) -> Some target.Position
                    | None when isTactical && (memberState.Awareness >= 1.0f || memberState.Posture = Engaging) ->
                        memberState.KnownThreatPosition
                    | _ -> None
                let hasAlignedAdjacentCover =
                    match threatPosOpt with
                    | Some tp -> Ai.isCoverAlignedWithThreat memberState.Position tp adjacentCoverOpt
                    | None -> false
                let nearbyCoverOpt =
                    if isTactical && not hasAlignedAdjacentCover then
                        match threatPosOpt with
                        | Some tp ->
                            Ai.tryGetAlignedNearbyCover
                                memberState.Position
                                tp
                                (Map.tryFind memberState.Id sensors.NearbyCover)
                        | None -> None
                    else
                        None

                match nearbyCoverOpt, threatPosOpt with
                | Some(coverPos, coverSlot), Some threatPos ->
                    let nextAwareness =
                        if Option.isSome visibleTargetOpt then memberState.Awareness else max memberState.Awareness 1.0f
                    let snapArrival pos =
                        let arrivalAligned = Ai.isCoverAlignedWithThreat pos threatPos adjacentCoverOpt
                        { memberState with
                            Position = pos
                            Posture = Engaging
                            Cover = if arrivalAligned then adjacentCoverOpt else Some coverSlot
                            WeaponCooldown = cooledCooldown
                            Facing = directionXZ pos threatPos memberState.Facing
                            Stance =
                                if memberState.ShockRemainingSeconds > 0.0f then
                                    SoldierStance.Kneeling
                                else
                                    SoldierStance.Standing
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = None
                            Awareness = nextAwareness
                            KnownThreatPosition = Some threatPos }

                    if Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ coverPos) <= state.ArrivalRadius then
                        snapArrival coverPos
                    else
                        let nextPos, arrived =
                            advanceTowardDestination
                                memberState.Position
                                coverPos
                                stepDistance
                                state.ArrivalRadius
                                steer
                                hasSteer
                        if arrived then
                            snapArrival nextPos
                        else
                            let moveFacing =
                                directionXZ
                                    memberState.Position
                                    nextPos
                                    (directionXZ memberState.Position threatPos memberState.Facing)
                            { memberState with
                                Position = nextPos
                                Posture = Engaging
                                Cover = None
                                WeaponCooldown = cooledCooldown
                                Facing = moveFacing
                                Stance = SoldierStance.Standing
                                DwellRemainingSeconds = 0.0f
                                MoveTarget = Some coverPos
                                Awareness = nextAwareness
                                KnownThreatPosition = Some threatPos }
                | _ when isTactical && memberState.ShockRemainingSeconds > 0.0f ->
                    let facing =
                        match threatPosOpt with
                        | Some threatPos -> directionXZ memberState.Position threatPos memberState.Facing
                        | None -> memberState.Facing
                    { memberState with
                        Posture = Engaging
                        Cover = adjacentCoverOpt
                        WeaponCooldown = cooledCooldown
                        Facing = facing
                        Stance = SoldierStance.Kneeling
                        DwellRemainingSeconds = 0.0f
                        MoveTarget = None }
                | _ ->
                match visibleTargetOpt with
                | Some(target, sightline) ->
                    let targetPos = target.Position
                    let facing = directionXZ memberState.Position targetPos memberState.Facing
                    let nextAwareness =
                        if isTactical then memberState.Awareness else 1.0f
                    let nextThreat = Some targetPos

                    if sightline.Distance <= effectiveWeaponRange then
                        { memberState with
                            Posture = Engaging
                            Cover = adjacentCoverOpt
                            WeaponCooldown = cooledCooldown
                            Facing = facing
                            Stance =
                                if isTactical && not hasAlignedAdjacentCover then
                                    SoldierStance.Kneeling
                                else
                                    SoldierStance.Standing
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = None
                            Awareness = nextAwareness
                            KnownThreatPosition = nextThreat }
                    else
                        let nextPos =
                            if hasSteer then
                                Vec3.add memberState.Position (Vec3.scale stepDistance steer)
                            else
                                memberState.Position
                        { memberState with
                            Position = nextPos
                            Posture = Engaging
                            Cover = None
                            WeaponCooldown = cooledCooldown
                            Facing = facing
                            Stance = SoldierStance.Standing
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = Some targetPos
                            Awareness = nextAwareness
                            KnownThreatPosition = nextThreat }
                | None ->
                    if fallbackState = PatrolFallbackState.Regrouped then
                        let facing =
                            match memberState.KnownThreatPosition with
                            | Some threatPos -> directionXZ memberState.Position threatPos memberState.Facing
                            | None -> directionXZ memberState.Position (Vec3.add memberState.Position (Vec3.create 0.0f 0.0f 1.0f)) memberState.Facing
                        { memberState with
                            Posture = Engaging
                            Cover = adjacentCoverOpt
                            WeaponCooldown = cooledCooldown
                            Facing = facing
                            Stance =
                                if Option.isSome adjacentCoverOpt then
                                    SoldierStance.Standing
                                else
                                    SoldierStance.Kneeling
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = None
                            Awareness = max memberState.Awareness 1.0f }
                    elif memberState.IsCampfireWarmer then
                        let fireFacing pos =
                            match memberState.Awareness >= 1.0f, memberState.KnownThreatPosition, state.CampfirePosition with
                            | true, Some threatPos, _ -> directionXZ pos threatPos memberState.Facing
                            | _, _, Some fp -> directionXZ pos fp memberState.Facing
                            | _ -> memberState.Facing
                        match List.tryHead memberState.Waypoints with
                        | Some seat when Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ seat) > state.ArrivalRadius ->
                            let nextPos, arrived =
                                advanceTowardDestination
                                    memberState.Position
                                    seat
                                    stepDistance
                                    state.ArrivalRadius
                                    steer
                                    hasSteer
                            if arrived then
                                { memberState with
                                    Position = nextPos
                                    Posture = Patrolling
                                    Cover = Map.tryFind memberState.Id sensors.AdjacentCover
                                    WeaponCooldown = cooledCooldown
                                    Facing = fireFacing nextPos
                                    Stance = memberState.RestStance
                                    DwellRemainingSeconds = 0.0f
                                    MoveTarget = None }
                            else
                                let moveFacing =
                                    directionXZ
                                        memberState.Position
                                        nextPos
                                        (directionXZ memberState.Position seat memberState.Facing)
                                { memberState with
                                    Position = nextPos
                                    Posture = Patrolling
                                    Cover = None
                                    WeaponCooldown = cooledCooldown
                                    Facing = moveFacing
                                    Stance = SoldierStance.Standing
                                    DwellRemainingSeconds = 0.0f
                                    MoveTarget = Some seat }
                        | _ ->
                            { memberState with
                                Posture = Patrolling
                                Cover = Map.tryFind memberState.Id sensors.AdjacentCover
                                WeaponCooldown = cooledCooldown
                                Facing = fireFacing memberState.Position
                                Stance = memberState.RestStance
                                DwellRemainingSeconds = 0.0f
                                MoveTarget = None }
                    else
                        match memberState.Waypoints with
                        | [] ->
                            { memberState with
                                Posture = Patrolling
                                Cover = Map.tryFind memberState.Id sensors.AdjacentCover
                                WeaponCooldown = cooledCooldown
                                Stance = SoldierStance.Standing
                                DwellRemainingSeconds = 0.0f
                                MoveTarget = None }
                        | waypoints ->
                            let idx =
                                if memberState.CurrentWaypointIndex >= 0 then
                                    memberState.CurrentWaypointIndex % waypoints.Length
                                else
                                    0
                            if memberState.DwellRemainingSeconds > 0.0f then
                                let remaining = max 0.0f (memberState.DwellRemainingSeconds - dt)
                                if remaining > 1e-5f then
                                    let scanFacing =
                                        if state.PatrolGoal = PatrolGoalKind.VillageSweep then
                                            let nextWp = waypoints.[(idx + 1) % waypoints.Length]
                                            let baseDir = directionXZ memberState.Position nextWp memberState.Facing
                                            let scanAngle =
                                                if remaining > state.WaypointDwellSeconds * 0.5f then 0.55f else -0.55f
                                            rotateXZ baseDir scanAngle
                                        else
                                            memberState.Facing
                                    { memberState with
                                        Posture = Patrolling
                                        Cover = Map.tryFind memberState.Id sensors.AdjacentCover
                                        WeaponCooldown = cooledCooldown
                                        Stance = SoldierStance.Standing
                                        DwellRemainingSeconds = remaining
                                        MoveTarget = None
                                        Facing = scanFacing }
                                else
                                    let nextIdx = (idx + 1) % waypoints.Length
                                    let nextWp = waypoints.[nextIdx]
                                    { memberState with
                                        Posture = Patrolling
                                        Cover = None
                                        CurrentWaypointIndex = nextIdx
                                        WeaponCooldown = cooledCooldown
                                        Stance = SoldierStance.Standing
                                        DwellRemainingSeconds = 0.0f
                                        MoveTarget = Some nextWp
                                        Facing = directionXZ memberState.Position nextWp memberState.Facing }
                            else
                                let targetWp = waypoints.[idx]
                                let nextPos, arrived =
                                    advanceTowardDestination
                                        memberState.Position
                                        targetWp
                                        stepDistance
                                        state.ArrivalRadius
                                        steer
                                        hasSteer
                                if arrived then
                                    if state.WaypointDwellSeconds > 0.0f then
                                        let dwellFacing =
                                            match state.PatrolGoal, state.CampfirePosition with
                                            | PatrolGoalKind.Bivouac, Some fp ->
                                                directionXZ fp nextPos memberState.Facing
                                            | _ ->
                                                let nextWp = waypoints.[(idx + 1) % waypoints.Length]
                                                let forward = directionXZ nextPos nextWp memberState.Facing
                                                if state.PatrolGoal = PatrolGoalKind.VillageSweep then
                                                    rotateXZ forward 0.55f
                                                else
                                                    forward
                                        { memberState with
                                            Position = nextPos
                                            Posture = Patrolling
                                            Cover = Map.tryFind memberState.Id sensors.AdjacentCover
                                            CurrentWaypointIndex = idx
                                            WeaponCooldown = cooledCooldown
                                            Stance = SoldierStance.Standing
                                            DwellRemainingSeconds = state.WaypointDwellSeconds
                                            MoveTarget = None
                                            Facing = dwellFacing }
                                    else
                                        let nextIdx = (idx + 1) % waypoints.Length
                                        let nextWp = waypoints.[nextIdx]
                                        { memberState with
                                            Position = nextPos
                                            Posture = Patrolling
                                            Cover = None
                                            CurrentWaypointIndex = nextIdx
                                            WeaponCooldown = cooledCooldown
                                            Stance = SoldierStance.Standing
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = Some nextWp
                                            Facing = directionXZ nextPos nextWp memberState.Facing }
                                else
                                    let moveFacing =
                                        directionXZ
                                            memberState.Position
                                            nextPos
                                            (directionXZ memberState.Position targetWp memberState.Facing)
                                    { memberState with
                                        Position = nextPos
                                        Posture = Patrolling
                                        Cover = None
                                        CurrentWaypointIndex = idx
                                        WeaponCooldown = cooledCooldown
                                        Stance = SoldierStance.Standing
                                        DwellRemainingSeconds = 0.0f
                                        MoveTarget = Some targetWp
                                        Facing = moveFacing }

    let private resolvePatrolShot
        (state: SimulationState)
        (memberState: PatrolMemberState)
        (target: SoldierState)
        (sightline: SightlineSample)
        (accSoldiers: Map<ActorId, SoldierState>)
        (accRng: DeterministicRng)
        (accEvents: SimEvent list)
        : PatrolMemberState * Map<ActorId, SoldierState> * DeterministicRng * SimEvent list =
        let hit, rngAfterShot =
            Combat.resolveShotForStance
                memberState.Position
                target.Position
                target.Cover
                sightline.TargetCover
                target.Stance
                sightline.Distance
                state.WeaponRange
                accRng

        let shotEv = ShotFired(memberState.Id, target.Id, memberState.Position, target.Position, hit)

        let nextSoldiers, eventsAfterHit =
            if hit then
                let nextHp, appliedDamage, downedNow = Combat.applyDamage target.Hp state.PatrolWeaponDamage
                let damagedWhileSearching =
                    appliedDamage > 0 && (match target.ActiveOrder with | Interact _ -> true | _ -> false)
                let nextOrder =
                    if nextHp <= 0 || damagedWhileSearching then Hold else target.ActiveOrder
                let nextInteraction =
                    if appliedDamage > 0 then None else target.ActiveInteraction
                let updatedTarget =
                    { target with
                        Hp = nextHp
                        IsSprinting = if nextHp <= 0 then false else target.IsSprinting
                        Stance = if nextHp <= 0 then SoldierStance.Standing else target.Stance
                        ActiveOrder = nextOrder
                        ActiveInteraction = nextInteraction
                        Cover = if nextHp <= 0 then None else target.Cover }
                let dmgEv = ActorDamaged(target.Id, memberState.Id, appliedDamage, nextHp, target.Position)
                let baseEvents = dmgEv :: shotEv :: accEvents
                let allHitEvents =
                    if downedNow then
                        ActorDowned(target.Id, target.Position) :: baseEvents
                    else
                        baseEvents
                Map.add target.Id updatedTarget accSoldiers, allHitEvents
            else
                accSoldiers, shotEv :: accEvents

        let updatedPatrolMember = { memberState with WeaponCooldown = state.WeaponCooldownSeconds }
        updatedPatrolMember, nextSoldiers, rngAfterShot, eventsAfterHit

    let private stepInProgress (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list =
        let rawSoldiersWithCommands, droneAfterCommands, bergenCacheAfterCommands, cachedLootAfterCommands, weatherAfterCommands, roeAfterCommands, revCommandEvents =
            input.Commands
            |> List.fold
                (applyCommand
                    state.ArrivalRadius
                    state.Patrol
                    state.FirstAidKits
                    (state.AllowOpenExtraction || state.IsPatrolRouted)
                    state.AllowOpenExtraction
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

            let outcome, finalSoldiersAfterOutcome, finalBergenCache, finalCachedLoot, revAllEvents =
                if state.Outcome = InProgress && allSoldiersDowned then
                    Defeat, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, SquadDefeated :: revEventsAfterPatrolFire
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

                    if stateAfterCommands.AllowOpenExtraction && hasRetreatingSoldier && allLivingInRetreatZone then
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
                        SquadRetreatedMapEdge(retreated, lostSoldiers) :: revEventsAfterPatrolFire
                    else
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
                                SquadExtracted(extracted, lostSoldiers) :: revEventsAfterPatrolFire
                            else
                                state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, revEventsAfterPatrolFire
                        | Uncached ->
                            state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, revEventsAfterPatrolFire
                else
                    state.Outcome, finalSoldiers, bergenCacheAfterCommands, cachedLootAfterCommands, revEventsAfterPatrolFire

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
                Outcome = finalOutcome },
            List.rev revAllEventsWithQrf

    let step (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list =
        if state.Outcome <> InProgress then
            state, []
        else
            stepInProgress state input
