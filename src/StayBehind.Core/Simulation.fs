namespace StayBehind.Core

module Simulation =
    let DefaultBaseMoveSpeed = 4.5f
    let DefaultArrivalRadius = 0.25f

    let createScenario (config: ScenarioConfig) : SimulationState =
        let soldiers =
            config.Spawns
            |> List.map (fun spawn ->
                spawn.Id,
                { Id = spawn.Id
                  Position = spawn.SpawnPosition
                  Hp = 100
                  RevivedCap = 100
                  CarryingBergen = false
                  ActiveOrder = Hold })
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
          Weather = Clear
          Soldiers = soldiers
          Patrol = Map.empty
          Drone = None
          BergenCache = Uncached
          Outcome = InProgress }

    let private applyCommand (arrivalRadius: float32) (soldiers: Map<ActorId, SoldierState>) (command: PlayerCommand) =
        match command with
        | MoveSoldier(actorId, destination) ->
            match Map.tryFind actorId soldiers with
            | Some soldier ->
                if Vec3.distance soldier.Position destination <= arrivalRadius then
                    Map.add actorId { soldier with ActiveOrder = Hold } soldiers
                else
                    Map.add actorId { soldier with ActiveOrder = MoveTo destination } soldiers
            | None -> soldiers

    let private stepSoldier
        (baseSpeed: float32)
        (arrivalRadius: float32)
        (dt: float32)
        (navSteers: Map<ActorId, Vec3>)
        (soldier: SoldierState)
        : SoldierState * SimEvent option =
        match soldier.ActiveOrder with
        | MoveTo dest ->
            let distToDest = Vec3.distance soldier.Position dest
            let stepDistance = baseSpeed * dt
            let rawSteer = navSteers |> Map.tryFind soldier.Id |> Option.defaultValue Vec3.zero
            let steer = Vec3.normalize rawSteer
            let hasSteer = Vec3.lengthSq steer > 1e-6f
            let dirToDest = Vec3.normalize (Vec3.sub dest soldier.Position)
            let steerAlignsWithTarget = hasSteer && Vec3.dot steer dirToDest > 0.7f

            if distToDest <= arrivalRadius || (steerAlignsWithTarget && distToDest <= stepDistance) then
                { soldier with
                    Position = dest
                    ActiveOrder = Hold },
                Some(SoldierArrived(soldier.Id, dest))
            elif hasSteer then
                let nextPos = Vec3.add soldier.Position (Vec3.scale stepDistance steer)
                let remaining = Vec3.distance nextPos dest
                if remaining <= arrivalRadius then
                    { soldier with
                        Position = dest
                        ActiveOrder = Hold },
                    Some(SoldierArrived(soldier.Id, dest))
                else
                    { soldier with Position = nextPos }, None
            else
                soldier, None
        | _ -> soldier, None

    let step (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list =
        let soldiersWithCommands =
            input.Commands |> List.fold (applyCommand state.ArrivalRadius) state.Soldiers

        if input.DeltaSeconds <= 0.0f then
            { state with Soldiers = soldiersWithCommands }, []
        else
            let nextSoldiers, revEvents =
                soldiersWithCommands
                |> Map.fold
                    (fun (accSoldiers, accEvents) id soldier ->
                        let updated, maybeEvent =
                            stepSoldier state.BaseMoveSpeed state.ArrivalRadius input.DeltaSeconds input.Sensors.NavSteer soldier

                        let nextEvents =
                            match maybeEvent with
                            | Some ev -> ev :: accEvents
                            | None -> accEvents

                        Map.add id updated accSoldiers, nextEvents)
                    (Map.empty, [])

            { state with
                ElapsedSeconds = state.ElapsedSeconds + input.DeltaSeconds
                Soldiers = nextSoldiers },
            List.rev revEvents
