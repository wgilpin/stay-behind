namespace StayBehind.Core

open System

type SeededContainerSpec =
    { NodeId: NodeId
      Label: string
      DefaultPosition: Vec3
      Contents: SupplyBundle list }

type SiteManifest =
    { SiteId: string
      DisplayName: string
      ScenePath: string
      RecipePath: string
      HasCommsRelay: bool
      DefaultBasePatrolCount: int
      BaseQrfSeconds: float32
      InitialContainers: SeededContainerSpec list }

module SiteManifest =
    let FarmsteadId = "farmstead"
    let RoadsideRelayId = "roadside-relay"
    let WoodlandApproachId = "spike_woodland_approach"

    let FarmsteadScenePath = "res://Scenes/Maps/FarmsteadSlice1.tscn"
    let RoadsideRelayScenePath = "res://Scenes/Maps/RoadsideRelay.tscn"
    let RaidHostScenePath = "res://Scenes/Maps/RaidHost.tscn"

    let private toContainerSpecs (nodes: Map<NodeId, LootNode>) : SeededContainerSpec list =
        nodes
        |> Map.toList
        |> List.map (fun (_, node) ->
            { NodeId = node.Id
              Label = node.Label
              DefaultPosition = node.Position
              Contents = node.Contents })

    let seedWoodlandApproachContainers (seed: uint32) : Map<NodeId, LootNode> =
        let rng = DeterministicRng.create (seed + 202u)
        let r0, _ = DeterministicRng.nextUInt32 rng
        let rationsQty = 1 + int (r0 % 2u)
        Map.ofList
            [ NodeId "loot-approach-crate",
              { Id = NodeId "loot-approach-crate"
                Kind = LootNodeKind.Container
                Position = Vec3.create 8.0f 0.0f -56.0f
                Label = "Approach Crate"
                Contents =
                  [ { Kind = SupplyKind.Rations; Quantity = rationsQty }
                    { Kind = SupplyKind.Fuel; Quantity = 1 }
                    { Kind = SupplyKind.Meds; Quantity = 1 } ]
                SearchDurationSeconds = Logistics.DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None } ]

    let farmsteadManifest : SiteManifest =
        { SiteId = FarmsteadId
          DisplayName = "Farmstead"
          ScenePath = RaidHostScenePath
          RecipePath = "res://Data/MapRecipes/farmstead_route.json"
          HasCommsRelay = false
          DefaultBasePatrolCount = Simulation.FarmsteadBivouacPatrolSpawns.Length
          BaseQrfSeconds = 120.0f
          InitialContainers =
              Logistics.seedFarmsteadContainers DeterministicRng.DefaultSeed
              |> toContainerSpecs }

    let roadsideRelayManifest : SiteManifest =
        { SiteId = RoadsideRelayId
          DisplayName = "Roadside Relay"
          ScenePath = RaidHostScenePath
          RecipePath = "res://Data/MapRecipes/roadside_relay_route.json"
          HasCommsRelay = true
          DefaultBasePatrolCount = Simulation.RoadsideRelayBivouacPatrolSpawns.Length
          BaseQrfSeconds = 120.0f
          InitialContainers =
              Logistics.seedRoadsideRelayContainers (DeterministicRng.DefaultSeed + 101u)
              |> toContainerSpecs }

    let woodlandApproachManifest : SiteManifest =
        { SiteId = WoodlandApproachId
          DisplayName = "Woodland Approach"
          ScenePath = RaidHostScenePath
          RecipePath = "res://Data/MapRecipes/spike_woodland_approach.json"
          HasCommsRelay = false
          DefaultBasePatrolCount = 2
          BaseQrfSeconds = 120.0f
          InitialContainers =
              seedWoodlandApproachContainers DeterministicRng.DefaultSeed
              |> toContainerSpecs }

    let all : SiteManifest list =
        [ farmsteadManifest
          roadsideRelayManifest
          woodlandApproachManifest ]

    let toSiteId (site: RaidSiteId) : string =
        match site with
        | Farmstead -> FarmsteadId
        | RoadsideRelay -> RoadsideRelayId
        | CustomSite siteId ->
            if String.IsNullOrWhiteSpace siteId then FarmsteadId else siteId

    let fromSiteId (siteId: string) : RaidSiteId =
        if String.Equals(siteId, FarmsteadId, StringComparison.OrdinalIgnoreCase) then
            Farmstead
        elif String.Equals(siteId, RoadsideRelayId, StringComparison.OrdinalIgnoreCase) then
            RoadsideRelay
        elif String.IsNullOrWhiteSpace siteId then
            Farmstead
        else
            CustomSite siteId

    let toRaidSiteKind (site: RaidSiteId) : RaidSiteKind =
        match site with
        | RoadsideRelay -> RaidSiteKind.RoadsideRelay
        | _ -> RaidSiteKind.Farmstead

    let fromRaidSiteKind (kind: RaidSiteKind) : RaidSiteId =
        match kind with
        | RaidSiteKind.RoadsideRelay -> RoadsideRelay
        | _ -> Farmstead

    let tryFind (siteId: string) : SiteManifest option =
        if String.IsNullOrWhiteSpace siteId then
            None
        else
            all
            |> List.tryFind (fun m -> String.Equals(m.SiteId, siteId, StringComparison.OrdinalIgnoreCase))

    let getOrDefault (siteId: string) : SiteManifest =
        tryFind siteId |> Option.defaultValue farmsteadManifest

    let cycleNextSite (current: RaidSiteId) : RaidSiteId =
        let currentId = toSiteId current
        let ids = all |> List.map (fun m -> m.SiteId)
        match ids |> List.tryFindIndex (fun id -> String.Equals(id, currentId, StringComparison.OrdinalIgnoreCase)) with
        | Some idx ->
            let nextId = ids.[(idx + 1) % ids.Length]
            fromSiteId nextId
        | None -> RoadsideRelay

    let seedContainersForSite (seed: uint32) (site: RaidSiteId) : Map<NodeId, LootNode> =
        match site with
        | Farmstead -> Logistics.seedFarmsteadContainers seed
        | RoadsideRelay -> Logistics.seedRoadsideRelayContainers (seed + 101u)
        | CustomSite siteId when String.Equals(siteId, WoodlandApproachId, StringComparison.OrdinalIgnoreCase) ->
            seedWoodlandApproachContainers seed
        | CustomSite _ -> Map.empty

    let seedAllSiteIntel (seed: uint32) : Map<RaidSiteId, SiteIntelState> =
        all
        |> List.map (fun manifest ->
            let site = fromSiteId manifest.SiteId
            site,
            { Site = site
              Containers = seedContainersForSite seed site })
        |> Map.ofList
