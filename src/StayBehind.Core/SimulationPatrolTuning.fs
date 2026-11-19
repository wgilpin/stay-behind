namespace StayBehind.Core

module internal SimulationPatrolTuning =
    let DefaultPatrolFacing = Vec3.create 0.0f 0.0f 1.0f

    let directionXZ (fromPos: Vec3) (toPos: Vec3) (fallback: Vec3) : Vec3 =
        let delta = Vec3.flattenXZ (Vec3.sub toPos fromPos)
        if Vec3.lengthSq delta > 1e-6f then
            Vec3.normalize delta
        else
            let flatFallback = Vec3.flattenXZ fallback
            if Vec3.lengthSq flatFallback > 1e-6f then Vec3.normalize flatFallback else DefaultPatrolFacing

    let private basePatrolId (actorId: ActorId) : string =
        let idStr = ActorId.value actorId
        let colonIdx = idStr.LastIndexOf(':')
        if colonIdx >= 0 && colonIdx + 1 < idStr.Length then
            idStr.Substring(colonIdx + 1)
        else
            idStr

    let private tryCampfirePositionForWarmer
        (arrivalRadius: float32)
        (patrolGoal: PatrolGoalKind)
        (campfirePositionOpt: Vec3 option)
        (actorId: ActorId)
        (memberState: PatrolMemberState)
        : Vec3 option =
        match patrolGoal, campfirePositionOpt with
        | PatrolGoalKind.Bivouac, Some campfirePos ->
            let baseId = basePatrolId actorId
            let isWarmerSlot = baseId = "patrol-1" || baseId = "patrol-2" || baseId = "patrol-3"
            let nearCampfire =
                Vec3.distance (Vec3.flattenXZ memberState.Position) (Vec3.flattenXZ campfirePos) <= 8.0f
            let stationaryWaypoints =
                memberState.Waypoints
                |> List.forall (fun wp ->
                    Vec3.distance (Vec3.flattenXZ wp) (Vec3.flattenXZ memberState.Position) <= max 0.35f arrivalRadius)
            if isWarmerSlot && nearCampfire && stationaryWaypoints then
                Some campfirePos
            else
                None
        | _ -> None

    /// Applies patrol-goal-specific post discipline: Bivouac holds both campfire warmers and outer sentries stationary at PostAnchor.
    let tunePatrolForGoal
        (arrivalRadius: float32)
        (patrolGoal: PatrolGoalKind)
        (campfirePositionOpt: Vec3 option)
        (patrolHp: int)
        (patrol: Map<ActorId, PatrolMemberState>)
        : Map<ActorId, PatrolMemberState> =
        let safeHp = max 1 patrolHp
        patrol
        |> Map.map (fun actorId memberState ->
            match tryCampfirePositionForWarmer arrivalRadius patrolGoal campfirePositionOpt actorId memberState with
            | Some campfirePos ->
                let restStance =
                    if basePatrolId actorId = "patrol-3" then
                        SoldierStance.Standing
                    else
                        SoldierStance.Kneeling
                let facing = directionXZ memberState.Position campfirePos memberState.Facing
                { memberState with
                    Hp = safeHp
                    IsCampfireWarmer = true
                    RestStance = restStance
                    Stance = restStance
                    Facing = facing
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = None }
            | None when patrolGoal = PatrolGoalKind.Bivouac ->
                { memberState with
                    Hp = safeHp
                    IsCampfireWarmer = false
                    RestStance = SoldierStance.Standing
                    Stance = SoldierStance.Standing
                    DwellRemainingSeconds = 0.0f
                    MoveTarget = None }
            | None ->
                { memberState with Hp = safeHp })
