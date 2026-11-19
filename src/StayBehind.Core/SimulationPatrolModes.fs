namespace StayBehind.Core

module internal SimulationPatrolModes =
    open SimulationPresets
    open SimulationSoldiers

    let stepInvestigating
        (state: SimulationState)
        (dt: float32)
        (memberState: PatrolMemberState)
        (cooledCooldown: float32)
        (stepDistance: float32)
        (steer: Vec3)
        (hasSteer: bool)
        (adjacentCoverOpt: CoverSlot option)
        : PatrolMemberState =
        if memberState.Awareness >= 1.0f then
            { memberState with
                Posture = Engaging
                Cover = adjacentCoverOpt
                WeaponCooldown = cooledCooldown
                DwellRemainingSeconds = 0.0f
                MoveTarget = None
                InvestigateTarget = None }
        else
            match memberState.InvestigateTarget with
            | Some(investigatePos, remSec) ->
                let dist = Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ investigatePos)
                if dist > state.ArrivalRadius then
                    let nextPos, arrived =
                        advanceTowardDestination
                            memberState.Position
                            investigatePos
                            stepDistance
                            state.ArrivalRadius
                            steer
                            hasSteer
                    let moveFacing =
                        directionXZ
                            memberState.Position
                            nextPos
                            (directionXZ memberState.Position investigatePos memberState.Facing)
                    { memberState with
                        Position = nextPos
                        Posture = Investigating
                        Cover = None
                        WeaponCooldown = cooledCooldown
                        Facing = moveFacing
                        Stance = SoldierStance.Standing
                        DwellRemainingSeconds = 0.0f
                        MoveTarget = if arrived then None else Some investigatePos
                        InvestigateTarget = Some(investigatePos, remSec) }
                else
                    let nextRem = remSec - dt
                    if nextRem > 0.0f then
                        let scanSign = if nextRem > Acoustics.DefaultInvestigateDurationSeconds * 0.5f then 0.55f else -0.55f
                        { memberState with
                            Posture = Investigating
                            Cover = adjacentCoverOpt
                            WeaponCooldown = cooledCooldown
                            Facing = rotateXZ memberState.Facing (scanSign * dt)
                            Stance = SoldierStance.Standing
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = None
                            InvestigateTarget = Some(investigatePos, nextRem) }
                    else
                        let returnTarget =
                            if Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ memberState.PostAnchor) > state.ArrivalRadius then
                                Some memberState.PostAnchor
                            else
                                None
                        { memberState with
                            Posture = Patrolling
                            Cover = adjacentCoverOpt
                            WeaponCooldown = cooledCooldown
                            Stance = memberState.RestStance
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = returnTarget
                            InvestigateTarget = None
                            Awareness = 0.0f }
            | None ->
                { memberState with
                    Posture = Patrolling
                    Cover = adjacentCoverOpt
                    WeaponCooldown = cooledCooldown
                    Stance = memberState.RestStance
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = None
                    InvestigateTarget = None }

    let stepCampfireWarmer
        (state: SimulationState)
        (sensors: SensorSnapshot)
        (memberState: PatrolMemberState)
        (cooledCooldown: float32)
        (stepDistance: float32)
        (steer: Vec3)
        (hasSteer: bool)
        : PatrolMemberState =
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

    let private stepBivouacPostSentry
        (state: SimulationState)
        (sensors: SensorSnapshot)
        (memberState: PatrolMemberState)
        (cooledCooldown: float32)
        (stepDistance: float32)
        (steer: Vec3)
        (hasSteer: bool)
        : PatrolMemberState =
        let distToPost = Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ memberState.PostAnchor)
        if distToPost > state.ArrivalRadius then
            let nextPos, arrived =
                advanceTowardDestination
                    memberState.Position
                    memberState.PostAnchor
                    stepDistance
                    state.ArrivalRadius
                    steer
                    hasSteer
            if arrived then
                let postFacing =
                    match List.tryHead memberState.Waypoints with
                    | Some wp -> directionXZ nextPos wp memberState.Facing
                    | None -> memberState.Facing
                { memberState with
                    Position = nextPos
                    Posture = Patrolling
                    Cover = Map.tryFind memberState.Id sensors.AdjacentCover
                    WeaponCooldown = cooledCooldown
                    Stance = memberState.RestStance
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = None
                    Facing = postFacing }
            else
                let moveFacing =
                    directionXZ
                        memberState.Position
                        nextPos
                        (directionXZ memberState.Position memberState.PostAnchor memberState.Facing)
                { memberState with
                    Position = nextPos
                    Posture = Patrolling
                    Cover = None
                    WeaponCooldown = cooledCooldown
                    Stance = SoldierStance.Standing
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = Some memberState.PostAnchor
                    Facing = moveFacing }
        else
            { memberState with
                Posture = Patrolling
                Cover = Map.tryFind memberState.Id sensors.AdjacentCover
                WeaponCooldown = cooledCooldown
                Stance = memberState.RestStance
                DwellRemainingSeconds = 0.0f
                MoveTarget = None }

    let stepWaypointPatrol
        (state: SimulationState)
        (dt: float32)
        (sensors: SensorSnapshot)
        (memberState: PatrolMemberState)
        (cooledCooldown: float32)
        (stepDistance: float32)
        (steer: Vec3)
        (hasSteer: bool)
        : PatrolMemberState =
        if state.PatrolGoal = PatrolGoalKind.Bivouac then
            stepBivouacPostSentry state sensors memberState cooledCooldown stepDistance steer hasSteer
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

    let resolvePatrolShot
        (state: SimulationState)
        (memberState: PatrolMemberState)
        (target: SoldierState)
        (sightline: SightlineSample)
        (accSoldiers: Map<ActorId, SoldierState>)
        (accRng: DeterministicRng)
        (accEvents: SimEvent list)
        : PatrolMemberState * Map<ActorId, SoldierState> * DeterministicRng * SimEvent list =
        let hit, rngAfterShot =
            Combat.resolveShotWithAccuracyForStance
                memberState.Position
                target.Position
                target.Cover
                sightline.TargetCover
                target.Stance
                sightline.Distance
                state.WeaponRange
                (Suppression.accuracyMultiplier memberState.Suppression)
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
