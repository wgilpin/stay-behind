namespace StayBehind.Core

open System

module Grenades =
    let MaxThrowRangeMeters = 16.0f
    let FuseDurationSeconds = 1.6f
    let ShrapnelRadiusMeters = 5.5f
    let SuppressionRadiusMeters = 9.5f
    let BaseShrapnelDamage = 80
    let BlastSuppressionCore = 0.85f
    let BlastSuppressionEdge = 0.45f
    let PartialCoverShrapnelMultiplier = 0.55f
    let HighCoverShrapnelMultiplier = 0.30f

    let shrapnelCoverMultiplier (coverGrade: CoverGrade) : float32 =
        match coverGrade with
        | CoverGrade.High -> HighCoverShrapnelMultiplier
        | CoverGrade.Partial -> PartialCoverShrapnelMultiplier
        | _ -> 1.0f

    let blastSuppressionDelta (distance: float32) : float32 =
        if distance > SuppressionRadiusMeters then
            0.0f
        elif distance <= ShrapnelRadiusMeters then
            BlastSuppressionCore
        else
            let span = max 0.01f (SuppressionRadiusMeters - ShrapnelRadiusMeters)
            let t = Math.Clamp((distance - ShrapnelRadiusMeters) / span, 0.0f, 1.0f)
            BlastSuppressionCore - (BlastSuppressionCore - BlastSuppressionEdge) * t

    let shrapnelDamage
        (blastOrigin: Vec3)
        (blastTarget: Vec3)
        (unitPos: Vec3)
        (unitCover: CoverSlot option)
        (sightlineCover: CoverGrade)
        (distance: float32)
        : int =
        if distance > ShrapnelRadiusMeters then
            0
        else
            let ratio = Math.Clamp(distance / ShrapnelRadiusMeters, 0.0f, 1.0f)
            let distScale = 1.0f - 0.55f * ratio
            let coverRefPos =
                if Vec3.distance (Vec3.flattenXZ blastTarget) (Vec3.flattenXZ unitPos) < 0.25f then
                    blastOrigin
                else
                    blastTarget
            let effectiveCover = Combat.effectiveCoverGrade coverRefPos unitPos unitCover sightlineCover
            let raw = float32 BaseShrapnelDamage * distScale * shrapnelCoverMultiplier effectiveCover
            max 1 (int (MathF.Round(raw)))

    let tryThrow
        (actorId: ActorId)
        (targetPos: Vec3)
        (soldiers: Map<ActorId, SoldierState>)
        (activeGrenades: ActiveGrenade list)
        (nextGrenadeId: int)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * ActiveGrenade list * int * SimEvent list =
        match Map.tryFind actorId soldiers with
        | Some soldier when soldier.Hp > 0 && soldier.Grenades > 0 ->
            let flatOrigin = Vec3.flattenXZ soldier.Position
            let flatTarget = Vec3.flattenXZ targetPos
            let throwDist = Vec3.distance flatOrigin flatTarget
            if throwDist > MaxThrowRangeMeters + 1e-3f then
                soldiers, activeGrenades, nextGrenadeId, revEvents
            else
                let updatedSoldier =
                    { soldier with
                        Grenades = soldier.Grenades - 1
                        ActiveOrder = Hold
                        ActiveInteraction = None
                        IsSprinting = false }
                let grenade : ActiveGrenade =
                    { Id = nextGrenadeId
                      ThrowerId = actorId
                      Origin = soldier.Position
                      Target = flatTarget
                      RemainingSeconds = FuseDurationSeconds
                      TotalSeconds = FuseDurationSeconds }
                let ev = GrenadeThrown(nextGrenadeId, actorId, soldier.Position, flatTarget)
                Map.add actorId updatedSoldier soldiers,
                activeGrenades @ [ grenade ],
                nextGrenadeId + 1,
                ev :: revEvents
        | _ -> soldiers, activeGrenades, nextGrenadeId, revEvents

    let private applyDetonation
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (lootNodes: Map<NodeId, LootNode>)
        (revEvents: SimEvent list)
        (grenade: ActiveGrenade)
        : Map<ActorId, PatrolMemberState> * Map<NodeId, LootNode> * SimEvent list =
        let blastFlat = Vec3.flattenXZ grenade.Target
        let detEv = GrenadeDetonated(grenade.Id, grenade.ThrowerId, grenade.Target)
        let eventsWithDet = detEv :: revEvents

        patrol
        |> Map.fold
            (fun (accPatrol, accLoot, accEvents) patrolId memberState ->
                if memberState.Hp <= 0 || memberState.Posture = EscapedOffMap then
                    Map.add patrolId memberState accPatrol, accLoot, accEvents
                else
                    let dist = Vec3.distance blastFlat (Vec3.flattenXZ memberState.Position)
                    let suppDelta = blastSuppressionDelta dist
                    let dmg =
                        if dist <= ShrapnelRadiusMeters then
                            let sightlineCover =
                                Map.tryFind (grenade.ThrowerId, patrolId) sightlines
                                |> Option.map (fun s -> s.TargetCover)
                                |> Option.defaultValue CoverGrade.None
                            shrapnelDamage grenade.Origin grenade.Target memberState.Position memberState.Cover sightlineCover dist
                        else
                            0

                    if dmg <= 0 && suppDelta <= 0.0f then
                        Map.add patrolId memberState accPatrol, accLoot, accEvents
                    else
                        let nextHp, appliedDmg, downedNow =
                            if dmg > 0 then Combat.applyDamage memberState.Hp dmg else memberState.Hp, 0, false
                        let nextSupp =
                            if nextHp <= 0 then
                                0.0f
                            else
                                Suppression.clamp01 (memberState.Suppression + suppDelta)
                        let nextPosture =
                            if nextHp > 0
                               && memberState.Posture <> RunningOffMap
                               && memberState.Posture <> FallingBack
                               && memberState.Posture <> Routing then
                                Engaging
                            else
                                memberState.Posture
                        let updatedMember =
                            { memberState with
                                Hp = nextHp
                                Cover = if nextHp <= 0 then None else memberState.Cover
                                Suppression = nextSupp
                                Awareness = if nextHp > 0 then 1.0f else memberState.Awareness
                                Posture = nextPosture
                                KnownThreatPosition =
                                    if nextHp > 0 then
                                        memberState.KnownThreatPosition |> Option.orElse (Some grenade.Origin)
                                    else
                                        memberState.KnownThreatPosition }
                        let eventsAfterDmg =
                            if appliedDmg > 0 then
                                ActorDamaged(patrolId, grenade.ThrowerId, appliedDmg, nextHp, memberState.Position) :: accEvents
                            else
                                accEvents
                        let finalEvents, finalLoot =
                            if downedNow then
                                let corpseNode =
                                    Logistics.createCorpseLootNodeForMember memberState.IsQrfMember patrolId memberState.Position
                                ActorDowned(patrolId, memberState.Position) :: eventsAfterDmg,
                                Map.add corpseNode.Id corpseNode accLoot
                            else
                                eventsAfterDmg, accLoot
                        Map.add patrolId updatedMember accPatrol, finalLoot, finalEvents)
            (Map.empty, lootNodes, eventsWithDet)

    let stepActiveGrenades
        (dt: float32)
        (sightlines: Map<ActorId * ActorId, SightlineSample>)
        (activeGrenades: ActiveGrenade list)
        (patrol: Map<ActorId, PatrolMemberState>)
        (lootNodes: Map<NodeId, LootNode>)
        (revEvents: SimEvent list)
        : ActiveGrenade list * Map<ActorId, PatrolMemberState> * Map<NodeId, LootNode> * SimEvent list =
        if dt <= 0.0f || List.isEmpty activeGrenades then
            activeGrenades, patrol, lootNodes, revEvents
        else
            let revRemaining, revDetonated =
                activeGrenades
                |> List.fold
                    (fun (rem, det) g ->
                        let nextRem = g.RemainingSeconds - dt
                        if nextRem <= 0.0f then
                            rem, { g with RemainingSeconds = 0.0f } :: det
                        else
                            { g with RemainingSeconds = nextRem } :: rem, det)
                    ([], [])
            let nextPatrol, nextLoot, nextRevEvents =
                revDetonated
                |> List.rev
                |> List.fold
                    (fun (accPatrol, accLoot, accEvents) g ->
                        applyDetonation sightlines accPatrol accLoot accEvents g)
                    (patrol, lootNodes, revEvents)
            List.rev revRemaining, nextPatrol, nextLoot, nextRevEvents
