namespace StayBehind.Core

open System

type VisionConeBand =
    | Forward = 0
    | Peripheral = 1
    | RearClose = 2
    | Blind = 3

module AiVision =
    let BergenDetectionRangeMultiplier = 1.25f
    let KneelingDetectionRangeMultiplier = 0.70f
    let ProneDetectionRangeMultiplier = 0.25f
    let CorpseDetectionRangeMultiplier = ProneDetectionRangeMultiplier
    let ForwardConeCosThreshold = 0.70f
    let PeripheralConeCosThreshold = 0.25f
    let PeripheralRangeMultiplier = 0.55f
    let PeripheralAwarenessGainMultiplier = 0.45f
    let RearCloseProximityRadius = 1.5f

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

    let effectiveCorpseDetectionRange (effectiveSightRange: float32) : float32 =
        max 0.0f effectiveSightRange * CorpseDetectionRangeMultiplier

    let internal tryFindEngageableSightline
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
            let timeToAlert =
                if d <= 10.0f then
                    0.50f + 0.35f * (d / 10.0f)
                elif d <= 14.0f then
                    let t = (d - 10.0f) / 4.0f
                    0.85f + 0.35f * t
                else
                    let t = Math.Clamp((d - 14.0f) / 14.0f, 0.0f, 1.0f)
                    1.20f + 1.20f * t
            let baseRate = 1.0f / timeToAlert
            let stanceGain =
                match soldierStance with
                | SoldierStance.Kneeling -> 0.50f
                | SoldierStance.Prone -> 0.16f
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
