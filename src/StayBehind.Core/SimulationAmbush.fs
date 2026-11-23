namespace StayBehind.Core

module SimulationAmbush =
    let CloseHuddleWitnessRadiusMeters = 5.5f

    let isDeliberateShot (wasSprintingBeforeStep: bool) (soldier: SoldierState) : bool =
        not wasSprintingBeforeStep
        && not soldier.IsSprinting
        && not (Suppression.isPinned soldier.Suppression)

    let private usesCovertOrRaidAmbushRules (state: SimulationState) (soldier: SoldierState) : bool =
        state.TrackAmmo
        || state.EnableQrfTimer
        || Option.isSome state.BaseEntrance
        || soldier.ActiveWeaponSlot <> ActiveWeaponSlot.Primary
        || soldier.Loadout.PrimaryWeapon <> PrimaryWeaponKind.Unsuppressed556

    let isLocalUnseenAmbushStrike
        (state: SimulationState)
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (wasSprintingBeforeStep: bool)
        (soldier: SoldierState)
        (target: PatrolMemberState)
        : bool =
        if not (isDeliberateShot wasSprintingBeforeStep soldier)
           || target.Hp <= 0
           || target.Posture = EscapedOffMap
           || not (Acoustics.isTargetUnalerted target) then
            false
        elif Ai.usesTacticalAwareness state.PatrolGoal && usesCovertOrRaidAmbushRules state soldier then
            not (Ai.canPatrolMemberSeeSoldierInZones state.ParishModifiers.ActiveFloodlightZones effectiveSightRange state.Weather sightlines target soldier)
        else
            Acoustics.isGuaranteedStealthStrike soldier target

    let private isEligibleWitness (memberState: PatrolMemberState) : bool =
        memberState.Hp > 0
        && memberState.Posture <> EscapedOffMap
        && memberState.Posture <> RunningOffMap
        && memberState.Posture <> Routing
        && memberState.Posture <> FallingBack
        && memberState.Posture <> Engaging
        && memberState.Awareness < 1.0f

    let private resolveWitnessThreatPosition
        (floodlightZones: MapBounds list)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (witness: PatrolMemberState)
        (shooterId: ActorId)
        (shooterPos: Vec3)
        (targetPos: Vec3)
        : Vec3 =
        match Map.tryFind shooterId soldiers with
        | Some shooter when
            shooter.Hp > 0
            && AiVision.canPatrolMemberSeeSoldierInZones floodlightZones effectiveSightRange weather sightlines witness shooter ->
            shooterPos
        | _ -> targetPos

    let private isShotWitnessedByMember
        (effectiveSightRange: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (witnessId: ActorId)
        (witness: PatrolMemberState)
        (targetId: ActorId)
        (targetPos: Vec3)
        : bool =
        if witnessId = targetId then
            false
        elif Vec3.distance (Vec3.flattenXZ witness.Position) (Vec3.flattenXZ targetPos) <= CloseHuddleWitnessRadiusMeters then
            true
        else
            match Map.tryFind (witnessId, targetId) sightlines with
            | Some sample when
                sample.HasLineOfSight
                && sample.Distance >= 0.0f
                && sample.Distance <= effectiveSightRange ->
                AiVision.isTargetInPatrolVisionCone
                    witness.Position
                    witness.Facing
                    targetPos
                    sample.Distance
                    effectiveSightRange
            | _ -> false

    let applyCloseHuddleWitnessEscalationInZones
        (floodlightZones: MapBounds list)
        (isTacticalGoal: bool)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (soldierShots: (ActorId * ActorId * Vec3 * Vec3 * bool) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        if not isTacticalGoal then
            patrol
        else
            let hitShots =
                soldierShots
                |> List.filter (fun (_, _, _, _, hit) -> hit)
            if List.isEmpty hitShots then
                patrol
            else
                patrol
                |> Map.map (fun patrolId memberState ->
                    if not (isEligibleWitness memberState) then
                        memberState
                    else
                        let witnessed =
                            hitShots
                            |> List.filter (fun (_, targetId, _, targetPos, _) ->
                                isShotWitnessedByMember effectiveSightRange sightlines patrolId memberState targetId targetPos)
                        match witnessed with
                        | [] -> memberState
                        | _ ->
                            let shooterId, _, shooterPos, targetPos, _ =
                                witnessed
                                |> List.minBy (fun (_, _, _, tpos, _) ->
                                    Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ tpos))
                            let threatPos =
                                resolveWitnessThreatPosition
                                    floodlightZones
                                    effectiveSightRange
                                    weather
                                    sightlines
                                    soldiers
                                    memberState
                                    shooterId
                                    shooterPos
                                    targetPos
                            { memberState with
                                Awareness = 1.0f
                                Posture = Engaging
                                DwellRemainingSeconds = 0.0f
                                MoveTarget = None
                                InvestigateTarget = None
                                KnownThreatPosition = Some threatPos
                                Facing = SimulationPresets.directionXZ memberState.Position threatPos memberState.Facing })

    let applyCloseHuddleWitnessEscalation
        (isTacticalGoal: bool)
        (effectiveSightRange: float32)
        (weather: WeatherCondition)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (soldiers: Map<ActorId, SoldierState>)
        (soldierShots: (ActorId * ActorId * Vec3 * Vec3 * bool) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        applyCloseHuddleWitnessEscalationInZones [] isTacticalGoal effectiveSightRange weather sightlines soldiers soldierShots patrol
