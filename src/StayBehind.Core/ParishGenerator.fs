namespace StayBehind.Core

open System

module ParishGenerator =
    let ParishBounds = ParishCottages.ParishBounds

    let private PoiHalfExtent = 30.0f
    let private MinObToGarrisonDistance = 150.0f

    let aabbOverlaps (a: MapBounds) (b: MapBounds) : bool =
        ParishCottages.aabbOverlaps a b

    let aabbInside (outer: MapBounds) (inner: MapBounds) : bool =
        ParishCottages.aabbInside outer inner

    let aabbClearsRoad (box: MapBounds) (road: RoadPolyline) (extraMargin: float32) : bool =
        ParishCottages.aabbClearsRoad box road extraMargin

    let private nextCardinalRotation (rng: DeterministicRng) : int * DeterministicRng =
        let v, nextRng = DeterministicRng.nextUInt32 rng
        int (v % 4u) * 90, nextRng

    let private makePoi (instanceId: string) (chunkId: string) (origin: Vec3) (rotDeg: int) : PlacedPoiSpec =
        ParishCottages.makePoiWithHalfExtent instanceId chunkId origin rotDeg PoiHalfExtent

    let private isBlueprintValid (bp: ParishBlueprint) : bool =
        let allPois = [ bp.WoodlandOb; bp.RussianGarrison ] @ bp.Pois
        let obDist = Vec3.distance (Vec3.flattenXZ bp.WoodlandOb.Origin) (Vec3.flattenXZ bp.RussianGarrison.Origin)
        let poisInside = allPois |> List.forall (fun p -> aabbInside bp.Bounds p.FootprintAabb)
        let mutable poisDisjoint = true
        for i in 0 .. allPois.Length - 1 do
            for j in i + 1 .. allPois.Length - 1 do
                if aabbOverlaps allPois.[i].FootprintAabb allPois.[j].FootprintAabb then
                    poisDisjoint <- false

        let roadsValid =
            not (List.isEmpty bp.Roads)
            && (bp.Roads |> List.forall (fun r -> r.Points.Length >= 2 && r.WidthMeters > 0.0f))

        let buaValid =
            bp.BuaPolygon.Length >= 4
            && (bp.BuaPolygon
                |> List.forall (fun v ->
                    v.X >= bp.Bounds.MinX && v.X <= bp.Bounds.MaxX && v.Z >= bp.Bounds.MinZ && v.Z <= bp.Bounds.MaxZ))

        let cottages =
            bp.Pois
            |> List.filter (fun p -> String.Equals(p.ChunkId, ParishIds.ScavengeCottagePoiChunkId, StringComparison.OrdinalIgnoreCase))
        let cottagesValid =
            cottages.Length >= 2
            && cottages.Length <= 3
            && (cottages |> List.forall (fun c -> bp.Roads |> List.forall (fun r -> aabbClearsRoad c.FootprintAabb r 0.5f)))

        let shellsValid =
            bp.RoadsideShells.Length >= 4
            && (bp.RoadsideShells
                |> List.forall (fun s ->
                    aabbInside bp.Bounds s.FootprintAabb
                    && (allPois |> List.forall (fun p -> not (aabbOverlaps s.FootprintAabb p.FootprintAabb)))
                    && (bp.Roads |> List.forall (fun r -> aabbClearsRoad s.FootprintAabb r 0.5f))))

        obDist >= MinObToGarrisonDistance && poisInside && poisDisjoint && roadsValid && buaValid && cottagesValid && shellsValid

    let private buildCandidate (seed: uint32) (attemptSeed: uint32) : ParishBlueprint =
        let rng0 = DeterministicRng.create attemptSeed
        let obX, rng1 = ParishCottages.nextRange rng0 -36.0f 36.0f
        let obZ, rng2 = ParishCottages.nextRange rng1 85.0f 88.5f
        let garrisonX, rng3 =
            let sign = if obX >= 0.0f then -1.0f else 1.0f
            let mag, nextR = ParishCottages.nextRange rng2 8.0f 42.0f
            sign * mag, nextR
        let garrisonZ, rng4 = ParishCottages.nextRange rng3 -88.5f -85.0f

        let swapRoll, rng5 = DeterministicRng.nextUInt32 rng4
        let farmOnWest = (swapRoll % 2u) = 0u
        let westX, rng6 = ParishCottages.nextRange rng5 -58.0f -54.0f
        let westZ, rng7 = ParishCottages.nextRange rng6 -18.0f 18.0f
        let eastX, rng8 = ParishCottages.nextRange rng7 54.0f 58.0f
        let eastZ, rng9 = ParishCottages.nextRange rng8 -18.0f 18.0f
        let farmRot, rng10 = nextCardinalRotation rng9
        let relayRot, rng11 = nextCardinalRotation rng10

        let farmOrigin, relayOrigin =
            if farmOnWest then
                Vec3.create westX 0.0f westZ, Vec3.create eastX 0.0f eastZ
            else
                Vec3.create eastX 0.0f eastZ, Vec3.create westX 0.0f westZ

        let woodlandOb = makePoi ParishIds.WoodlandBaseInstanceId ParishIds.WoodlandBaseChunkId (Vec3.create obX 0.0f obZ) 0
        let garrison = makePoi ParishIds.RussianGarrisonPoiInstanceId ParishIds.RussianGarrisonPoiChunkId (Vec3.create garrisonX 0.0f garrisonZ) 180
        let farmPoi = makePoi ParishIds.FarmsteadPoiInstanceId ParishIds.FarmsteadPoiChunkId farmOrigin farmRot
        let relayPoi = makePoi ParishIds.RoadsideRelayPoiInstanceId ParishIds.RoadsideRelayPoiChunkId relayOrigin relayRot
        let fixedPois = [ farmPoi; relayPoi ]

        let bend1X, rng12 = ParishCottages.nextRange rng11 -5.0f 5.0f
        let bend2X, rng13 = ParishCottages.nextRange rng12 -5.0f 5.0f
        let bend3X, rng14 = ParishCottages.nextRange rng13 -5.0f 5.0f
        let crossZ, rng15 = ParishCottages.nextRange rng14 -4.0f 4.0f

        let mainRoad : RoadPolyline =
            { Id = "road-main"
              WidthMeters = 6.0f
              Points =
                [ Vec3.create (bend1X * 0.5f) 0.0f 114.0f
                  Vec3.create bend1X 0.0f 48.0f
                  Vec3.create bend2X 0.0f 0.0f
                  Vec3.create bend3X 0.0f -48.0f
                  Vec3.create (bend3X * 0.5f) 0.0f -114.0f ] }

        let crossRoad : RoadPolyline =
            { Id = "road-cross"
              WidthMeters = 5.0f
              Points =
                [ Vec3.create -21.0f 0.0f crossZ
                  Vec3.create bend2X 0.0f crossZ
                  Vec3.create 21.0f 0.0f crossZ ] }

        let roads = [ mainRoad; crossRoad ]

        let buaPolygon =
            [ Vec3.create -22.0f 0.0f -46.0f
              Vec3.create 22.0f 0.0f -46.0f
              Vec3.create 24.0f 0.0f 0.0f
              Vec3.create 22.0f 0.0f 46.0f
              Vec3.create -22.0f 0.0f 46.0f
              Vec3.create -24.0f 0.0f 0.0f ]

        let fixedPoiBoxes =
            ([ woodlandOb; garrison ] @ fixedPois)
            |> List.map (fun p -> p.FootprintAabb)

        let cottages, rng16 = ParishCottages.placeScavengeCottages rng15 mainRoad roads fixedPoiBoxes
        let pois = fixedPois @ cottages
        let allPoiBoxes =
            ([ woodlandOb; garrison ] @ pois)
            |> List.map (fun p -> p.FootprintAabb)

        let shells, _ = ParishCottages.buildRoadsideShells rng16 mainRoad roads allPoiBoxes

        { Seed = seed
          Bounds = ParishBounds
          Roads = roads
          BuaPolygon = buaPolygon
          WoodlandOb = woodlandOb
          RussianGarrison = garrison
          Pois = pois
          RoadsideShells = shells }

    let private fallbackBlueprint (seed: uint32) : ParishBlueprint =
        let woodlandOb = makePoi ParishIds.WoodlandBaseInstanceId ParishIds.WoodlandBaseChunkId (Vec3.create 0.0f 0.0f 86.0f) 0
        let garrison = makePoi ParishIds.RussianGarrisonPoiInstanceId ParishIds.RussianGarrisonPoiChunkId (Vec3.create 0.0f 0.0f -86.0f) 180
        let farmPoi = makePoi ParishIds.FarmsteadPoiInstanceId ParishIds.FarmsteadPoiChunkId (Vec3.create -56.0f 0.0f 6.0f) 0
        let relayPoi = makePoi ParishIds.RoadsideRelayPoiInstanceId ParishIds.RoadsideRelayPoiChunkId (Vec3.create 56.0f 0.0f -6.0f) 180
        let cottage1 = ParishCottages.makePoiWithHalfExtent "scavenge_cottage_01" ParishIds.ScavengeCottagePoiChunkId (Vec3.create -14.5f 0.0f -43.0f) 90 ParishCottages.ScavengeCottageHalfExtent
        let cottage2 = ParishCottages.makePoiWithHalfExtent "scavenge_cottage_02" ParishIds.ScavengeCottagePoiChunkId (Vec3.create 14.5f 0.0f 43.0f) 270 ParishCottages.ScavengeCottageHalfExtent
        let pois = [ farmPoi; relayPoi; cottage1; cottage2 ]
        let mainRoad : RoadPolyline =
            { Id = "road-main"
              WidthMeters = 6.0f
              Points = [ Vec3.create 0.0f 0.0f 114.0f; Vec3.create 0.0f 0.0f -114.0f ] }
        let crossRoad : RoadPolyline =
            { Id = "road-cross"
              WidthMeters = 5.0f
              Points = [ Vec3.create -20.0f 0.0f 0.0f; Vec3.create 20.0f 0.0f 0.0f ] }
        let roads = [ mainRoad; crossRoad ]
        let allPoiBoxes = ([ woodlandOb; garrison ] @ pois) |> List.map (fun p -> p.FootprintAabb)
        let shells, _ = ParishCottages.buildRoadsideShells (DeterministicRng.create 1u) mainRoad roads allPoiBoxes
        { Seed = seed
          Bounds = ParishBounds
          Roads = roads
          BuaPolygon =
            [ Vec3.create -22.0f 0.0f -46.0f
              Vec3.create 22.0f 0.0f -46.0f
              Vec3.create 22.0f 0.0f 46.0f
              Vec3.create -22.0f 0.0f 46.0f ]
          WoodlandOb = woodlandOb
          RussianGarrison = garrison
          Pois = pois
          RoadsideShells = shells }

    let generate (seed: uint32) : ParishBlueprint =
        let rec tryAttempt attempt =
            if attempt >= 16 then
                fallbackBlueprint seed
            else
                let attemptSeed = seed + uint32 attempt * 7919u
                let candidate = buildCandidate seed attemptSeed
                if isBlueprintValid candidate then
                    candidate
                else
                    tryAttempt (attempt + 1)
        tryAttempt 0

    let seedPersistentContainers (seed: uint32) (blueprint: ParishBlueprint) : Map<NodeId, LootNode> =
        let poisWithGarrison = blueprint.RussianGarrison :: blueprint.Pois
        poisWithGarrison
        |> List.fold
            (fun (acc, cottageIdx) poi ->
                if String.Equals(poi.ChunkId, ParishIds.FarmsteadPoiChunkId, StringComparison.OrdinalIgnoreCase) then
                    let seeded = Logistics.seedFarmsteadContainers seed |> ParishCottages.namespaceContainers poi.InstanceId
                    Map.fold (fun m k v -> Map.add k v m) acc seeded, cottageIdx
                elif String.Equals(poi.ChunkId, ParishIds.RoadsideRelayPoiChunkId, StringComparison.OrdinalIgnoreCase) then
                    let seeded = Logistics.seedRoadsideRelayContainers (seed + 101u) |> ParishCottages.namespaceContainers poi.InstanceId
                    Map.fold (fun m k v -> Map.add k v m) acc seeded, cottageIdx
                elif String.Equals(poi.ChunkId, ParishIds.RussianGarrisonPoiChunkId, StringComparison.OrdinalIgnoreCase) then
                    let seeded = ParishCottages.seedGarrisonContainers seed |> ParishCottages.namespaceContainers poi.InstanceId
                    Map.fold (fun m k v -> Map.add k v m) acc seeded, cottageIdx
                elif String.Equals(poi.ChunkId, ParishIds.ScavengeCottagePoiChunkId, StringComparison.OrdinalIgnoreCase) then
                    let seeded = ParishCottages.seedScavengeCottageContainers seed cottageIdx |> ParishCottages.namespaceContainers poi.InstanceId
                    Map.fold (fun m k v -> Map.add k v m) acc seeded, cottageIdx + 1
                else
                    acc, cottageIdx)
            (Map.empty, 1)
        |> fst
