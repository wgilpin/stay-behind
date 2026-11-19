namespace StayBehind.Core

open System

module ParishGenerator =
    let ParishBounds = MapBounds.create -90.0f 90.0f -120.0f 120.0f

    let private PoiHalfExtent = 30.0f
    let private ScavengeCottageHalfExtent = 10.0f
    let private MinObToGarrisonDistance = 150.0f

    let aabbOverlaps (a: MapBounds) (b: MapBounds) : bool =
        a.MinX < b.MaxX && a.MaxX > b.MinX && a.MinZ < b.MaxZ && a.MaxZ > b.MinZ

    let aabbInside (outer: MapBounds) (inner: MapBounds) : bool =
        inner.MinX >= outer.MinX
        && inner.MaxX <= outer.MaxX
        && inner.MinZ >= outer.MinZ
        && inner.MaxZ <= outer.MaxZ

    let private expandAabb (box: MapBounds) (margin: float32) : MapBounds =
        MapBounds.create (box.MinX - margin) (box.MaxX + margin) (box.MinZ - margin) (box.MaxZ + margin)

    let private aabbFromCenter (center: Vec3) (halfX: float32) (halfZ: float32) : MapBounds =
        MapBounds.create (center.X - halfX) (center.X + halfX) (center.Z - halfZ) (center.Z + halfZ)

    let private pointToSegmentDistanceXZ (p: Vec3) (a: Vec3) (b: Vec3) : float32 =
        let abx = b.X - a.X
        let abz = b.Z - a.Z
        let lenSq = abx * abx + abz * abz
        if lenSq <= 1e-6f then
            let dx = p.X - a.X
            let dz = p.Z - a.Z
            MathF.Sqrt(dx * dx + dz * dz)
        else
            let t = Math.Clamp(((p.X - a.X) * abx + (p.Z - a.Z) * abz) / lenSq, 0.0f, 1.0f)
            let cx = a.X + abx * t
            let cz = a.Z + abz * t
            let dx = p.X - cx
            let dz = p.Z - cz
            MathF.Sqrt(dx * dx + dz * dz)

    let private segmentIntersectsAabbXZ (a: Vec3) (b: Vec3) (box: MapBounds) : bool =
        let mutable tMin = 0.0f
        let mutable tMax = 1.0f
        let dx = b.X - a.X
        let dz = b.Z - a.Z
        let clip (p: float32) (q: float32) =
            if MathF.Abs(p) <= 1e-6f then
                q >= 0.0f
            else
                let r = q / p
                if p < 0.0f then
                    if r > tMax then false
                    else
                        if r > tMin then tMin <- r
                        true
                else
                    if r < tMin then false
                    else
                        if r < tMax then tMax <- r
                        true
        clip -dx (a.X - box.MinX)
        && clip dx (box.MaxX - a.X)
        && clip -dz (a.Z - box.MinZ)
        && clip dz (box.MaxZ - a.Z)

    let aabbClearsRoad (box: MapBounds) (road: RoadPolyline) (extraMargin: float32) : bool =
        let required = road.WidthMeters * 0.5f + max 0.0f extraMargin
        let corners =
            [ Vec3.create box.MinX 0.0f box.MinZ
              Vec3.create box.MaxX 0.0f box.MinZ
              Vec3.create box.MaxX 0.0f box.MaxZ
              Vec3.create box.MinX 0.0f box.MaxZ
              Vec3.create ((box.MinX + box.MaxX) * 0.5f) 0.0f ((box.MinZ + box.MaxZ) * 0.5f) ]
        road.Points
        |> List.pairwise
        |> List.forall (fun (a, b) ->
            not (segmentIntersectsAabbXZ a b box)
            && (corners |> List.forall (fun c -> pointToSegmentDistanceXZ c a b >= required)))

    let private nextRange (rng: DeterministicRng) (lo: float32) (hi: float32) : float32 * DeterministicRng =
        let u, nextRng = DeterministicRng.nextFloat01 rng
        lo + (hi - lo) * u, nextRng

    let private nextCardinalRotation (rng: DeterministicRng) : int * DeterministicRng =
        let v, nextRng = DeterministicRng.nextUInt32 rng
        int (v % 4u) * 90, nextRng

    let private interpolateRoadX (points: Vec3 list) (z: float32) : float32 =
        let pairs = points |> List.pairwise
        match pairs |> List.tryFind (fun (a, b) -> (z >= min a.Z b.Z) && (z <= max a.Z b.Z)) with
        | Some(a, b) ->
            let dz = b.Z - a.Z
            if MathF.Abs(dz) <= 1e-5f then
                a.X
            else
                let t = Math.Clamp((z - a.Z) / dz, 0.0f, 1.0f)
                a.X + (b.X - a.X) * t
        | None -> 0.0f

    let private makePoiWithHalfExtent
        (instanceId: string)
        (chunkId: string)
        (origin: Vec3)
        (rotDeg: int)
        (halfExtent: float32)
        : PlacedPoiSpec =
        { InstanceId = instanceId
          ChunkId = chunkId
          Origin = origin
          RotationDegrees = rotDeg
          FootprintAabb = aabbFromCenter origin halfExtent halfExtent }

    let private makePoi (instanceId: string) (chunkId: string) (origin: Vec3) (rotDeg: int) : PlacedPoiSpec =
        makePoiWithHalfExtent instanceId chunkId origin rotDeg PoiHalfExtent

    let private placeScavengeCottages
        (rng0: DeterministicRng)
        (mainRoad: RoadPolyline)
        (allRoads: RoadPolyline list)
        (fixedPoiBoxes: MapBounds list)
        : PlacedPoiSpec list * DeterministicRng =
        let countRoll, r1 = DeterministicRng.nextUInt32 rng0
        let startRoll, r2 = DeterministicRng.nextUInt32 r1
        let targetCount = 2 + int (countRoll % 2u)
        let candidateSlots =
            [ -43.0f, -1.0f
              43.0f, 1.0f
              -43.0f, 1.0f
              43.0f, -1.0f
              -24.0f, -1.0f
              24.0f, 1.0f
              -24.0f, 1.0f
              24.0f, -1.0f
              -68.0f, -1.0f
              68.0f, 1.0f
              -68.0f, 1.0f
              68.0f, -1.0f ]
        let offset = int (startRoll % uint32 candidateSlots.Length)
        let rotatedSlots =
            [ for i in 0 .. candidateSlots.Length - 1 -> candidateSlots.[(i + offset) % candidateSlots.Length] ]

        let mutable rng = r2
        let mutable placed : PlacedPoiSpec list = []

        for zBase, sideSign in rotatedSlots do
            if placed.Length < targetCount then
                let zJitter, rNext1 = nextRange rng -1.5f 1.5f
                let setback, rNext2 = nextRange rNext1 1.5f 3.5f
                rng <- rNext2

                let z = zBase + zJitter
                let roadX = interpolateRoadX mainRoad.Points z
                let offsetX = mainRoad.WidthMeters * 0.5f + ScavengeCottageHalfExtent + setback
                let origin = Vec3.create (roadX + sideSign * offsetX) 0.0f z
                let box = aabbFromCenter origin ScavengeCottageHalfExtent ScavengeCottageHalfExtent
                let paddedBox = expandAabb box 1.0f

                let insideBounds = aabbInside ParishBounds box
                let clearsFixedPois = fixedPoiBoxes |> List.forall (fun p -> not (aabbOverlaps paddedBox p))
                let clearsCottages = placed |> List.forall (fun c -> not (aabbOverlaps paddedBox c.FootprintAabb))
                let clearsRoads = allRoads |> List.forall (fun rd -> aabbClearsRoad box rd 0.75f)

                if insideBounds && clearsFixedPois && clearsCottages && clearsRoads then
                    let idx = placed.Length + 1
                    let rotDeg = if sideSign < 0.0f then 90 else 270
                    let spec =
                        makePoiWithHalfExtent
                            (sprintf "scavenge_cottage_%02d" idx)
                            ParishIds.ScavengeCottagePoiChunkId
                            origin
                            rotDeg
                            ScavengeCottageHalfExtent
                    placed <- placed @ [ spec ]

        placed, rng

    let private buildRoadsideShells
        (rng0: DeterministicRng)
        (mainRoad: RoadPolyline)
        (allRoads: RoadPolyline list)
        (poiBoxes: MapBounds list)
        : RoadsideShellSpec list * DeterministicRng =
        let zSlots = [ -40.0f; -26.0f; -12.0f; 12.0f; 26.0f; 40.0f ]
        let mutable rng = rng0
        let mutable accepted : RoadsideShellSpec list = []
        let mutable idx = 0

        for zBase in zSlots do
            for sideSign in [ -1.0f; 1.0f ] do
                idx <- idx + 1
                let kindRoll, r1 = DeterministicRng.nextUInt32 rng
                let zJitter, r2 = nextRange r1 -1.5f 1.5f
                let extraSetback, r3 = nextRange r2 1.8f 3.4f
                rng <- r3

                let kind, width, depth, height =
                    match int (kindRoll % 3u) with
                    | 0 -> RoadsideShellKind.CottageShell, 8.5f, 6.2f, 5.2f
                    | 1 -> RoadsideShellKind.TerraceShell, 10.0f, 6.0f, 5.6f
                    | _ -> RoadsideShellKind.GardenHedge, 7.0f, 1.6f, 1.5f

                let z = zBase + zJitter
                let roadX = interpolateRoadX mainRoad.Points z
                // Orient front face along the N-S road (depth along X, width along Z).
                let halfX = depth * 0.5f
                let halfZ = width * 0.5f
                let offsetX = mainRoad.WidthMeters * 0.5f + halfX + extraSetback
                let origin = Vec3.create (roadX + sideSign * offsetX) 0.0f z
                let box = aabbFromCenter origin halfX halfZ
                let paddedBox = expandAabb box 0.8f

                let insideBounds = aabbInside ParishBounds box
                let clearsPois = poiBoxes |> List.forall (fun p -> not (aabbOverlaps paddedBox p))
                let clearsExisting = accepted |> List.forall (fun s -> not (aabbOverlaps paddedBox s.FootprintAabb))
                let clearsRoads = allRoads |> List.forall (fun rd -> aabbClearsRoad box rd 0.75f)

                if insideBounds && clearsPois && clearsExisting && clearsRoads then
                    let rotDeg = if sideSign < 0.0f then 90.0f else 270.0f
                    accepted <-
                        accepted
                        @ [ { Id = sprintf "bua-shell-%02d" idx
                              Kind = kind
                              Origin = origin
                              RotationDegrees = rotDeg
                              WidthMeters = width
                              DepthMeters = depth
                              HeightMeters = height
                              FootprintAabb = box } ]

        accepted, rng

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
        let obX, rng1 = nextRange rng0 -36.0f 36.0f
        let obZ, rng2 = nextRange rng1 85.0f 88.5f
        let garrisonX, rng3 =
            let sign = if obX >= 0.0f then -1.0f else 1.0f
            let mag, nextR = nextRange rng2 8.0f 42.0f
            sign * mag, nextR
        let garrisonZ, rng4 = nextRange rng3 -88.5f -85.0f

        let swapRoll, rng5 = DeterministicRng.nextUInt32 rng4
        let farmOnWest = (swapRoll % 2u) = 0u
        let westX, rng6 = nextRange rng5 -58.0f -54.0f
        let westZ, rng7 = nextRange rng6 -18.0f 18.0f
        let eastX, rng8 = nextRange rng7 54.0f 58.0f
        let eastZ, rng9 = nextRange rng8 -18.0f 18.0f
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

        let bend1X, rng12 = nextRange rng11 -5.0f 5.0f
        let bend2X, rng13 = nextRange rng12 -5.0f 5.0f
        let bend3X, rng14 = nextRange rng13 -5.0f 5.0f
        let crossZ, rng15 = nextRange rng14 -4.0f 4.0f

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

        let cottages, rng16 = placeScavengeCottages rng15 mainRoad roads fixedPoiBoxes
        let pois = fixedPois @ cottages
        let allPoiBoxes =
            ([ woodlandOb; garrison ] @ pois)
            |> List.map (fun p -> p.FootprintAabb)

        let shells, _ = buildRoadsideShells rng16 mainRoad roads allPoiBoxes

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
        let cottage1 = makePoiWithHalfExtent "scavenge_cottage_01" ParishIds.ScavengeCottagePoiChunkId (Vec3.create -14.5f 0.0f -43.0f) 90 ScavengeCottageHalfExtent
        let cottage2 = makePoiWithHalfExtent "scavenge_cottage_02" ParishIds.ScavengeCottagePoiChunkId (Vec3.create 14.5f 0.0f 43.0f) 270 ScavengeCottageHalfExtent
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
        let shells, _ = buildRoadsideShells (DeterministicRng.create 1u) mainRoad roads allPoiBoxes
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

    let private namespaceContainers (instanceId: string) (nodes: Map<NodeId, LootNode>) : Map<NodeId, LootNode> =
        nodes
        |> Map.toSeq
        |> Seq.map (fun (localId, node) ->
            let fullId = ParishIds.namespaceNodeId instanceId localId
            fullId, { node with Id = fullId })
        |> Map.ofSeq

    let private seedScavengeCottageContainers (seed: uint32) (cottageIndex: int) : Map<NodeId, LootNode> =
        let rng0 = DeterministicRng.create (seed + uint32 (cottageIndex * 313 + 701))
        let r0, rng1 = DeterministicRng.nextUInt32 rng0
        let r1, rng2 = DeterministicRng.nextUInt32 rng1
        let r2, _ = DeterministicRng.nextUInt32 rng2
        let extraSupply =
            match int (r2 % 3u) with
            | 0 -> { Kind = SupplyKind.Fuel; Quantity = 1 }
            | 1 -> { Kind = SupplyKind.Batteries; Quantity = 1 }
            | _ -> { Kind = SupplyKind.Ammo22Lr; Quantity = 10 }
        let nodes =
            [ { Id = NodeId "loot-pantry"
                Kind = LootNodeKind.Container
                Position = Vec3.create -3.5f 0.0f -2.0f
                Label = "Cottage Pantry"
                Contents =
                  [ { Kind = SupplyKind.Rations; Quantity = 1 + int (r0 % 2u) }
                    extraSupply ]
                SearchDurationSeconds = Logistics.DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-study"
                Kind = LootNodeKind.Container
                Position = Vec3.create 3.5f 0.0f 2.0f
                Label = "Cottage Study"
                Contents =
                  [ { Kind = SupplyKind.Meds; Quantity = 1 + int (r1 % 2u) }
                    { Kind = SupplyKind.Ammo556; Quantity = 15 } ]
                SearchDurationSeconds = Logistics.DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None } ]
        nodes |> List.map (fun n -> n.Id, n) |> Map.ofList

    let seedPersistentContainers (seed: uint32) (blueprint: ParishBlueprint) : Map<NodeId, LootNode> =
        blueprint.Pois
        |> List.fold
            (fun (acc, cottageIdx) poi ->
                if String.Equals(poi.ChunkId, ParishIds.FarmsteadPoiChunkId, StringComparison.OrdinalIgnoreCase) then
                    let seeded = Logistics.seedFarmsteadContainers seed |> namespaceContainers poi.InstanceId
                    Map.fold (fun m k v -> Map.add k v m) acc seeded, cottageIdx
                elif String.Equals(poi.ChunkId, ParishIds.RoadsideRelayPoiChunkId, StringComparison.OrdinalIgnoreCase) then
                    let seeded = Logistics.seedRoadsideRelayContainers (seed + 101u) |> namespaceContainers poi.InstanceId
                    Map.fold (fun m k v -> Map.add k v m) acc seeded, cottageIdx
                elif String.Equals(poi.ChunkId, ParishIds.ScavengeCottagePoiChunkId, StringComparison.OrdinalIgnoreCase) then
                    let seeded = seedScavengeCottageContainers seed cottageIdx |> namespaceContainers poi.InstanceId
                    Map.fold (fun m k v -> Map.add k v m) acc seeded, cottageIdx + 1
                else
                    acc, cottageIdx)
            (Map.empty, 1)
        |> fst
