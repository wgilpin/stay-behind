namespace StayBehind.Core

open System

type SabotageNodeKindDto =
    | IntelLead = 0
    | PhysicalAccess = 1
    | SystemicCoupling = 2
    | DormantPrep = 3
    | HeadworksVector = 4
    | CrownJewel = 5

type SabotageNodeStatusDto =
    | Hidden = 0
    | Rumoured = 1
    | Verified = 2
    | Prepared = 3
    | Burned = 4

type SabotageGateKindDto =
    | AndGate = 0
    | OrGate = 1

[<Struct>]
type SabotageNodeDto =
    { Id: string
      Title: string
      BriefNote: string
      Tier: int
      Kind: SabotageNodeKindDto
      Gate: SabotageGateKindDto
      Status: SabotageNodeStatusDto
      PoiInstanceId: string
      WorldNodeId: string
      IsBurnable: bool }

[<Struct>]
type SabotageEdgeDto =
    { FromId: string
      ToId: string
      GateKind: SabotageGateKindDto }

type SabotageGraphSnapshotDto
    (
        isParishOperation: bool,
        seed: uint32,
        operationalClockTotalNights: int,
        nightsElapsed: int,
        isHeadworksVulnerable: bool,
        isHeadworksDestroyed: bool,
        nodes: SabotageNodeDto[],
        edges: SabotageEdgeDto[],
        openVectorIds: string[],
        vhfLureAvailable: bool,
        vhfLureArmedForNextSortie: bool,
        vhfLureConsumed: bool
    ) =
    static member Empty =
        SabotageGraphSnapshotDto(false, 0u, 0, 0, false, false, Array.empty, Array.empty, Array.empty, false, false, false)

    member _.IsParishOperation = isParishOperation
    member _.Seed = seed
    member _.OperationalClockTotalNights = max 0 operationalClockTotalNights
    member _.NightsElapsed = max 0 nightsElapsed
    member _.NightsRemaining = max 0 (max 0 operationalClockTotalNights - max 0 nightsElapsed)
    member _.IsHeadworksVulnerable = isHeadworksVulnerable
    member _.IsHeadworksDestroyed = isHeadworksDestroyed
    member _.Nodes = if isNull (box nodes) then Array.empty else nodes
    member _.Edges = if isNull (box edges) then Array.empty else edges
    member _.OpenVectorIds = if isNull (box openVectorIds) then Array.empty else openVectorIds
    member _.VhfLureAvailable = vhfLureAvailable
    member _.VhfLureArmedForNextSortie = vhfLureArmedForNextSortie
    member _.VhfLureConsumed = vhfLureConsumed

module internal InteropSabotageGraphMapping =
    let private toNodeKindDto =
        function
        | SabotageNodeKind.IntelLead -> SabotageNodeKindDto.IntelLead
        | SabotageNodeKind.PhysicalAccess -> SabotageNodeKindDto.PhysicalAccess
        | SabotageNodeKind.SystemicCoupling -> SabotageNodeKindDto.SystemicCoupling
        | SabotageNodeKind.DormantPrep -> SabotageNodeKindDto.DormantPrep
        | SabotageNodeKind.HeadworksVector -> SabotageNodeKindDto.HeadworksVector
        | SabotageNodeKind.CrownJewel -> SabotageNodeKindDto.CrownJewel

    let private toNodeStatusDto =
        function
        | SabotageNodeStatus.Hidden -> SabotageNodeStatusDto.Hidden
        | SabotageNodeStatus.Rumoured -> SabotageNodeStatusDto.Rumoured
        | SabotageNodeStatus.Verified -> SabotageNodeStatusDto.Verified
        | SabotageNodeStatus.Prepared -> SabotageNodeStatusDto.Prepared
        | SabotageNodeStatus.Burned -> SabotageNodeStatusDto.Burned

    let private toGateKindDto =
        function
        | SabotageGateKind.AndGate -> SabotageGateKindDto.AndGate
        | SabotageGateKind.OrGate -> SabotageGateKindDto.OrGate

    let private toNodeDto (node: SabotageNode) : SabotageNodeDto =
        { Id = SabotageNodeId.value node.Id
          Title = node.Title
          BriefNote = node.BriefNote
          Tier = node.Tier
          Kind = toNodeKindDto node.Kind
          Gate = toGateKindDto node.Gate
          Status = toNodeStatusDto node.Status
          PoiInstanceId = node.PoiInstanceId |> Option.defaultValue ""
          WorldNodeId = node.WorldNodeId |> Option.map NodeId.value |> Option.defaultValue ""
          IsBurnable = node.IsBurnable }

    let private toEdgeDto (edge: SabotageEdge) : SabotageEdgeDto =
        { FromId = SabotageNodeId.value edge.FromId
          ToId = SabotageNodeId.value edge.ToId
          GateKind = toGateKindDto edge.GateKind }

    let toSabotageGraphSnapshotDto (op: OperationState) : SabotageGraphSnapshotDto =
        match op.Parish with
        | None -> SabotageGraphSnapshotDto.Empty
        | Some parish ->
            let graph = parish.SabotageGraph
            let nodes =
                graph.Nodes
                |> Map.values
                |> Seq.sortBy (fun n -> n.Tier, SabotageNodeId.value n.Id)
                |> Seq.map toNodeDto
                |> Seq.toArray
            let edges =
                graph.Edges
                |> List.map toEdgeDto
                |> List.toArray
            let openVectors =
                SabotageGraph.openVectorIds graph
                |> Set.toArray
                |> Array.map SabotageNodeId.value
                |> Array.sort
            SabotageGraphSnapshotDto(
                true,
                graph.Seed,
                graph.OperationalClockTotalNights,
                graph.NightsElapsed,
                SabotageGraph.isHeadworksVulnerable graph,
                SabotageGraph.isCrownJewelPrepared graph,
                nodes,
                edges,
                openVectors,
                graph.VhfLureAvailable,
                graph.VhfLureArmedForNextSortie,
                graph.VhfLureConsumed)
