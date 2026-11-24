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

type SystemicCouplingKindDto =
    | FeederPowerCut = 0
    | DieselLouvresOpen = 1
    | FuelLineDisrupted = 2

type DormantPrepKindDto =
    | QuietBreach = 0
    | ForwardCache = 1
    | StagedCharge = 2

[<Struct>]
type DormantPrepEntryDto =
    { NodeId: string
      WorldNodeId: string
      PoiInstanceId: string
      PreparedNight: int
      PrepKind: DormantPrepKindDto }

[<Struct>]
type SectorHardeningEntryDto =
    { PoiInstanceId: string
      HardeningLevel: int
      FloodlightsActive: bool
      BuddyPairsEnabled: bool
      HasLastIncidentNight: bool
      LastIncidentNight: int }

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
        vhfLureConsumed: bool,
        activeCouplings: SystemicCouplingKindDto[],
        activeFloodlightPois: string[],
        sectorHardening: SectorHardeningEntryDto[],
        dormantPrepEntries: DormantPrepEntryDto[]
    ) =
    new(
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
        vhfLureConsumed: bool,
        activeCouplings: SystemicCouplingKindDto[],
        activeFloodlightPois: string[],
        sectorHardening: SectorHardeningEntryDto[]
    ) =
        SabotageGraphSnapshotDto(
            isParishOperation,
            seed,
            operationalClockTotalNights,
            nightsElapsed,
            isHeadworksVulnerable,
            isHeadworksDestroyed,
            nodes,
            edges,
            openVectorIds,
            vhfLureAvailable,
            vhfLureArmedForNextSortie,
            vhfLureConsumed,
            activeCouplings,
            activeFloodlightPois,
            sectorHardening,
            Array.empty)

    new(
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
        SabotageGraphSnapshotDto(
            isParishOperation,
            seed,
            operationalClockTotalNights,
            nightsElapsed,
            isHeadworksVulnerable,
            isHeadworksDestroyed,
            nodes,
            edges,
            openVectorIds,
            vhfLureAvailable,
            vhfLureArmedForNextSortie,
            vhfLureConsumed,
            Array.empty,
            Array.empty,
            Array.empty,
            Array.empty)

    static member Empty =
        SabotageGraphSnapshotDto(false, 0u, 0, 0, false, false, Array.empty, Array.empty, Array.empty, false, false, false, Array.empty, Array.empty, Array.empty, Array.empty)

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
    member _.ActiveCouplings = if isNull (box activeCouplings) then Array.empty else activeCouplings
    member _.ActiveFloodlightPois = if isNull (box activeFloodlightPois) then Array.empty else activeFloodlightPois
    member _.SectorHardening = if isNull (box sectorHardening) then Array.empty else sectorHardening
    member _.DormantPrepEntries = if isNull (box dormantPrepEntries) then Array.empty else dormantPrepEntries

module internal InteropSabotageGraphMapping =
    let private toCouplingKindDto =
        function
        | SystemicCouplingKind.FeederPowerCut -> SystemicCouplingKindDto.FeederPowerCut
        | SystemicCouplingKind.DieselLouvresOpen -> SystemicCouplingKindDto.DieselLouvresOpen
        | SystemicCouplingKind.FuelLineDisrupted -> SystemicCouplingKindDto.FuelLineDisrupted

    let private toHardeningEntryDto (poiId: string) (state: SectorHardeningState) : SectorHardeningEntryDto =
        { PoiInstanceId = poiId
          HardeningLevel = state.HardeningLevel
          FloodlightsActive = state.FloodlightsActive
          BuddyPairsEnabled = state.BuddyPairsEnabled
          HasLastIncidentNight = state.LastIncidentNight.IsSome
          LastIncidentNight = state.LastIncidentNight |> Option.defaultValue 0 }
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

    let private resolveDormantPrepKind (parish: ParishSectorState) (entry: DormantPrepEntry) : DormantPrepKindDto =
        match Map.tryFind entry.WorldNodeId parish.FixtureStates with
        | Some TacticalFixtureState.Open -> DormantPrepKindDto.QuietBreach
        | Some TacticalFixtureState.DormantPe8
        | Some TacticalFixtureState.DormantThermite -> DormantPrepKindDto.StagedCharge
        | _ when Map.containsKey entry.WorldNodeId parish.FieldStashes -> DormantPrepKindDto.ForwardCache
        | _ ->
            let nodeIdStr = SabotageNodeId.value entry.NodeId
            if nodeIdStr.StartsWith("dormant-breach:", StringComparison.Ordinal) then
                DormantPrepKindDto.QuietBreach
            elif nodeIdStr.StartsWith("dormant-stash:", StringComparison.Ordinal) then
                DormantPrepKindDto.ForwardCache
            else
                DormantPrepKindDto.StagedCharge

    let private toDormantPrepEntryDto (parish: ParishSectorState) (entry: DormantPrepEntry) : DormantPrepEntryDto =
        { NodeId = SabotageNodeId.value entry.NodeId
          WorldNodeId = NodeId.value entry.WorldNodeId
          PoiInstanceId = entry.PoiInstanceId
          PreparedNight = entry.PreparedNight
          PrepKind = resolveDormantPrepKind parish entry }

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
            let modifiers =
                SabotageGraph.projectRuntimeModifiers (Some parish.Blueprint) graph parish.SectorHardening
            let activeCouplings =
                graph.ActiveCouplings
                |> Set.toArray
                |> Array.map toCouplingKindDto
                |> Array.sort
            let activeFloodlightPois =
                modifiers.ActiveFloodlightPois
                |> Set.toArray
                |> Array.sort
            let sectorHardening =
                parish.SectorHardening
                |> Map.toSeq
                |> Seq.sortBy fst
                |> Seq.map (fun (poiId, state) -> toHardeningEntryDto poiId state)
                |> Seq.toArray
            let dormantPrepEntries =
                graph.DormantPrepByPoi
                |> Map.toSeq
                |> Seq.collect snd
                |> Seq.sortBy (fun e -> e.PoiInstanceId, NodeId.value e.WorldNodeId)
                |> Seq.map (toDormantPrepEntryDto parish)
                |> Seq.toArray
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
                graph.VhfLureConsumed,
                activeCouplings,
                activeFloodlightPois,
                sectorHardening,
                dormantPrepEntries)
