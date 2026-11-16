namespace StayBehind.Core

open System

module Suppression =
    let SuppressedThreshold = 0.35f
    let PinnedThreshold = 0.70f
    let SplashRadiusMeters = 4.5f
    let DecayPerSecondOpen = 0.18f
    let DecayPerSecondInCover = 0.26f
    let BaseShotSuppression = 0.26f
    let HitSuppressionBonus = 0.02f
    let PartialCoverMitigation = 0.65f
    let HighCoverMitigation = 0.45f

    let clamp01 (value: float32) : float32 =
        Math.Clamp(value, 0.0f, 1.0f)

    let isSuppressed (suppression: float32) : bool =
        suppression >= SuppressedThreshold

    let isPinned (suppression: float32) : bool =
        suppression >= PinnedThreshold

    let accuracyMultiplier (suppression: float32) : float32 =
        if suppression < SuppressedThreshold then
            1.0f
        else
            1.0f - 0.55f * clamp01 suppression

    let moveSpeedMultiplier (suppression: float32) : float32 =
        if suppression < SuppressedThreshold then
            1.0f
        else
            1.0f - 0.35f * clamp01 suppression

    let pinStance (currentStance: SoldierStance) : SoldierStance =
        if currentStance = SoldierStance.Prone then
            SoldierStance.Prone
        else
            SoldierStance.Kneeling

    let hasCover (cover: CoverSlot option) : bool =
        match cover with
        | Some slot -> slot.Grade <> CoverGrade.None
        | None -> false

    let decay (dt: float32) (inCover: bool) (suppression: float32) : float32 =
        if dt <= 0.0f then
            clamp01 suppression
        else
            let rate = if inCover then DecayPerSecondInCover else DecayPerSecondOpen
            clamp01 (suppression - rate * dt)

    let coverMitigation (coverGrade: CoverGrade) : float32 =
        match coverGrade with
        | CoverGrade.High -> HighCoverMitigation
        | CoverGrade.Partial -> PartialCoverMitigation
        | _ -> 1.0f

    let shotDelta
        (shooterPos: Vec3)
        (unitPos: Vec3)
        (unitCover: CoverSlot option)
        (sightlineCover: CoverGrade)
        (distanceFromImpact: float32)
        (isDirectTarget: bool)
        (hit: bool)
        : float32 =
        if not isDirectTarget && distanceFromImpact > SplashRadiusMeters then
            0.0f
        else
            let baseAmount = BaseShotSuppression + (if hit then HitSuppressionBonus else 0.0f)
            let splashScale =
                if isDirectTarget then
                    1.0f
                else
                    let ratio = Math.Clamp(distanceFromImpact / SplashRadiusMeters, 0.0f, 1.0f)
                    0.72f - 0.32f * ratio
            let effectiveCover = Combat.effectiveCoverGrade shooterPos unitPos unitCover sightlineCover
            baseAmount * splashScale * coverMitigation effectiveCover

    let collectNewShots (previousRevEvents: SimEvent list) (currentRevEvents: SimEvent list) =
        let newCount = List.length currentRevEvents - List.length previousRevEvents
        if newCount <= 0 then
            []
        else
            currentRevEvents
            |> List.take newCount
            |> List.choose (function
                | ShotFired(shooterId, targetId, shooterPos, targetPos, hit) ->
                    Some(shooterId, targetId, shooterPos, targetPos, hit)
                | _ -> None)

    let applyDecayToPatrol (dt: float32) (patrol: Map<ActorId, PatrolMemberState>) : Map<ActorId, PatrolMemberState> =
        patrol
        |> Map.map (fun _ memberState ->
            if memberState.Hp <= 0 || memberState.Posture = EscapedOffMap then
                { memberState with Suppression = 0.0f }
            else
                { memberState with Suppression = decay dt (hasCover memberState.Cover) memberState.Suppression })

    let applyDecayToSoldiers (dt: float32) (soldiers: Map<ActorId, SoldierState>) : Map<ActorId, SoldierState> =
        soldiers
        |> Map.map (fun _ soldier ->
            if soldier.Hp <= 0 then
                { soldier with Suppression = 0.0f }
            else
                { soldier with Suppression = decay dt (hasCover soldier.Cover) soldier.Suppression })

    let applySoldierShotsToPatrol
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (shots: (ActorId * ActorId * Vec3 * Vec3 * bool) list)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        if List.isEmpty shots then
            patrol
        else
            shots
            |> List.fold
                (fun accPatrol (shooterId, targetId, shooterPos, targetPos, hit) ->
                    let flatTarget = Vec3.flattenXZ targetPos
                    accPatrol
                    |> Map.map (fun patrolId memberState ->
                        if memberState.Hp <= 0 || memberState.Posture = EscapedOffMap then
                            memberState
                        else
                            let isDirect = (patrolId = targetId)
                            let dist =
                                if isDirect then
                                    0.0f
                                else
                                    Vec3.distance flatTarget (Vec3.flattenXZ memberState.Position)
                            let sightlineCover =
                                Map.tryFind (shooterId, patrolId) sightlines
                                |> Option.map (fun s -> s.TargetCover)
                                |> Option.defaultValue CoverGrade.None
                            let delta = shotDelta shooterPos memberState.Position memberState.Cover sightlineCover dist isDirect hit
                            if delta > 0.0f then
                                { memberState with Suppression = clamp01 (memberState.Suppression + delta) }
                            else
                                memberState))
                patrol

    let enforceSoldierPinning (soldier: SoldierState) : SoldierState =
        if soldier.Hp <= 0 then
            { soldier with
                Suppression = 0.0f
                IsSprinting = false
                ActiveInteraction = None }
        elif isPinned soldier.Suppression then
            let nextOrder =
                match soldier.ActiveOrder with
                | Interact _ -> Hold
                | other -> other
            { soldier with
                IsSprinting = false
                ActiveOrder = nextOrder
                ActiveInteraction = None }
        else
            soldier

    let applyPatrolShotsToSoldiers
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (shots: (ActorId * ActorId * Vec3 * Vec3 * bool) list)
        (soldiers: Map<ActorId, SoldierState>)
        : Map<ActorId, SoldierState> =
        if List.isEmpty shots then
            soldiers
        else
            shots
            |> List.fold
                (fun accSoldiers (shooterId, targetId, shooterPos, targetPos, hit) ->
                    let flatTarget = Vec3.flattenXZ targetPos
                    accSoldiers
                    |> Map.map (fun soldierId soldier ->
                        if soldier.Hp <= 0 then
                            enforceSoldierPinning soldier
                        else
                            let isDirect = (soldierId = targetId)
                            let dist =
                                if isDirect then
                                    0.0f
                                else
                                    Vec3.distance flatTarget (Vec3.flattenXZ soldier.Position)
                            let sightlineCover =
                                Map.tryFind (shooterId, soldierId) sightlines
                                |> Option.map (fun s -> s.TargetCover)
                                |> Option.defaultValue CoverGrade.None
                            let delta = shotDelta shooterPos soldier.Position soldier.Cover sightlineCover dist isDirect hit
                            let updated =
                                if delta > 0.0f then
                                    { soldier with Suppression = clamp01 (soldier.Suppression + delta) }
                                else
                                    soldier
                            enforceSoldierPinning updated))
                soldiers

    let pinnedHoldPatrolMember
        (adoptPinStance: bool)
        (adjacentCoverOpt: CoverSlot option)
        (cooledCooldown: float32)
        (facing: Vec3)
        (knownThreatOpt: Vec3 option)
        (memberState: PatrolMemberState)
        : PatrolMemberState =
        { memberState with
            Posture = Engaging
            Cover = adjacentCoverOpt
            WeaponCooldown = cooledCooldown
            Facing = facing
            Stance =
                if adoptPinStance then
                    pinStance memberState.Stance
                else
                    memberState.Stance
            DwellRemainingSeconds = 0.0f
            MoveTarget = None
            Awareness = max memberState.Awareness 1.0f
            KnownThreatPosition = knownThreatOpt }
