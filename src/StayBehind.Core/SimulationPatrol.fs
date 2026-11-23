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
                Ai.selectNearestConeVisibleSoldierTargetInZones
                    state.ParishModifiers.ActiveFloodlightZones
                    memberState
                    effectiveSightRange
                    state.Weather
                    sightlines
                    soldiers
                |> Option.map (fun (soldier, sample, _) -> soldier, sample)
        else
            Ai.selectNearestVisibleSoldierTargetInZones
                state.ParishModifiers.ActiveFloodlightZones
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
                FallbackTarget = None
                AlarmPhase = NoAlarm }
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
                FallbackTarget = None
                AlarmPhase = NoAlarm }
        else
            let cooledCooldown = max 0.0f (memberState.WeaponCooldown - dt)
            let baseStepDistance = state.BaseMoveSpeed * dt
            let stepDistance = baseStepDistance * Suppression.moveSpeedMultiplier memberState.Suppression
            let steer, hasSteer = normalizedSteer sensors.NavSteer memberState.Id
            let effectiveSightRange =
                Weather.effectiveSightRangeWithLight
                    state.Weather
                    (NightClock.dawnLightLevel state.NightMinutes)
                    state.MaxSightRange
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
                        FallbackTarget = None
                        AlarmPhase = NoAlarm }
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
                    FallbackTarget = None
                    AlarmPhase = NoAlarm }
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
                    ShockFlinchRemainingSeconds = 0.0f
                    AlarmPhase = NoAlarm }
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
                | None when memberState.AlarmPhase <> NoAlarm ->
                    let facing, threat =
                        match visibleTargetOpt with
                        | Some(target, _) ->
                            directionXZ memberState.Position target.Position memberState.Facing, Some target.Position
                        | None -> memberState.Facing, memberState.KnownThreatPosition
                    { memberState with
                        WeaponCooldown = cooledCooldown
                        Facing = facing
                        KnownThreatPosition = threat }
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
                        SimulationPatrolModes.stepInvestigating state dt memberState cooledCooldown stepDistance steer hasSteer adjacentCoverOpt
                    elif memberState.IsCampfireWarmer then
                        SimulationPatrolModes.stepCampfireWarmer state sensors memberState cooledCooldown stepDistance steer hasSteer
                    else
                        SimulationPatrolModes.stepWaypointPatrol state dt sensors memberState cooledCooldown stepDistance steer hasSteer

    let resolvePatrolShot = SimulationPatrolModes.resolvePatrolShot
