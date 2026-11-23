namespace StayBehind.Core

module internal SimulationCorpseAlert =
    open SimulationPresets

    let setPatrolInvestigating (targetPos: Vec3) (memberState: PatrolMemberState) : PatrolMemberState =
        { memberState with
            Posture = Investigating
            Awareness = max memberState.Awareness Acoustics.DefaultInvestigateAwareness
            Cover = None
            Stance = SoldierStance.Standing
            DwellRemainingSeconds = 0.0f
            MoveTarget = Some targetPos
            InvestigateTarget = Some(targetPos, Acoustics.DefaultInvestigateDurationSeconds)
            Facing = directionXZ memberState.Position targetPos memberState.Facing }

    let canRespondToIndirectAlert (memberState: PatrolMemberState) : bool =
        memberState.Hp > 0
        && memberState.Posture <> EscapedOffMap
        && memberState.Posture <> RunningOffMap
        && memberState.Posture <> Routing
        && memberState.Posture <> FallingBack
        && memberState.Posture <> Engaging
        && memberState.Awareness < 1.0f
        && memberState.AlarmPhase = NoAlarm

    let canObserveCorpse (memberState: PatrolMemberState) : bool =
        memberState.Hp > 0
        && not memberState.IsQrfMember
        && memberState.Posture <> EscapedOffMap
        && memberState.Posture <> RunningOffMap
        && memberState.Posture <> Routing
        && memberState.Posture <> FallingBack
        && memberState.Posture <> Engaging
        && memberState.Awareness < 1.0f
        && memberState.AlarmPhase = NoAlarm

    let tryFindUndiscoveredCorpseForMemberInZones
        (floodlightZones: MapBounds list)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (claimedCorpseIds: Set<NodeId>)
        (lootNodes: Map<NodeId, LootNode>)
        (observerId: ActorId)
        (observer: PatrolMemberState)
        : (NodeId * Vec3) option =
        if not (canObserveCorpse observer) then
            None
        else
            lootNodes
            |> Map.toSeq
            |> Seq.choose (fun (nodeId, node) ->
                if node.Kind <> LootNodeKind.Corpse
                   || node.IsCorpseDiscovered
                   || Set.contains nodeId claimedCorpseIds then
                    None
                else
                    match Map.tryFind (observerId, ActorId(NodeId.value nodeId)) sightlines with
                    | Some sample when sample.HasLineOfSight && sample.Distance >= 0.0f ->
                        let corpseSightRange =
                            AiVision.effectiveCorpseDetectionRangeInZones floodlightZones effectiveSightRange node.Position
                        let band, _ =
                            AiVision.classifyVisionCone
                                observer.Position
                                observer.Facing
                                node.Position
                                sample.Distance
                                corpseSightRange
                        if band <> VisionConeBand.Blind then
                            Some(sample.Distance, nodeId, node.Position)
                        else
                            None
                    | _ -> None)
            |> Seq.sortBy (fun (dist, nid, _) -> dist, NodeId.value nid)
            |> Seq.tryHead
            |> Option.map (fun (_, nid, pos) -> nid, pos)

    let tryFindUndiscoveredCorpseForMember
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (claimedCorpseIds: Set<NodeId>)
        (lootNodes: Map<NodeId, LootNode>)
        (observerId: ActorId)
        (observer: PatrolMemberState)
        : (NodeId * Vec3) option =
        tryFindUndiscoveredCorpseForMemberInZones [] effectiveSightRange sightlines claimedCorpseIds lootNodes observerId observer

    let alertMatesAroundCorpse
        (observerId: ActorId)
        (observerPos: Vec3)
        (corpsePos: Vec3)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        patrol
        |> Map.map (fun pid m ->
            if pid <> observerId
               && not m.IsQrfMember
               && canRespondToIndirectAlert m
               && Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ observerPos) <= Ai.MateAlertRadius then
                setPatrolInvestigating corpsePos m
            else
                m)
