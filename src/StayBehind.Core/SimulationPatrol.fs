namespace StayBehind.Core

module internal SimulationPatrol =
    open SimulationPresets
    open SimulationSoldiers

    let selectPatrolVisibleTarget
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

    let stepPatrolMember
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
            let baseStepDistance = state.BaseMoveSpeed * dt
            let stepDistance = baseStepDistance * Suppression.moveSpeedMultiplier memberState.Suppression
            let steer, hasSteer = normalizedSteer sensors.NavSteer memberState.Id
            let effectiveSightRange = Weather.effectiveSightRange state.Weather state.MaxSightRange
            let effectiveWeaponRange = min state.WeaponRange effectiveSightRange
            let isTactical = Ai.usesTacticalAwareness state.PatrolGoal
            let adjacentCoverOpt = Map.tryFind memberState.Id sensors.AdjacentCover

            if memberState.Posture = RunningOffMap && not memberState.IsQrfMember then
                let runnerStepDistance = baseStepDistance * Ai.RunnerSpeedMultiplier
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
            elif isPatrolRouted && not memberState.IsQrfMember then
                let nextPos, _ =
                    advanceTowardDestination
                        memberState.Position
                        state.PatrolRetreatExit
                        baseStepDistance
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
            elif fallbackState = PatrolFallbackState.FallingBack
                 && not memberState.IsQrfMember
                 && (not (ParishIds.isParishSiteId state.SiteId) || memberState.Posture = FallingBack) then
                let target = memberState.FallbackTarget |> Option.defaultValue state.PatrolRetreatExit
                let fallbackStepDistance = baseStepDistance * Ai.FallbackSpeedMultiplier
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
                match QrfWave.stepQrfPursuer state dt sensors soldiers memberState visibleTargetOpt with
                | Some qrfStepped -> qrfStepped
                | None ->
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
                    if (isTactical || Suppression.isPinned memberState.Suppression) && not hasAlignedAdjacentCover then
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
                                if memberState.ShockRemainingSeconds > 0.0f
                                   || ((isTactical || memberState.IsQrfMember) && Suppression.isPinned memberState.Suppression) then
                                    Suppression.pinStance memberState.Stance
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
                                Stance =
                                    if (isTactical || memberState.IsQrfMember) && Suppression.isPinned memberState.Suppression then
                                        Suppression.pinStance memberState.Stance
                                    else
                                        SoldierStance.Standing
                                DwellRemainingSeconds = 0.0f
                                MoveTarget = Some coverPos
                                Awareness = nextAwareness
                                KnownThreatPosition = Some threatPos }
                | _ when Suppression.isPinned memberState.Suppression ->
                    let facing =
                        match threatPosOpt with
                        | Some threatPos -> directionXZ memberState.Position threatPos memberState.Facing
                        | None -> memberState.Facing
                    Suppression.pinnedHoldPatrolMember (isTactical || memberState.IsQrfMember) adjacentCoverOpt cooledCooldown facing threatPosOpt memberState
                | _ when memberState.ShockRemainingSeconds > 0.0f ->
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
                    if fallbackState = PatrolFallbackState.Regrouped
                       && (not (ParishIds.isParishSiteId state.SiteId)
                           || memberState.Posture = Engaging
                           || memberState.Posture = FallingBack
                           || memberState.Awareness >= 1.0f) then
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
                    elif memberState.Posture = Investigating then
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
                                        { memberState with
                                            Posture = Patrolling
                                            Cover = adjacentCoverOpt
                                            WeaponCooldown = cooledCooldown
                                            Stance = memberState.RestStance
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = Some memberState.PostAnchor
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
