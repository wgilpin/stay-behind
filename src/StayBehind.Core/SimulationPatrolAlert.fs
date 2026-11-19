namespace StayBehind.Core

module internal SimulationPatrolAlert =
    open SimulationPresets

    let isPatrolCombatAlerted (patrol: Map<ActorId, PatrolMemberState>) : bool =
        patrol
        |> Map.exists (fun _ m ->
            m.Hp > 0
            && m.Posture <> EscapedOffMap
            && (m.Posture = Engaging
                || m.Posture = FallingBack
                || m.Posture = RunningOffMap
                || m.Awareness >= 1.0f))

    let isAmbushVolleyEligible
        (dt: float32)
        (currentAlertElapsed: float32 option)
        (spottedPatrol: Map<ActorId, PatrolMemberState>)
        : bool =
        if not (isPatrolCombatAlerted spottedPatrol) then
            true
        else
            let elapsed =
                match currentAlertElapsed with
                | Some prev -> prev + dt
                | None -> dt
            elapsed <= Acoustics.AmbushVolleyWindowSeconds

    let stepAmbushAlertElapsed
        (dt: float32)
        (previousAlertElapsed: float32 option)
        (wasAlertedBeforeShots: bool)
        (finalPatrol: Map<ActorId, PatrolMemberState>)
        : float32 option =
        if not (isPatrolCombatAlerted finalPatrol) then
            None
        else
            match previousAlertElapsed with
            | Some prev -> Some(prev + dt)
            | None -> Some(if wasAlertedBeforeShots then dt else 0.0f)

    let stepPatrolAwareness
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
                        KnownThreatPosition = None
                        InvestigateTarget = None }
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
                                KnownThreatPosition = Some target.Position
                                InvestigateTarget = None }
                        else
                            let gain = Ai.awarenessGainRatePerSecond band sample.Distance target.Stance * dt
                            let nextAwareness = min 1.0f (memberState.Awareness + gain)
                            if nextAwareness >= 1.0f then
                                newlyAlerted.Add(patrolId, memberState.Position, target.Position)
                                { memberState with
                                    Awareness = 1.0f
                                    Posture = Engaging
                                    ShockRemainingSeconds = cooledShock
                                    ShockFlinchRemainingSeconds = cooledFlinch
                                    KnownThreatPosition = Some target.Position
                                    InvestigateTarget = None }
                            else
                                { memberState with
                                    Awareness = nextAwareness
                                    ShockRemainingSeconds = cooledShock
                                    ShockFlinchRemainingSeconds = cooledFlinch }
                    | None ->
                        let nextAwareness =
                            if memberState.Awareness >= 1.0f then
                                1.0f
                            elif memberState.Posture = Investigating then
                                max Acoustics.DefaultInvestigateAwareness memberState.Awareness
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
                            Posture = Engaging
                            KnownThreatPosition = Some threatPos
                            InvestigateTarget = None
                            Facing = directionXZ mateState.Position threatPos mateState.Facing }
                    | None -> mateState)

    let applyAmbushContactShock
        (isParishRaid: bool)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldierShots: (ActorId * ActorId * Vec3 * Vec3 * bool) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        (rng: DeterministicRng)
        : Map<ActorId, PatrolMemberState> * DeterministicRng =
        if List.isEmpty soldierShots then
            patrol, rng
        else
            let hitTargets =
                soldierShots
                |> List.choose (fun (_, targetId, _, _, hit) -> if hit then Some targetId else None)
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
                            match soldierShots |> List.tryFind (fun (_, targetId, _, _, _) -> targetId = patrolId) with
                            | Some(_, _, pos, _, _) -> pos
                            | None ->
                                soldierShots
                                |> List.minBy (fun (_, _, pos, _, _) ->
                                    Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ pos))
                                |> fun (_, _, pos, _, _) -> pos

                        let isDirectTarget =
                            soldierShots |> List.exists (fun (_, targetId, _, _, _) -> targetId = patrolId)
                        let hasShooterLos =
                            soldierShots
                            |> List.exists (fun (shooterId, _, _, _, _) ->
                                match Map.tryFind (patrolId, shooterId) sightlines with
                                | Some s -> s.HasLineOfSight && s.Distance >= 0.0f && s.Distance <= effectiveSightRange
                                | None -> false)
                        let isNearTargetedMate =
                            soldierShots
                            |> List.exists (fun (_, _, _, targetPos, _) ->
                                Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ targetPos) <= Ai.MateAlertRadius)

                        if isDirectTarget || hasShooterLos || isNearTargetedMate then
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
                                    InvestigateTarget = None
                                    Facing = facing
                                    Stance = SoldierStance.Kneeling
                                    MoveTarget = None }
                            Map.add patrolId shocked accPatrol, rng3
                        elif memberState.Posture <> Routing
                             && memberState.Posture <> FallingBack
                             && memberState.Posture <> Engaging
                             && (not isParishRaid
                                 || (soldierShots
                                     |> List.exists (fun (_, tid, spos, _, _) ->
                                         let eventPrefix = ParishIds.tryInstancePrefix (ActorId.value tid)
                                         ParishIds.isWithinLocalAlertScope true spos eventPrefix patrolId memberState.Position))) then
                            let uAngle, rng1 = DeterministicRng.nextFloat01 accRng
                            let uRad, rng2 = DeterministicRng.nextFloat01 rng1
                            let jitterRadius = 3.0f + uRad * (Acoustics.DistantGunshotSectorJitterMeters - 3.0f)
                            let angle = uAngle * 2.0f * System.MathF.PI
                            let sectorOrigin =
                                Vec3.add
                                    shooterPos
                                    (Vec3.create (cos angle * jitterRadius) 0.0f (sin angle * jitterRadius))
                            let investigating =
                                { memberState with
                                    Posture = Investigating
                                    Awareness = max memberState.Awareness Acoustics.DefaultInvestigateAwareness
                                    Cover = None
                                    Stance = SoldierStance.Standing
                                    DwellRemainingSeconds = 0.0f
                                    KnownThreatPosition = None
                                    MoveTarget = Some sectorOrigin
                                    InvestigateTarget = Some(sectorOrigin, Acoustics.DefaultInvestigateDurationSeconds)
                                    Facing = directionXZ memberState.Position sectorOrigin memberState.Facing }
                            Map.add patrolId investigating accPatrol, rng2
                        else
                            Map.add patrolId memberState accPatrol, accRng)
                (Map.empty, rng)

    let applyNonLoudAcousticEvents
        (nonLoudShots: (ActorId * ActorId * Vec3 * bool * AcousticTier) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        (rng: DeterministicRng)
        : Map<ActorId, PatrolMemberState> * DeterministicRng =
        if List.isEmpty nonLoudShots then
            patrol, rng
        else
            nonLoudShots
            |> List.fold
                (fun (accPatrol, accRng) (_, targetId, shooterPos, hit, tier) ->
                    let radius = Acoustics.hearingRadius tier
                    accPatrol
                    |> Map.fold
                        (fun (nextPatrol, innerRng) patrolId memberState ->
                            if hit
                               && patrolId = targetId
                               && memberState.Hp > 0
                               && memberState.Posture <> EscapedOffMap
                               && memberState.Posture <> RunningOffMap then
                                let alerted =
                                    { memberState with
                                        Awareness = 1.0f
                                        Posture = Engaging
                                        ShockRemainingSeconds = max memberState.ShockRemainingSeconds Ai.ContactShockMinSeconds
                                        KnownThreatPosition = Some shooterPos
                                        InvestigateTarget = None
                                        Stance = SoldierStance.Kneeling
                                        MoveTarget = None
                                        Facing = directionXZ memberState.Position shooterPos memberState.Facing }
                                Map.add patrolId alerted nextPatrol, innerRng
                            elif memberState.Hp > 0
                                 && memberState.Posture <> EscapedOffMap
                                 && memberState.Posture <> RunningOffMap
                                 && memberState.Posture <> Routing
                                 && memberState.Posture <> FallingBack
                                 && memberState.Posture <> Engaging
                                 && memberState.Awareness < 1.0f then
                                let dist = Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ shooterPos)
                                if dist <= radius then
                                    let maskedOrigin, nextRng =
                                        if tier = AcousticTier.SuppressedSupersonic then
                                            let uAngle, r1 = DeterministicRng.nextFloat01 innerRng
                                            let uRad, r2 = DeterministicRng.nextFloat01 r1
                                            let jitterRadius = 3.0f + uRad * (Acoustics.SuppressedSupersonicMaskRadiusMeters - 3.0f)
                                            let angle = uAngle * 2.0f * System.MathF.PI
                                            let offset = Vec3.create (cos angle * jitterRadius) 0.0f (sin angle * jitterRadius)
                                            Vec3.add shooterPos offset, r2
                                        else
                                            shooterPos, innerRng
                                    let investigating =
                                        { memberState with
                                            Posture = Investigating
                                            Awareness = max memberState.Awareness Acoustics.DefaultInvestigateAwareness
                                            Cover = None
                                            Stance = SoldierStance.Standing
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = Some maskedOrigin
                                            InvestigateTarget = Some(maskedOrigin, Acoustics.DefaultInvestigateDurationSeconds)
                                            Facing = directionXZ memberState.Position maskedOrigin memberState.Facing }
                                    Map.add patrolId investigating nextPatrol, nextRng
                                else
                                    Map.add patrolId memberState nextPatrol, innerRng
                            else
                                Map.add patrolId memberState nextPatrol, innerRng)
                        (Map.empty, accRng))
                (patrol, rng)

    let applyBlastInvestigation
        (isParishRaid: bool)
        (revEvents: SimEvent list)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        let blasts =
            revEvents
            |> List.choose (function
                | GrenadeDetonated(_, _, pos) -> Some(pos, None)
                | ClaymoreDetonated(_, _, pos) -> Some(pos, None)
                | FixtureDestroyed(fixtureId, pos, true) ->
                    Some(pos, ParishIds.tryInstancePrefix (NodeId.value fixtureId))
                | _ -> None)
        if List.isEmpty blasts then
            patrol
        else
            patrol
            |> Map.map (fun patrolId memberState ->
                if memberState.Hp <= 0
                   || memberState.Posture = EscapedOffMap
                   || memberState.Posture = RunningOffMap
                   || memberState.Posture = Routing
                   || memberState.Posture = FallingBack
                   || memberState.Posture = Engaging
                   || memberState.Awareness >= 1.0f then
                    memberState
                else
                    let matchingBlasts =
                        blasts
                        |> List.filter (fun (blastPos, prefixOpt) ->
                            ParishIds.isWithinLocalAlertScope isParishRaid blastPos prefixOpt patrolId memberState.Position)
                    match matchingBlasts with
                    | [] -> memberState
                    | _ ->
                        let nearestPos =
                            matchingBlasts
                            |> List.minBy (fun (blastPos, _) ->
                                Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ blastPos))
                            |> fst
                        { memberState with
                            Posture = Investigating
                            Awareness = max memberState.Awareness Acoustics.DefaultInvestigateAwareness
                            Cover = None
                            Stance = SoldierStance.Standing
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = Some nearestPos
                            InvestigateTarget = Some(nearestPos, Acoustics.DefaultInvestigateDurationSeconds)
                            Facing = directionXZ memberState.Position nearestPos memberState.Facing })

    let applyAcousticEvents
        (isParishRaid: bool)
        (isTacticalGoal: bool)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (categorizedShots: (ActorId * ActorId * Vec3 * Vec3 * bool * AcousticTier) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        (rng: DeterministicRng)
        : Map<ActorId, PatrolMemberState> * DeterministicRng =
        let loudShots =
            categorizedShots
            |> List.choose (fun (sid, tid, spos, tpos, hit, tier) ->
                if tier = AcousticTier.LoudUnsuppressed then Some(sid, tid, spos, tpos, hit) else None)
        let nonLoudShots =
            categorizedShots
            |> List.choose (fun (sid, tid, spos, _, hit, tier) ->
                if tier <> AcousticTier.LoudUnsuppressed then Some(sid, tid, spos, hit, tier) else None)

        let patrolAfterLoud, rngAfterLoud =
            if isTacticalGoal then
                applyAmbushContactShock isParishRaid effectiveSightRange sightlines loudShots patrol rng
            else
                patrol, rng
        applyNonLoudAcousticEvents nonLoudShots patrolAfterLoud rngAfterLoud
