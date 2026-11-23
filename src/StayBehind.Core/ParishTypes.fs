namespace StayBehind.Core

open System

type RoadPolyline =
    { Id: string
      WidthMeters: float32
      Points: Vec3 list }

type PlacedPoiSpec =
    { InstanceId: string
      ChunkId: string
      Origin: Vec3
      RotationDegrees: int
      FootprintAabb: MapBounds }

type RoadsideShellKind =
    | CottageShell = 0
    | TerraceShell = 1
    | GardenHedge = 2

type RoadsideShellSpec =
    { Id: string
      Kind: RoadsideShellKind
      Origin: Vec3
      RotationDegrees: float32
      WidthMeters: float32
      DepthMeters: float32
      HeightMeters: float32
      FootprintAabb: MapBounds }

type ParishBlueprint =
    { Seed: uint32
      Bounds: MapBounds
      Roads: RoadPolyline list
      BuaPolygon: Vec3 list
      WoodlandOb: PlacedPoiSpec
      RussianGarrison: PlacedPoiSpec
      Pois: PlacedPoiSpec list
      RoadsideShells: RoadsideShellSpec list }

type ParishSectorState =
    { Blueprint: ParishBlueprint
      GarrisonReserve: int
      IsRelaySabotaged: bool
      IsFuelSabotaged: bool
      IsGarrisonHqSabotaged: bool
      PersistentContainers: Map<NodeId, LootNode>
      FieldStashes: Map<NodeId, LootNode>
      FixtureStates: Map<NodeId, TacticalFixtureState>
      DiscoveredOccupationIds: Set<string>
      IsObDestroyed: bool
      NightMinutes: float32
      KilledPatrolIdsTonight: Set<ActorId>
      ClearedPoiIdsTonight: Set<string>
      SabotageGraph: SabotageGraphState
      SectorHardening: Map<string, SectorHardeningState> }

type OperationState =
    { Day: int
      MaxDays: int
      HideoutCompromise: int
      ParishAlert: int
      DroneCharge: float32
      Supplies: SupplyStock
      Armoury: ArmouryStock
      Weather: WeatherCondition
      TargetSite: RaidSiteId
      Sites: Map<RaidSiteId, SiteIntelState>
      Roster: Map<ActorId, PersistentSoldier>
      Seed: uint32
      HasRadioWeatherIntel: bool
      HasRadioPatrolIntel: bool
      WasForcedBugOut: bool
      Grenades: int
      Outcome: OperationOutcome
      Parish: ParishSectorState option }
    member this.FirstAidKits = this.Supplies.Meds
    member this.TargetSiteId =
        match this.TargetSite with
        | Farmstead -> "farmstead"
        | RoadsideRelay -> "roadside-relay"
        | CustomSite siteId -> siteId

module ParishIds =
    let ParishMaxDays = 7
    let DefaultGarrisonReserve = 28
    let ParishSectorSiteId = "parish_sector"
    let ParishLocalAlertRadiusMeters = 85.0f
    let ParishBaseQrfSeconds = 25.0f
    let ParishMaxLivingActiveEnemies = 20

    let isParishSiteId (siteId: string) : bool =
        not (String.IsNullOrWhiteSpace siteId)
        && String.Equals(siteId, ParishSectorSiteId, StringComparison.OrdinalIgnoreCase)

    let tryInstancePrefix (rawId: string) : string option =
        if String.IsNullOrWhiteSpace rawId then
            None
        else
            let sep = rawId.IndexOf(':')
            if sep > 0 && sep + 1 < rawId.Length then
                Some(rawId.Substring(0, sep))
            else
                None

    let isWithinLocalAlertScope
        (isParishRaid: bool)
        (eventPos: Vec3)
        (eventPrefixOpt: string option)
        (memberId: ActorId)
        (memberPos: Vec3)
        : bool =
        if not isParishRaid then
            true
        else
            let distOk =
                Vec3.distance (Vec3.flattenXZ memberPos) (Vec3.flattenXZ eventPos) <= ParishLocalAlertRadiusMeters
            let prefixOk =
                match eventPrefixOpt, tryInstancePrefix (ActorId.value memberId) with
                | Some ep, Some mp -> String.Equals(ep, mp, StringComparison.Ordinal)
                | _ -> false
            distOk || prefixOk

    let WoodlandBaseInstanceId = "woodland_base"
    let WoodlandBaseChunkId = "woodland_base"
    let FarmsteadPoiInstanceId = "farmstead_poi"
    let FarmsteadPoiChunkId = "farmstead_poi"
    let RoadsideRelayPoiInstanceId = "roadside_relay_poi"
    let RoadsideRelayPoiChunkId = "roadside_relay_poi"
    let RussianGarrisonPoiInstanceId = "russian_garrison_poi"
    let RussianGarrisonPoiChunkId = "russian_garrison_poi"
    let ScavengeCottagePoiChunkId = "scavenge_cottage_poi"

    let namespaceNodeId (instanceId: string) (localNodeId: NodeId) : NodeId =
        let raw = NodeId.value localNodeId
        let prefix = instanceId + ":"
        if raw.StartsWith(prefix, StringComparison.Ordinal) then
            localNodeId
        else
            NodeId(prefix + raw)

    let trySplitNamespacedNodeId (nodeId: NodeId) : (string * string) option =
        let raw = NodeId.value nodeId
        let sep = raw.IndexOf(':')
        if sep > 0 && sep + 1 < raw.Length then
            Some(raw.Substring(0, sep), raw.Substring(sep + 1))
        else
            None
