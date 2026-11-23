module StayBehind.Core.Tests.SabotageGraphCoreTests

open System
open StayBehind.Core
open Xunit

let private validContainersAndFixtures (bp: ParishBlueprint) : Set<string> =
    let validPois =
        [ bp.RussianGarrison ] @ bp.Pois
        |> List.map (fun p -> p.InstanceId)
        |> Set.ofList
    let containers =
        ParishGenerator.seedPersistentContainers bp.Seed bp
        |> Map.keys
        |> Seq.map NodeId.value
    let fixtures =
        seq {
            if Set.contains ParishIds.FarmsteadPoiInstanceId validPois then
                yield $"{ParishIds.FarmsteadPoiInstanceId}:farm-vehicle"
            if Set.contains ParishIds.RoadsideRelayPoiInstanceId validPois then
                yield $"{ParishIds.RoadsideRelayPoiInstanceId}:relay-mast-pe8"
                yield $"{ParishIds.RoadsideRelayPoiInstanceId}:relay-rack-thermite"
                yield $"{ParishIds.RoadsideRelayPoiInstanceId}:relay-generator"
            if Set.contains ParishIds.RussianGarrisonPoiInstanceId validPois then
                yield $"{ParishIds.RussianGarrisonPoiInstanceId}:garrison-fuel-depot"
                yield $"{ParishIds.RussianGarrisonPoiInstanceId}:garrison-hq-dump"
        }
    Seq.append containers fixtures |> Set.ofSeq

[<Fact>]
let ``Generated_4_tier_AND_OR_graph_varies_across_seeds_and_preserves_solvability_when_all_burnable_nodes_burn`` () =
    let seeds = [ 101u; 202u; 777u; 4242u ]
    let mutBindingSignatures = ResizeArray<string>()

    for seed in seeds do
        let op = Operation.createNewParishWithSeed seed
        Assert.Equal(7, op.MaxDays)
        Assert.True(op.Parish.IsSome)

        let parish = op.Parish.Value
        let graph = parish.SabotageGraph

        Assert.Equal(seed, graph.Seed)
        Assert.Equal(7, graph.OperationalClockTotalNights)
        Assert.Equal(0, graph.NightsElapsed)
        Assert.True(SabotageGraph.isGraphSolvable graph, $"Seed {seed} graph must start solvable")

        // All tiers 0..3 present
        let tiersPresent = graph.Nodes |> Map.values |> Seq.map (fun n -> n.Tier) |> Set.ofSeq
        for tier in 0 .. 3 do
            Assert.Contains(tier, tiersPresent)

        // Exactly 1 CrownJewel at tier 3 and 3 HeadworksVector nodes at tier 2 linked via OrGate
        let crownNodes =
            graph.Nodes
            |> Map.values
            |> Seq.filter (fun n -> n.Kind = SabotageNodeKind.CrownJewel)
            |> Seq.toList
        Assert.Single(crownNodes) |> ignore
        let crown = crownNodes.Head
        Assert.Equal(3, crown.Tier)
        Assert.False(crown.IsBurnable)

        let vectorNodes =
            graph.Nodes
            |> Map.values
            |> Seq.filter (fun n -> n.Kind = SabotageNodeKind.HeadworksVector)
            |> Seq.toList
        Assert.Equal(3, vectorNodes.Length)
        for v in vectorNodes do
            Assert.Equal(2, v.Tier)
            Assert.Contains(
                { FromId = v.Id; ToId = crown.Id; GateKind = SabotageGateKind.OrGate },
                graph.Edges)
            let incomingAnd =
                graph.Edges
                |> List.filter (fun e -> e.ToId = v.Id && e.GateKind = SabotageGateKind.AndGate)
            Assert.True(incomingAnd.Length >= 2, $"Vector {SabotageNodeId.value v.Id} should have >= 2 AND prerequisites")

        // At least one HeadworksVector is non-burnable
        let nonBurnableVectors = vectorNodes |> List.filter (fun v -> not v.IsBurnable)
        Assert.NotEmpty(nonBurnableVectors)

        // All Tier 0 / Tier 1 bound WorldNodeIds exist in real Parish POIs/containers/fixtures
        let validWorldIds = validContainersAndFixtures parish.Blueprint
        for node in Map.values graph.Nodes do
            match node.PoiInstanceId, node.WorldNodeId with
            | Some poiId, Some worldId ->
                let rawWorldId = NodeId.value worldId
                Assert.StartsWith(poiId + ":", rawWorldId, StringComparison.Ordinal)
                Assert.Contains(rawWorldId, validWorldIds)
            | _ -> ()

        // Determinism check for same seed
        let opAgain = Operation.createNewParishWithSeed seed
        Assert.Equal<Map<SabotageNodeId, SabotageNode>>(graph.Nodes, opAgain.Parish.Value.SabotageGraph.Nodes)
        Assert.Equal<SabotageEdge list>(graph.Edges, opAgain.Parish.Value.SabotageGraph.Edges)

        // Capture binding signature to verify variation across seeds
        let sigStr =
            graph.Nodes
            |> Map.toList
            |> List.sortBy (fst >> SabotageNodeId.value)
            |> List.map (fun (id, n) ->
                let w = n.WorldNodeId |> Option.map NodeId.value |> Option.defaultValue ""
                $"{SabotageNodeId.value id}={w}")
            |> String.concat ";"
        mutBindingSignatures.Add(sigStr)

        // Burn every burnable node in the graph -> solvability MUST remain true
        let allBurnableBurned =
            { graph with
                Nodes =
                    graph.Nodes
                    |> Map.map (fun _ n ->
                        if n.IsBurnable then { n with Status = SabotageNodeStatus.Burned }
                        else n) }
        Assert.True(
            SabotageGraph.isGraphSolvable allBurnableBurned,
            $"Seed {seed} graph must remain solvable after burning all burnable nodes")

        // If every vector is burned (hypothetical override), solvability becomes false
        let allVectorsBurned =
            { graph with
                Nodes =
                    graph.Nodes
                    |> Map.map (fun _ n ->
                        if n.Kind = SabotageNodeKind.HeadworksVector then { n with Status = SabotageNodeStatus.Burned }
                        else n) }
        Assert.False(SabotageGraph.isGraphSolvable allVectorsBurned)

    Assert.True(
        (mutBindingSignatures |> Seq.distinct |> Seq.length) >= 3,
        "Expected deterministic graph bindings to vary across distinct seeds")

