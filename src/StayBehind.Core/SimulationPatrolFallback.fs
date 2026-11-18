namespace StayBehind.Core

module internal SimulationPatrolFallback =
    open SimulationPresets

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
