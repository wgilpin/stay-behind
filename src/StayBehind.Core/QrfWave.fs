namespace StayBehind.Core

module QrfWave =
    let MinFollowUpWaveSeconds = 45.0f
    let MaxFollowUpWaveSeconds = 60.0f
    let MaxLivingActiveEnemies = 14
    let ParishMaxLivingActiveEnemies = ParishIds.ParishMaxLivingActiveEnemies
    let ParishBaseQrfSeconds = ParishIds.ParishBaseQrfSeconds
    let BaseWaveAlertDelta = 5
    let QrfStandoffExtraMeters = QrfPursuer.QrfStandoffExtraMeters

    type QrfStepResult = QrfPursuer.QrfStepResult

    let private waveStaggerOffsets : Vec3[] =
        [| Vec3.zero
           Vec3.create -1.2f 0.0f 0.8f
           Vec3.create 1.2f 0.0f 0.8f
           Vec3.create 0.0f 0.0f -1.2f |]

    let private parishWaveStaggerOffsets : Vec3[] =
        [| Vec3.create -1.1f 0.0f 0.0f
           Vec3.create 1.1f 0.0f 0.0f
           Vec3.create -1.1f 0.0f -1.6f
           Vec3.create 1.1f 0.0f -1.6f
           Vec3.create -1.1f 0.0f -3.2f
           Vec3.create 1.1f 0.0f -3.2f
           Vec3.create -1.1f 0.0f -4.8f
           Vec3.create 1.1f 0.0f -4.8f |]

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
        && (not (List.isEmpty state.QrfEntryAnchors)
            || (ParishIds.isParishSiteId state.SiteId && state.GarrisonQrfAnchor.IsSome))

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
        state.QrfDispatchOrigin
        |> Option.orElse soldierShotPos
        |> Option.orElse patrolKnownPos
        |> Option.orElse riggedRelayPos

    let withLiveDispatchOrigin
        (state: SimulationState)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : SimulationState =
        if effectiveState state = Dormant then
            state
        else
            match QrfPursuer.tryFindLiveSpotterThreatPosInZones state.ParishModifiers.ActiveFloodlightZones effectiveSightRange weather sightlines soldiers patrol with
            | Some spottedPos -> { state with QrfDispatchOrigin = Some spottedPos }
            | None -> state

    let spawnWave
        (waveIndex: int)
        (state: SimulationState)
        (patrol: Map<ActorId, PatrolMemberState>)
        (rng: DeterministicRng)
        (contactHintOpt: Vec3 option)
        : Map<ActorId, PatrolMemberState> * DeterministicRng * int * Vec3 option =
        let isParish = ParishIds.isParishSiteId state.SiteId
        let hasParishAnchor = isParish && state.GarrisonQrfAnchor.IsSome
        if not hasParishAnchor && List.isEmpty state.QrfEntryAnchors then
            patrol, rng, 0, None
        else
            let livingCount =
                patrol
                |> Map.toSeq
                |> Seq.sumBy (fun (_, m) ->
                    if m.Hp > 0 && m.Posture <> EscapedOffMap then 1 else 0)
            let maxLiving =
                if isParish then ParishMaxLivingActiveEnemies else MaxLivingActiveEnemies
            let capacity = max 0 (maxLiving - livingCount)
            let desiredCount =
                if isParish then
                    ParishGarrison.waveDesiredCount state
                elif waveIndex <= 1 then
                    if state.ParishAlert >= 40 then 4 else 3
                else
                    4
            let spawnCount = ParishGarrison.cappedWaveSpawnCount state desiredCount capacity
            if spawnCount <= 0 then
                patrol, rng, 0, None
            else
                let entryPos =
                    if isParish then
                        match state.GarrisonQrfAnchor with
                        | Some garrisonAnchor -> garrisonAnchor
                        | None -> selectEntryAnchor waveIndex contactHintOpt state.QrfEntryAnchors
                    else
                        selectEntryAnchor waveIndex contactHintOpt state.QrfEntryAnchors
                let offsets =
                    if isParish then parishWaveStaggerOffsets else waveStaggerOffsets
                let qrfHp =
                    if state.ParishAlert >= 60 then 90
                    elif state.ParishAlert >= 25 then 75
                    else 60
                let initialApproachTargetOpt =
                    contactHintOpt
                    |> Option.orElse state.CampfirePosition
                let nextPatrol =
                    [ 0 .. spawnCount - 1 ]
                    |> List.fold
                        (fun acc i ->
                            let offset = offsets.[i % offsets.Length]
                            let rawPos = Vec3.add entryPos offset
                            let clampedFlat = MapBounds.clampXZ state.MapBounds rawPos
                            let pos = Vec3.create clampedFlat.X entryPos.Y clampedFlat.Z
                            let id = ActorId $"patrol-qrf-w{waveIndex}-{i + 1}"
                            let facing =
                                match initialApproachTargetOpt with
                                | Some target ->
                                    SimulationPresets.directionXZ
                                        pos
                                        target
                                        SimulationPresets.DefaultPatrolFacing
                                | None -> SimulationPresets.DefaultPatrolFacing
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
                                  MoveTarget = initialApproachTargetOpt
                                  Awareness = 1.0f
                                  ShockRemainingSeconds = 0.0f
                                  ShockFlinchRemainingSeconds = 0.0f
                                  KnownThreatPosition = contactHintOpt
                                  FallbackTarget = None
                                  IsQrfMember = true
                                  Suppression = 0.0f
                                  IsArmoured = true
                                  PostAnchor = pos
                                  InvestigateTarget = None
                                  AlarmPhase = NoAlarm }
                            Map.add id memberState acc)
                        patrol
                nextPatrol, rng, spawnCount, Some entryPos

    let stepQrfPursuer
        (state: SimulationState)
        (dt: float32)
        (sensors: SensorSnapshot)
        (soldiers: Map<ActorId, SoldierState>)
        (memberState: PatrolMemberState)
        (visibleTargetOpt: (SoldierState * SightlineSample) option)
        : PatrolMemberState option =
        QrfPursuer.stepQrfPursuer state dt sensors soldiers memberState visibleTargetOpt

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
        (radioOriginOpt: Vec3 option)
        (liveSpotterPosOpt: Vec3 option)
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
              QrfDispatchOrigin = state.QrfDispatchOrigin
              RemainingGarrisonReserve = state.RemainingGarrisonReserve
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
              QrfDispatchOrigin = state.QrfDispatchOrigin
              RemainingGarrisonReserve = state.RemainingGarrisonReserve
              Rng = rng
              ReversedEvents = revAllEvents }
        else
            let refreshedDispatchOrigin =
                liveSpotterPosOpt |> Option.orElse state.QrfDispatchOrigin
            let stateWithDispatchOrigin =
                { state with QrfDispatchOrigin = refreshedDispatchOrigin }

            let trySpawnFollowUpWave () : QrfStepResult =
                let nextWaveIndex = stateWithDispatchOrigin.QrfWaveCount + 1
                let nextDelay = nextWaveDelaySeconds stateWithDispatchOrigin.ParishAlert
                let contactHint = resolveContactHint stateWithDispatchOrigin soldiers patrol isRelayRiggedAfterLoot revEventsAfterPatrolFire
                let patrolAfterSpawn, nextRng, spawnedCount, maybeEntry =
                    spawnWave nextWaveIndex stateWithDispatchOrigin patrol rng contactHint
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
                      QrfDispatchOrigin = refreshedDispatchOrigin
                      RemainingGarrisonReserve = ParishGarrison.deductWaveSpawnFromReserve stateWithDispatchOrigin count
                      Rng = nextRng
                      ReversedEvents = QrfWaveSpawned(nextWaveIndex, count, entryPos) :: revAllEvents }
                | _ ->
                    let heldWaveIndex = stateWithDispatchOrigin.QrfWaveCount
                    let nextWaveState = WaveActive(heldWaveIndex, nextDelay)
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrol
                      IsPatrolRouted = isPatrolRouted
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = Some nextDelay
                      QrfWaveState = nextWaveState
                      QrfWaveCount = stateWithDispatchOrigin.QrfWaveCount
                      QrfDispatchOrigin = refreshedDispatchOrigin
                      RemainingGarrisonReserve = stateWithDispatchOrigin.RemainingGarrisonReserve
                      Rng = nextRng
                      ReversedEvents = revAllEvents }

            match currentWaveState with
            | Countdown remaining ->
                let nextRemaining = remaining - dt
                if nextRemaining <= 0.0f then
                    if supportsWaveSpawning state then
                        trySpawnFollowUpWave ()
                    else
                        QrfPursuer.scatterSquad soldiers patrol isPatrolRouted rng state.QrfWaveCount refreshedDispatchOrigin state.RemainingGarrisonReserve revAllEvents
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
                      QrfDispatchOrigin = refreshedDispatchOrigin
                      RemainingGarrisonReserve = state.RemainingGarrisonReserve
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
                      QrfDispatchOrigin = refreshedDispatchOrigin
                      RemainingGarrisonReserve = state.RemainingGarrisonReserve
                      Rng = rng
                      ReversedEvents = revAllEvents }
            | Dormant ->
                let acousticOriginOpt =
                    revEventsAfterPatrolFire
                    |> List.rev
                    |> List.tryPick (function
                        | ShotFired(shooterId, _, shooterPos, _, _) ->
                            match Map.tryFind shooterId soldiers with
                            | Some soldier ->
                                if Acoustics.tierForSoldier soldier = AcousticTier.LoudUnsuppressed then
                                    Some shooterPos
                                else
                                    None
                            | None -> Some shooterPos
                        | GrenadeDetonated(_, _, pos)
                        | ClaymoreDetonated(_, _, pos)
                        | FixtureDestroyed(_, pos, true) -> Some pos
                        | _ -> None)
                let triggerOriginOpt =
                    acousticOriginOpt
                    |> Option.orElse radioOriginOpt
                if Option.isSome triggerOriginOpt then
                    let isParish = ParishIds.isParishSiteId state.SiteId
                    let baseDuration =
                        if isParish then
                            ParishGarrison.qrfMusterBaseSeconds state
                        elif state.QrfTriggerDurationSeconds <= 0.0f then
                            SimulationPresets.DefaultQrfDurationSeconds
                        else
                            SimulationPresets.clampQrfDuration state.QrfTriggerDurationSeconds
                    let duration = baseDuration * SabotageFixtures.qrfDurationScale state
                    let dispatchOrigin =
                        liveSpotterPosOpt |> Option.orElse triggerOriginOpt
                    { Outcome = outcome
                      Soldiers = soldiers
                      Patrol = patrol
                      IsPatrolRouted = isPatrolRouted
                      BergenCache = bergenCache
                      CachedBergenLoot = cachedBergenLoot
                      QrfRemainingSeconds = Some duration
                      QrfWaveState = Countdown duration
                      QrfWaveCount = state.QrfWaveCount
                      QrfDispatchOrigin = dispatchOrigin
                      RemainingGarrisonReserve = state.RemainingGarrisonReserve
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
                      QrfDispatchOrigin = state.QrfDispatchOrigin
                      RemainingGarrisonReserve = state.RemainingGarrisonReserve
                      Rng = rng
                      ReversedEvents = revAllEvents }
