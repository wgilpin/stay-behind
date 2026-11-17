namespace StayBehind.Core

module QrfWave =
    let MinFollowUpWaveSeconds = 45.0f
    let MaxFollowUpWaveSeconds = 60.0f
    let MaxLivingActiveEnemies = 14
    let BaseWaveAlertDelta = 5
    let QrfStandoffExtraMeters = 6.0f

    let private waveStaggerOffsets : Vec3[] =
        [| Vec3.zero
           Vec3.create -1.2f 0.0f 0.8f
           Vec3.create 1.2f 0.0f 0.8f
           Vec3.create 0.0f 0.0f -1.2f |]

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
          Rng: DeterministicRng
          ReversedEvents: SimEvent list }

    let effectiveState (state: SimulationState) : QrfWaveState =
        match state.QrfWaveState, state.QrfRemainingSeconds with
        | WaveActive(waveIndex, _), Some remaining -> WaveActive(waveIndex, remaining)
        | WaveActive(waveIndex, nextWaveSeconds), None -> WaveActive(waveIndex, nextWaveSeconds)
        | Countdown _, Some remaining -> Countdown remaining
        | Countdown remaining, None -> Countdown remaining
        | Dormant, Some remaining -> Countdown remaining
        | Dormant, None -> Dormant

    let remainingSecondsOption (waveState: QrfWaveState) : float32 option =
        match waveState with
        | Dormant -> None
        | Countdown remaining -> Some(max 0.0f remaining)
        | WaveActive(_, nextWaveSeconds) -> Some(max 0.0f nextWaveSeconds)

    let supportsWaveSpawning (state: SimulationState) : bool =
        SimulationPresets.hasWoodlandBaseEntrance state.BaseEntrance
        && not (List.isEmpty state.QrfEntryAnchors)

    let nextWaveDelaySeconds (parishAlert: int) : float32 =
        let clamped = System.Math.Clamp(parishAlert, 0, 100)
        MaxFollowUpWaveSeconds - (float32 clamped / 100.0f) * (MaxFollowUpWaveSeconds - MinFollowUpWaveSeconds)

    let selectEntryAnchor (waveIndex: int) (contactPosOpt: Vec3 option) (anchors: Vec3 list) : Vec3 =
        match anchors with
        | [] -> Vec3.zero
        | [ single ] -> single
        | _ ->
            let wave1Anchor =
                match contactPosOpt with
                | Some cp ->
                    let flatCp = Vec3.flattenXZ cp
                    anchors |> List.minBy (fun a -> Vec3.distance (Vec3.flattenXZ a) flatCp, a.Z, a.X)
                | None ->
                    anchors |> List.minBy (fun a -> a.Z, a.X)
            if waveIndex <= 1 then
                wave1Anchor
            else
                let others =
                    anchors
                    |> List.filter (fun a -> a <> wave1Anchor)
                    |> List.sortByDescending (fun a -> a.Z, -a.X)
                if List.isEmpty others then
                    wave1Anchor
                else
                    others.[(waveIndex - 2) % others.Length]

    let private resolveContactHint
        (state: SimulationState)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (isRelayRigged: bool)
        (revEvents: SimEvent list)
        : Vec3 option =
        let soldierShotPos =
            revEvents
            |> List.tryPick (function
                | ShotFired(shooterId, _, shooterPos, _, _) ->
                    match Map.tryFind shooterId soldiers with
                    | Some soldier when Acoustics.tierForSoldier soldier = AcousticTier.LoudUnsuppressed -> Some shooterPos
                    | _ -> None
                | _ -> None)
        let patrolKnownPos =
            patrol
            |> Map.tryPick (fun _ m -> m.KnownThreatPosition)
        let riggedRelayPos =
            if isRelayRigged then
                state.LootNodes
                |> Map.tryPick (fun _ node ->
                    if node.Kind = LootNodeKind.CommsRelay then Some node.Position else None)
            else
                None
        soldierShotPos
        |> Option.orElse patrolKnownPos
        |> Option.orElse riggedRelayPos

    let spawnWave
        (waveIndex: int)
        (state: SimulationState)
        (patrol: Map<ActorId, PatrolMemberState>)
        (rng: DeterministicRng)
        (contactHintOpt: Vec3 option)
        : Map<ActorId, PatrolMemberState> * DeterministicRng * int * Vec3 option =
        if List.isEmpty state.QrfEntryAnchors then
            patrol, rng, 0, None
        else
            let livingCount =
                patrol
                |> Map.toSeq
                |> Seq.sumBy (fun (_, m) ->
                    if m.Hp > 0 && m.Posture <> EscapedOffMap then 1 else 0)
            let capacity = max 0 (MaxLivingActiveEnemies - livingCount)
            let desiredCount =
                if waveIndex <= 1 then
                    if state.ParishAlert >= 40 then 4 else 3
                else
                    4
            let spawnCount = min desiredCount capacity
            if spawnCount <= 0 then
                patrol, rng, 0, None
            else
                let entryPos = selectEntryAnchor waveIndex contactHintOpt state.QrfEntryAnchors
                let qrfHp =
                    if state.ParishAlert >= 60 then 90
                    elif state.ParishAlert >= 25 then 75
                    else 60
                let initialApproachTarget =
                    contactHintOpt
                    |> Option.orElse (state.BaseEntrance |> Option.map (fun z -> z.Center))
                    |> Option.defaultValue state.PatrolRetreatExit
                let nextPatrol =
                    [ 0 .. spawnCount - 1 ]
                    |> List.fold
                        (fun acc i ->
                            let offset = waveStaggerOffsets.[i % waveStaggerOffsets.Length]
                            let rawPos = Vec3.add entryPos offset
                            let clampedFlat = MapBounds.clampXZ state.MapBounds rawPos
                            let pos = Vec3.create clampedFlat.X entryPos.Y clampedFlat.Z
                            let id = ActorId $"patrol-qrf-w{waveIndex}-{i + 1}"
                            let facing =
                                SimulationPresets.directionXZ
                                    pos
                                    initialApproachTarget
                                    SimulationPresets.DefaultPatrolFacing
                            let memberState : PatrolMemberState =
                                { Id = id
                                  Position = pos
                                  Hp = qrfHp
                                  IsSpotted = false
                                  Cover = None
                                  Posture = Engaging
                                  Waypoints = []
                                  CurrentWaypointIndex = 0
                                  WeaponCooldown = 0.0f
                                  Facing = facing
                                  Stance = SoldierStance.Standing
                                  RestStance = SoldierStance.Standing
                                  IsCampfireWarmer = false
                                  DwellRemainingSeconds = 0.0f
                                  MoveTarget = Some initialApproachTarget
                                  Awareness = 1.0f
                                  ShockRemainingSeconds = 0.0f
                                  ShockFlinchRemainingSeconds = 0.0f
                                  KnownThreatPosition = contactHintOpt
                                  FallbackTarget = None
                                  IsQrfMember = true
                                  Suppression = 0.0f
                                  IsArmoured = true
                                  PostAnchor = pos
                                  InvestigateTarget = None }
                            Map.add id memberState acc)
                        patrol
                nextPatrol, rng, spawnCount, Some entryPos

    let private scatterSquad
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (isPatrolRouted: bool)
        (rng: DeterministicRng)
        (waveCount: int)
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
            let stepDistance = state.BaseMoveSpeed * Suppression.moveSpeedMultiplier memberState.Suppression * dt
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

    let stepQrf
        (state: SimulationState)
        (dt: float32)
        (outcome: MissionOutcome)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (isPatrolRouted: bool)
        (bergenCache: BergenCacheState)
        (cachedBergenLoot: SupplyBundle list)
        (isRelayRiggedAfterLoot: bool)
        (wasRelayRiggedBefore: bool)
        (radioConfirmedThisStep: bool)
        (rng: DeterministicRng)
        (revEventsAfterPatrolFire: SimEvent list)
        (revAllEvents: SimEvent list)
        : QrfStepResult =
        let currentWaveState = effectiveState state
        if not state.EnableQrfTimer then
            { Outcome = outcome
              Soldiers = soldiers
              Patrol = patrol
              IsPatrolRouted = isPatrolRouted
              BergenCache = bergenCache
              CachedBergenLoot = cachedBergenLoot
              QrfRemainingSeconds = state.QrfRemainingSeconds
              QrfWaveState = state.QrfWaveState
              QrfWaveCount = state.QrfWaveCount
              Rng = rng
              ReversedEvents = revAllEvents }
        elif outcome <> InProgress then
            let nextWaveState =
                match currentWaveState with
                | Dormant -> Dormant
                | Countdown rem -> Countdown(max 0.0f (rem - dt))
                | WaveActive(idx, rem) -> WaveActive(idx, max 0.0f (rem - dt))
            { Outcome = outcome
              Soldiers = soldiers
              Patrol = patrol
              IsPatrolRouted = isPatrolRouted
              BergenCache = bergenCache
              CachedBergenLoot = cachedBergenLoot
              QrfRemainingSeconds = remainingSecondsOption nextWaveState
              QrfWaveState = nextWaveState
              QrfWaveCount = state.QrfWaveCount
              Rng = rng
              ReversedEvents = revAllEvents }
        else
            let trySpawnFollowUpWave () =
                let nextWaveIndex = state.QrfWaveCount + 1
                let nextDelay = nextWaveDelaySeconds state.ParishAlert
                let contactHint = resolveContactHint state soldiers patrol isRelayRiggedAfterLoot revEventsAfterPatrolFire
                let patrolAfterSpawn, nextRng, spawnedCount, maybeEntry =
                    spawnWave nextWaveIndex state patrol rng contactHint
                match spawnedCount, maybeEntry with
                | count, Some entryPos when count > 0 ->
                    let nextWaveState = WaveActive(nextWaveIndex, nextDelay)
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrolAfterSpawn
                      IsPatrolRouted = false
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = Some nextDelay
                      QrfWaveState = nextWaveState
                      QrfWaveCount = nextWaveIndex
                      Rng = nextRng
                      ReversedEvents = QrfWaveSpawned(nextWaveIndex, count, entryPos) :: revAllEvents }
                | _ ->
                    let heldWaveIndex = state.QrfWaveCount
                    let nextWaveState = WaveActive(heldWaveIndex, nextDelay)
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrol
                      IsPatrolRouted = isPatrolRouted
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = Some nextDelay
                      QrfWaveState = nextWaveState
                      QrfWaveCount = state.QrfWaveCount
                      Rng = nextRng
                      ReversedEvents = revAllEvents }

            match currentWaveState with
            | Countdown remaining ->
                let nextRemaining = remaining - dt
                if nextRemaining <= 0.0f then
                    if supportsWaveSpawning state then
                        trySpawnFollowUpWave ()
                    else
                        scatterSquad soldiers patrol isPatrolRouted rng state.QrfWaveCount revAllEvents
                else
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrol
                      IsPatrolRouted = isPatrolRouted
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = Some nextRemaining
                      QrfWaveState = Countdown nextRemaining
                      QrfWaveCount = state.QrfWaveCount
                      Rng = rng
                      ReversedEvents = revAllEvents }
            | WaveActive(activeWaveIndex, nextWaveRemaining) ->
                let nextRemaining = nextWaveRemaining - dt
                if nextRemaining <= 0.0f then
                    trySpawnFollowUpWave ()
                else
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrol
                      IsPatrolRouted = isPatrolRouted
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = Some nextRemaining
                      QrfWaveState = WaveActive(activeWaveIndex, nextRemaining)
                      QrfWaveCount = state.QrfWaveCount
                      Rng = rng
                      ReversedEvents = revAllEvents }
            | Dormant ->
                let shotFiredThisStep =
                    revEventsAfterPatrolFire
                    |> List.exists (function
                        | ShotFired(shooterId, _, _, _, _) ->
                            match Map.tryFind shooterId soldiers with
                            | Some soldier -> Acoustics.tierForSoldier soldier = AcousticTier.LoudUnsuppressed
                            | None -> true
                        | GrenadeDetonated _
                        | ClaymoreDetonated _ -> true
                        | _ -> false)
                let patrolConfirmedThisStep =
                    patrol
                    |> Map.exists (fun _ m ->
                        m.Hp > 0
                        && m.Posture <> EscapedOffMap
                        && (m.Awareness >= 1.0f || m.Posture = Engaging))
                let relayRiggedThisStep =
                    isRelayRiggedAfterLoot && not wasRelayRiggedBefore
                if shotFiredThisStep || patrolConfirmedThisStep || relayRiggedThisStep || radioConfirmedThisStep then
                    let duration =
                        if state.QrfTriggerDurationSeconds <= 0.0f then
                            SimulationPresets.DefaultQrfDurationSeconds
                        else
                            SimulationPresets.clampQrfDuration state.QrfTriggerDurationSeconds
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrol
                      IsPatrolRouted = isPatrolRouted
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = Some duration
                      QrfWaveState = Countdown duration
                      QrfWaveCount = state.QrfWaveCount
                      Rng = rng
                      ReversedEvents = QrfTriggered duration :: revAllEvents }
                else
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrol
                      IsPatrolRouted = isPatrolRouted
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = None
                      QrfWaveState = Dormant
                      QrfWaveCount = state.QrfWaveCount
                      Rng = rng
                      ReversedEvents = revAllEvents }
