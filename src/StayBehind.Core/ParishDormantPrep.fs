namespace StayBehind.Core

open System

/// Dormant prep tracking (quiet breaches, POI forward caches, dormant charges) and POI-scoped alert sweeps.
module ParishDormantPrep =
    let containsXZ (bounds: MapBounds) (pos: Vec3) : bool =
        let minX = MathF.Min(bounds.MinX, bounds.MaxX)
        let maxX = MathF.Max(bounds.MinX, bounds.MaxX)
        let minZ = MathF.Min(bounds.MinZ, bounds.MaxZ)
        let maxZ = MathF.Max(bounds.MinZ, bounds.MaxZ)
        pos.X >= minX && pos.X <= maxX && pos.Z >= minZ && pos.Z <= maxZ

    let resolvePoiForPosition (blueprint: ParishBlueprint) (pos: Vec3) : string option =
        (blueprint.RussianGarrison :: blueprint.Pois)
        |> List.tryFind (fun poi -> containsXZ poi.FootprintAabb pos)
        |> Option.map (fun poi -> poi.InstanceId)

    let resolvePoiForFixture
        (parish: ParishSectorState)
        (raidFixtures: Map<NodeId, TacticalFixture>)
        (fixtureId: NodeId)
        : string option =
        match ParishIds.trySplitNamespacedNodeId fixtureId with
        | Some(poiId, _) -> Some poiId
        | None ->
            match Map.tryFind fixtureId raidFixtures |> Option.bind (fun f -> resolvePoiForPosition parish.Blueprint f.Position) with
            | Some poiId -> Some poiId
            | None ->
                parish.SabotageGraph.DormantPrepByPoi
                |> Map.tryPick (fun poiId entries ->
                    if entries |> List.exists (fun e -> e.WorldNodeId = fixtureId) then Some poiId
                    else None)

    let private sweepFixtureStateForAlert (fstate: TacticalFixtureState) : TacticalFixtureState =
        match fstate with
        | TacticalFixtureState.Open -> TacticalFixtureState.Locked
        | TacticalFixtureState.DormantPe8
        | TacticalFixtureState.DormantThermite -> TacticalFixtureState.Intact
        | other -> other

    let foldDormantPrep
        (day: int)
        (parish: ParishSectorState)
        (raid: SimulationState)
        (incidentPois: Set<string>)
        (foldedFixtureStates: Map<NodeId, TacticalFixtureState>)
        (foldedFieldStashes: Map<NodeId, LootNode>)
        : Map<NodeId, TacticalFixtureState> * Map<NodeId, LootNode> * Map<string, DormantPrepEntry list> =
        let sweptFixtureStates =
            if Set.isEmpty incidentPois then
                foldedFixtureStates
            else
                foldedFixtureStates
                |> Map.map (fun nodeId fstate ->
                    match resolvePoiForFixture parish raid.TacticalFixtures nodeId with
                    | Some poiId when Set.contains poiId incidentPois -> sweepFixtureStateForAlert fstate
                    | _ -> fstate)

        let sweptFieldStashes =
            if Set.isEmpty incidentPois then
                foldedFieldStashes
            else
                foldedFieldStashes
                |> Map.filter (fun _ stashNode ->
                    match resolvePoiForPosition parish.Blueprint stashNode.Position with
                    | Some poiId -> not (Set.contains poiId incidentPois)
                    | None -> true)

        let priorNightByWorldId =
            parish.SabotageGraph.DormantPrepByPoi
            |> Map.fold
                (fun acc poiId entries ->
                    entries
                    |> List.fold (fun m e -> Map.add (poiId, e.WorldNodeId) e.PreparedNight m) acc)
                Map.empty

        let graphNodeByWorldId =
            parish.SabotageGraph.Nodes
            |> Map.fold
                (fun acc nodeId node ->
                    match node.WorldNodeId with
                    | Some worldId -> Map.add worldId nodeId acc
                    | None -> acc)
                Map.empty

        let makeEntry poiId prefix worldId : DormantPrepEntry =
            let sabNodeId =
                Map.tryFind worldId graphNodeByWorldId
                |> Option.defaultWith (fun () -> SabotageNodeId $"{prefix}:{NodeId.value worldId}")
            let preparedNight =
                Map.tryFind (poiId, worldId) priorNightByWorldId
                |> Option.defaultValue (max 1 day)
            { NodeId = sabNodeId
              WorldNodeId = worldId
              PoiInstanceId = poiId
              PreparedNight = preparedNight }

        let entries = ResizeArray<DormantPrepEntry>()

        for KeyValue(nodeId, fstate) in sweptFixtureStates do
            let prefixOpt =
                match fstate with
                | TacticalFixtureState.Open -> Some "dormant-breach"
                | TacticalFixtureState.DormantPe8
                | TacticalFixtureState.DormantThermite -> Some "dormant-charge"
                | _ -> None
            match prefixOpt with
            | Some prefix ->
                match resolvePoiForFixture parish raid.TacticalFixtures nodeId with
                | Some poiId -> entries.Add(makeEntry poiId prefix nodeId)
                | None -> ()
            | None -> ()

        for KeyValue(stashId, stashNode) in sweptFieldStashes do
            if not (List.isEmpty stashNode.Contents) then
                match resolvePoiForPosition parish.Blueprint stashNode.Position with
                | Some poiId -> entries.Add(makeEntry poiId "dormant-stash" stashId)
                | None -> ()

        let nextDormantPrepByPoi =
            entries
            |> Seq.groupBy (fun e -> e.PoiInstanceId)
            |> Seq.map (fun (poiId, grp) ->
                poiId, grp |> Seq.sortBy (fun e -> NodeId.value e.WorldNodeId) |> Seq.toList)
            |> Map.ofSeq

        sweptFixtureStates, sweptFieldStashes, nextDormantPrepByPoi
