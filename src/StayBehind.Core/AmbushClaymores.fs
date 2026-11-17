namespace StayBehind.Core

open System

/// Claymore emplacement, arming, tripwire/clacker triggers and 60-degree cone resolution.
/// Runs ahead of the main step so its events reach the QRF trigger scan like a frag detonation.
module AmbushClaymores =
    let EmplaceRangeMeters = 3.0f
    let ArmingSeconds = 1.5f
    let TripwireRadiusMeters = 5.0f
    let KillRadiusMeters = 8.0f
    let WoundRadiusMeters = 14.0f
    let ArcHalfAngleDegrees = 30.0f
    let WoundDamage = 60

    let private defaultFacing : Vec3 = Vec3.create 0.0f 0.0f 1.0f

    let private emplaceOne
        (actorId: ActorId)
        (mode: ClaymoreTriggerMode)
        (target: Vec3)
        (aimFacing: Vec3 option)
        (soldiers: Map<ActorId, SoldierState>)
        (mines: EmplacedClaymore list)
        (nextId: int)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * EmplacedClaymore list * int * SimEvent list =
        match Map.tryFind actorId soldiers with
        | Some soldier when soldier.Hp > 0 && soldier.Loadout.ClaymoreMines > 0 ->
            let flatTarget = Vec3.flattenXZ target
            let offset = Vec3.sub flatTarget (Vec3.flattenXZ soldier.Position)
            if Vec3.length offset > EmplaceRangeMeters + 1e-3f then
                soldiers, mines, nextId, revEvents
            else
                let fallback = if Vec3.length offset < 1e-4f then defaultFacing else Vec3.normalize offset
                let facing =
                    match aimFacing |> Option.map Vec3.flattenXZ with
                    | Some f when Vec3.length f >= 1e-4f -> Vec3.normalize f
                    | _ -> fallback
                let mine : EmplacedClaymore =
                    { Id = nextId
                      OwnerId = actorId
                      Position = flatTarget
                      Facing = facing
                      Mode = mode
                      ArmingRemainingSeconds = ArmingSeconds }
                let updated =
                    { soldier with
                        Loadout = { soldier.Loadout with ClaymoreMines = soldier.Loadout.ClaymoreMines - 1 }
                        ActiveOrder = Hold
                        ActiveInteraction = None
                        IsSprinting = false }
                Map.add actorId updated soldiers,
                mines @ [ mine ],
                nextId + 1,
                ClaymoreEmplaced(nextId, actorId, flatTarget, facing, mode) :: revEvents
        | _ -> soldiers, mines, nextId, revEvents

    /// True when `point` lies inside the forward arc of a mine at `origin` facing `facing`.
    let isInArc (origin: Vec3) (facing: Vec3) (point: Vec3) : bool =
        let offset = Vec3.sub (Vec3.flattenXZ point) (Vec3.flattenXZ origin)
        let len = Vec3.length offset
        if len < 1e-4f then
            true
        else
            let cosAngle = Vec3.dot (Vec3.normalize offset) (Vec3.normalize facing)
            cosAngle >= MathF.Cos(ArcHalfAngleDegrees * MathF.PI / 180.0f) - 1e-4f

    let private pinnedSuppression = 1.0f

    /// Outcome for one actor: `None` if untouched, else the new HP and whether it was downed now.
    let private resolveActor (mine: EmplacedClaymore) (position: Vec3) (hp: int) : (int * int * bool) option =
        if hp <= 0 then
            None
        else
            let dist = Vec3.distance mine.Position (Vec3.flattenXZ position)
            if dist > WoundRadiusMeters || not (isInArc mine.Position mine.Facing position) then
                None
            else
                let damage = if dist <= KillRadiusMeters then hp else WoundDamage
                Some(Combat.applyDamage hp damage)

    let private detonate
        (mine: EmplacedClaymore)
        (soldiers: Map<ActorId, SoldierState>)
        (patrol: Map<ActorId, PatrolMemberState>)
        (lootNodes: Map<NodeId, LootNode>)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * Map<ActorId, PatrolMemberState> * Map<NodeId, LootNode> * SimEvent list =
        let withDet = ClaymoreDetonated(mine.Id, mine.OwnerId, mine.Position) :: revEvents

        let nextSoldiers, eventsAfterSoldiers =
            soldiers
            |> Map.fold
                (fun (acc, ev) id s ->
                    match resolveActor mine s.Position s.Hp with
                    | None -> Map.add id s acc, ev
                    | Some(nextHp, applied, downed) ->
                        let updated =
                            { s with
                                Hp = nextHp
                                Suppression = if nextHp <= 0 then 0.0f else pinnedSuppression
                                IsSprinting = if nextHp <= 0 then false else s.IsSprinting
                                ActiveOrder = if nextHp <= 0 then Hold else s.ActiveOrder
                                ActiveInteraction = if applied > 0 then None else s.ActiveInteraction
                                Cover = if nextHp <= 0 then None else s.Cover }
                        let ev1 = ActorDamaged(id, mine.OwnerId, applied, nextHp, s.Position) :: ev
                        let ev2 = if downed then ActorDowned(id, s.Position) :: ev1 else ev1
                        Map.add id updated acc, ev2)
                (Map.empty, withDet)

        let nextPatrol, nextLoot, eventsAfterPatrol =
            patrol
            |> Map.fold
                (fun (acc, loot, ev) id m ->
                    if m.Posture = EscapedOffMap then
                        Map.add id m acc, loot, ev
                    else
                        match resolveActor mine m.Position m.Hp with
                        | None -> Map.add id m acc, loot, ev
                        | Some(nextHp, applied, downed) ->
                            let updated =
                                { m with
                                    Hp = nextHp
                                    Cover = if nextHp <= 0 then None else m.Cover
                                    Suppression = if nextHp <= 0 then 0.0f else pinnedSuppression
                                    Awareness = if nextHp > 0 then 1.0f else m.Awareness
                                    Posture =
                                        if nextHp > 0 && m.Posture <> RunningOffMap && m.Posture <> FallingBack && m.Posture <> Routing then
                                            Engaging
                                        else
                                            m.Posture
                                    KnownThreatPosition =
                                        if nextHp > 0 then
                                            m.KnownThreatPosition |> Option.orElse (Some mine.Position)
                                        else
                                            m.KnownThreatPosition }
                            let ev1 = ActorDamaged(id, mine.OwnerId, applied, nextHp, m.Position) :: ev
                            if downed then
                                let corpse = Logistics.createCorpseLootNodeForMember m.IsQrfMember id m.Position
                                Map.add id updated acc, Map.add corpse.Id corpse loot, ActorDowned(id, m.Position) :: ev1
                            else
                                Map.add id updated acc, loot, ev1)
                (Map.empty, lootNodes, eventsAfterSoldiers)

        nextSoldiers, nextPatrol, nextLoot, eventsAfterPatrol

    let private isArmed (mine: EmplacedClaymore) : bool = mine.ArmingRemainingSeconds <= 0.0f

    let private isHostileInTripwire (patrol: Map<ActorId, PatrolMemberState>) (mine: EmplacedClaymore) : bool =
        patrol
        |> Map.exists (fun _ m ->
            m.Hp > 0
            && m.Posture <> EscapedOffMap
            && Vec3.distance mine.Position (Vec3.flattenXZ m.Position) <= TripwireRadiusMeters)

    /// Emplaces mines, fires clackers, ticks arming, fires tripwires. Returns reversed events.
    let step
        (state: SimulationState)
        (commands: PlayerCommand list)
        (dt: float32)
        : SimulationState * SimEvent list =
        let hasMines = not (List.isEmpty state.EmplacedClaymores)
        let hasCommands =
            commands
            |> List.exists (function
                | UseKitItemAimed(_, key, _, _)
                | UseKitItemAt(_, key, _) -> Loadout.isClaymoreTripwireKitKey key || Loadout.isClaymoreCommandKitKey key
                | UseKitItem(_, key) -> Loadout.isClaymoreDetonateKitKey key
                | _ -> false)
        if not hasMines && not hasCommands then
            state, []
        else
            // 1. Arming countdown for existing mines (new mines start a full countdown).
            let ticked =
                if dt <= 0.0f then
                    state.EmplacedClaymores
                else
                    state.EmplacedClaymores
                    |> List.map (fun m -> { m with ArmingRemainingSeconds = max 0.0f (m.ArmingRemainingSeconds - dt) })

            // 2. Emplace commands and clackers, in command order.
            let soldiers, mines, nextId, revEvents, clackedOwners =
                commands
                |> List.fold
                    (fun (s, m, id, ev, owners) command ->
                        match command with
                        | UseKitItemAt(actorId, key, target) when Loadout.isClaymoreTripwireKitKey key ->
                            let s2, m2, id2, ev2 = emplaceOne actorId ClaymoreTriggerMode.Tripwire target None s m id ev
                            s2, m2, id2, ev2, owners
                        | UseKitItemAt(actorId, key, target) when Loadout.isClaymoreCommandKitKey key ->
                            let s2, m2, id2, ev2 = emplaceOne actorId ClaymoreTriggerMode.Command target None s m id ev
                            s2, m2, id2, ev2, owners
                        | UseKitItemAimed(actorId, key, target, facing) when Loadout.isClaymoreTripwireKitKey key ->
                            let s2, m2, id2, ev2 = emplaceOne actorId ClaymoreTriggerMode.Tripwire target (Some facing) s m id ev
                            s2, m2, id2, ev2, owners
                        | UseKitItemAimed(actorId, key, target, facing) when Loadout.isClaymoreCommandKitKey key ->
                            let s2, m2, id2, ev2 = emplaceOne actorId ClaymoreTriggerMode.Command target (Some facing) s m id ev
                            s2, m2, id2, ev2, owners
                        | UseKitItem(actorId, key) when Loadout.isClaymoreDetonateKitKey key ->
                            match Map.tryFind actorId s with
                            | Some owner when owner.Hp > 0 -> s, m, id, ev, actorId :: owners
                            | _ -> s, m, id, ev, owners
                        | _ -> s, m, id, ev, owners)
                    (state.Soldiers, ticked, state.NextClaymoreId, [], [])

            // 3. Triggers: owner clackers for armed command mines, hostiles for armed tripwires.
            let firing, kept =
                mines
                |> List.partition (fun m ->
                    isArmed m
                    && (match m.Mode with
                        | ClaymoreTriggerMode.Command -> List.contains m.OwnerId clackedOwners
                        | _ -> isHostileInTripwire state.Patrol m))

            // 4. Resolve each detonation against the current actors.
            let soldiersAfter, patrolAfter, lootAfter, eventsAfter =
                firing
                |> List.fold
                    (fun (s, p, l, ev) mine -> detonate mine s p l ev)
                    (soldiers, state.Patrol, state.LootNodes, revEvents)

            { state with
                Soldiers = soldiersAfter
                Patrol = patrolAfter
                LootNodes = lootAfter
                EmplacedClaymores = kept
                NextClaymoreId = nextId },
            eventsAfter
