namespace StayBehind.Core

open System

/// Parish-specific raid hydration and post-raid folding extracted from OperationRaidFold (ISS-16).
module ParishFold =
    let isFieldStashId (nodeId: NodeId) : bool =
        (NodeId.value nodeId).StartsWith("field-stash-", StringComparison.Ordinal)

    let private nextFieldStashId (day: int) (existing: Map<NodeId, LootNode>) : NodeId =
        let rec loop n =
            let candidate = NodeId $"field-stash-d{day}-{n}"
            if Map.containsKey candidate existing then loop (n + 1) else candidate
        loop 1

    let hydrateLootNodes
        (parish: ParishSectorState)
        (mapDef: RaidMapDefinition)
        : Map<NodeId, LootNode> =
        let boundContainers =
            parish.PersistentContainers
            |> Map.toSeq
            |> Seq.choose (fun (nodeId, node) ->
                match Map.tryFind nodeId mapDef.LootAnchors with
                | Some anchorPos -> Some(nodeId, { node with Position = anchorPos })
                | None -> None)
            |> Map.ofSeq

        let withStashes =
            parish.FieldStashes
            |> Map.fold
                (fun acc stashId stashNode ->
                    if List.isEmpty stashNode.Contents then acc
                    else Map.add stashId stashNode acc)
                boundContainers

        match mapDef.CommsRelayAnchor with
        | Some relayPos ->
            let relayNode = { Logistics.createCommsRelayNode () with Position = relayPos }
            Map.add Logistics.CommsRelayNodeId relayNode withStashes
        | None -> withStashes

    let hydrateTacticalFixtures
        (parish: ParishSectorState)
        (mapFixtures: Map<NodeId, TacticalFixture>)
        : Map<NodeId, TacticalFixture> =
        mapFixtures
        |> Map.map (fun nodeId fixture ->
            match Map.tryFind nodeId parish.FixtureStates with
            | Some persistedState -> { fixture with State = persistedState }
            | None -> fixture)

    let postBlastAlertBonus (raid: SimulationState) : int =
        let hasArmedPe8 =
            raid.TacticalFixtures
            |> Map.exists (fun _ f ->
                match f.State with
                | DelayArmed _ -> true
                | _ -> false)
        if hasArmedPe8 then Sabotage.PostBlastAlertBonus else 0

    let private persistedFixtureState (resolveArmed: bool) (fixture: TacticalFixture) : TacticalFixtureState option =
        match fixture.State with
        | TacticalFixtureState.Open -> Some TacticalFixtureState.Open
        | TacticalFixtureState.DormantPe8 -> Some TacticalFixtureState.DormantPe8
        | TacticalFixtureState.DormantThermite -> Some TacticalFixtureState.DormantThermite
        | TacticalFixtureState.DestroyedSilent -> Some TacticalFixtureState.DestroyedSilent
        | TacticalFixtureState.DestroyedBlast -> Some TacticalFixtureState.DestroyedBlast
        | TacticalFixtureState.DelayArmed _ when resolveArmed -> Some TacticalFixtureState.DestroyedBlast
        | TacticalFixtureState.BurningThermite _ when resolveArmed -> Some TacticalFixtureState.DestroyedSilent
        | _ -> None

    let private foldFixtureStates
        (raid: SimulationState)
        (existing: Map<NodeId, TacticalFixtureState>)
        : Map<NodeId, TacticalFixtureState> =
        let isUntouchedScrub = raid.IsSortieScrubbed && SortieResolution.isUntouchedSortie raid
        let resolveArmed = raid.Outcome <> InProgress && not isUntouchedScrub
        raid.TacticalFixtures
        |> Map.fold
            (fun acc nodeId fixture ->
                match persistedFixtureState resolveArmed fixture with
                | Some nextState -> Map.add nodeId nextState acc
                | None -> acc)
            existing

    let private foldContainers
        (raid: SimulationState)
        (parish: ParishSectorState)
        : Map<NodeId, LootNode> =
        raid.LootNodes
        |> Map.fold
            (fun acc nodeId node ->
                if node.Kind = LootNodeKind.Container
                   && not (isFieldStashId nodeId)
                   && not (Map.containsKey nodeId parish.FieldStashes) then
                    Map.add nodeId node acc
                else
                    acc)
            parish.PersistentContainers

    let private foldFieldStashes
        (op: OperationState)
        (raid: SimulationState)
        (parish: ParishSectorState)
        : Map<NodeId, LootNode> =
        let updatedExisting =
            parish.FieldStashes
            |> Map.fold
                (fun acc stashId stashNode ->
                    match Map.tryFind stashId raid.LootNodes with
                    | Some updatedNode ->
                        if List.isEmpty updatedNode.Contents then acc
                        else Map.add stashId { stashNode with Contents = updatedNode.Contents } acc
                    | None ->
                        if List.isEmpty stashNode.Contents then acc
                        else Map.add stashId stashNode acc)
                Map.empty

        let isLivingExtraction =
            match raid.Outcome with
            | Victory(extracted, _) ->
                not (List.isEmpty extracted)
                && not (raid.IsSortieScrubbed && SortieResolution.isUntouchedSortie raid)
            | _ -> false

        if not isLivingExtraction then
            updatedExisting
        else
            match OperationRaidResolution.tryExtractUnrecoveredFieldCache raid with
            | Some(cachePos, loot) when not (List.isEmpty loot) ->
                let stashId = nextFieldStashId op.Day updatedExisting
                let stashNode : LootNode =
                    { Id = stashId
                      Kind = LootNodeKind.Container
                      Position = cachePos
                      Label = $"Field Stash (Day {op.Day})"
                      Contents = loot
                      SearchDurationSeconds = Logistics.DefaultContainerSearchSeconds
                      IsCorpseDiscovered = false
                      CheckInRemainingSeconds = None }
                Map.add stashId stashNode updatedExisting
            | _ -> updatedExisting

    let projectModifiers (op: OperationState) : ParishRuntimeModifiers =
        match op.Parish with
        | Some parish ->
            SabotageGraph.projectRuntimeModifiers (Some parish.Blueprint) parish.SabotageGraph parish.SectorHardening
        | None -> ParishRuntimeModifiers.empty

    let isParishHeadworksVictory (raid: SimulationState) (nextParish: ParishSectorState) : bool =
        raid.ParishModifiers.IsHeadworksVulnerable && SabotageGraph.isCrownJewelPrepared nextParish.SabotageGraph

    let private collectLeverageFromRaid
        (raid: SimulationState)
        (parish: ParishSectorState)
        (hasLivingSurvivors: bool)
        : Set<SabotageNodeId> =
        if not hasLivingSurvivors then
            Set.empty
        else
            raid.ParishModifiers.ActiveLeveragePickups
            |> Map.fold
                (fun acc worldNodeId sabNodeId ->
                    match Map.tryFind worldNodeId raid.LootNodes with
                    | Some raidNode ->
                        let wasCollected =
                            List.isEmpty raidNode.Contents
                            || match Map.tryFind worldNodeId parish.PersistentContainers with
                               | Some prevNode -> raidNode.Contents <> prevNode.Contents
                               | None -> false
                        if wasCollected then Set.add sabNodeId acc else acc
                    | None -> acc)
                Set.empty

    let private collectSabotagedFixtures (foldedFixtureStates: Map<NodeId, TacticalFixtureState>) : Set<NodeId> =
        foldedFixtureStates
        |> Map.fold
            (fun acc nodeId fstate ->
                if ParishGarrison.isWreckedState fstate then Set.add nodeId acc else acc)
            Set.empty

    let foldParishAfterRaid
        (op: OperationState)
        (raid: SimulationState)
        (parish: ParishSectorState)
        : ParishSectorState =
        let isUntouchedScrub = raid.IsSortieScrubbed && SortieResolution.isUntouchedSortie raid
        if isUntouchedScrub || raid.Outcome = InProgress then
            parish
        else
            let foldedFixtureStates = foldFixtureStates raid parish.FixtureStates
            let foldedFieldStashes = foldFieldStashes op raid parish
            let incidentPois = ParishAlertHardening.incidentPoisForRaid parish raid foldedFixtureStates
            let nextFixtureStates, nextFieldStashes, nextDormantPrep =
                ParishDormantPrep.foldDormantPrep op.Day parish raid incidentPois foldedFixtureStates foldedFieldStashes
            let nextReserve, nextRelay, nextFuel, nextHq =
                ParishGarrison.foldGarrisonAfterRaid parish raid foldedFixtureStates isUntouchedScrub
            let nextKilledIds, nextClearedPois =
                ParishGarrison.foldTonightPatrolAttrition parish raid isUntouchedScrub
            let nextNightMinutes = NightClock.addTurnaround raid.NightMinutes
            let hasLivingSurvivors =
                match raid.Outcome with
                | Victory(extracted, _) -> not (List.isEmpty extracted)
                | RetreatedMapEdge(survivors, _)
                | ScatteredByQrf(survivors, _) -> not (List.isEmpty survivors)
                | _ -> false
            let isLivingExtraction =
                match raid.Outcome with
                | Victory(extracted, _) -> not (List.isEmpty extracted)
                | _ -> false
            let nextHardening =
                ParishAlertHardening.foldIncidents op.Day parish raid foldedFixtureStates isUntouchedScrub
            let collectedLeverage = collectLeverageFromRaid raid parish hasLivingSurvivors
            let baseSabotagedFixtures = collectSabotagedFixtures nextFixtureStates
            let sabotagedFixtures =
                if nextRelay then Set.add Logistics.CommsRelayNodeId baseSabotagedFixtures
                else baseSabotagedFixtures
            let headworksDestroyed =
                isLivingExtraction
                && raid.ParishModifiers.IsHeadworksVulnerable
                && ParishGarrison.hasWreckedHqFixtureState nextFixtureStates
            let graphWithDormant = { parish.SabotageGraph with DormantPrepByPoi = nextDormantPrep }
            let foldedGraph =
                SabotageGraph.applyRaidOutcome collectedLeverage sabotagedFixtures headworksDestroyed graphWithDormant
                |> SabotageGraph.consumeVhfLureIfActive raid.ParishModifiers.VhfLureActiveTonight
            let nextGraph = ParishAlertHardening.burnCompromisedLeads nextHardening foldedGraph
            { parish with
                GarrisonReserve = nextReserve
                IsRelaySabotaged = nextRelay
                IsFuelSabotaged = nextFuel
                IsGarrisonHqSabotaged = nextHq
                PersistentContainers = foldContainers raid parish
                FieldStashes = nextFieldStashes
                FixtureStates = nextFixtureStates
                DiscoveredOccupationIds = Set.union parish.DiscoveredOccupationIds raid.DiscoveredOccupationIds
                NightMinutes = nextNightMinutes
                KilledPatrolIdsTonight = nextKilledIds
                ClearedPoiIdsTonight = nextClearedPois
                SabotageGraph = nextGraph
                SectorHardening = nextHardening }
