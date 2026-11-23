namespace StayBehind.Core

open System
open System.Collections.Generic

module SabotageGraph =
    let OperationalClockTotalNights = 7
    let CrownJewelNodeId = SabotageNodeId "crown-headworks"
    let CovertVectorNodeId = SabotageNodeId "vec-covert-cipher"
    let SystemicVectorNodeId = SabotageNodeId "vec-diesel-exhaust"
    let HeavyVectorNodeId = SabotageNodeId "vec-heavy-breach"

    let private shuffleList (rng: DeterministicRng) (items: 'T list) : 'T list * DeterministicRng =
        let arr = List.toArray items
        let mutable r = rng
        for i in arr.Length - 1 .. -1 .. 1 do
            let roll, nextR = DeterministicRng.nextUInt32 r
            r <- nextR
            let j = int (roll % uint32 (i + 1))
            let tmp = arr.[i]
            arr.[i] <- arr.[j]
            arr.[j] <- tmp
        Array.toList arr, r

    let private containerCandidates (blueprint: ParishBlueprint) : (string * string) list =
        let cottages =
            blueprint.Pois
            |> List.filter (fun p ->
                String.Equals(p.ChunkId, ParishIds.ScavengeCottagePoiChunkId, StringComparison.OrdinalIgnoreCase))
            |> List.collect (fun c ->
                [ c.InstanceId, "loot-pantry"
                  c.InstanceId, "loot-study" ])

        cottages
        @ [ ParishIds.FarmsteadPoiInstanceId, "loot-barn"
            ParishIds.FarmsteadPoiInstanceId, "loot-shed"
            ParishIds.FarmsteadPoiInstanceId, "loot-west-yard"
            ParishIds.RoadsideRelayPoiInstanceId, "loot-pharmacy-backroom"
            ParishIds.RoadsideRelayPoiInstanceId, "loot-relay-cabinet"
            ParishIds.RussianGarrisonPoiInstanceId, "loot-garrison-stores" ]

    let private pickDistinctBindings
        (rng: DeterministicRng)
        (count: int)
        (pool: (string * string) list)
        (used: Set<string>)
        : (string * NodeId) list * Set<string> * DeterministicRng =
        let shuffled, nextRng = shuffleList rng pool
        let mutable nextUsed = used
        let picked = ResizeArray<string * NodeId>()
        for poiId, localId in shuffled do
            if picked.Count < count then
                let nsId = ParishIds.namespaceNodeId poiId (NodeId localId)
                let key = NodeId.value nsId
                if not (Set.contains key nextUsed) then
                    nextUsed <- Set.add key nextUsed
                    picked.Add(poiId, nsId)
        Seq.toList picked, nextUsed, nextRng

    let private makeNode
        (id: string)
        (title: string)
        (briefNote: string)
        (tier: int)
        (kind: SabotageNodeKind)
        (gate: SabotageGateKind)
        (status: SabotageNodeStatus)
        (poiOpt: string option)
        (worldNodeOpt: NodeId option)
        (isBurnable: bool)
        : SabotageNode =
        { Id = SabotageNodeId id
          Title = title
          BriefNote = briefNote
          Tier = tier
          Kind = kind
          Gate = gate
          Status = status
          PoiInstanceId = poiOpt
          WorldNodeId = worldNodeOpt
          IsBurnable = isBurnable }

    let isCrownJewelPrepared (graph: SabotageGraphState) : bool =
        graph.Nodes
        |> Map.exists (fun _ n -> n.Kind = SabotageNodeKind.CrownJewel && n.Status = SabotageNodeStatus.Prepared)

    let isGraphSolvable (graph: SabotageGraphState) : bool =
        let memo = Dictionary<SabotageNodeId, bool>()

        let rec canSatisfy (visiting: Set<SabotageNodeId>) (nodeId: SabotageNodeId) : bool =
            match memo.TryGetValue(nodeId) with
            | true, cached -> cached
            | false, _ ->
                if Set.contains nodeId visiting then
                    false
                else
                    match Map.tryFind nodeId graph.Nodes with
                    | None -> false
                    | Some node when node.Status = SabotageNodeStatus.Burned ->
                        memo.[nodeId] <- false
                        false
                    | Some _ ->
                        let nextVisiting = Set.add nodeId visiting
                        let incoming = graph.Edges |> List.filter (fun e -> e.ToId = nodeId)
                        let result =
                            if List.isEmpty incoming then
                                true
                            else
                                let andEdges, orEdges =
                                    incoming |> List.partition (fun e -> e.GateKind = SabotageGateKind.AndGate)
                                let andOk = andEdges |> List.forall (fun e -> canSatisfy nextVisiting e.FromId)
                                let orOk =
                                    List.isEmpty orEdges
                                    || (orEdges |> List.exists (fun e -> canSatisfy nextVisiting e.FromId))
                                andOk && orOk
                        memo.[nodeId] <- result
                        result

        let crowns =
            graph.Nodes
            |> Map.values
            |> Seq.filter (fun n -> n.Kind = SabotageNodeKind.CrownJewel)
            |> Seq.toList
        not (List.isEmpty crowns) && (crowns |> List.exists (fun c -> canSatisfy Set.empty c.Id))

    let private buildGraphForSeed (seed: uint32) (blueprint: ParishBlueprint) : SabotageGraphState =
        let rng0 = DeterministicRng.create (seed ^^^ 0xA5A51337u)
        let allContainers = containerCandidates blueprint

        let intelBindings, used1, rng1 = pickDistinctBindings rng0 3 allContainers Set.empty
        let accessBindings, _, rng2 = pickDistinctBindings rng1 2 allContainers used1

        let heavyFuelPool =
            [ ParishIds.RussianGarrisonPoiInstanceId, "garrison-fuel-depot"
              ParishIds.FarmsteadPoiInstanceId, "farm-vehicle" ]
        let shuffledFuel, rng3 = shuffleList rng2 heavyFuelPool
        let heavyFuelPoi, heavyFuelLocal = shuffledFuel.[0]
        let motorFuelPoi, motorFuelLocal = shuffledFuel.[1]

        let feederPool =
            [ ParishIds.RoadsideRelayPoiInstanceId, "relay-generator"
              ParishIds.RoadsideRelayPoiInstanceId, "relay-rack-thermite" ]
        let shuffledFeeder, rng4 = shuffleList rng3 feederPool
        let feederPoi, feederLocal = shuffledFeeder.[0]

        let linkSwapRoll, _ = DeterministicRng.nextUInt32 rng4
        let crossLinkKeysToFeeder = (linkSwapRoll % 2u) = 0u

        let intel0Poi, intel0Node = intelBindings.[0]
        let intel1Poi, intel1Node = intelBindings.[1]
        let intel2Poi, intel2Node = intelBindings.[2]
        let access0Poi, access0Node = accessBindings.[0]
        let access1Poi, access1Node = accessBindings.[1]

        let nodesList =
            [ // Tier 0 — Intel Sources
              makeNode
                  "intel-cipher-clue"
                  "Signal Cipher Ledger"
                  "Locate Headworks sentry cipher routing notes."
                  0 SabotageNodeKind.IntelLead SabotageGateKind.OrGate SabotageNodeStatus.Rumoured
                  (Some intel0Poi) (Some intel0Node) true
              makeNode
                  "intel-feeder-blueprint"
                  "Feeder Wiring Schematic"
                  "Trace the rural feeder lines serving the bunker perimeter."
                  0 SabotageNodeKind.IntelLead SabotageGateKind.OrGate SabotageNodeStatus.Rumoured
                  (Some intel1Poi) (Some intel1Node) true
              makeNode
                  "intel-heavy-ordnance"
                  "Headworks Structural Recon"
                  "Confirm heavy blast approach on garrison fuel and relay comms."
                  0 SabotageNodeKind.IntelLead SabotageGateKind.OrGate SabotageNodeStatus.Verified
                  (Some intel2Poi) (Some intel2Node) false

              // Tier 1 — Physical Access & Sub-systems
              makeNode
                  "access-cipher-book"
                  "Codebook & Shift Roster"
                  "Recover active patrol cipher key before codes rotate."
                  1 SabotageNodeKind.PhysicalAccess SabotageGateKind.AndGate SabotageNodeStatus.Rumoured
                  (Some access0Poi) (Some access0Node) true
              makeNode
                  "access-sentry-keys"
                  "Sluice Gate Passkey"
                  "Secure service gate access token for quiet bunker entry."
                  1 SabotageNodeKind.PhysicalAccess SabotageGateKind.AndGate SabotageNodeStatus.Rumoured
                  (Some access1Poi) (Some access1Node) true
              makeNode
                  "sys-feeder-power"
                  "Feeder Power Switchgear"
                  "Cut feeder switchgear to darken floodlights and force backup diesel."
                  1 SabotageNodeKind.SystemicCoupling SabotageGateKind.AndGate SabotageNodeStatus.Rumoured
                  (Some feederPoi) (Some(ParishIds.namespaceNodeId feederPoi (NodeId feederLocal))) true
              makeNode
                  "sys-motor-fuel"
                  "Aux Fuel & Transport"
                  "Disrupt auxiliary motor fuel lines supplying the sector."
                  1 SabotageNodeKind.SystemicCoupling SabotageGateKind.AndGate SabotageNodeStatus.Rumoured
                  (Some motorFuelPoi) (Some(ParishIds.namespaceNodeId motorFuelPoi (NodeId motorFuelLocal))) true
              makeNode
                  "sys-heavy-comms"
                  "Relay Mast Demolition"
                  "Drop the main roadside mast to delay QRF response."
                  1 SabotageNodeKind.SystemicCoupling SabotageGateKind.AndGate SabotageNodeStatus.Verified
                  (Some ParishIds.RoadsideRelayPoiInstanceId)
                  (Some(ParishIds.namespaceNodeId ParishIds.RoadsideRelayPoiInstanceId (NodeId Sabotage.RelayMastPe8FixtureId)))
                  false
              makeNode
                  "sys-heavy-fuel"
                  "Fuel Reserve Demolition"
                  "Blast primary fuel reserves to starve garrison armour."
                  1 SabotageNodeKind.SystemicCoupling SabotageGateKind.AndGate SabotageNodeStatus.Verified
                  (Some heavyFuelPoi) (Some(ParishIds.namespaceNodeId heavyFuelPoi (NodeId heavyFuelLocal))) false

              // Tier 2 — Three OR Headworks Vectors (each requiring AND prerequisites)
              makeNode
                  (SabotageNodeId.value CovertVectorNodeId)
                  "Covert Cipher Entry"
                  "Slip inside the Headworks under valid shift ciphers."
                  2 SabotageNodeKind.HeadworksVector SabotageGateKind.AndGate SabotageNodeStatus.Rumoured
                  (Some ParishIds.RussianGarrisonPoiInstanceId) None true
              makeNode
                  (SabotageNodeId.value SystemicVectorNodeId)
                  "Diesel Louvre Bypass"
                  "Cut feeder power and fuel lines to force open Headworks exhaust louvres."
                  2 SabotageNodeKind.HeadworksVector SabotageGateKind.AndGate SabotageNodeStatus.Rumoured
                  (Some ParishIds.RussianGarrisonPoiInstanceId) None true
              makeNode
                  (SabotageNodeId.value HeavyVectorNodeId)
                  "Heavy Ordnance Breach"
                  "Shatter comms and fuel support, then force the outer bunker shutter."
                  2 SabotageNodeKind.HeadworksVector SabotageGateKind.AndGate SabotageNodeStatus.Verified
                  (Some ParishIds.RussianGarrisonPoiInstanceId) None false

              // Tier 3 — Crown Jewel
              makeNode
                  (SabotageNodeId.value CrownJewelNodeId)
                  "Bunker Headworks"
                  "Destroy the garrison bunker headworks before Night 7."
                  3 SabotageNodeKind.CrownJewel SabotageGateKind.OrGate SabotageNodeStatus.Verified
                  (Some ParishIds.RussianGarrisonPoiInstanceId)
                  (Some(ParishIds.namespaceNodeId ParishIds.RussianGarrisonPoiInstanceId (NodeId "garrison-hq-dump")))
                  false ]

        let nodes = nodesList |> List.map (fun n -> n.Id, n) |> Map.ofList

        let keysIntelSource =
            if crossLinkKeysToFeeder then SabotageNodeId "intel-feeder-blueprint"
            else SabotageNodeId "intel-cipher-clue"

        let edges =
            [ // Tier 0 -> Tier 1
              { FromId = SabotageNodeId "intel-cipher-clue"; ToId = SabotageNodeId "access-cipher-book"; GateKind = SabotageGateKind.AndGate }
              { FromId = keysIntelSource; ToId = SabotageNodeId "access-sentry-keys"; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "intel-feeder-blueprint"; ToId = SabotageNodeId "sys-feeder-power"; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "intel-feeder-blueprint"; ToId = SabotageNodeId "sys-motor-fuel"; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "intel-heavy-ordnance"; ToId = SabotageNodeId "sys-heavy-comms"; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "intel-heavy-ordnance"; ToId = SabotageNodeId "sys-heavy-fuel"; GateKind = SabotageGateKind.AndGate }

              // Tier 1 -> Tier 2 (AND prerequisites per vector)
              { FromId = SabotageNodeId "access-cipher-book"; ToId = CovertVectorNodeId; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "access-sentry-keys"; ToId = CovertVectorNodeId; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "sys-feeder-power"; ToId = SystemicVectorNodeId; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "sys-motor-fuel"; ToId = SystemicVectorNodeId; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "sys-heavy-comms"; ToId = HeavyVectorNodeId; GateKind = SabotageGateKind.AndGate }
              { FromId = SabotageNodeId "sys-heavy-fuel"; ToId = HeavyVectorNodeId; GateKind = SabotageGateKind.AndGate }

              // Tier 2 -> Tier 3 (3 OR vectors feeding Crown Jewel)
              { FromId = CovertVectorNodeId; ToId = CrownJewelNodeId; GateKind = SabotageGateKind.OrGate }
              { FromId = SystemicVectorNodeId; ToId = CrownJewelNodeId; GateKind = SabotageGateKind.OrGate }
              { FromId = HeavyVectorNodeId; ToId = CrownJewelNodeId; GateKind = SabotageGateKind.OrGate } ]

        { Seed = seed
          OperationalClockTotalNights = OperationalClockTotalNights
          NightsElapsed = 0
          Nodes = nodes
          Edges = edges
          ActiveCouplings = Set.empty
          DormantPrepByPoi = Map.empty
          VhfLureAvailable = true
          VhfLureArmedForNextSortie = false
          VhfLureConsumed = false }

    let generate (seed: uint32) (blueprint: ParishBlueprint) : SabotageGraphState =
        let candidate = buildGraphForSeed seed blueprint
        if isGraphSolvable candidate then
            candidate
        else
            buildGraphForSeed DeterministicRng.DefaultSeed blueprint

    let tickOperationalClock (graph: SabotageGraphState) : SabotageGraphState =
        { graph with NightsElapsed = max 0 graph.NightsElapsed + 1 }

    let isClockExpired (graph: SabotageGraphState) : bool =
        graph.NightsElapsed >= graph.OperationalClockTotalNights && not (isCrownJewelPrepared graph)

    let private allAndPrerequisitesPrepared (graph: SabotageGraphState) (nodeId: SabotageNodeId) : bool =
        let andEdges =
            graph.Edges
            |> List.filter (fun e -> e.ToId = nodeId && e.GateKind = SabotageGateKind.AndGate)
        not (List.isEmpty andEdges)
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
