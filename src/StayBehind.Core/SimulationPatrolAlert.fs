namespace StayBehind.Core

module internal SimulationPatrolAlert =
    open SimulationPresets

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
                                InvestigateTarget = None
                                Facing = facing
                                Stance = SoldierStance.Kneeling
                                MoveTarget = None }
                        Map.add patrolId shocked accPatrol, rng3)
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

    let applyAcousticEvents
        (isTacticalGoal: bool)
        (categorizedShots: (ActorId * ActorId * Vec3 * Vec3 * bool * AcousticTier) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        (rng: DeterministicRng)
        : Map<ActorId, PatrolMemberState> * DeterministicRng =
        let loudShots =
            categorizedShots
            |> List.choose (fun (sid, tid, spos, _, hit, tier) ->
                if tier = AcousticTier.LoudUnsuppressed then Some(sid, tid, spos, hit) else None)
        let nonLoudShots =
            categorizedShots
            |> List.choose (fun (sid, tid, spos, _, hit, tier) ->
                if tier <> AcousticTier.LoudUnsuppressed then Some(sid, tid, spos, hit, tier) else None)

        let patrolAfterLoud, rngAfterLoud =
            if isTacticalGoal then
                applyAmbushContactShock loudShots patrol rng
            else
                patrol, rng
        applyNonLoudAcousticEvents nonLoudShots patrolAfterLoud rngAfterLoud

    let prepareRunnersAndFallback
        (stateAfterCommands: SimulationState)
        (isPatrolRouted: bool)
        (patrolAfterSoldierFire: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> * PatrolFallbackState * float32 * bool =
        let garrisonPatrol =
            patrolAfterSoldierFire
            |> Map.filter (fun _ m -> not m.IsQrfMember)

        let downedPatrolCount =
            garrisonPatrol
            |> Map.filter (fun _ m -> m.Hp <= 0)
            |> Map.count

        let escapedBeforeStepCount =
            garrisonPatrol
            |> Map.filter (fun _ m -> m.Hp > 0 && m.Posture = EscapedOffMap)
            |> Map.count

        let activePatrolIdsBeforeStep =
            garrisonPatrol
            |> Map.toList
            |> List.choose (fun (id, m) ->
                if m.Hp > 0 && m.Posture <> EscapedOffMap then Some id else None)

        let activePatrolCountBeforeStep = List.length activePatrolIdsBeforeStep
        let brokenPatrolCount = downedPatrolCount + escapedBeforeStepCount

        let runnersBreakTriggered =
            stateAfterCommands.EnablePatrolRunners
            && not isPatrolRouted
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
                    if not memberState.IsQrfMember && memberState.Hp > 0 && memberState.Posture <> EscapedOffMap && isAlerted then
                        { memberState with
                            Posture = RunningOffMap
                            Cover = None
                            Stance = SoldierStance.Standing
                            DwellRemainingSeconds = 0.0f
                            FallbackTarget = None
                            MoveTarget = Some stateAfterCommands.PatrolRetreatExit
                            InvestigateTarget = None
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
                if not m.IsQrfMember && m.Hp > 0 && m.Posture <> EscapedOffMap && m.Posture <> RunningOffMap then
                    Some id
                else
                    None)

        let hasAlertedGarrisonSurvivor =
            patrolPreparedForRunners
            |> Map.exists (fun _ m ->
                not m.IsQrfMember
                && m.Hp > 0
                && m.Posture <> EscapedOffMap
                && m.Posture <> RunningOffMap
                && (m.Awareness >= 1.0f || m.Posture = Engaging))

        let fallbackTriggeredNow =
            not isPatrolRouted
            && not runnersBreakTriggered
            && stateAfterCommands.PatrolFallbackState = PatrolFallbackState.NotTriggered
            && stateAfterCommands.InitialPatrolCount >= 3
            && downedPatrolCount >= 2
            && hasAlertedGarrisonSurvivor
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
                        if memberState.IsQrfMember
                           || memberState.Hp <= 0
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
                                InvestigateTarget = None
                                Awareness = max memberState.Awareness 1.0f
                                ShockRemainingSeconds = 0.0f
                                ShockFlinchRemainingSeconds = 0.0f
                                KnownThreatPosition = knownThreat
                                Facing = directionXZ memberState.Position rally memberState.Facing })
                updated, PatrolFallbackState.FallingBack, 0.0f
            else
                patrolPreparedForRunners, stateAfterCommands.PatrolFallbackState, stateAfterCommands.FallbackElapsedSeconds

        patrolPreparedForFallback, activeFallbackState, fallbackElapsedBeforeStep, runnersBreakTriggered

    let resolveFallbackRegroupAndRout
        (stateAfterCommands: SimulationState)
        (wasPatrolRouted: bool)
        (activeFallbackState: PatrolFallbackState)
        (fallbackElapsedBeforeStep: float32)
        (dt: float32)
        (sensors: SensorSnapshot)
        (steppedPatrolRaw: Map<ActorId, PatrolMemberState>)
        (revEventsAfterGrenades: SimEvent list)
        : Map<ActorId, PatrolMemberState> * PatrolFallbackState * float32 * ActorId list * bool * SimEvent list =
        let steppedPatrol, nextFallbackState, nextFallbackElapsed =
            if not wasPatrolRouted && activeFallbackState = PatrolFallbackState.FallingBack then
                let elapsed = fallbackElapsedBeforeStep + dt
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
                            if m.IsQrfMember || m.Hp <= 0 || m.Posture = EscapedOffMap || m.Posture = RunningOffMap then
                                m
                            else
                                let adjCover = Map.tryFind id sensors.AdjacentCover
                                let facing =
                                    match m.KnownThreatPosition with
                                    | Some tp -> directionXZ m.Position tp m.Facing
                                    | None -> directionXZ m.Position (Vec3.add m.Position (Vec3.create 0.0f 0.0f 1.0f)) m.Facing
                                { m with
                                    Posture = Engaging
                                    Cover = adjCover
                                    MoveTarget = None
                                    FallbackTarget = None
                                    InvestigateTarget = None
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
            |> List.fold (fun acc (id, pos) -> RunnerEscaped(id, pos) :: acc) revEventsAfterGrenades

        let activePatrolRemaining =
            steppedPatrol
            |> Map.exists (fun _ m -> m.Hp > 0 && m.Posture <> EscapedOffMap)

        let routTriggeredNow =
            not wasPatrolRouted
            && stateAfterCommands.InitialPatrolCount > 0
            && not activePatrolRemaining

        let isPatrolRouted = wasPatrolRouted || routTriggeredNow

        let revEventsAfterRout =
            if routTriggeredNow then
                PatrolRouted :: revEventsAfterRunnerEscapes
            else
                revEventsAfterRunnerEscapes

        steppedPatrol, nextFallbackState, nextFallbackElapsed, escapedRunnerIdsAfterStep, isPatrolRouted, revEventsAfterRout

    let private setPatrolInvestigating (targetPos: Vec3) (memberState: PatrolMemberState) : PatrolMemberState =
        { memberState with
            Posture = Investigating
            Awareness = max memberState.Awareness Acoustics.DefaultInvestigateAwareness
            Cover = None
            Stance = SoldierStance.Standing
            DwellRemainingSeconds = 0.0f
            MoveTarget = Some targetPos
            InvestigateTarget = Some(targetPos, Acoustics.DefaultInvestigateDurationSeconds)
            Facing = directionXZ memberState.Position targetPos memberState.Facing }

    let private canRespondToIndirectAlert (memberState: PatrolMemberState) : bool =
        memberState.Hp > 0
        && memberState.Posture <> EscapedOffMap
        && memberState.Posture <> RunningOffMap
        && memberState.Posture <> Routing
        && memberState.Posture <> FallingBack
        && memberState.Posture <> Engaging
        && memberState.Awareness < 1.0f

    let private isLivingAlertedWitness (memberState: PatrolMemberState) : bool =
        memberState.Hp > 0
        && memberState.Posture <> EscapedOffMap
        && (memberState.Posture = Investigating
            || memberState.Posture = Engaging
            || memberState.Posture = FallingBack
            || memberState.Posture = RunningOffMap
            || memberState.Awareness >= Acoustics.DefaultInvestigateAwareness)

    let stepCorpseDiscoveryAndCheckIns
        (dt: float32)
        (effectiveSightRange: float32)
        (enableQrfTimer: bool)
        (currentQrfState: QrfWaveState)
        (preExistingLootNodes: Map<NodeId, LootNode>)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (lootNodes: Map<NodeId, LootNode>)
        (currentRadioConfirm: float32 option)
        (revEvents: SimEvent list)
        : Map<ActorId, PatrolMemberState> * Map<NodeId, LootNode> * float32 option * bool * SimEvent list =
        let canObserveCorpse (m: PatrolMemberState) =
            m.Hp > 0
            && m.Posture <> EscapedOffMap
            && m.Posture <> RunningOffMap
            && m.Posture <> Routing

        let patrolAfterDiscovery, lootAfterDiscovery, indirectAfterDiscovery, revEventsAfterDiscovery =
            lootNodes
            |> Map.fold
                (fun (accPatrol, accLoot, accIndirect, accEvents) nodeId node ->
                    if node.Kind <> LootNodeKind.Corpse || node.IsCorpseDiscovered then
                        accPatrol, accLoot, accIndirect, accEvents
                    else
                        let observerOpt =
                            accPatrol
                            |> Map.toSeq
                            |> Seq.choose (fun (pid, m) ->
                                if not (canObserveCorpse m) then
                                    None
                                else
                                    match Map.tryFind (pid, ActorId(NodeId.value nodeId)) sightlines with
                                    | Some sample when sample.HasLineOfSight && sample.Distance >= 0.0f ->
                                        let band, _ =
                                            Ai.classifyVisionCone
                                                m.Position
                                                m.Facing
                                                node.Position
                                                sample.Distance
                                                effectiveSightRange
                                        if band <> VisionConeBand.Blind then Some(pid, m) else None
                                    | _ -> None)
                            |> Seq.tryHead
                        match observerOpt with
                        | Some(observerId, observer) ->
                            let discoveredNode =
                                { node with
                                    IsCorpseDiscovered = true
                                    CheckInRemainingSeconds = None }
                            let nextLoot = Map.add nodeId discoveredNode accLoot
                            let nextPatrol =
                                accPatrol
                                |> Map.map (fun pid m ->
                                    if not (canRespondToIndirectAlert m) then
                                        m
                                    elif pid = observerId then
                                        setPatrolInvestigating node.Position m
                                    elif not m.IsQrfMember
                                         && Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ observer.Position) <= Ai.MateAlertRadius then
                                        setPatrolInvestigating node.Position m
                                    else
                                        m)
                            nextPatrol, nextLoot, true, CorpseDiscovered(observerId, nodeId, node.Position) :: accEvents
                        | None ->
                            accPatrol, accLoot, accIndirect, accEvents)
                (patrol, lootNodes, false, revEvents)

        let patrolAfterCheckIns, lootAfterCheckIns, indirectAfterCheckIns, revEventsAfterCheckIns =
            lootAfterDiscovery
            |> Map.fold
                (fun (accPatrol, accLoot, accIndirect, accEvents) nodeId node ->
                    if node.Kind <> LootNodeKind.Corpse || node.IsCorpseDiscovered then
                        accPatrol, accLoot, accIndirect, accEvents
                    else
                        match node.CheckInRemainingSeconds with
                        | Some rem when Map.containsKey nodeId preExistingLootNodes ->
                            let nextRem = rem - dt
                            if nextRem <= 0.0f then
                                let nodeStr = NodeId.value nodeId
                                let patrolIdOpt =
                                    if nodeStr.StartsWith("corpse-", System.StringComparison.Ordinal) then
                                        Some(ActorId(nodeStr.Substring("corpse-".Length)))
                                    else
                                        None
                                let postAnchor =
                                    patrolIdOpt
                                    |> Option.bind (fun pid -> Map.tryFind pid accPatrol)
                                    |> Option.map (fun m -> m.PostAnchor)
                                    |> Option.defaultValue node.Position
                                let expiredNode = { node with CheckInRemainingSeconds = None }
                                let nextLoot = Map.add nodeId expiredNode accLoot
                                let nextPatrol =
                                    accPatrol
                                    |> Map.map (fun _ m ->
                                        if not m.IsQrfMember && canRespondToIndirectAlert m then
                                            setPatrolInvestigating postAnchor m
                                        else
                                            m)
                                nextPatrol, nextLoot, true, CheckInMissed(nodeId, postAnchor) :: accEvents
                            else
                                let tickedNode = { node with CheckInRemainingSeconds = Some nextRem }
                                accPatrol, Map.add nodeId tickedNode accLoot, accIndirect, accEvents
                        | _ ->
                            accPatrol, accLoot, accIndirect, accEvents)
                (patrolAfterDiscovery, lootAfterDiscovery, indirectAfterDiscovery, revEventsAfterDiscovery)

        let hasLivingWitness =
            patrolAfterCheckIns |> Map.exists (fun _ -> isLivingAlertedWitness)

        let nextRadioConfirm, radioConfirmedNow =
            if not enableQrfTimer || currentQrfState <> Dormant then
                None, false
            else
                match currentRadioConfirm with
                | None ->
                    if indirectAfterCheckIns && hasLivingWitness then
                        Some Acoustics.SiteRadioConfirmSeconds, false
                    else
                        None, false
                | Some rem ->
                    if not hasLivingWitness then
                        None, false
                    else
                        let nextRem = rem - dt
                        if nextRem <= 0.0f then
                            None, true
                        else
                            Some nextRem, false

        patrolAfterCheckIns, lootAfterCheckIns, nextRadioConfirm, radioConfirmedNow, revEventsAfterCheckIns
