namespace StayBehind.Core

module Ai =
    let BergenDetectionRangeMultiplier = 1.25f
    let KneelingDetectionRangeMultiplier = 0.70f
    let ProneDetectionRangeMultiplier = 0.25f
    let WeaponsTightMinHitChance = 0.25f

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
        | Some memberState when memberState.Hp > 0 ->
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
            if memberState.Hp <= 0 || not memberState.IsSpotted then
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

    let isSquadCompromised
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        : bool =
        patrol
        |> Map.exists (fun patrolId memberState ->
            memberState.Hp > 0
            && memberState.Posture <> Routing
            && (memberState.Posture = Engaging
                || Option.isSome (
                    selectNearestVisibleSoldierTarget
                        patrolId
                        effectiveSightRange
                        weather
                        sightlines
                        soldiers)))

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
                let accuracyMultiplier = Readiness.accuracyMultiplier soldier.Readiness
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
                                SoldierStance.Standing
                                sample.Distance
                                weaponRange
                                accuracyMultiplier
                        hitChance >= WeaponsTightMinHitChance)
        | _ -> selectNearestSpottedPatrolTarget soldier.Id weaponRange effectiveSightRange sightlines patrol
