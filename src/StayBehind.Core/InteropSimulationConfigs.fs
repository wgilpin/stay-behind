namespace StayBehind.Core

open System

module internal InteropSimulationConfigs =
    let DefaultConfig () : ScenarioConfigDto =
        { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
          ArrivalRadius = Simulation.DefaultArrivalRadius
          Spawns =
            [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f }
               { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 6.0f }
               { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 6.0f } |] }

    let DefaultPatrolConfig () : PatrolScenarioConfigDto =
        let baseConfig = DefaultConfig()
        { BaseMoveSpeed = baseConfig.BaseMoveSpeed
          ArrivalRadius = baseConfig.ArrivalRadius
          MaxSightRange = Simulation.DefaultMaxSightRange
          Soldiers = baseConfig.Spawns
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 9.5f 0.0f -10.0f }
               { Id = "patrol-2"; Position = Vec3.create 12.0f 0.0f -4.0f }
               { Id = "patrol-3"; Position = Vec3.create -13.0f 0.0f -6.0f }
               { Id = "patrol-4"; Position = Vec3.create -4.5f 0.0f -14.5f }
               { Id = "patrol-5"; Position = Vec3.create -3.0f 0.0f -15.0f }
               { Id = "patrol-6"; Position = Vec3.create -1.8f 0.0f -14.5f } |] }

    let DefaultCombatConfig () : CombatScenarioConfigDto =
        let patrolConfig = DefaultPatrolConfig()
        { BaseMoveSpeed = patrolConfig.BaseMoveSpeed
          ArrivalRadius = patrolConfig.ArrivalRadius
          MaxSightRange = patrolConfig.MaxSightRange
          WeaponRange = Combat.DefaultWeaponRange
          WeaponCooldownSeconds = Combat.DefaultWeaponCooldownSeconds
          WeaponDamage = Combat.DefaultWeaponDamage
          Seed = DeterministicRng.DefaultSeed
          Soldiers = patrolConfig.Soldiers
          Patrol = patrolConfig.Patrol }

    let DefaultPatrolAiConfig () : PatrolAiScenarioConfigDto =
        let combatConfig = DefaultCombatConfig()
        { BaseMoveSpeed = combatConfig.BaseMoveSpeed
          ArrivalRadius = combatConfig.ArrivalRadius
          MaxSightRange = combatConfig.MaxSightRange
          WeaponRange = combatConfig.WeaponRange
          WeaponCooldownSeconds = combatConfig.WeaponCooldownSeconds
          WeaponDamage = combatConfig.WeaponDamage
          Seed = combatConfig.Seed
          PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
          Soldiers = combatConfig.Soldiers
          Patrol =
            [| { Id = "patrol-1"
                 Position = Vec3.create 9.5f 0.0f -10.0f
                 Waypoints =
                    [| Vec3.create 4.0f 0.0f -8.5f
                       Vec3.create 9.5f 0.0f -12.0f
                       Vec3.create 9.5f 0.0f -10.0f |] }
               { Id = "patrol-2"
                 Position = Vec3.create 12.0f 0.0f -4.0f
                 Waypoints =
                    [| Vec3.create 9.0f 0.0f -2.0f
                       Vec3.create 12.0f 0.0f -7.0f
                       Vec3.create 12.0f 0.0f -4.0f |] }
               { Id = "patrol-3"
                 Position = Vec3.create -13.0f 0.0f -6.0f
                 Waypoints =
                    [| Vec3.create -9.0f 0.0f -8.0f
                       Vec3.create -13.0f 0.0f -10.0f
                       Vec3.create -13.0f 0.0f -6.0f |] }
               { Id = "patrol-4"
                 Position = Vec3.create -4.5f 0.0f -14.5f
                 Waypoints =
                    [| Vec3.create -5.2f 0.0f -18.5f
                       Vec3.create -4.5f 0.0f -18.5f
                       Vec3.create -4.5f 0.0f -14.5f |] }
               { Id = "patrol-5"
                 Position = Vec3.create -3.0f 0.0f -15.0f
                 Waypoints =
                    [| Vec3.create -3.0f 0.0f -19.0f
                       Vec3.create -3.8f 0.0f -16.5f
                       Vec3.create -3.0f 0.0f -15.0f |] }
               { Id = "patrol-6"
                 Position = Vec3.create -2.0f 0.0f -14.5f
                 Waypoints =
                    [| Vec3.create -2.2f 0.0f -18.5f
                       Vec3.create -3.0f 0.0f -18.5f
                       Vec3.create -2.0f 0.0f -14.5f |] } |] }

    let DefaultSurvivalConfig () : SurvivalScenarioConfigDto =
        let patrolAiConfig = DefaultPatrolAiConfig()
        { BaseMoveSpeed = patrolAiConfig.BaseMoveSpeed
          ArrivalRadius = patrolAiConfig.ArrivalRadius
          MaxSightRange = patrolAiConfig.MaxSightRange
          WeaponRange = patrolAiConfig.WeaponRange
          WeaponCooldownSeconds = patrolAiConfig.WeaponCooldownSeconds
          WeaponDamage = patrolAiConfig.WeaponDamage
          Seed = patrolAiConfig.Seed
          PatrolRetreatExit = patrolAiConfig.PatrolRetreatExit
          StartCarryingBergens = true
          FirstAidKits = Combat.DefaultFirstAidKits
          Soldiers = patrolAiConfig.Soldiers
          Patrol = patrolAiConfig.Patrol }

    let private toPatrolSpawnDto (p: PatrolSpawnConfig) : PatrolAiSpawnDto =
        { Id = ActorId.value p.Id
          Position = p.SpawnPosition
          Waypoints = List.toArray p.Waypoints }

    let private createSiteConfigForGoal (site: RaidSiteId) (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        let soldierSlots, retreatExit, bivouacSpawns, sweepSpawns, campfirePos =
            match site with
            | Farmstead ->
                Simulation.FarmsteadSoldierSlots,
                Simulation.DefaultPatrolRetreatExit,
                Simulation.FarmsteadBivouacPatrolSpawns,
                Simulation.FarmsteadVillageSweepPatrolSpawns,
                Simulation.DefaultCampfirePosition
            | RoadsideRelay ->
                Simulation.RoadsideRelaySoldierSlots,
                Simulation.RoadsideRelayRetreatExit,
                Simulation.RoadsideRelayBivouacPatrolSpawns,
                Simulation.RoadsideRelayVillageSweepPatrolSpawns,
                Simulation.RoadsideRelayCampfirePosition
            | CustomSite _ ->
                Simulation.FarmsteadSoldierSlots,
                Simulation.DefaultPatrolRetreatExit,
                Simulation.FarmsteadBivouacPatrolSpawns,
                Simulation.FarmsteadVillageSweepPatrolSpawns,
                Simulation.DefaultCampfirePosition

        let soldiers : SoldierSpawnDto[] =
            soldierSlots
            |> List.map (fun (slot: SoldierSpawnConfig) ->
                { SoldierSpawnDto.Id = ActorId.value slot.Id
                  Position = slot.SpawnPosition })
            |> List.toArray

        let patrol, patrolGoal, hasCampfire, dwellSeconds =
            match goal with
            | PatrolGoalKind.WaypointPatrol ->
                match site with
                | Farmstead ->
                    [| { Id = "patrol-1"
                         Position = Vec3.create 2.0f 0.0f -18.5f
                         Waypoints =
                            [| Vec3.create 1.5f 0.0f -17.5f
                               Vec3.create 4.0f 0.0f -19.5f
                               Vec3.create 2.0f 0.0f -18.5f |] }
                       { Id = "patrol-2"
                         Position = Vec3.create 13.0f 0.0f -20.5f
                         Waypoints =
                            [| Vec3.create 12.5f 0.0f -18.5f
                               Vec3.create 15.0f 0.0f -21.5f
                               Vec3.create 8.5f 0.0f -21.0f |] }
                       { Id = "patrol-3"
                         Position = Vec3.create -10.5f 0.0f -18.5f
                         Waypoints =
                            [| Vec3.create -8.5f 0.0f -17.5f
                               Vec3.create -12.5f 0.0f -20.5f
                               Vec3.create -10.5f 0.0f -18.5f |] }
                       { Id = "patrol-4"
                         Position = Vec3.create -3.5f 0.0f -17.5f
                         Waypoints =
                            [| Vec3.create -5.0f 0.0f -20.5f
                               Vec3.create -1.0f 0.0f -20.5f
                               Vec3.create -3.5f 0.0f -17.5f |] }
                       { Id = "patrol-5"
                         Position = Vec3.create 1.5f 0.0f -20.0f
                         Waypoints =
                            [| Vec3.create 2.5f 0.0f -22.5f
                               Vec3.create -1.5f 0.0f -22.0f
                               Vec3.create 1.5f 0.0f -20.0f |] }
                       { Id = "patrol-6"
                         Position = Vec3.create 8.5f 0.0f -21.0f
                         Waypoints =
                            [| Vec3.create 5.5f 0.0f -22.5f
                               Vec3.create 11.5f 0.0f -22.0f
                               Vec3.create 8.5f 0.0f -21.0f |] } |],
                    PatrolGoalKind.WaypointPatrol,
                    false,
                    0.0f
                | RoadsideRelay ->
                    sweepSpawns |> List.map toPatrolSpawnDto |> List.toArray,
                    PatrolGoalKind.WaypointPatrol,
                    false,
                    0.0f
                | CustomSite _ ->
                    sweepSpawns |> List.map toPatrolSpawnDto |> List.toArray,
                    PatrolGoalKind.WaypointPatrol,
                    false,
                    0.0f
            | PatrolGoalKind.VillageSweep ->
                sweepSpawns |> List.map toPatrolSpawnDto |> List.toArray,
                PatrolGoalKind.VillageSweep,
                false,
                Simulation.DefaultWaypointDwellSeconds
            | _ ->
                bivouacSpawns |> List.map toPatrolSpawnDto |> List.toArray,
                PatrolGoalKind.Bivouac,
                true,
                Simulation.DefaultWaypointDwellSeconds

        { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
          ArrivalRadius = Simulation.DefaultArrivalRadius
          MaxSightRange = Simulation.DefaultMaxSightRange
          WeaponRange = Combat.DefaultWeaponRange
          WeaponCooldownSeconds = 1.15f
          SoldierWeaponCooldownSeconds = 0.55f
          WeaponDamage = 35
          PatrolWeaponDamage = 10
          PatrolHp = 60
          Seed = DeterministicRng.DefaultSeed
          PatrolRetreatExit = retreatExit
          StartCarryingBergens = true
          FirstAidKits = Combat.DefaultFirstAidKits
          DroneOperatorId = "soldier-1"
          InitialWeather = WeatherCondition.Clear
          InitialRoe = SquadRoe.WeaponsTight
          PatrolGoal = patrolGoal
          HasCampfire = hasCampfire
          CampfirePosition = if hasCampfire then campfirePos else Vec3.zero
          WaypointDwellSeconds = dwellSeconds
          AllowOpenExtraction = false
          TrackAmmo = false
          EnablePatrolRunners = false
          EnableQrfTimer = false
          QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds
          Soldiers = soldiers
          Patrol = patrol }

    let CreateSlice1ConfigForGoal (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        createSiteConfigForGoal Farmstead goal

    let DefaultSlice1Config () : Slice1ScenarioConfigDto =
        CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac

    let CreateRoadsideRelayConfigForGoal (goal: PatrolGoalKind) : Slice1ScenarioConfigDto =
        createSiteConfigForGoal RoadsideRelay goal

    let DefaultRoadsideRelayConfig () : Slice1ScenarioConfigDto =
        CreateRoadsideRelayConfigForGoal PatrolGoalKind.VillageSweep

    let private toSoldierSpawns (soldiers: SoldierSpawnDto[]) : SoldierSpawnConfig list =
        if isNull (box soldiers) then
            []
        else
            soldiers
            |> Array.map (fun s -> { SoldierSpawnConfig.Id = ActorId s.Id; SpawnPosition = s.Position })
            |> Array.toList

    let private toPatrolAiSpawns (patrol: PatrolAiSpawnDto[]) : PatrolSpawnConfig list =
        if isNull (box patrol) then
            []
        else
            patrol
            |> Array.map (fun p ->
                let waypoints =
                    if isNull (box p.Waypoints) then [] else Array.toList p.Waypoints
                { PatrolSpawnConfig.Id = ActorId p.Id
                  SpawnPosition = p.Position
                  Waypoints = waypoints })
            |> Array.toList

    let CreateScenario (config: ScenarioConfigDto) : SimulationState =
        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = Simulation.DefaultMaxSightRange
              WeaponRange = Combat.DefaultWeaponRange
              WeaponCooldownSeconds = Combat.DefaultWeaponCooldownSeconds
              WeaponDamage = Combat.DefaultWeaponDamage
              Seed = DeterministicRng.DefaultSeed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Spawns
              PatrolSpawns = []
              PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreatePatrolScenario (config: PatrolScenarioConfigDto) : SimulationState =
        let patrolSpawns : PatrolSpawnConfig list =
            if isNull (box config.Patrol) then
                []
            else
                config.Patrol
                |> Array.map (fun p ->
                    { PatrolSpawnConfig.Id = ActorId p.Id
                      SpawnPosition = p.Position
                      Waypoints = [] })
                |> Array.toList

        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = Combat.DefaultWeaponRange
              WeaponCooldownSeconds = Combat.DefaultWeaponCooldownSeconds
              WeaponDamage = Combat.DefaultWeaponDamage
              Seed = DeterministicRng.DefaultSeed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = patrolSpawns
              PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreateCombatScenario (config: CombatScenarioConfigDto) : SimulationState =
        let patrolSpawns : PatrolSpawnConfig list =
            if isNull (box config.Patrol) then
                []
            else
                config.Patrol
                |> Array.map (fun p ->
                    { PatrolSpawnConfig.Id = ActorId p.Id
                      SpawnPosition = p.Position
                      Waypoints = [] })
                |> Array.toList

        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = config.WeaponRange
              WeaponCooldownSeconds = config.WeaponCooldownSeconds
              WeaponDamage = config.WeaponDamage
              Seed = config.Seed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = patrolSpawns
              PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreatePatrolAiScenario (config: PatrolAiScenarioConfigDto) : SimulationState =
        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = config.WeaponRange
              WeaponCooldownSeconds = config.WeaponCooldownSeconds
              WeaponDamage = config.WeaponDamage
              Seed = config.Seed
              StartCarryingBergens = false
              SeedRaidLoot = false
              FirstAidKits = Combat.DefaultFirstAidKits
              DroneOperatorId = None
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = toPatrolAiSpawns config.Patrol
              PatrolRetreatExit = config.PatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreateSurvivalScenario (config: SurvivalScenarioConfigDto) : SimulationState =
        Simulation.createScenario
            { BaseMoveSpeed = config.BaseMoveSpeed
              ArrivalRadius = config.ArrivalRadius
              MaxSightRange = config.MaxSightRange
              WeaponRange = config.WeaponRange
              WeaponCooldownSeconds = config.WeaponCooldownSeconds
              WeaponDamage = config.WeaponDamage
              Seed = config.Seed
              StartCarryingBergens = config.StartCarryingBergens
              SeedRaidLoot = false
              FirstAidKits = max 0 config.FirstAidKits
              DroneOperatorId = Some (ActorId "soldier-1")
              Spawns = toSoldierSpawns config.Soldiers
              PatrolSpawns = toPatrolAiSpawns config.Patrol
              PatrolRetreatExit = config.PatrolRetreatExit
              AllowOpenExtraction = false
              TrackAmmo = false
              EnablePatrolRunners = false
              EnableQrfTimer = false
              QrfTriggerDurationSeconds = Simulation.DefaultQrfDurationSeconds }

    let CreateSlice1Scenario (config: Slice1ScenarioConfigDto) : SimulationState =
        let droneOp =
            if String.IsNullOrWhiteSpace config.DroneOperatorId then
                None
            else
                Some(ActorId config.DroneOperatorId)
        let weather =
            if Enum.IsDefined(typeof<WeatherCondition>, config.InitialWeather) then
                config.InitialWeather
            else
                WeatherCondition.Clear
        let roe =
            if Enum.IsDefined(typeof<SquadRoe>, config.InitialRoe) then
                config.InitialRoe
            else
                SquadRoe.WeaponsTight
        let state =
            Simulation.createScenario
                { BaseMoveSpeed = config.BaseMoveSpeed
                  ArrivalRadius = config.ArrivalRadius
                  MaxSightRange = config.MaxSightRange
                  WeaponRange = config.WeaponRange
                  WeaponCooldownSeconds = config.WeaponCooldownSeconds
                  WeaponDamage = config.WeaponDamage
                  Seed = config.Seed
                  StartCarryingBergens = config.StartCarryingBergens
                  SeedRaidLoot = false
                  FirstAidKits = max 0 config.FirstAidKits
                  DroneOperatorId = droneOp
                  Spawns = toSoldierSpawns config.Soldiers
                  PatrolSpawns = toPatrolAiSpawns config.Patrol
                  PatrolRetreatExit = config.PatrolRetreatExit
                  AllowOpenExtraction = config.AllowOpenExtraction
                  TrackAmmo = config.TrackAmmo
                  EnablePatrolRunners = config.EnablePatrolRunners
                  EnableQrfTimer = config.EnableQrfTimer
                  QrfTriggerDurationSeconds = config.QrfTriggerDurationSeconds }
        let soldierCooldown =
            if config.SoldierWeaponCooldownSeconds > 0.0f then
                config.SoldierWeaponCooldownSeconds
            else
                state.WeaponCooldownSeconds
        let patrolDamage =
            if config.PatrolWeaponDamage > 0 then
                config.PatrolWeaponDamage
            else
                state.WeaponDamage
        let patrolGoal =
            if Enum.IsDefined(typeof<PatrolGoalKind>, config.PatrolGoal) then
                config.PatrolGoal
            else
                PatrolGoalKind.WaypointPatrol
        let campfirePosition =
            if config.HasCampfire then Some config.CampfirePosition else None
        let dwellSeconds = max 0.0f config.WaypointDwellSeconds
        let tunedPatrol =
            Simulation.tunePatrolForGoal
                state.ArrivalRadius
                patrolGoal
                campfirePosition
                config.PatrolHp
                state.Patrol
        { state with
            Weather = weather
            Roe = roe
            SoldierWeaponCooldownSeconds = soldierCooldown
            PatrolWeaponDamage = patrolDamage
            PatrolGoal = patrolGoal
            CampfirePosition = campfirePosition
            WaypointDwellSeconds = dwellSeconds
            Patrol = tunedPatrol }

    let toRaidMapDefinition (dto: RaidMapDefinitionDto) : RaidMapDefinition =
        let siteId =
            if String.IsNullOrWhiteSpace dto.SiteId then "custom-site" else dto.SiteId
        let qrfAnchors =
            if isNull (box dto.QrfEntryAnchors) then [] else Array.toList dto.QrfEntryAnchors
        let retreatExits =
            if isNull (box dto.RetreatExits) then [] else Array.toList dto.RetreatExits
        let lootAnchors =
            if isNull (box dto.LootAnchors) then
                Map.empty
            else
                dto.LootAnchors
                |> Array.choose (fun a ->
                    if String.IsNullOrWhiteSpace a.NodeId then None else Some(NodeId a.NodeId, a.Position))
                |> Map.ofArray
        let tacticalFixtures =
            if isNull (box dto.TacticalFixtures) then
                Map.empty
            else
                dto.TacticalFixtures
                |> Array.choose (fun f ->
                    if String.IsNullOrWhiteSpace f.NodeId then
                        None
                    else
                        let nodeId = NodeId f.NodeId
                        Some(nodeId, Sabotage.createInitialFixture nodeId f.Kind f.Position f.Label))
                |> Map.ofArray
        { SiteId = siteId
          Bounds = MapBounds.create dto.Bounds.MinX dto.Bounds.MaxX dto.Bounds.MinZ dto.Bounds.MaxZ
          BaseEntrance = dto.BaseEntranceZone
          SquadSpawns = toSoldierSpawns dto.SquadSpawns
          BivouacPatrolSpawns = toPatrolAiSpawns dto.BivouacPatrolSpawns
          SweepPatrolSpawns = toPatrolAiSpawns dto.SweepPatrolSpawns
          ReinforcementSpawns = toPatrolAiSpawns dto.ReinforcementSpawns
          CampfirePosition = if dto.HasCampfire then Some dto.CampfirePosition else None
          QrfEntryAnchors = qrfAnchors
          GarrisonQrfAnchor = if dto.HasGarrisonQrfAnchor then Some dto.GarrisonQrfAnchor else None
          RetreatExits = retreatExits
          LootAnchors = lootAnchors
          CommsRelayAnchor = if dto.HasCommsRelay then Some dto.CommsRelayAnchor else None
          TacticalFixtures = tacticalFixtures }

    let CreateScenarioFromMapDefinition (definition: RaidMapDefinitionDto) : SimulationState =
        definition |> toRaidMapDefinition |> Simulation.createFromMapDefinition
