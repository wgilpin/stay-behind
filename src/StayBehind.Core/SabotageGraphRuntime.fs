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
        (graph: SabotageGraphState)
        (_sectorHardening: Map<string, SectorHardeningState>)
        : ParishRuntimeModifiers =
        let openVectors = openVectorIds graph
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
        { IsHeadworksVulnerable = not (Set.isEmpty openVectors)
          OpenVectorIds = openVectors
          ActiveFloodlightPois = Set.empty
          HardenedBuddyPois = Set.empty
          VhfLureActiveTonight = graph.VhfLureArmedForNextSortie
          ActiveLeveragePickups = activePickups }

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

        { graph with Nodes = finalNodes }
