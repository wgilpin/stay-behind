namespace StayBehind.Core

open System

/// Pure per-POI alert-hardening fold and compromised stealth lead burning.
module ParishAlertHardening =
    let MaxHardeningLevel = 2

    let incidentPoisForRaid
        (parish: ParishSectorState)
        (raid: SimulationState)
        (foldedFixtureStates: Map<NodeId, TacticalFixtureState>)
        : Set<string> =
        let deadSentryPois =
            raid.Patrol
            |> Map.toSeq
            |> Seq.choose (fun (id, m) ->
                if not m.IsQrfMember && m.Hp <= 0 then
                    ParishIds.tryInstancePrefix (ActorId.value id)
                else
                    None)
            |> Set.ofSeq

        let blastedFixturePois =
            ParishGarrison.newlyBlastedPoiPrefixes parish raid foldedFixtureStates

        let alarmPois =
            match ParishGarrison.resolveAlertedPoiPrefixesForSortie raid with
            | Some prefixes when not (Set.isEmpty prefixes) -> prefixes
            | Some _ ->
                match raid.QrfDispatchOrigin with
                | Some origin ->
                    let allPois = parish.Blueprint.RussianGarrison :: parish.Blueprint.Pois
                    allPois
                    |> List.sortBy (fun p -> Vec3.distance (Vec3.flattenXZ p.Origin) (Vec3.flattenXZ origin))
                    |> List.tryHead
                    |> Option.map (fun p -> Set.singleton p.InstanceId)
                    |> Option.defaultValue Set.empty
                | None -> Set.empty
            | None -> Set.empty

        Set.unionMany [ deadSentryPois; blastedFixturePois; alarmPois ]

    let foldIncidents
        (day: int)
        (parish: ParishSectorState)
        (raid: SimulationState)
        (foldedFixtureStates: Map<NodeId, TacticalFixtureState>)
        (isUntouchedScrub: bool)
        : Map<string, SectorHardeningState> =
        if raid.Outcome = InProgress || isUntouchedScrub then
            parish.SectorHardening
        else
            let incidentPois = incidentPoisForRaid parish raid foldedFixtureStates
            if Set.isEmpty incidentPois then
                parish.SectorHardening
            else
                incidentPois
                |> Set.fold
                    (fun acc poiId ->
                        let current =
                            Map.tryFind poiId acc
                            |> Option.defaultValue SectorHardeningState.baseline
                        let nextState =
                            { HardeningLevel = min MaxHardeningLevel (max 0 current.HardeningLevel + 1)
                              FloodlightsActive = true
                              BuddyPairsEnabled = true
                              LastIncidentNight = Some day }
                        Map.add poiId nextState acc)
                    parish.SectorHardening

    let private isBurnableStealthLead (node: SabotageNode) : bool =
        node.IsBurnable
        && (node.Kind = SabotageNodeKind.IntelLead || node.Kind = SabotageNodeKind.PhysicalAccess)
        && node.Status <> SabotageNodeStatus.Prepared
        && node.Status <> SabotageNodeStatus.Burned

    let burnCompromisedLeads
        (sectorHardening: Map<string, SectorHardeningState>)
        (graph: SabotageGraphState)
        : SabotageGraphState =
        let lockedDownPois =
            sectorHardening
            |> Map.toSeq
            |> Seq.choose (fun (poiId, state) ->
                if state.HardeningLevel >= MaxHardeningLevel then Some poiId else None)
            |> Set.ofSeq

        if Set.isEmpty lockedDownPois then
            graph
        else
            let candidateIds =
                graph.Nodes
                |> Map.toList
                |> List.choose (fun (id, node) ->
                    match node.PoiInstanceId with
                    | Some poiId when Set.contains poiId lockedDownPois && isBurnableStealthLead node -> Some id
                    | _ -> None)

            candidateIds
            |> List.fold
                (fun accGraph nodeId ->
                    match Map.tryFind nodeId accGraph.Nodes with
                    | Some node ->
                        let trialGraph =
                            { accGraph with
                                Nodes = Map.add nodeId { node with Status = SabotageNodeStatus.Burned } accGraph.Nodes }
                        if SabotageGraph.isGraphSolvable trialGraph then
                            trialGraph
                        else
                            accGraph
                    | None -> accGraph)
                graph
