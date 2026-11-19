namespace StayBehind.Core

[<Struct>]
type RoadPolylineDto =
    { Id: string
      WidthMeters: float32
      Points: Vec3[] }

[<Struct>]
type PlacedPoiDto =
    { InstanceId: string
      ChunkId: string
      Origin: Vec3
      RotationDegrees: int
      FootprintAabb: MapBounds }

[<Struct>]
type RoadsideShellDto =
    { Id: string
      Kind: RoadsideShellKind
      Origin: Vec3
      RotationDegrees: float32
      WidthMeters: float32
      DepthMeters: float32
      HeightMeters: float32
      FootprintAabb: MapBounds }

[<Struct>]
type ParishBlueprintDto =
    { Seed: uint32
      Bounds: MapBounds
      Roads: RoadPolylineDto[]
      BuaPolygon: Vec3[]
      WoodlandOb: PlacedPoiDto
      RussianGarrison: PlacedPoiDto
      Pois: PlacedPoiDto[]
      RoadsideShells: RoadsideShellDto[] }

[<Struct>]
type ParishStateDto =
    { GarrisonReserve: int
      IsRelaySabotaged: bool
      IsFuelSabotaged: bool
      IsGarrisonHqSabotaged: bool
      IsObDestroyed: bool
      OpenBreachIds: string[]
      DestroyedFixtureIds: string[]
      DiscoveredOccupationIds: string[] }

[<Struct>]
type ParishStatusSnapshotDto =
    { GarrisonReserve: int
      IsRelaySabotaged: bool
      IsFuelSabotaged: bool
      IsGarrisonHqSabotaged: bool
      IsObDestroyed: bool
      DidSquadEscapeObDestruction: bool
      DiscoveredOccupationCount: int }
    static member Empty =
        { GarrisonReserve = 0
          IsRelaySabotaged = false
          IsFuelSabotaged = false
          IsGarrisonHqSabotaged = false
          IsObDestroyed = false
          DidSquadEscapeObDestruction = false
          DiscoveredOccupationCount = 0 }

module internal InteropParishMapping =
    let openBreachIds (parish: ParishSectorState) : string[] =
        parish.FixtureStates
        |> Map.toSeq
        |> Seq.choose (fun (id, st) ->
            if st = TacticalFixtureState.Open then Some(NodeId.value id) else None)
        |> Seq.toArray

    let destroyedFixtureIds (parish: ParishSectorState) : string[] =
        parish.FixtureStates
        |> Map.toSeq
        |> Seq.choose (fun (id, st) ->
            match st with
            | TacticalFixtureState.DestroyedSilent
            | TacticalFixtureState.DestroyedBlast -> Some(NodeId.value id)
            | _ -> None)
        |> Seq.toArray

    let toParishStateDto (parish: ParishSectorState) : ParishStateDto =
        { GarrisonReserve = parish.GarrisonReserve
          IsRelaySabotaged = parish.IsRelaySabotaged
          IsFuelSabotaged = parish.IsFuelSabotaged
          IsGarrisonHqSabotaged = parish.IsGarrisonHqSabotaged
          IsObDestroyed = parish.IsObDestroyed
          OpenBreachIds = openBreachIds parish
          DestroyedFixtureIds = destroyedFixtureIds parish
          DiscoveredOccupationIds = parish.DiscoveredOccupationIds |> Set.toArray }

    let toParishStatusSnapshotDto (op: OperationState) : ParishStatusSnapshotDto =
        match op.Parish with
        | Some parish ->
            let anyLiving = op.Roster |> Map.exists (fun _ s -> not s.IsDead && s.Hp > 0)
            { GarrisonReserve = max 0 parish.GarrisonReserve
              IsRelaySabotaged = parish.IsRelaySabotaged
              IsFuelSabotaged = parish.IsFuelSabotaged
              IsGarrisonHqSabotaged = parish.IsGarrisonHqSabotaged
              IsObDestroyed = parish.IsObDestroyed
              DidSquadEscapeObDestruction = parish.IsObDestroyed && anyLiving
              DiscoveredOccupationCount = parish.DiscoveredOccupationIds.Count }
        | None -> ParishStatusSnapshotDto.Empty
    let toPlacedPoiDto (poi: PlacedPoiSpec) : PlacedPoiDto =
        { InstanceId = poi.InstanceId
          ChunkId = poi.ChunkId
          Origin = poi.Origin
          RotationDegrees = poi.RotationDegrees
          FootprintAabb = poi.FootprintAabb }

    let toRoadPolylineDto (road: RoadPolyline) : RoadPolylineDto =
        { Id = road.Id
          WidthMeters = road.WidthMeters
          Points = road.Points |> List.toArray }

    let toRoadsideShellDto (shell: RoadsideShellSpec) : RoadsideShellDto =
        { Id = shell.Id
          Kind = shell.Kind
          Origin = shell.Origin
          RotationDegrees = shell.RotationDegrees
          WidthMeters = shell.WidthMeters
          DepthMeters = shell.DepthMeters
          HeightMeters = shell.HeightMeters
          FootprintAabb = shell.FootprintAabb }

    let toParishBlueprintDto (bp: ParishBlueprint) : ParishBlueprintDto =
        { Seed = bp.Seed
          Bounds = bp.Bounds
          Roads = bp.Roads |> List.map toRoadPolylineDto |> List.toArray
          BuaPolygon = bp.BuaPolygon |> List.toArray
          WoodlandOb = toPlacedPoiDto bp.WoodlandOb
          RussianGarrison = toPlacedPoiDto bp.RussianGarrison
          Pois = bp.Pois |> List.map toPlacedPoiDto |> List.toArray
          RoadsideShells = bp.RoadsideShells |> List.map toRoadsideShellDto |> List.toArray }
