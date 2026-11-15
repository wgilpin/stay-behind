namespace StayBehind.Core

open System

module Operation =
    let DefaultMaxDays = 7
    let DefaultDroneOperatorId = ActorId "soldier-1"

    let forecastWeather (seed: uint32) (day: int) : WeatherCondition =
        if day <= 1 then
            WeatherCondition.Clear
        else
            let rng = DeterministicRng.create (seed + uint32 (day * 7919))
            let roll, _ = DeterministicRng.nextUInt32 rng
            match int (roll % 4u) with
            | 1 -> WeatherCondition.Rain
            | 2 -> WeatherCondition.Fog
            | 3 -> WeatherCondition.Snow
            | _ -> WeatherCondition.Clear

    let createNewWithSeed (seed: uint32) : OperationState =
        let roster =
            Simulation.FarmsteadSoldierSlots
            |> List.map (fun slot ->
                slot.Id,
                { Id = slot.Id
                  Hp = 100
                  RevivedCap = 100
                  IsDead = false
                  Readiness = Readiness.DefaultFullReadiness
                  PocketItem = None })
            |> Map.ofList

        { Day = 1
          MaxDays = DefaultMaxDays
          FirstAidKits = Combat.DefaultFirstAidKits
          Weather = forecastWeather seed 1
          TargetSite = Farmstead
          Roster = roster
          Seed = seed
          Outcome = OperationOutcome.OperationActive }

    let createNew () : OperationState =
        createNewWithSeed DeterministicRng.DefaultSeed

    let beginRaid (op: OperationState) : SimulationState =
        let livingSlots =
            Simulation.FarmsteadSoldierSlots
            |> List.choose (fun slot ->
                match Map.tryFind slot.Id op.Roster with
                | Some ps when not ps.IsDead && ps.Hp > 0 -> Some(slot, ps)
                | _ -> None)

        let spawns = livingSlots |> List.map fst
        let droneOp =
            if livingSlots |> List.exists (fun (slot, _) -> slot.Id = DefaultDroneOperatorId) then
                Some DefaultDroneOperatorId
            else
                None

        let raidSeed = op.Seed + uint32 (max 1 op.Day)
        let baseState =
            Simulation.createScenario
                { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
                  ArrivalRadius = Simulation.DefaultArrivalRadius
                  MaxSightRange = Simulation.DefaultMaxSightRange
                  WeaponRange = Combat.DefaultWeaponRange
                  WeaponCooldownSeconds = 1.15f
                  WeaponDamage = 35
                  Seed = raidSeed
                  StartCarryingBergens = true
                  SeedRaidLoot = true
                  FirstAidKits = max 0 op.FirstAidKits
                  DroneOperatorId = droneOp
                  Spawns = spawns
                  PatrolSpawns = Simulation.FarmsteadBivouacPatrolSpawns
                  PatrolRetreatExit = Simulation.DefaultPatrolRetreatExit
                  AllowOpenExtraction = true }

        let persistentSoldiers =
            livingSlots
            |> List.map (fun (_, ps) -> ps.Id, ps)
            |> Map.ofList

        let hydratedSoldiers =
            baseState.Soldiers
            |> Map.map (fun id soldier ->
                match Map.tryFind id persistentSoldiers with
                | Some ps ->
                    let cap = Math.Clamp(ps.RevivedCap, 1, 100)
                    let hp = Math.Clamp(ps.Hp, 1, cap)
                    { soldier with
                        Hp = hp
                        RevivedCap = cap
                        Readiness = ps.Readiness
                        Stamina = Readiness.maxStamina ps.Readiness
                        PocketItem = ps.PocketItem }
                | None -> soldier)

        let campfirePos = Simulation.DefaultCampfirePosition
        let tunedPatrol =
            Simulation.tunePatrolForGoal
                baseState.ArrivalRadius
                PatrolGoalKind.Bivouac
                (Some campfirePos)
                60
                baseState.Patrol

        { baseState with
            Weather = op.Weather
            Roe = SquadRoe.WeaponsTight
            SoldierWeaponCooldownSeconds = 0.55f
            PatrolWeaponDamage = 10
            PatrolGoal = PatrolGoalKind.Bivouac
            CampfirePosition = Some campfirePos
            WaypointDwellSeconds = Simulation.DefaultWaypointDwellSeconds
            Soldiers = hydratedSoldiers
            Patrol = tunedPatrol }

    let private markSoldierDead (soldier: PersistentSoldier) : PersistentSoldier =
        { soldier with
            Hp = 0
            IsDead = true
            PocketItem = None }

    let private resolveRosterWithSurvivors (op: OperationState) (raid: SimulationState) (survivors: ActorId list) (lost: ActorId list) : OperationState =
        let nextDay = op.Day + 1
        let survivorSet = Set.ofList survivors
        let lostSet = Set.ofList lost
        let nextRoster =
            op.Roster
            |> Map.map (fun id persistent ->
                if persistent.IsDead || Set.contains id lostSet then
                    markSoldierDead persistent
                elif Set.contains id survivorSet then
                    match Map.tryFind id raid.Soldiers with
                    | Some rs when rs.Hp > 0 ->
                        let cap = Math.Clamp(rs.RevivedCap, 1, 100)
                        let hp = Math.Clamp(rs.Hp, 1, cap)
                        { persistent with
                            Hp = hp
                            RevivedCap = cap
                            IsDead = false
                            Readiness = rs.Readiness
                            PocketItem = rs.PocketItem }
                    | _ -> markSoldierDead persistent
                else
                    match Map.tryFind id raid.Soldiers with
                    | Some rs when rs.Hp <= 0 -> markSoldierDead persistent
                    | _ -> persistent)
        let allDead =
            nextRoster |> Map.forall (fun _ s -> s.IsDead || s.Hp <= 0)
        let nextOutcome =
            if allDead || nextDay > op.MaxDays then
                OperationOutcome.OperationDefeat
            else
                OperationOutcome.OperationActive
        { op with
            Day = nextDay
            FirstAidKits = max 0 raid.FirstAidKits
            Weather = forecastWeather op.Seed nextDay
            Roster = nextRoster
            Outcome = nextOutcome }

    let resolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            match raid.Outcome with
            | InProgress -> op
            | Defeat ->
                let nextDay = op.Day + 1
                let nextRoster =
                    op.Roster
                    |> Map.map (fun id persistent ->
                        if persistent.IsDead then
                            markSoldierDead persistent
                        else
                            match Map.tryFind id raid.Soldiers with
                            | Some _ -> markSoldierDead persistent
                            | None -> persistent)
                { op with
                    Day = nextDay
                    FirstAidKits = max 0 raid.FirstAidKits
                    Weather = forecastWeather op.Seed nextDay
                    Roster = nextRoster
                    Outcome = OperationOutcome.OperationDefeat }
            | Victory(extracted, lost) ->
                resolveRosterWithSurvivors op raid extracted lost
            | RetreatedMapEdge(retreated, lost) ->
                resolveRosterWithSurvivors op raid retreated lost

    let stepHideoutColdRest (op: OperationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            let nextDay = op.Day + 1
            let allDead =
                op.Roster |> Map.forall (fun _ s -> s.IsDead || s.Hp <= 0)
            let nextOutcome =
                if allDead || nextDay > op.MaxDays then
                    OperationOutcome.OperationDefeat
                else
                    OperationOutcome.OperationActive
            { op with
                Day = nextDay
                Weather = forecastWeather op.Seed nextDay
                Outcome = nextOutcome }
