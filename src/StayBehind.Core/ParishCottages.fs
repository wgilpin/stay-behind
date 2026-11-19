namespace StayBehind.Core

open System

module ParishCottages =
    let ParishBounds = MapBounds.create -90.0f 90.0f -120.0f 120.0f
    let ScavengeCottageHalfExtent = 10.0f

    let aabbOverlaps (a: MapBounds) (b: MapBounds) : bool =
        a.MinX < b.MaxX && a.MaxX > b.MinX && a.MinZ < b.MaxZ && a.MaxZ > b.MinZ

    let aabbInside (outer: MapBounds) (inner: MapBounds) : bool =
        inner.MinX >= outer.MinX
        && inner.MaxX <= outer.MaxX
        && inner.MinZ >= outer.MinZ
        && inner.MaxZ <= outer.MaxZ

    let expandAabb (box: MapBounds) (margin: float32) : MapBounds =
        MapBounds.create (box.MinX - margin) (box.MaxX + margin) (box.MinZ - margin) (box.MaxZ + margin)

    let aabbFromCenter (center: Vec3) (halfX: float32) (halfZ: float32) : MapBounds =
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

    let nextRange (rng: DeterministicRng) (lo: float32) (hi: float32) : float32 * DeterministicRng =
        let u, nextRng = DeterministicRng.nextFloat01 rng
        lo + (hi - lo) * u, nextRng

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

    let makePoiWithHalfExtent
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

    let placeScavengeCottages
        (rng0: DeterministicRng)
        (mainRoad: RoadPolyline)
        (allRoads: RoadPolyline list)
        (fixedPoiBoxes: MapBounds list)
        : PlacedPoiSpec list * DeterministicRng =
        let countRoll, r1 = DeterministicRng.nextUInt32 rng0
        let startRoll, r2 = DeterministicRng.nextUInt32 r1
        let targetCount = 2 + int (countRoll % 2u)
        let candidateSlots =
            [ -43.0f, -1.0f; 43.0f, 1.0f; -43.0f, 1.0f; 43.0f, -1.0f
              -24.0f, -1.0f; 24.0f, 1.0f; -24.0f, 1.0f; 24.0f, -1.0f
              -68.0f, -1.0f; 68.0f, 1.0f; -68.0f, 1.0f; 68.0f, -1.0f ]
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

    let buildRoadsideShells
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

    let namespaceContainers (instanceId: string) (nodes: Map<NodeId, LootNode>) : Map<NodeId, LootNode> =
        nodes
        |> Map.toSeq
        |> Seq.map (fun (localId, node) ->
            let fullId = ParishIds.namespaceNodeId instanceId localId
            fullId, { node with Id = fullId })
        |> Map.ofSeq

    let seedScavengeCottageContainers (seed: uint32) (cottageIndex: int) : Map<NodeId, LootNode> =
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

    let seedGarrisonContainers (seed: uint32) : Map<NodeId, LootNode> =
        let rng0 = DeterministicRng.create (seed + 409u)
        let r0, rng1 = DeterministicRng.nextUInt32 rng0
        let r1, rng2 = DeterministicRng.nextUInt32 rng1
        let r2, _ = DeterministicRng.nextUInt32 rng2
        let nodes =
            [ { Id = NodeId "loot-garrison-armoury"
                Kind = LootNodeKind.Container
                Position = Vec3.create -8.0f 0.0f -6.0f
                Label = "Garrison Armoury Crate"
                Contents =
                  [ { Kind = SupplyKind.Ammo545; Quantity = 30 }
                    { Kind = SupplyKind.Grenades; Quantity = 1 + int (r0 % 2u) }
                    { Kind = SupplyKind.DemoParts; Quantity = 1 } ]
                SearchDurationSeconds = Logistics.DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None }
              { Id = NodeId "loot-garrison-stores"
                Kind = LootNodeKind.Container
                Position = Vec3.create 8.0f 0.0f 6.0f
                Label = "Garrison Quartermaster Stores"
                Contents =
                  [ { Kind = SupplyKind.Rations; Quantity = 1 + int (r1 % 2u) }
                    { Kind = SupplyKind.Meds; Quantity = 1 + int (r2 % 2u) }
                    { Kind = SupplyKind.Fuel; Quantity = 1 } ]
                SearchDurationSeconds = Logistics.DefaultContainerSearchSeconds
                IsCorpseDiscovered = false
                CheckInRemainingSeconds = None } ]
        nodes |> List.map (fun n -> n.Id, n) |> Map.ofList
