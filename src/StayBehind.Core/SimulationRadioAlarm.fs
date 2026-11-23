namespace StayBehind.Core

module internal SimulationRadioAlarm =
    open SimulationPresets
    open SimulationSoldiers

    let CorpseInspectRadius = 2.2f
    let CorpseInspectSeconds = 1.8f
    let RadioCoverMaxSeekSeconds = 3.0f
    let RadioCrouchFallbackSeconds = 0.4f
    let RadioTransmitSeconds = 3.5f

    let private isNonAlarmCapable (memberState: PatrolMemberState) : bool =
        memberState.Hp <= 0
        || memberState.IsQrfMember
        || memberState.Posture = EscapedOffMap
        || memberState.Posture = RunningOffMap
        || memberState.Posture = Routing
        || memberState.Posture = FallingBack

    let enterSeekingRadioCover
        (sensors: SensorSnapshot)
        (anchorThreatPos: Vec3)
        (memberState: PatrolMemberState)
        : PatrolMemberState =
        let nearbyCoverOpt =
            Ai.tryGetAlignedNearbyCover
                memberState.Position
                anchorThreatPos
                (Map.tryFind memberState.Id sensors.NearbyCover)
        let coverTargetOpt, seekRem, moveTarget, stance, cover =
            match nearbyCoverOpt with
            | Some(coverPos, _) ->
                Some coverPos, RadioCoverMaxSeekSeconds, Some coverPos, SoldierStance.Standing, None
            | None ->
                let adjCover = Map.tryFind memberState.Id sensors.AdjacentCover
                None, RadioCrouchFallbackSeconds, None, SoldierStance.Kneeling, adjCover
        { memberState with
            Posture = Engaging
            Awareness = max memberState.Awareness 1.0f
            Cover = cover
            Stance = stance
            DwellRemainingSeconds = 0.0f
            MoveTarget = moveTarget
            InvestigateTarget = None
            KnownThreatPosition = Some anchorThreatPos
            Facing = directionXZ memberState.Position anchorThreatPos memberState.Facing
            AlarmPhase = SeekingRadioCover(anchorThreatPos, coverTargetOpt, seekRem) }

    let clearActiveRadioCallsIfQrfActive
        (qrfState: QrfWaveState)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        if qrfState = Dormant then
            patrol
        else
            patrol
            |> Map.map (fun _ m ->
                match m.AlarmPhase with
                | SeekingRadioCover _
                | TransmittingRadio _ -> { m with AlarmPhase = NoAlarm }
                | _ -> m)

    let prepareAlarmPhases
        (floodlightZones: MapBounds list)
        (enableQrfTimer: bool)
        (currentQrfState: QrfWaveState)
        (effectiveSightRange: float32)
        (sensors: SensorSnapshot)
        (lootNodes: Map<NodeId, LootNode>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        let initialClaimedCorpses =
            patrol
            |> Map.toSeq
            |> Seq.choose (fun (_, m) ->
                if m.Hp <= 0 then
                    None
                else
                    match m.AlarmPhase with
                    | ApproachingCorpse(cid, _)
                    | InspectingCorpse(cid, _, _) -> Some cid
                    | _ -> None)
            |> Set.ofSeq

        let steppedPatrol, _ =
            patrol
            |> Map.fold
                (fun (accPatrol, accClaimed) pid m ->
                    if isNonAlarmCapable m then
                        let cleared =
                            if m.AlarmPhase = NoAlarm then m else { m with AlarmPhase = NoAlarm }
                        Map.add pid cleared accPatrol, accClaimed
                    elif currentQrfState <> Dormant
                         && (match m.AlarmPhase with SeekingRadioCover _ | TransmittingRadio _ -> true | _ -> false) then
                        Map.add pid { m with AlarmPhase = NoAlarm } accPatrol, accClaimed
                    elif m.AlarmPhase <> NoAlarm then
                        Map.add pid m accPatrol, accClaimed
                    elif enableQrfTimer
                         && currentQrfState = Dormant
                         && (m.Awareness >= 1.0f || m.Posture = Engaging) then
                        let anchorThreat = m.KnownThreatPosition |> Option.defaultValue m.Position
                        Map.add pid (enterSeekingRadioCover sensors anchorThreat m) accPatrol, accClaimed
                    else
                        match SimulationCorpseAlert.tryFindUndiscoveredCorpseForMemberInZones
                                  floodlightZones
                                  effectiveSightRange
                                  sensors.Sightlines
                                  accClaimed
                                  lootNodes
                                  pid
                                  m with
                        | Some(corpseId, corpsePos) ->
                            let approaching =
                                { m with
                                    Posture = Investigating
                                    Awareness = max m.Awareness Acoustics.DefaultInvestigateAwareness
                                    Cover = None
                                    Stance = SoldierStance.Standing
                                    DwellRemainingSeconds = 0.0f
                                    MoveTarget = Some corpsePos
                                    InvestigateTarget = None
                                    Facing = directionXZ m.Position corpsePos m.Facing
                                    AlarmPhase = ApproachingCorpse(corpseId, corpsePos) }
                            Map.add pid approaching accPatrol, Set.add corpseId accClaimed
                        | None ->
                            Map.add pid m accPatrol, accClaimed)
                (Map.empty, initialClaimedCorpses)
        steppedPatrol

    let stepAlarmPhases
        (state: SimulationState)
        (dt: float32)
        (enableQrfTimer: bool)
        (currentQrfState: QrfWaveState)
        (sensors: SensorSnapshot)
        (patrol: Map<ActorId, PatrolMemberState>)
        (lootNodes: Map<NodeId, LootNode>)
        (revEvents: SimEvent list)
        : Map<ActorId, PatrolMemberState> * Map<NodeId, LootNode> * Vec3 option * SimEvent list =
        let pendingMateAlerts = ResizeArray<ActorId * Vec3 * Vec3>()

        let steppedPatrol, steppedLoot, radioOriginOpt, nextEvents =
            patrol
            |> Map.fold
                (fun (accPatrol, accLoot, accOrigin, accEvents) pid m ->
                    if isNonAlarmCapable m then
                        let cleared = if m.AlarmPhase = NoAlarm then m else { m with AlarmPhase = NoAlarm }
                        Map.add pid cleared accPatrol, accLoot, accOrigin, accEvents
                    else
                        let stepDistance = state.BaseMoveSpeed * Suppression.moveSpeedMultiplier m.Suppression * dt
                        let steer, hasSteer = normalizedSteer sensors.NavSteer pid
                        let adjCover = Map.tryFind pid sensors.AdjacentCover

                        match m.AlarmPhase with
                        | NoAlarm ->
                            Map.add pid m accPatrol, accLoot, accOrigin, accEvents
                        | ApproachingCorpse(corpseId, corpsePos) ->
                            let isStillUndiscovered =
                                match Map.tryFind corpseId accLoot with
                                | Some(node: LootNode) -> node.Kind = LootNodeKind.Corpse && not node.IsCorpseDiscovered
                                | None -> false
                            if not isStillUndiscovered then
                                let reset = { m with AlarmPhase = NoAlarm; Posture = Patrolling; MoveTarget = None }
                                Map.add pid reset accPatrol, accLoot, accOrigin, accEvents
                            elif m.Awareness >= 1.0f then
                                let nextM =
                                    if enableQrfTimer && currentQrfState = Dormant then
                                        enterSeekingRadioCover sensors (m.KnownThreatPosition |> Option.defaultValue corpsePos) m
                                    else
                                        { m with AlarmPhase = NoAlarm }
                                Map.add pid nextM accPatrol, accLoot, accOrigin, accEvents
                            else
                                let distNow = Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ corpsePos)
                                if distNow <= CorpseInspectRadius then
                                    let inspecting =
                                        { m with
                                            Posture = Investigating
                                            Cover = adjCover
                                            Stance = SoldierStance.Kneeling
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = None
                                            InvestigateTarget = None
                                            Facing = directionXZ m.Position corpsePos m.Facing
                                            AlarmPhase = InspectingCorpse(corpseId, corpsePos, CorpseInspectSeconds) }
                                    Map.add pid inspecting accPatrol, accLoot, accOrigin, accEvents
                                else
                                    let nextPos, _ =
                                        advanceTowardDestination
                                            m.Position
                                            corpsePos
                                            stepDistance
                                            state.ArrivalRadius
                                            steer
                                            hasSteer
                                    let distAfter = Vec3.distance (Vec3.flattenXZ nextPos) (Vec3.flattenXZ corpsePos)
                                    let facing =
                                        directionXZ m.Position nextPos (directionXZ m.Position corpsePos m.Facing)
                                    if distAfter <= CorpseInspectRadius then
                                        let inspecting =
                                            { m with
                                                Position = nextPos
                                                Posture = Investigating
                                                Cover = adjCover
                                                Stance = SoldierStance.Kneeling
                                                DwellRemainingSeconds = 0.0f
                                                MoveTarget = None
                                                InvestigateTarget = None
                                                Facing = directionXZ nextPos corpsePos facing
                                                AlarmPhase = InspectingCorpse(corpseId, corpsePos, CorpseInspectSeconds) }
                                        Map.add pid inspecting accPatrol, accLoot, accOrigin, accEvents
                                    else
                                        let moving =
                                            { m with
                                                Position = nextPos
                                                Posture = Investigating
                                                Cover = None
                                                Stance = SoldierStance.Standing
                                                DwellRemainingSeconds = 0.0f
                                                MoveTarget = Some corpsePos
                                                InvestigateTarget = None
                                                Facing = facing
                                                AlarmPhase = ApproachingCorpse(corpseId, corpsePos) }
                                        Map.add pid moving accPatrol, accLoot, accOrigin, accEvents
                        | InspectingCorpse(corpseId, corpsePos, remSec) ->
                            if m.Awareness >= 1.0f then
                                let nextM =
                                    if enableQrfTimer && currentQrfState = Dormant then
                                        enterSeekingRadioCover sensors (m.KnownThreatPosition |> Option.defaultValue corpsePos) m
                                    else
                                        { m with AlarmPhase = NoAlarm }
                                Map.add pid nextM accPatrol, accLoot, accOrigin, accEvents
                            else
                                let nextRem = remSec - dt
                                if nextRem > 0.0f then
                                    let inspecting =
                                        { m with
                                            Posture = Investigating
                                            Cover = adjCover
                                            Stance = SoldierStance.Kneeling
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = None
                                            InvestigateTarget = None
                                            Facing = directionXZ m.Position corpsePos m.Facing
                                            AlarmPhase = InspectingCorpse(corpseId, corpsePos, nextRem) }
                                    Map.add pid inspecting accPatrol, accLoot, accOrigin, accEvents
                                else
                                    let nextLoot =
                                        accLoot
                                        |> Map.change corpseId (Option.map (fun (node: LootNode) ->
                                            { node with
                                                IsCorpseDiscovered = true
                                                CheckInRemainingSeconds = None }))
                                    pendingMateAlerts.Add(pid, m.Position, corpsePos)
                                    let nextEvents = CorpseDiscovered(pid, corpseId, corpsePos) :: accEvents
                                    let nextMember =
                                        if enableQrfTimer && currentQrfState = Dormant then
                                            enterSeekingRadioCover sensors corpsePos m
                                        else
                                            { m with
                                                Posture = Investigating
                                                Awareness = max m.Awareness Acoustics.DefaultInvestigateAwareness
                                                Cover = adjCover
                                                Stance = SoldierStance.Kneeling
                                                DwellRemainingSeconds = 0.0f
                                                MoveTarget = None
                                                InvestigateTarget = Some(corpsePos, Acoustics.DefaultInvestigateDurationSeconds)
                                                KnownThreatPosition = Some corpsePos
                                                AlarmPhase = NoAlarm }
                                    Map.add pid nextMember accPatrol, nextLoot, accOrigin, nextEvents
                        | SeekingRadioCover(anchorThreatPos, existingCoverOpt, remSec) ->
                            if currentQrfState <> Dormant then
                                Map.add pid { m with AlarmPhase = NoAlarm } accPatrol, accLoot, accOrigin, accEvents
                            else
                                let coverTargetOpt, effectiveRem =
                                    match existingCoverOpt with
                                    | Some cp -> Some cp, remSec
                                    | None ->
                                        match Ai.tryGetAlignedNearbyCover m.Position anchorThreatPos (Map.tryFind pid sensors.NearbyCover) with
                                        | Some(cp, _) -> Some cp, max remSec RadioCoverMaxSeekSeconds
                                        | None -> None, remSec
                                let nextRem = effectiveRem - dt
                                let beginTransmit (callPos: Vec3) =
                                    let tx =
                                        { m with
                                            Position = callPos
                                            Posture = Engaging
                                            Awareness = max m.Awareness 1.0f
                                            Cover = adjCover
                                            Stance = SoldierStance.Kneeling
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = None
                                            InvestigateTarget = None
                                            KnownThreatPosition = Some anchorThreatPos
                                            Facing = directionXZ callPos anchorThreatPos m.Facing
                                            AlarmPhase = TransmittingRadio(callPos, RadioTransmitSeconds) }
                                    Map.add pid tx accPatrol, accLoot, accOrigin, RadioCallStarted(pid, callPos) :: accEvents

                                match coverTargetOpt with
                                | Some coverPos ->
                                    let distNow = Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ coverPos)
                                    if distNow <= state.ArrivalRadius then
                                        beginTransmit coverPos
                                    else
                                        let nextPos, arrived =
                                            advanceTowardDestination
                                                m.Position
                                                coverPos
                                                stepDistance
                                                state.ArrivalRadius
                                                steer
                                                hasSteer
                                        if arrived || nextRem <= 0.0f then
                                            beginTransmit nextPos
                                        else
                                            let moveFacing =
                                                directionXZ m.Position nextPos (directionXZ m.Position coverPos m.Facing)
                                            let moving =
                                                { m with
                                                    Position = nextPos
                                                    Posture = Engaging
                                                    Awareness = max m.Awareness 1.0f
                                                    Cover = None
                                                    Stance = SoldierStance.Standing
                                                    DwellRemainingSeconds = 0.0f
                                                    MoveTarget = Some coverPos
                                                    InvestigateTarget = None
                                                    KnownThreatPosition = Some anchorThreatPos
                                                    Facing = moveFacing
                                                    AlarmPhase = SeekingRadioCover(anchorThreatPos, Some coverPos, nextRem) }
                                            Map.add pid moving accPatrol, accLoot, accOrigin, accEvents
                                | None ->
                                    if nextRem <= 0.0f then
                                        beginTransmit m.Position
                                    else
                                        let crouching =
                                            { m with
                                                Posture = Engaging
                                                Awareness = max m.Awareness 1.0f
                                                Cover = adjCover
                                                Stance = SoldierStance.Kneeling
                                                DwellRemainingSeconds = 0.0f
                                                MoveTarget = None
                                                InvestigateTarget = None
                                                KnownThreatPosition = Some anchorThreatPos
                                                Facing = directionXZ m.Position anchorThreatPos m.Facing
                                                AlarmPhase = SeekingRadioCover(anchorThreatPos, None, nextRem) }
                                        Map.add pid crouching accPatrol, accLoot, accOrigin, accEvents
                        | TransmittingRadio(callOrigin, remSec) ->
                            if currentQrfState <> Dormant then
                                Map.add pid { m with AlarmPhase = NoAlarm } accPatrol, accLoot, accOrigin, accEvents
                            else
                                let nextRem = remSec - dt
                                if nextRem <= 0.0f then
                                    let doneM =
                                        { m with
                                            Posture = Engaging
                                            Awareness = max m.Awareness 1.0f
                                            Cover = adjCover
                                            Stance = SoldierStance.Kneeling
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = None
                                            InvestigateTarget = None
                                            AlarmPhase = NoAlarm }
                                    Map.add pid doneM accPatrol, accLoot, (accOrigin |> Option.orElse (Some callOrigin)), accEvents
                                else
                                    let tx =
                                        { m with
                                            Posture = Engaging
                                            Awareness = max m.Awareness 1.0f
                                            Cover = adjCover
                                            Stance = SoldierStance.Kneeling
                                            DwellRemainingSeconds = 0.0f
                                            MoveTarget = None
                                            InvestigateTarget = None
                                            AlarmPhase = TransmittingRadio(callOrigin, nextRem) }
                                    Map.add pid tx accPatrol, accLoot, accOrigin, accEvents)
                (patrol, lootNodes, None, revEvents)

        let finalPatrol =
            pendingMateAlerts
            |> Seq.fold
                (fun acc (obsId, obsPos, corpsePos) ->
                    SimulationCorpseAlert.alertMatesAroundCorpse obsId obsPos corpsePos acc)
                steppedPatrol

        finalPatrol, steppedLoot, radioOriginOpt, nextEvents
