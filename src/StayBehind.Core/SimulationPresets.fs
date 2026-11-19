namespace StayBehind.Core

module internal SimulationPresets =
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

    let rotateXZ (v: Vec3) (radians: float32) : Vec3 =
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

    let hasWoodlandBaseEntrance (baseEntrance: BaseEntranceZone option) : bool =
        match baseEntrance with
        | Some zone -> zone.IsWoodland && zone.Radius > 0.0f
        | None -> false
    let DroneObserverId = "drone"
    let DefaultDroneMoveSpeed = 12.0f
    let DefaultDroneMaxRange = 28.0f
    let DefaultDroneReconRadius = 14.0f
    let DefaultDroneBatteryDrainPerSecond = 0.02f
    let DefaultDroneMapBounds = MapBounds.create -28.0f 28.0f -28.0f 28.0f

    let clampDroneTarget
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
                  WeaponCooldown = 0.0f
                  Suppression = 0.0f
                  Grenades = 1
                  Loadout = Loadout.defaultStandaloneLoadout
                  ActiveWeaponSlot = ActiveWeaponSlot.Primary
                  Ammo22LrRounds = 0
                  Ammo9mmRounds = 0 })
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
                  FallbackTarget = None
                  IsQrfMember = false
                  Suppression = 0.0f
                  IsArmoured = false
                  PostAnchor = spawn.SpawnPosition
                  InvestigateTarget = None })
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
          QrfWaveState = Dormant
          QrfWaveCount = 0
          SiteRadioConfirmRemainingSeconds = None
          AmbushAlertElapsedSeconds = None
          ParishAlert = 0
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
          TacticalFixtures = Map.empty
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
          SiteId = ""
          MapBounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f
          BaseEntrance = None
          BaseExposure = None
          QrfEntryAnchors = []
          GarrisonQrfAnchor = None
          RetreatExits = []
          StagedDemolitionParts = 0
          StagedRelayCodes = 0
          IsRelayRigged = false
          ActiveGrenades = []
          NextGrenadeId = 1
          ActiveSmokeClouds = []
          NextSmokeCloudId = 1
          EmplacedClaymores = []
          NextClaymoreId = 1
          AllocatedGrenades = 0
          AllocatedAmmo22Lr = 0
          AllocatedAmmo9mm = 0
          StartingSoldierHp = soldiers |> Map.map (fun _ s -> s.Hp)
          StartingDroneBattery = initialDrone |> Option.map (fun d -> d.Battery) |> Option.defaultValue 0.0f
          HasSortieActivity = false
          IsSortieScrubbed = false
          DiscoveredOccupationIds = Set.empty
          AbandonedFieldCache = None
          RemainingGarrisonReserve = System.Int32.MaxValue
          IsRelaySabotaged = false
          IsFuelSabotaged = false
          IsGarrisonHqSabotaged = false
          NightMinutes = 0.0f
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
            let baseId =
                let colonIdx = idStr.LastIndexOf(':')
                if colonIdx >= 0 && colonIdx + 1 < idStr.Length then
                    idStr.Substring(colonIdx + 1)
                else
                    idStr
            let isStationedWarmer =
                match patrolGoal, campfirePositionOpt with
                | PatrolGoalKind.Bivouac, Some campfirePos ->
                    (baseId = "patrol-1" || baseId = "patrol-2" || baseId = "patrol-3")
                    && Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ campfirePos) <= 8.0f
                    && (memberState.Waypoints
                        |> List.forall (fun wp ->
                            Vec3.distance (Vec3.flattenXZ wp) (Vec3.flattenXZ memberState.Position) <= max 0.35f arrivalRadius))
                | _ -> false
            if isStationedWarmer then
                let restStance =
                    if baseId = "patrol-3" then SoldierStance.Standing else SoldierStance.Kneeling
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

    let createFromMapDefinition (def: RaidMapDefinition) : SimulationState =
        let patrolSpawns, patrolGoal, campfirePos, dwellSeconds =
            if not (List.isEmpty def.BivouacPatrolSpawns) then
                let goal =
                    if def.CampfirePosition.IsSome then
                        PatrolGoalKind.Bivouac
                    else
                        PatrolGoalKind.WaypointPatrol
                let dwell =
                    if def.CampfirePosition.IsSome then
                        DefaultWaypointDwellSeconds
                    else
                        0.0f
                def.BivouacPatrolSpawns, goal, def.CampfirePosition, dwell
            elif not (List.isEmpty def.SweepPatrolSpawns) then
                def.SweepPatrolSpawns, PatrolGoalKind.VillageSweep, None, DefaultWaypointDwellSeconds
            else
                [], PatrolGoalKind.WaypointPatrol, None, 0.0f

        let retreatExit = def.RetreatExits |> List.tryHead |> Option.defaultValue Vec3.zero
        let droneOp =
            def.SquadSpawns
            |> List.tryFind (fun s -> s.Id = ActorId "soldier-1")
            |> Option.orElse (List.tryHead def.SquadSpawns)
            |> Option.map (fun s -> s.Id)

        let baseState =
            createScenario
                { BaseMoveSpeed = DefaultBaseMoveSpeed
                  ArrivalRadius = DefaultArrivalRadius
                  MaxSightRange = DefaultMaxSightRange
                  WeaponRange = Combat.DefaultWeaponRange
                  WeaponCooldownSeconds = 1.15f
                  WeaponDamage = 35
                  Seed = DeterministicRng.DefaultSeed
                  StartCarryingBergens = true
                  SeedRaidLoot = false
                  FirstAidKits = Combat.DefaultFirstAidKits
                  DroneOperatorId = droneOp
                  Spawns = def.SquadSpawns
                  PatrolSpawns = patrolSpawns
                  PatrolRetreatExit = retreatExit
                  AllowOpenExtraction = false
                  TrackAmmo = false
                  EnablePatrolRunners = false
                  EnableQrfTimer = false
                  QrfTriggerDurationSeconds = DefaultQrfDurationSeconds }

        let tunedPatrol =
            tunePatrolForGoal
                baseState.ArrivalRadius
                patrolGoal
                campfirePos
                60
                baseState.Patrol

        let lootNodes =
            match def.CommsRelayAnchor with
            | Some relayPos ->
                Map.ofList
                    [ Logistics.CommsRelayNodeId,
                      { Id = Logistics.CommsRelayNodeId
                        Kind = LootNodeKind.CommsRelay
                        Position = relayPos
                        Label = "Comms Relay"
                        Contents = []
                        SearchDurationSeconds = Logistics.DefaultCommsRelayRigSeconds
                        IsCorpseDiscovered = false
                        CheckInRemainingSeconds = None } ]
            | None -> Map.empty

        { baseState with
            SiteId = def.SiteId
            QrfTriggerDurationSeconds =
                if ParishIds.isParishSiteId def.SiteId then
                    ParishIds.ParishBaseQrfSeconds
                else
                    baseState.QrfTriggerDurationSeconds
            MapBounds = MapBounds.create def.Bounds.MinX def.Bounds.MaxX def.Bounds.MinZ def.Bounds.MaxZ
            BaseEntrance = Some def.BaseEntrance
            QrfEntryAnchors = def.QrfEntryAnchors
            GarrisonQrfAnchor = def.GarrisonQrfAnchor
            RetreatExits = def.RetreatExits
            Weather = WeatherCondition.Clear
            Roe = SquadRoe.WeaponsTight
            SoldierWeaponCooldownSeconds = 0.55f
            PatrolWeaponDamage = 10
            PatrolGoal = patrolGoal
            CampfirePosition = campfirePos
            WaypointDwellSeconds = dwellSeconds
            Patrol = tunedPatrol
            LootNodes = lootNodes
            TacticalFixtures = def.TacticalFixtures }
