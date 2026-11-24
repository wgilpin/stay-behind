namespace StayBehind.Core

open System

module SabotageGraphRuntime =
    let rec private hasBurnedAndAncestor
        (graph: SabotageGraphState)
        (visiting: Set<SabotageNodeId>)
        (nodeId: SabotageNodeId)
        : bool =
        if Set.contains nodeId visiting then
            false
        else
            match Map.tryFind nodeId graph.Nodes with
            | Some n when n.Status = SabotageNodeStatus.Burned -> true
            | Some _ ->
                let nextVisiting = Set.add nodeId visiting
                graph.Edges
                |> List.exists (fun e ->
                    e.ToId = nodeId
                    && e.GateKind = SabotageGateKind.AndGate
                    && hasBurnedAndAncestor graph nextVisiting e.FromId)
            | None -> false

    let private allAndPrerequisitesPrepared (graph: SabotageGraphState) (nodeId: SabotageNodeId) : bool =
        let andEdges =
            graph.Edges
            |> List.filter (fun e -> e.ToId = nodeId && e.GateKind = SabotageGateKind.AndGate)
        not (List.isEmpty andEdges)
        && not (hasBurnedAndAncestor graph Set.empty nodeId)
        && (andEdges
            |> List.forall (fun e ->
                match Map.tryFind e.FromId graph.Nodes with
                | Some src -> src.Status = SabotageNodeStatus.Prepared
                | None -> false))

    let openVectorIds (graph: SabotageGraphState) : Set<SabotageNodeId> =
        graph.Nodes
        |> Map.toSeq
        |> Seq.choose (fun (id, n) ->
            if n.Kind = SabotageNodeKind.HeadworksVector
               && n.Status <> SabotageNodeStatus.Burned
               && (n.Status = SabotageNodeStatus.Prepared || allAndPrerequisitesPrepared graph id) then
                Some id
            else
                None)
        |> Set.ofSeq

    let isHeadworksVulnerable (graph: SabotageGraphState) : bool =
        not (Set.isEmpty (openVectorIds graph))

    let projectRuntimeModifiers
        (blueprintOpt: ParishBlueprint option)
        (graph: SabotageGraphState)
        (sectorHardening: Map<string, SectorHardeningState>)
        : ParishRuntimeModifiers =
        let openVectors = openVectorIds graph
        let feederCut = Set.contains SystemicCouplingKind.FeederPowerCut graph.ActiveCouplings
        let activeFloodlightPois =
            if feederCut then
                Set.empty
            else
                sectorHardening
                |> Map.toSeq
                |> Seq.choose (fun (poiId, state) -> if state.FloodlightsActive then Some poiId else None)
                |> Set.ofSeq
        let activeFloodlightZones =
            match blueprintOpt with
            | Some blueprint when not (Set.isEmpty activeFloodlightPois) ->
                (blueprint.RussianGarrison :: blueprint.Pois)
                |> List.choose (fun poi ->
                    if Set.contains poi.InstanceId activeFloodlightPois then Some poi.FootprintAabb
                    else None)
            | _ -> []
        let currentNight = max 1 (graph.NightsElapsed + 1)
        let hardenedBuddyPois =
            sectorHardening
            |> Map.toSeq
            |> Seq.choose (fun (poiId, state) ->
                let readyForNight =
                    match state.LastIncidentNight with
                    | Some lastNight -> currentNight > lastNight
                    | None -> true
                if state.BuddyPairsEnabled && readyForNight then Some poiId else None)
            |> Set.ofSeq
        let activePickups =
            graph.Nodes
            |> Map.toSeq
            |> Seq.choose (fun (nodeId, node) ->
                match node.WorldNodeId with
                | Some worldId
                    when (node.Kind = SabotageNodeKind.IntelLead || node.Kind = SabotageNodeKind.PhysicalAccess)
                         && node.Status <> SabotageNodeStatus.Prepared
                         && node.Status <> SabotageNodeStatus.Burned ->
                    Some(worldId, nodeId)
                | _ -> None)
            |> Map.ofSeq
        let activeDormantPrepIds =
            graph.DormantPrepByPoi
            |> Map.toSeq
            |> Seq.collect snd
            |> Seq.map (fun entry -> entry.WorldNodeId)
            |> Set.ofSeq
        { IsHeadworksVulnerable = not (Set.isEmpty openVectors)
          OpenVectorIds = openVectors
          ActiveFloodlightPois = activeFloodlightPois
          ActiveFloodlightZones = activeFloodlightZones
          HardenedBuddyPois = hardenedBuddyPois
          VhfLureActiveTonight = graph.VhfLureArmedForNextSortie
          ActiveLeveragePickups = activePickups
          ActiveDormantPrepIds = activeDormantPrepIds }

    let private matchesSabotagedFixture (sabotagedFixtureIds: Set<NodeId>) (node: SabotageNode) : bool =
        let splitPoiLocal (id: NodeId) =
            match ParishIds.trySplitNamespacedNodeId id with
            | Some(poi, localId) -> Some poi, localId
            | None -> None, NodeId.value id
        match node.WorldNodeId with
        | None -> false
        | Some wId when Set.contains wId sabotagedFixtureIds -> true
        | Some wId ->
            let poiOpt, localId = splitPoiLocal wId
            sabotagedFixtureIds
            |> Set.exists (fun sid ->
                let sPoiOpt, sLocal = splitPoiLocal sid
                String.Equals(localId, sLocal, StringComparison.OrdinalIgnoreCase)
                && (poiOpt.IsNone || sPoiOpt.IsNone || String.Equals(poiOpt.Value, sPoiOpt.Value, StringComparison.OrdinalIgnoreCase)))

    let private isRadioOrCipherNodePrepared (nodes: Map<SabotageNodeId, SabotageNode>) : bool =
        let isPrepared idStr =
            match Map.tryFind (SabotageNodeId idStr) nodes with
            | Some n -> n.Status = SabotageNodeStatus.Prepared
            | None -> false
        isPrepared "intel-cipher-clue"
        || isPrepared "access-cipher-book"
        || isPrepared "sys-feeder-power"
        || isPrepared "sys-heavy-comms"

    let private isRoadsideRelaySabotaged (sabotagedFixtureIds: Set<NodeId>) : bool =
        sabotagedFixtureIds
        |> Set.exists (fun nodeId ->
            let localId =
                match ParishIds.trySplitNamespacedNodeId nodeId with
                | Some(_, localPart) -> localPart
                | None -> NodeId.value nodeId
            String.Equals(localId, Sabotage.RelayMastPe8FixtureId, StringComparison.OrdinalIgnoreCase)
            || String.Equals(localId, Sabotage.RelayRackThermiteFixtureId, StringComparison.OrdinalIgnoreCase)
            || String.Equals(localId, NodeId.value Logistics.CommsRelayNodeId, StringComparison.OrdinalIgnoreCase))

    let setVhfLureArmed (armed: bool) (graph: SabotageGraphState) : SabotageGraphState =
        if graph.VhfLureAvailable && not graph.VhfLureConsumed then
            if graph.VhfLureArmedForNextSortie = armed then graph
            else { graph with VhfLureArmedForNextSortie = armed }
        elif not graph.VhfLureArmedForNextSortie then
            graph
        else
            { graph with VhfLureArmedForNextSortie = false }

    let consumeVhfLureIfActive (wasActiveTonight: bool) (graph: SabotageGraphState) : SabotageGraphState =
        if wasActiveTonight || graph.VhfLureArmedForNextSortie then
            { graph with
                VhfLureAvailable = false
                VhfLureArmedForNextSortie = false
                VhfLureConsumed = true }
        else
            graph

    let applyRaidOutcome
        (collectedLeverageNodeIds: Set<SabotageNodeId>)
        (sabotagedFixtureIds: Set<NodeId>)
        (headworksDestroyed: bool)
        (graph: SabotageGraphState)
        : SabotageGraphState =
        let afterDirectPreparation =
            graph.Nodes
            |> Map.map (fun id node ->
                if node.Status = SabotageNodeStatus.Burned then
                    node
                elif node.Kind = SabotageNodeKind.CrownJewel then
                    if headworksDestroyed then { node with Status = SabotageNodeStatus.Prepared } else node
                elif node.Kind = SabotageNodeKind.HeadworksVector then
                    node
                elif Set.contains id collectedLeverageNodeIds || matchesSabotagedFixture sabotagedFixtureIds node then
                    { node with Status = SabotageNodeStatus.Prepared }
                else
                    node)

        let verifiedByUpstream =
            graph.Edges
            |> List.fold
                (fun (acc: Map<SabotageNodeId, SabotageNode>) edge ->
                    match Map.tryFind edge.FromId acc, Map.tryFind edge.ToId acc with
                    | Some src, Some dst
                        when src.Status = SabotageNodeStatus.Prepared
                             && (dst.Status = SabotageNodeStatus.Hidden || dst.Status = SabotageNodeStatus.Rumoured) ->
                        Map.add edge.ToId { dst with Status = SabotageNodeStatus.Verified } acc
                    | _ -> acc)
                afterDirectPreparation

        let tempGraph = { graph with Nodes = verifiedByUpstream }
        let finalNodes =
            verifiedByUpstream
            |> Map.map (fun id node ->
                if node.Kind = SabotageNodeKind.HeadworksVector
                   && node.Status <> SabotageNodeStatus.Burned
                   && allAndPrerequisitesPrepared tempGraph id then
                    { node with Status = SabotageNodeStatus.Prepared }
                else
                    node)

        let isNodePrepared (idStr: string) =
            match Map.tryFind (SabotageNodeId idStr) finalNodes with
            | Some n -> n.Status = SabotageNodeStatus.Prepared
            | None -> false

        let feederPowerCut = isNodePrepared "sys-feeder-power"
        let fuelLineDisrupted = isNodePrepared "sys-motor-fuel"
        let dieselLouvresOpen =
            isNodePrepared "vec-diesel-exhaust"
            || (feederPowerCut && fuelLineDisrupted)

        let activeCouplings =
            [ if feederPowerCut then yield SystemicCouplingKind.FeederPowerCut
              if fuelLineDisrupted then yield SystemicCouplingKind.FuelLineDisrupted
              if dieselLouvresOpen then yield SystemicCouplingKind.DieselLouvresOpen ]
            |> Set.ofList

        let radioCipherUnlocked =
            isRadioOrCipherNodePrepared finalNodes
            || isRoadsideRelaySabotaged sabotagedFixtureIds
        let nextVhfAvailable =
            not graph.VhfLureConsumed && (graph.VhfLureAvailable || radioCipherUnlocked)

        { graph with
            Nodes = finalNodes
            ActiveCouplings = activeCouplings
            VhfLureAvailable = nextVhfAvailable }
