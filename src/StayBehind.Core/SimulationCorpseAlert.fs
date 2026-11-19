namespace StayBehind.Core

module internal SimulationCorpseAlert =
    open SimulationPresets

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
        (isParishRaid: bool)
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
                                let eventPrefixOpt =
                                    patrolIdOpt
                                    |> Option.bind (fun pid -> ParishIds.tryInstancePrefix (ActorId.value pid))
                                    |> Option.orElseWith (fun () -> ParishIds.tryInstancePrefix nodeStr)
                                let expiredNode = { node with CheckInRemainingSeconds = None }
                                let nextLoot = Map.add nodeId expiredNode accLoot
                                let nextPatrol =
                                    accPatrol
                                    |> Map.map (fun pid m ->
                                        if not m.IsQrfMember
                                           && canRespondToIndirectAlert m
                                           && ParishIds.isWithinLocalAlertScope isParishRaid postAnchor eventPrefixOpt pid m.Position then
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
