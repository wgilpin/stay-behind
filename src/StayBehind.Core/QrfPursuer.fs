namespace StayBehind.Core

module QrfPursuer =
    let QrfStandoffExtraMeters = 6.0f

    type QrfStepResult =
        { Outcome: MissionOutcome
          Soldiers: Map<ActorId, SoldierState>
          Patrol: Map<ActorId, PatrolMemberState>
          IsPatrolRouted: bool
          BergenCache: BergenCacheState
          CachedBergenLoot: SupplyBundle list
          QrfRemainingSeconds: float32 option
          QrfWaveState: QrfWaveState
          QrfWaveCount: int
          RemainingGarrisonReserve: int
          Rng: DeterministicRng
          ReversedEvents: SimEvent list }

    let scatterSquad
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (isPatrolRouted: bool)
        (rng: DeterministicRng)
        (waveCount: int)
        (remainingGarrisonReserve: int)
        (revEvents: SimEvent list)
        : QrfStepResult =
        let scattered =
            soldiers
            |> Map.toList
            |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)
        let lost =
            soldiers
            |> Map.toList
            |> List.choose (fun (id, s) -> if s.Hp <= 0 then Some id else None)
        let strippedSoldiers =
            soldiers
            |> Map.map (fun _ s ->
                if s.Hp > 0 then
                    let nextOrder =
                        match s.ActiveOrder with
                        | Interact _ -> Hold
                        | other -> other
                    { s with
                        CarryingBergen = false
                        CarriedBergenLoot = []
                        ActiveOrder = nextOrder
                        ActiveInteraction = None }
                else
                    { s with ActiveInteraction = None })
        { Outcome = ScatteredByQrf(scattered, lost)
          Soldiers = strippedSoldiers
          Patrol = patrol
          IsPatrolRouted = isPatrolRouted
          BergenCache = Uncached
          CachedBergenLoot = []
          QrfRemainingSeconds = Some 0.0f
          QrfWaveState = Countdown 0.0f
          QrfWaveCount = waveCount
          RemainingGarrisonReserve = remainingGarrisonReserve
          Rng = rng
          ReversedEvents = SquadScatteredByQrf(scattered, lost) :: revEvents }

    let stepQrfPursuer
        (state: SimulationState)
        (dt: float32)
        (sensors: SensorSnapshot)
        (soldiers: Map<ActorId, SoldierState>)
        (memberState: PatrolMemberState)
        (visibleTargetOpt: (SoldierState * SightlineSample) option)
        : PatrolMemberState option =
        if not memberState.IsQrfMember || Option.isSome visibleTargetOpt then
            None
        else
            let cooledCooldown = max 0.0f (memberState.WeaponCooldown - dt)
            let stepDistance =
                state.BaseMoveSpeed
                * Suppression.moveSpeedMultiplier memberState.Suppression
                * ParishGarrison.qrfPursuerMoveScale state
                * dt
            let steer, hasSteer = SimulationSoldiers.normalizedSteer sensors.NavSteer memberState.Id
            let adjacentCoverOpt = Map.tryFind memberState.Id sensors.AdjacentCover

            if Suppression.isPinned memberState.Suppression then
                let threatPosOpt =
                    memberState.KnownThreatPosition
                    |> Option.orElse (
                        soldiers
                        |> Map.toSeq
                        |> Seq.choose (fun (_, s) -> if s.Hp > 0 then Some s.Position else None)
                        |> Seq.sortBy (fun p -> Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ p))
                        |> Seq.tryHead)
                let hasAlignedAdjacent =
                    match threatPosOpt with
                    | Some tp -> Ai.isCoverAlignedWithThreat memberState.Position tp adjacentCoverOpt
                    | None -> false
                let nearbyCoverOpt =
                    if not hasAlignedAdjacent then
                        match threatPosOpt with
                        | Some tp -> Ai.tryGetAlignedNearbyCover memberState.Position tp (Map.tryFind memberState.Id sensors.NearbyCover)
                        | None -> None
                    else
                        None
                match nearbyCoverOpt, threatPosOpt with
                | Some(coverPos, coverSlot), Some threatPos ->
                    let dist = Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ coverPos)
                    let nextPos, arrived =
                        if dist <= state.ArrivalRadius then coverPos, true
                        else SimulationSoldiers.advanceTowardDestination memberState.Position coverPos stepDistance state.ArrivalRadius steer hasSteer
                    let facing =
                        if arrived then SimulationPresets.directionXZ nextPos threatPos memberState.Facing
                        else SimulationPresets.directionXZ memberState.Position nextPos (SimulationPresets.directionXZ memberState.Position threatPos memberState.Facing)
                    Some
                        { memberState with
                            Position = nextPos
                            Posture = Engaging
                            Cover = if arrived then Some coverSlot else None
                            WeaponCooldown = cooledCooldown
                            Facing = facing
                            Stance = Suppression.pinStance memberState.Stance
                            DwellRemainingSeconds = 0.0f
                            MoveTarget = if arrived then None else Some coverPos
                            Awareness = max memberState.Awareness 1.0f
                            KnownThreatPosition = Some threatPos
                            FallbackTarget = None }
                | _ ->
                    let facing =
                        match threatPosOpt with
                        | Some tp -> SimulationPresets.directionXZ memberState.Position tp memberState.Facing
                        | None -> memberState.Facing
                    Some(Suppression.pinnedHoldPatrolMember true adjacentCoverOpt cooledCooldown facing threatPosOpt memberState)
            else

            let woodlandZoneOpt =
                match state.BaseEntrance with
                | Some zone when zone.IsWoodland && zone.Radius > 0.0f -> Some zone
                | _ -> None

            let standoffPointFor (zone: BaseEntranceZone) (fromPos: Vec3) =
                let standoffRadius = zone.Radius + QrfStandoffExtraMeters
                let flatFrom = Vec3.flattenXZ fromPos
                let flatZone = Vec3.flattenXZ zone.Center
                let delta = Vec3.sub flatFrom flatZone
                let dirFromZone =
                    if Vec3.lengthSq delta > 1e-6f then
                        Vec3.normalize delta
                    else
                        Vec3.create 0.0f 0.0f -1.0f
                Vec3.create
                    (flatZone.X + dirFromZone.X * standoffRadius)
                    zone.Center.Y
                    (flatZone.Z + dirFromZone.Z * standoffRadius)

            let clampTargetOutsideStandoff (targetPos: Vec3) =
                match woodlandZoneOpt with
                | Some zone ->
                    let standoffRadius = zone.Radius + QrfStandoffExtraMeters
                    if Vec3.distance (Vec3.flattenXZ targetPos) (Vec3.flattenXZ zone.Center) < standoffRadius then
                        standoffPointFor zone memberState.Position
                    else
                        targetPos
                | None -> targetPos

            let activeKnownThreat =
                match memberState.KnownThreatPosition with
                | Some tp ->
                    let effectiveTp = clampTargetOutsideStandoff tp
                    if Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ effectiveTp) <= max state.ArrivalRadius 1.0f then
                        None
                    else
                        Some tp
                | None -> None

            let makePursuitState pos cover facing moveTarget knownThreat =
                { memberState with
                    Position = pos
                    Posture = Engaging
                    Cover = cover
                    WeaponCooldown = cooledCooldown
                    Facing = facing
                    Stance = SoldierStance.Standing
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = moveTarget
                    Awareness = max memberState.Awareness 1.0f
                    ShockRemainingSeconds = 0.0f
                    ShockFlinchRemainingSeconds = 0.0f
                    KnownThreatPosition = knownThreat
                    FallbackTarget = None }

            match activeKnownThreat with
            | Some tp ->
                let targetPos = clampTargetOutsideStandoff tp
                let nextPos, arrived =
                    SimulationSoldiers.advanceTowardDestination
                        memberState.Position
                        targetPos
                        stepDistance
                        state.ArrivalRadius
                        steer
                        hasSteer
                let nextThreat, nextMoveTarget =
                    if arrived then
                        None, (woodlandZoneOpt |> Option.map (fun z -> standoffPointFor z nextPos))
                    else
                        Some tp, Some targetPos
                let facing =
                    SimulationPresets.directionXZ
                        memberState.Position
                        nextPos
                        (SimulationPresets.directionXZ memberState.Position targetPos memberState.Facing)
                Some(makePursuitState nextPos None facing nextMoveTarget nextThreat)
            | None ->
                match woodlandZoneOpt with
                | Some zone ->
                    let standoffRadius = zone.Radius + QrfStandoffExtraMeters
                    let holdTolerance = max state.ArrivalRadius 0.25f
                    let distToZone = Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ zone.Center)
                    if distToZone <= standoffRadius + holdTolerance then
                        let facing = SimulationPresets.directionXZ memberState.Position zone.Center memberState.Facing
                        Some(makePursuitState memberState.Position adjacentCoverOpt facing None None)
                    else
                        let standoffTarget = standoffPointFor zone memberState.Position
                        let nextPos, arrived =
                            SimulationSoldiers.advanceTowardDestination
                                memberState.Position
                                standoffTarget
                                stepDistance
                                state.ArrivalRadius
                                steer
                                hasSteer
                        let nextDistToZone = Vec3.distance (Vec3.flattenXZ nextPos) (Vec3.flattenXZ zone.Center)
                        if arrived || nextDistToZone <= standoffRadius + holdTolerance then
                            let holdPos =
                                if nextDistToZone < standoffRadius then
                                    standoffPointFor zone nextPos
                                else
                                    nextPos
                            let facing = SimulationPresets.directionXZ holdPos zone.Center memberState.Facing
                            Some(makePursuitState holdPos adjacentCoverOpt facing None None)
                        else
                            let facing =
                                SimulationPresets.directionXZ
                                    memberState.Position
                                    nextPos
                                    (SimulationPresets.directionXZ memberState.Position standoffTarget memberState.Facing)
                            Some(makePursuitState nextPos None facing (Some standoffTarget) None)
                | None ->
                    let fallbackCorridorTarget =
                        soldiers
                        |> Map.toSeq
                        |> Seq.choose (fun (_, s) -> if s.Hp > 0 then Some s.Position else None)
                        |> Seq.sortBy (fun p -> Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ p))
                        |> Seq.tryHead
                        |> Option.defaultValue state.PatrolRetreatExit
                    let nextPos, arrived =
                        SimulationSoldiers.advanceTowardDestination
                            memberState.Position
                            fallbackCorridorTarget
                            stepDistance
                            state.ArrivalRadius
                            steer
                            hasSteer
                    let facing = SimulationPresets.directionXZ memberState.Position fallbackCorridorTarget memberState.Facing
                    let moveTarget = if arrived then None else Some fallbackCorridorTarget
                    let cover = if arrived then adjacentCoverOpt else None
                    Some(makePursuitState nextPos cover facing moveTarget None)
