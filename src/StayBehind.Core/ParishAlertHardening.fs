namespace StayBehind.Core

open System

/// Pure per-POI alert-hardening fold and compromised stealth lead burning.
module ParishAlertHardening =
    let MaxHardeningLevel = 2
    let private BuddyOffsetXZ = Vec3.create 1.8f 0.0f 1.2f

    let resolveAlertedPoiPrefixesForSortie (raid: SimulationState) : Set<string> option =
        let alarmSounded =
            raid.QrfWaveState <> Dormant
            || raid.QrfRemainingSeconds.IsSome
            || raid.QrfWaveCount > 0
        if not alarmSounded then
            None
        else
            let prefixedPatrol =
                raid.Patrol
                |> Map.toList
                |> List.choose (fun (id, m) ->
                    if m.IsQrfMember then
                        None
                    else
                        ParishIds.tryInstancePrefix (ActorId.value id)
                        |> Option.map (fun prefix -> prefix, m))
            let alertedPrefixes =
                prefixedPatrol
                |> List.choose (fun (prefix, m) ->
                    if m.Hp <= 0 || m.Awareness >= 1.0f || m.Posture = Engaging || m.AlarmPhase <> NoAlarm then
                        Some prefix
                    else
                        None)
                |> Set.ofList
            match raid.QrfDispatchOrigin with
            | Some origin ->
                let nearestPrefix =
                    prefixedPatrol
                    |> List.sortBy (fun (_, m) -> Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ origin))
                    |> List.tryHead
                    |> Option.map fst
                match nearestPrefix with
                | Some prefix -> Some(Set.singleton prefix)
                | None -> Some alertedPrefixes
            | None ->
                Some alertedPrefixes

    let newlyBlastedPoiPrefixes
        (parish: ParishSectorState)
        (raid: SimulationState)
        (foldedFixtureStates: Map<NodeId, TacticalFixtureState>)
        : Set<string> =
        let isNewlyBlasted id =
            let inFolded = Map.tryFind id foldedFixtureStates = Some TacticalFixtureState.DestroyedBlast
            let inRaid =
                match Map.tryFind id raid.TacticalFixtures with
                | Some f -> match f.State with TacticalFixtureState.DestroyedBlast | TacticalFixtureState.DelayArmed _ -> true | _ -> false
                | None -> false
            (inFolded || inRaid) && Map.tryFind id parish.FixtureStates <> Some TacticalFixtureState.DestroyedBlast
        Seq.append (Map.keys raid.TacticalFixtures) (Map.keys foldedFixtureStates)
        |> Seq.distinct
        |> Seq.choose (fun id -> if isNewlyBlasted id then ParishIds.trySplitNamespacedNodeId id |> Option.map fst else None)
        |> Set.ofSeq

    let expandBuddyPairSpawns
        (hardenedBuddyPois: Set<string>)
        (maxTotalSpawns: int)
        (baseSpawns: PatrolSpawnConfig list)
        : PatrolSpawnConfig list =
        let cappedTotal = max 0 maxTotalSpawns
        let cappedBase = baseSpawns |> List.truncate cappedTotal
        if Set.isEmpty hardenedBuddyPois || cappedBase.Length >= cappedTotal then
            cappedBase
        else
            let mutable budget = cappedTotal - cappedBase.Length
            let mutable seenIds = cappedBase |> List.map (fun s -> s.Id) |> Set.ofList
            let result = ResizeArray<PatrolSpawnConfig>(cappedTotal)
            for spawn in cappedBase do
                result.Add(spawn)
                if budget > 0 then
                    match ParishIds.tryInstancePrefix (ActorId.value spawn.Id) with
                    | Some poiId when Set.contains poiId hardenedBuddyPois ->
                        let buddyId = ActorId $"{ActorId.value spawn.Id}-buddy"
                        if not (Set.contains buddyId seenIds) then
                            let shiftPos (p: Vec3) =
                                MapBounds.clampXZ ParishGenerator.ParishBounds (Vec3.add p BuddyOffsetXZ)
                            let buddyPos = shiftPos spawn.SpawnPosition
                            let buddyWaypoints =
                                if List.isEmpty spawn.Waypoints then [ buddyPos ]
                                else spawn.Waypoints |> List.map shiftPos
                            result.Add(
                                { Id = buddyId
                                  SpawnPosition = buddyPos
                                  Waypoints = buddyWaypoints })
                            seenIds <- Set.add buddyId seenIds
                            budget <- budget - 1
                    | _ -> ()
            Seq.toList result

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
            newlyBlastedPoiPrefixes parish raid foldedFixtureStates

        let alarmPois =
            match resolveAlertedPoiPrefixesForSortie raid with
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
