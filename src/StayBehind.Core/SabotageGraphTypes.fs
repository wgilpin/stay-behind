namespace StayBehind.Core

type SabotageNodeId = SabotageNodeId of string

module SabotageNodeId =
    let value (SabotageNodeId id) = id

type SabotageNodeKind =
    | IntelLead
    | PhysicalAccess
    | SystemicCoupling
    | DormantPrep
    | HeadworksVector
    | CrownJewel

type SabotageNodeStatus =
    | Hidden
    | Rumoured
    | Verified
    | Prepared
    | Burned

type SabotageGateKind =
    | AndGate
    | OrGate

type SystemicCouplingKind =
    | FeederPowerCut
    | DieselLouvresOpen
    | FuelLineDisrupted

type SabotageNode =
    { Id: SabotageNodeId
      Title: string
      BriefNote: string
      Tier: int
      Kind: SabotageNodeKind
      Gate: SabotageGateKind
      Status: SabotageNodeStatus
      PoiInstanceId: string option
      WorldNodeId: NodeId option
      IsBurnable: bool }

type SabotageEdge =
    { FromId: SabotageNodeId
      ToId: SabotageNodeId
      GateKind: SabotageGateKind }

type DormantPrepEntry =
    { NodeId: SabotageNodeId
      WorldNodeId: NodeId
      PoiInstanceId: string
      PreparedNight: int }

type SectorHardeningState =
    { HardeningLevel: int
      FloodlightsActive: bool
      BuddyPairsEnabled: bool
      LastIncidentNight: int option }

module SectorHardeningState =
    let baseline =
        { HardeningLevel = 0
          FloodlightsActive = false
          BuddyPairsEnabled = false
          LastIncidentNight = None }

type SabotageGraphState =
    { Seed: uint32
      OperationalClockTotalNights: int
      NightsElapsed: int
      Nodes: Map<SabotageNodeId, SabotageNode>
      Edges: SabotageEdge list
      ActiveCouplings: Set<SystemicCouplingKind>
      DormantPrepByPoi: Map<string, DormantPrepEntry list>
      VhfLureAvailable: bool
      VhfLureArmedForNextSortie: bool
      VhfLureConsumed: bool }

type ParishRuntimeModifiers =
    { IsHeadworksVulnerable: bool
      OpenVectorIds: Set<SabotageNodeId>
      ActiveFloodlightPois: Set<string>
      ActiveFloodlightZones: MapBounds list
      HardenedBuddyPois: Set<string>
      VhfLureActiveTonight: bool
      ActiveLeveragePickups: Map<NodeId, SabotageNodeId>
      ActiveDormantPrepIds: Set<NodeId> }

module ParishRuntimeModifiers =
    let empty =
        { IsHeadworksVulnerable = false
          OpenVectorIds = Set.empty
          ActiveFloodlightPois = Set.empty
          ActiveFloodlightZones = []
          HardenedBuddyPois = Set.empty
          VhfLureActiveTonight = false
          ActiveLeveragePickups = Map.empty
          ActiveDormantPrepIds = Set.empty }
