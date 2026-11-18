namespace StayBehind.Core

open System

type VisionConeBand =
    | Forward = 0
    | Peripheral = 1
    | RearClose = 2
    | Blind = 3

[<Struct>]
type NearbyCoverCandidate =
    { Position: Vec3
      Grade: CoverGrade
      Normal: Vec3 }

[<Struct>]
type CoverAssignmentRequest =
    { ActorId: string
      ActorPosition: Vec3
      ThreatPosition: Vec3
      HasPreferredPosition: bool
      PreferredPosition: Vec3
      Candidates: NearbyCoverCandidate[] }

[<Struct>]
type CoverAssignmentResult =
    { ActorId: string
      Position: Vec3
      Grade: CoverGrade
      Normal: Vec3 }

module Ai =
    let BergenDetectionRangeMultiplier = 1.25f
    let KneelingDetectionRangeMultiplier = 0.70f
    let ProneDetectionRangeMultiplier = 0.25f
    let WeaponsTightMinHitChance = 0.25f
    let ForwardConeCosThreshold = 0.35f
    let PeripheralConeCosThreshold = -0.25f
    let PeripheralRangeMultiplier = 0.55f
    let PeripheralAwarenessGainMultiplier = 0.45f
    let RearCloseProximityRadius = 2.5f
    let AwarenessDecayPerSecond = 0.35f
    let MateAlertRadius = 14.0f
    let ContactShockMinSeconds = 0.60f
    let ContactShockRangeSeconds = 1.00f
    let ContactShockHitFlinchSeconds = 0.45f
    let ContactShockInitialFlinchSeconds = 0.35f
    let GunshotOriginJitterMinRadius = 1.50f
    let GunshotOriginJitterRangeRadius = 3.00f
    let NearbyCoverSearchRadius = 8.0f
    let NearbyCoverMinSeparation = 1.2f
    let FallbackSpeedMultiplier = 1.25f
    let RunnerSpeedMultiplier = 1.30f
    let FallbackArrivalRadius = 1.5f
    let FallbackMaxSeconds = 8.0f

    /// Validated northern farmstead rally positions behind FarmShed/BarnOutbuilding,
    /// projecting within 0.6m XZ onto NavigationMesh_farmstead and clear of obstacles/cover.
    let NorthernFarmsteadFallbackRallyPoints : Vec3 array =
        [| Vec3.create -5.0f 0.0f -14.8f
           Vec3.create -2.0f 0.0f -15.2f
           Vec3.create -7.5f 0.0f -16.8f
           Vec3.create 3.2f 0.0f -19.2f
           Vec3.create 6.2f 0.0f -20.0f
           Vec3.create 10.2f 0.0f -20.2f |]

    /// Deterministically assigns distinct northern fallback rally points to living patrol survivors.
    let assignFallbackRallyPoints (survivorIds: ActorId list) : Map<ActorId, Vec3> =
        let sortedIds = survivorIds |> List.sort
        sortedIds
        |> List.mapi (fun idx patrolId ->
            let rally = NorthernFarmsteadFallbackRallyPoints.[idx % NorthernFarmsteadFallbackRallyPoints.Length]
            patrolId, rally)
        |> Map.ofList

    let usesTacticalAwareness (patrolGoal: PatrolGoalKind) : bool =
        patrolGoal <> PatrolGoalKind.WaypointPatrol

    let isCoverAlignedWithThreat
        (actorPos: Vec3)
        (threatPos: Vec3)
        (cover: CoverSlot option)
        : bool =
        match cover with
        | Some slot when slot.Grade <> CoverGrade.None ->
            let toThreat = Vec3.flattenXZ (Vec3.sub threatPos actorPos)
            let coverDir = Vec3.flattenXZ slot.Normal
            if Vec3.lengthSq toThreat <= 1e-6f || Vec3.lengthSq coverDir <= 1e-6f then
                false
            else
                Vec3.dot (Vec3.normalize coverDir) (Vec3.normalize toThreat) > Combat.CoverAlignmentThreshold
        | _ -> false

    let IsCoverAlignedWithThreat
        (actorPos: Vec3)
        (threatPos: Vec3)
        (grade: CoverGrade)
        (normal: Vec3)
        : bool =
        if grade = CoverGrade.None then
            false
        else
            isCoverAlignedWithThreat actorPos threatPos (Some { Grade = grade; Normal = normal })

    let tryGetAlignedNearbyCover
        (actorPos: Vec3)
        (threatPos: Vec3)
        (nearbyCover: (Vec3 * CoverSlot) option)
        : (Vec3 * CoverSlot) option =
        match nearbyCover with
        | Some(coverPos, slot) when
            slot.Grade <> CoverGrade.None
            && Vec3.distance (Vec3.flattenXZ actorPos) (Vec3.flattenXZ coverPos) <= NearbyCoverSearchRadius
            && isCoverAlignedWithThreat coverPos threatPos (Some slot) ->
            Some(coverPos, slot)
        | _ -> None

    let assignNonOverlappingNearbyCoverWithReserved
        (minSeparation: float32)
        (reservedPositions: Vec3[])
        (requests: CoverAssignmentRequest[])
        : CoverAssignmentResult[] =
        if isNull (box requests) || requests.Length = 0 then
            Array.empty
        else
            let safeMinSep = max 0.0f minSeparation
            let minSepSq = max 0.0f (safeMinSep - 1e-4f) * max 0.0f (safeMinSep - 1e-4f)
            let reserved = ResizeArray<Vec3>()
            if not (isNull (box reservedPositions)) then
                for p in reservedPositions do
                    reserved.Add(Vec3.flattenXZ p)

            let sortedRequests =
                requests
                |> Array.sortBy (fun r -> r.ActorId)

            let results = ResizeArray<CoverAssignmentResult>(sortedRequests.Length)
            for req in sortedRequests do
                let candidates =
                    if isNull (box req.Candidates) then Array.empty else req.Candidates
                let actorFlat = Vec3.flattenXZ req.ActorPosition
                let threatFlat = Vec3.flattenXZ req.ThreatPosition

                let bestOpt =
                    candidates
                    |> Array.choose (fun cand ->
                        if cand.Grade = CoverGrade.None then
                            None
                        else
                            let candFlat = Vec3.flattenXZ cand.Position
                            let moveDist = Vec3.distance actorFlat candFlat
                            if moveDist > NearbyCoverSearchRadius then
                                None
                            else
                                let toThreat = Vec3.sub threatFlat candFlat
                                let coverDir = Vec3.flattenXZ cand.Normal
                                if Vec3.lengthSq toThreat <= 1e-6f || Vec3.lengthSq coverDir <= 1e-6f then
                                    None
                                else
                                    let normCover = Vec3.normalize coverDir
                                    let alignmentDot = Vec3.dot normCover (Vec3.normalize toThreat)
                                    if alignmentDot <= Combat.CoverAlignmentThreshold then
                                        None
                                    else
                                        let overlapsReserved =
                                            reserved
                                            |> Seq.exists (fun r ->
                                                let dx = candFlat.X - r.X
                                                let dz = candFlat.Z - r.Z
                                                dx * dx + dz * dz < minSepSq)
                                        if overlapsReserved then
                                            None
                                        else
                                            let isPreferred =
                                                req.HasPreferredPosition
                                                && Vec3.distance candFlat (Vec3.flattenXZ req.PreferredPosition) <= 0.35f
                                            let gradeBonus = if cand.Grade = CoverGrade.High then 0.75f else 0.0f
                                            let prefBonus = if isPreferred then 1.50f else 0.0f
                                            let score = moveDist - alignmentDot * 2.0f - gradeBonus - prefBonus
                                            Some(score, cand.Position.X, cand.Position.Z, cand, normCover))
                    |> Array.sortBy (fun (score, x, z, _, _) -> score, x, z)
                    |> Array.tryHead

                match bestOpt with
                | Some(_, _, _, cand, normCover) ->
                    reserved.Add(Vec3.flattenXZ cand.Position)
                    results.Add(
                        { ActorId = req.ActorId
                          Position = cand.Position
                          Grade = cand.Grade
                          Normal = normCover })
                | None -> ()

            results.ToArray()

    let assignNonOverlappingNearbyCover
        (minSeparation: float32)
        (requests: CoverAssignmentRequest[])
        : CoverAssignmentResult[] =
        assignNonOverlappingNearbyCoverWithReserved minSeparation Array.empty requests

    let effectiveSoldierDetectionRange
        (weather: WeatherCondition)
        (effectiveSightRange: float32)
        (soldier: SoldierState)
        : float32 =
        let bergenMultiplier =
            if soldier.CarryingBergen then
                BergenDetectionRangeMultiplier
            else
                1.0f
        let stanceMultiplier =
            match soldier.Stance with
            | SoldierStance.Kneeling -> KneelingDetectionRangeMultiplier
            | SoldierStance.Prone -> ProneDetectionRangeMultiplier
            | _ -> 1.0f
        effectiveSightRange * bergenMultiplier * stanceMultiplier * Weather.patrolDetectionMultiplier weather

    let private tryFindEngageableSightline
        (soldierId: ActorId)
        (patrolId: ActorId)
        (effectiveRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        : SightlineSample option =
        match Map.tryFind (soldierId, patrolId) sightlines with
        | Some sample when
            sample.HasLineOfSight
            && sample.Distance >= 0.0f
            && sample.Distance <= effectiveRange ->
            Some sample
        | _ -> None

    let tryGetEngageableTarget
        (soldierId: ActorId)
        (targetId: ActorId)
        (weaponRange: float32)
        (maxSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : (PatrolMemberState * SightlineSample) option =
        let effectiveRange = min weaponRange maxSightRange

        match Map.tryFind targetId patrol with
        | Some memberState when memberState.Hp > 0 && memberState.Posture <> EscapedOffMap ->
            tryFindEngageableSightline soldierId targetId effectiveRange sightlines
            |> Option.map (fun sample -> memberState, sample)
        | _ -> None

    let private selectNearestSpottedPatrolTargetWhere
        (soldierId: ActorId)
        (weaponRange: float32)
        (maxSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (predicate: PatrolMemberState -> SightlineSample -> bool)
        : (PatrolMemberState * SightlineSample) option =
        let effectiveRange = min weaponRange maxSightRange

        patrol
        |> Map.toSeq
        |> Seq.choose (fun (patrolId, memberState) ->
            if memberState.Hp <= 0 || memberState.Posture = EscapedOffMap || not memberState.IsSpotted then
                None
            else
                match tryFindEngageableSightline soldierId patrolId effectiveRange sightlines with
                | Some sample when predicate memberState sample -> Some(memberState, sample)
                | _ -> None)
        |> Seq.sortBy (fun (memberState, sample) -> sample.Distance, ActorId.value memberState.Id)
        |> Seq.tryHead

    let selectNearestSpottedPatrolTarget
        (soldierId: ActorId)
        (weaponRange: float32)
        (maxSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : (PatrolMemberState * SightlineSample) option =
        selectNearestSpottedPatrolTargetWhere
            soldierId
            weaponRange
            maxSightRange
            sightlines
            patrol
            (fun _ _ -> true)

    let classifyVisionCone
        (observerPos: Vec3)
        (observerFacing: Vec3)
        (targetPos: Vec3)
        (distance: float32)
        (baseDetectionRange: float32)
        : VisionConeBand * float32 =
        if distance < 0.0f || baseDetectionRange <= 0.0f then
            VisionConeBand.Blind, 0.0f
        else
            let flatDelta = Vec3.flattenXZ (Vec3.sub targetPos observerPos)
            if Vec3.lengthSq flatDelta <= 1e-6f then
                if distance <= baseDetectionRange then
                    VisionConeBand.Forward, baseDetectionRange
                else
                    VisionConeBand.Blind, 0.0f
            else
                let flatFacing = Vec3.flattenXZ observerFacing
                let normFacing =
                    if Vec3.lengthSq flatFacing > 1e-6f then
                        Vec3.normalize flatFacing
                    else
                        Vec3.create 0.0f 0.0f 1.0f
                let normToTarget = Vec3.normalize flatDelta
                let cosAngle = Vec3.dot normFacing normToTarget
                if cosAngle >= ForwardConeCosThreshold then
                    if distance <= baseDetectionRange then
                        VisionConeBand.Forward, baseDetectionRange
                    else
                        VisionConeBand.Blind, 0.0f
                elif cosAngle >= PeripheralConeCosThreshold then
                    let peripheralRange = baseDetectionRange * PeripheralRangeMultiplier
                    if distance <= peripheralRange then
                        VisionConeBand.Peripheral, peripheralRange
                    elif distance <= RearCloseProximityRadius && distance <= baseDetectionRange then
                        VisionConeBand.RearClose, min RearCloseProximityRadius baseDetectionRange
                    else
                        VisionConeBand.Blind, 0.0f
                elif distance <= RearCloseProximityRadius && distance <= baseDetectionRange then
                    VisionConeBand.RearClose, min RearCloseProximityRadius baseDetectionRange
                else
                    VisionConeBand.Blind, 0.0f

    let isTargetInPatrolVisionCone
        (patrolPos: Vec3)
        (patrolFacing: Vec3)
        (targetPos: Vec3)
        (distance: float32)
        (baseDetectionRange: float32)
        : bool =
        let band, _ = classifyVisionCone patrolPos patrolFacing targetPos distance baseDetectionRange
        band <> VisionConeBand.Blind

    let awarenessGainRatePerSecond
        (band: VisionConeBand)
        (distance: float32)
        (soldierStance: SoldierStance)
        : float32 =
        match band with
        | VisionConeBand.Blind -> 0.0f
        | _ ->
            let d = max 0.0f distance
            if band = VisionConeBand.Forward && soldierStance = SoldierStance.Standing && d <= 10.0f then
                let nearInstantTime = 0.03f + 0.02f * (d / 10.0f)
                1.0f / nearInstantTime
            else
                let timeToAlert =
                    if d <= 10.0f then
                        0.45f + 0.20f * (d / 10.0f)
                    elif d <= 14.0f then
                        let t = (d - 10.0f) / 4.0f
                        0.65f + 0.25f * t
                    else
                        let t = Math.Clamp((d - 14.0f) / 14.0f, 0.0f, 1.0f)
                        0.90f + 0.90f * t
                let baseRate = 1.0f / timeToAlert
                let stanceGain =
                    match soldierStance with
                    | SoldierStance.Kneeling -> 0.60f
                    | SoldierStance.Prone -> 0.40f
                    | _ -> 1.0f
                let bandGain =
                    match band with
                    | VisionConeBand.Peripheral
                    | VisionConeBand.RearClose -> PeripheralAwarenessGainMultiplier
                    | _ -> 1.0f
                baseRate * stanceGain * bandGain

    let selectNearestVisibleSoldierTarget
        (patrolId: ActorId)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        : (SoldierState * SightlineSample) option =
        soldiers
        |> Map.toSeq
        |> Seq.choose (fun (soldierId, soldierState) ->
            if soldierState.Hp <= 0 then
                None
            else
                let detectionRange = effectiveSoldierDetectionRange weather effectiveSightRange soldierState
                tryFindEngageableSightline patrolId soldierId detectionRange sightlines
                |> Option.map (fun sample -> soldierState, sample))
        |> Seq.sortBy (fun (soldierState, sample) -> sample.Distance, ActorId.value soldierState.Id)
        |> Seq.tryHead

    let canPatrolMemberSeeSoldier
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (target: PatrolMemberState)
        (soldier: SoldierState)
        : bool =
        let detectionRange = effectiveSoldierDetectionRange weather effectiveSightRange soldier
        match tryFindEngageableSightline target.Id soldier.Id detectionRange sightlines with
        | Some sample ->
            let band, _ =
                classifyVisionCone
                    target.Position
                    target.Facing
                    soldier.Position
                    sample.Distance
                    detectionRange
            band <> VisionConeBand.Blind
        | None -> false

    let selectNearestConeVisibleSoldierTarget
        (memberState: PatrolMemberState)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        : (SoldierState * SightlineSample * VisionConeBand) option =
        soldiers
        |> Map.toSeq
        |> Seq.choose (fun (soldierId, soldierState) ->
            if soldierState.Hp <= 0 then
                None
            else
                let detectionRange = effectiveSoldierDetectionRange weather effectiveSightRange soldierState
                match tryFindEngageableSightline memberState.Id soldierId detectionRange sightlines with
                | Some sample ->
                    let band, _ =
                        classifyVisionCone
                            memberState.Position
                            memberState.Facing
                            soldierState.Position
                            sample.Distance
                            detectionRange
                    if band = VisionConeBand.Blind then
                        None
                    else
                        Some(soldierState, sample, band)
                | None -> None)
        |> Seq.sortBy (fun (soldierState, sample, _) -> sample.Distance, ActorId.value soldierState.Id)
        |> Seq.tryHead

    let isSquadCompromisedForGoal
        (patrolGoal: PatrolGoalKind)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : bool =
        if usesTacticalAwareness patrolGoal then
            patrol
            |> Map.exists (fun _ memberState ->
                memberState.Hp > 0
                && memberState.Posture <> Routing
                && memberState.Posture <> EscapedOffMap
                && (memberState.Posture = Engaging || memberState.Awareness >= 1.0f))
        else
            patrol
            |> Map.exists (fun patrolId memberState ->
                memberState.Hp > 0
                && memberState.Posture <> Routing
                && memberState.Posture <> EscapedOffMap
                && (memberState.Posture = Engaging
                    || memberState.Posture = FallingBack
                    || Option.isSome (
                        selectNearestVisibleSoldierTarget
                            patrolId
                            effectiveSightRange
                            weather
                            sightlines
                            soldiers)))

    let isSquadCompromised
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : bool =
        isSquadCompromisedForGoal PatrolGoalKind.WaypointPatrol effectiveSightRange weather sightlines soldiers patrol

    let selectAutonomousPatrolTarget
        (roe: SquadRoe)
        (isCompromised: bool)
        (soldier: SoldierState)
        (weaponRange: float32)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : (PatrolMemberState * SightlineSample) option =
        match roe with
        | SquadRoe.WeaponsHold -> None
        | SquadRoe.WeaponsTight ->
            if not isCompromised then
                None
            else
                let accuracyMultiplier =
                    Readiness.accuracyMultiplier soldier.Readiness
                    * Suppression.accuracyMultiplier soldier.Suppression
                selectNearestSpottedPatrolTargetWhere
                    soldier.Id
                    weaponRange
                    effectiveSightRange
                    sightlines
                    patrol
                    (fun target sample ->
                        let hitChance =
                            Combat.shotHitProbabilityForStance
                                soldier.Position
                                target.Position
                                target.Cover
                                sample.TargetCover
                                target.Stance
                                sample.Distance
                                weaponRange
                                accuracyMultiplier
                        hitChance >= WeaponsTightMinHitChance)
        | _ -> selectNearestSpottedPatrolTarget soldier.Id weaponRange effectiveSightRange sightlines patrol
