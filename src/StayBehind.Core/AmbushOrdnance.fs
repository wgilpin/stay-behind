namespace StayBehind.Core

open System

module AmbushOrdnance =
    let SmokeMaxThrowRangeMeters = 16.0f
    let SmokeFuseSeconds = 1.0f
    let SmokeCloudRadiusMeters = 5.5f
    let SmokeCloudLifetimeSeconds = 14.0f

    let private isLive (cloud: ActiveSmokeCloud) : bool = cloud.FuseRemainingSeconds <= 0.0f

    let tryThrowSmoke
        (actorId: ActorId)
        (targetPos: Vec3)
        (soldiers: Map<ActorId, SoldierState>)
        (clouds: ActiveSmokeCloud list)
        (nextCloudId: int)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * ActiveSmokeCloud list * int * SimEvent list =
        match Map.tryFind actorId soldiers with
        | Some soldier when soldier.Hp > 0 && soldier.Loadout.SmokeGrenades > 0 ->
            let flatTarget = Vec3.flattenXZ targetPos
            let throwDist = Vec3.distance (Vec3.flattenXZ soldier.Position) flatTarget
            if throwDist > SmokeMaxThrowRangeMeters + 1e-3f then
                soldiers, clouds, nextCloudId, revEvents
            else
                let updated =
                    { soldier with
                        Loadout = { soldier.Loadout with SmokeGrenades = soldier.Loadout.SmokeGrenades - 1 }
                        ActiveOrder = Hold
                        ActiveInteraction = None
                        IsSprinting = false }
                let cloud : ActiveSmokeCloud =
                    { Id = nextCloudId
                      ThrowerId = actorId
                      Center = flatTarget
                      Radius = SmokeCloudRadiusMeters
                      FuseRemainingSeconds = SmokeFuseSeconds
                      RemainingSeconds = SmokeCloudLifetimeSeconds
                      TotalSeconds = SmokeCloudLifetimeSeconds }
                Map.add actorId updated soldiers,
                clouds @ [ cloud ],
                nextCloudId + 1,
                SmokeThrown(nextCloudId, actorId, soldier.Position, flatTarget) :: revEvents
        | _ -> soldiers, clouds, nextCloudId, revEvents

    /// Applies positioned kit commands (`UseKitItemAt`) in order; unknown keys are ignored.
    let applyPositionedKitCommands
        (commands: PlayerCommand list)
        (soldiers: Map<ActorId, SoldierState>)
        (clouds: ActiveSmokeCloud list)
        (nextCloudId: int)
        (revEvents: SimEvent list)
        : Map<ActorId, SoldierState> * ActiveSmokeCloud list * int * SimEvent list =
        commands
        |> List.fold
            (fun (s, c, id, ev) command ->
                match command with
                | UseKitItemAt(actorId, itemKey, target) when Loadout.isSmokeKitKey itemKey ->
                    tryThrowSmoke actorId target s c id ev
                | _ -> s, c, id, ev)
            (soldiers, clouds, nextCloudId, revEvents)

    let stepSmokeClouds
        (dt: float32)
        (clouds: ActiveSmokeCloud list)
        (revEvents: SimEvent list)
        : ActiveSmokeCloud list * SimEvent list =
        if dt <= 0.0f || List.isEmpty clouds then
            clouds, revEvents
        else
            let revKept, events =
                clouds
                |> List.fold
                    (fun (kept, ev) cloud ->
                        if cloud.FuseRemainingSeconds > 0.0f then
                            { cloud with FuseRemainingSeconds = max 0.0f (cloud.FuseRemainingSeconds - dt) } :: kept, ev
                        else
                            let remaining = cloud.RemainingSeconds - dt
                            if remaining <= 0.0f then
                                kept, SmokeDissipated(cloud.Id, cloud.Center) :: ev
                            else
                                { cloud with RemainingSeconds = remaining } :: kept, ev)
                    ([], revEvents)
            List.rev revKept, events

    /// True when the XZ segment a-b passes within `radius` of `center`.
    let segmentCrossesCloud (a: Vec3) (b: Vec3) (center: Vec3) (radius: float32) : bool =
        let ax, az = a.X, a.Z
        let dx, dz = b.X - a.X, b.Z - a.Z
        let lenSq = dx * dx + dz * dz
        let t =
            if lenSq < 1e-9f then 0.0f
            else Math.Clamp(((center.X - ax) * dx + (center.Z - az) * dz) / lenSq, 0.0f, 1.0f)
        let px, pz = ax + t * dx, az + t * dz
        let ex, ez = center.X - px, center.Z - pz
        ex * ex + ez * ez <= radius * radius

    let private resolvePosition (state: SimulationState) (id: ActorId) : Vec3 option =
        match Map.tryFind id state.Soldiers with
        | Some s -> Some s.Position
        | None ->
            match Map.tryFind id state.Patrol with
            | Some m -> Some m.Position
            | None ->
                let raw = ActorId.value id
                if raw = SimulationPresets.DroneObserverId then
                    state.Drone |> Option.map (fun d -> d.Position)
                else
                    Map.tryFind (NodeId raw) state.LootNodes |> Option.map (fun n -> n.Position)
                    |> Option.orElse (Map.tryFind (NodeId raw) state.TacticalFixtures |> Option.map (fun f -> f.Position))

    /// Marks every sightline whose segment crosses a live cloud as no-LOS.
    let maskSightlines (state: SimulationState) (sensors: SensorSnapshot) : SensorSnapshot =
        let live = state.ActiveSmokeClouds |> List.filter isLive
        if List.isEmpty live then
            sensors
        else
            let masked =
                sensors.Sightlines
                |> Map.map (fun (a, b) sample ->
                    if not sample.HasLineOfSight then
                        sample
                    else
                        match resolvePosition state a, resolvePosition state b with
                        | Some pa, Some pb when live |> List.exists (fun c -> segmentCrossesCloud pa pb c.Center c.Radius) ->
                            { sample with HasLineOfSight = false }
                        | _ -> sample)
            { sensors with Sightlines = masked }