[<Fact>]
let ``Parish_7_night_operational_clock_defeats_after_night_7_without_headworks_destruction_leaving_legacy_untouched`` () =
    // 1. Parish clock via stepHideoutDay: Nights 1..6 stay active, Night 7 -> OperationDefeat
    let mutable opStep = Operation.createNewParishWithSeed 303u
    Assert.Equal(7, opStep.MaxDays)
    Assert.Equal(0, opStep.Parish.Value.SabotageGraph.NightsElapsed)

    for night in 1 .. 6 do
        opStep <- OperationHideout.stepHideoutDay HideoutDayPlan.Empty opStep
        Assert.Equal(OperationOutcome.OperationActive, opStep.Outcome)
        Assert.Equal(night + 1, opStep.Day)
        Assert.Equal(night, opStep.Parish.Value.SabotageGraph.NightsElapsed)

    opStep <- OperationHideout.stepHideoutDay HideoutDayPlan.Empty opStep
    Assert.Equal(8, opStep.Day)
    Assert.Equal(7, opStep.Parish.Value.SabotageGraph.NightsElapsed)
    Assert.Equal(OperationOutcome.OperationDefeat, opStep.Outcome)

    // 2. Parish clock via relocateHideout: advancing past Night 7 -> OperationDefeat
    let mutable opRelocate = Operation.createNewParishWithSeed 404u
    for night in 1 .. 6 do
        opRelocate <- OperationHideout.relocateHideout opRelocate
        Assert.Equal(OperationOutcome.OperationActive, opRelocate.Outcome)
        Assert.Equal(night, opRelocate.Parish.Value.SabotageGraph.NightsElapsed)

    opRelocate <- OperationHideout.relocateHideout opRelocate
    Assert.Equal(8, opRelocate.Day)
    Assert.Equal(7, opRelocate.Parish.Value.SabotageGraph.NightsElapsed)
    Assert.Equal(OperationOutcome.OperationDefeat, opRelocate.Outcome)

    // 3. If CrownJewel is Prepared on Night 7, clock advance does not mark OperationDefeat
    let opBase = Operation.createNewParishWithSeed 505u
    let preparedNodes =
        opBase.Parish.Value.SabotageGraph.Nodes
        |> Map.map (fun _ n ->
            if n.Kind = SabotageNodeKind.CrownJewel then { n with Status = SabotageNodeStatus.Prepared }
            else n)
    let opCrownPreparedNight7 =
        { opBase with
            Day = 7
            Parish =
                Some
                    { opBase.Parish.Value with
                        SabotageGraph =
                            { opBase.Parish.Value.SabotageGraph with
                                NightsElapsed = 6
                                Nodes = preparedNodes } } }
    let afterPrepared = OperationHideout.stepHideoutDay HideoutDayPlan.Empty opCrownPreparedNight7
    Assert.NotEqual(OperationOutcome.OperationDefeat, afterPrepared.Outcome)

    // 4. Legacy Parish = None operation preserves DefaultMaxDays = 7 and forced-bug-out behaviour
    let legacy0 = Operation.createNewWithSeed 303u
    Assert.True(legacy0.Parish.IsNone)
    Assert.Equal(7, legacy0.MaxDays)
    let legacyHighCompromise =
        { legacy0 with
            HideoutCompromise = 90
            Supplies = { legacy0.Supplies with Fuel = 2; Rations = 2 } }
    let legacyPlan = { HideoutDayPlan.Empty with CookHotMeal = true }
    let legacyBuggedOut = OperationHideout.stepHideoutDay legacyPlan legacyHighCompromise
    Assert.Equal(OperationOutcome.OperationActive, legacyBuggedOut.Outcome)
    Assert.True(legacyBuggedOut.WasForcedBugOut)
    Assert.Equal(15, legacyBuggedOut.HideoutCompromise)
