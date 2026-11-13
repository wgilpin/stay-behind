namespace StayBehind.Core

module Simulation =
    let DefaultBaseMoveSpeed = 4.5f
    let DefaultArrivalRadius = 0.25f
    let DefaultMaxSightRange = 28.0f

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
                  ActiveOrder = Hold
                  Cover = None
                  WeaponCooldown = 0.0f })
            |> Map.ofList

        let patrol =
            config.PatrolSpawns
            |> List.map (fun spawn ->
                spawn.Id,
                { Id = spawn.Id
                  Position = spawn.SpawnPosition
                  Hp = 100
                  IsSpotted = false
                  Cover = None })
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
          WeaponDamage =
            if config.WeaponDamage > 0 then
                config.WeaponDamage
            else
                Combat.DefaultWeaponDamage
          Rng = DeterministicRng.create config.Seed
          Weather = Clear
          Soldiers = soldiers
          Patrol = patrol
          Drone = None
          BergenCache = Uncached
          Outcome = InProgress }

    let private applyCommand (arrivalRadius: float32) (soldiers: Map<ActorId, SoldierState>) (command: PlayerCommand) =
        match command with
        | MoveSoldier(actorId, destination) ->
            match Map.tryFind actorId soldiers with
            | Some soldier ->
                if soldier.Hp <= 0 then
                    Map.add
                        actorId
                        { soldier with
                            ActiveOrder = Hold
                            Cover = None }
                        soldiers
                elif Vec3.distance soldier.Position destination <= arrivalRadius then
                    Map.add actorId { soldier with ActiveOrder = Hold } soldiers
                else
                    Map.add
                        actorId
                        { soldier with
                            ActiveOrder = MoveTo destination
                            Cover = None }
                        soldiers
            | None -> soldiers

    let private stepSoldier
        (baseSpeed: float32)
        (arrivalRadius: float32)
        (dt: float32)
        (navSteers: Map<ActorId, Vec3>)
        (soldier: SoldierState)
        : SoldierState * SimEvent option =
        if soldier.Hp <= 0 then
            { soldier with
                ActiveOrder = Hold
                Cover = None },
            None
        else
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

    let private isPatrolMemberSpotted
        (maxSightRange: float32)
        (soldiers: Map<ActorId, SoldierState>)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrolId: ActorId)
        : bool =
        soldiers
        |> Map.exists (fun soldierId soldier ->
            if soldier.Hp <= 0 then
                false
            else
                match Map.tryFind (soldierId, patrolId) sightlines with
                | Some sample -> sample.HasLineOfSight && sample.Distance >= 0.0f && sample.Distance <= maxSightRange
                | None -> false)

    let private snapSoldierCover (adjacentCover: Map<ActorId, CoverSlot>) (soldier: SoldierState) : SoldierState =
        if soldier.Hp <= 0 then
            { soldier with Cover = None }
        else
            match soldier.ActiveOrder with
            | Hold -> { soldier with Cover = Map.tryFind soldier.Id adjacentCover }
            | _ -> { soldier with Cover = None }

    let step (state: SimulationState) (input: StepInput) : SimulationState * SimEvent list =
        let soldiersWithCommands =
            input.Commands |> List.fold (applyCommand state.ArrivalRadius) state.Soldiers

        if input.DeltaSeconds <= 0.0f then
            { state with Soldiers = soldiersWithCommands }, []
        else
            let movedSoldiers, revMoveEvents =
                soldiersWithCommands
                |> Map.fold
                    (fun (accSoldiers, accEvents) id soldier ->
                        let updated, maybeEvent =
                            stepSoldier state.BaseMoveSpeed state.ArrivalRadius input.DeltaSeconds input.Sensors.NavSteer soldier

                        let snapped =
                            updated
                            |> snapSoldierCover input.Sensors.AdjacentCover
                            |> fun s ->
                                { s with
                                    WeaponCooldown = max 0.0f (s.WeaponCooldown - input.DeltaSeconds) }

                        let nextEvents =
                            match maybeEvent with
                            | Some ev -> ev :: accEvents
                            | None -> accEvents

                        Map.add id snapped accSoldiers, nextEvents)
                    (Map.empty, [])

            let spottedPatrol =
                state.Patrol
                |> Map.map (fun patrolId memberState ->
                    { memberState with
                        IsSpotted = isPatrolMemberSpotted state.MaxSightRange movedSoldiers input.Sensors.Sightlines patrolId
                        Cover =
                            if memberState.Hp > 0 then
                                Map.tryFind patrolId input.Sensors.AdjacentCover
                            else
                                None })

            let firedSoldiers, finalPatrol, nextRng, revAllEvents =
                movedSoldiers
                |> Map.fold
                    (fun (accSoldiers, accPatrol, accRng, accEvents) id soldier ->
                        match soldier.ActiveOrder with
                        | Hold when soldier.Hp > 0 && soldier.WeaponCooldown <= 0.0f ->
                            match
                                Ai.selectNearestSpottedPatrolTarget
                                    id
                                    state.WeaponRange
                                    state.MaxSightRange
                                    input.Sensors.Sightlines
                                    accPatrol
                            with
                            | Some(target, sightline) ->
                                let hit, rngAfterShot =
                                    Combat.resolveShot
                                        soldier.Position
                                        target.Position
                                        target.Cover
                                        sightline.TargetCover
                                        sightline.Distance
                                        state.WeaponRange
                                        accRng

                                let shotEv = ShotFired(soldier.Id, target.Id, soldier.Position, target.Position, hit)

                                let nextPatrol, eventsAfterHit =
                                    if hit then
                                        let nextHp, appliedDamage, downedNow = Combat.applyDamage target.Hp state.WeaponDamage
                                        let updatedTarget =
                                            { target with
                                                Hp = nextHp
                                                Cover = if nextHp <= 0 then None else target.Cover }
                                        let dmgEv = ActorDamaged(target.Id, soldier.Id, appliedDamage, nextHp, target.Position)
                                        let baseEvents = dmgEv :: shotEv :: accEvents
                                        let allHitEvents =
                                            if downedNow then
                                                ActorDowned(target.Id, target.Position) :: baseEvents
                                            else
                                                baseEvents
                                        Map.add target.Id updatedTarget accPatrol, allHitEvents
                                    else
                                        accPatrol, shotEv :: accEvents

                                let updatedSoldier = { soldier with WeaponCooldown = state.WeaponCooldownSeconds }
                                Map.add id updatedSoldier accSoldiers, nextPatrol, rngAfterShot, eventsAfterHit
                            | None -> Map.add id soldier accSoldiers, accPatrol, accRng, accEvents
                        | _ -> Map.add id soldier accSoldiers, accPatrol, accRng, accEvents)
                    (Map.empty, spottedPatrol, state.Rng, revMoveEvents)

            { state with
                ElapsedSeconds = state.ElapsedSeconds + input.DeltaSeconds
                Rng = nextRng
                Soldiers = firedSoldiers
                Patrol = finalPatrol },
            List.rev revAllEvents
