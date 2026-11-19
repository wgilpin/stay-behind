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

module internal InteropParishMapping =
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
