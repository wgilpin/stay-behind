module StayBehind.Core.Tests.SiteLootDemolitionPrepTests

open System
open System.Globalization
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private loadStayBehindAssembly (contextName: string) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
    loadCtx, asm

let private emptySensors : SensorSnapshotDto =
    SensorSnapshotDto(Array.empty, Array.empty, Array.empty, Array.empty)

let private parseNavMesh (navBody: string) : Vec3[] * int[][] =
    let vertsMatch = Regex.Match(navBody, """vertices\s*=\s*PackedVector3Array\(([^)]+)\)""")
    Assert.True(vertsMatch.Success, "Expected baked NavigationMesh vertices")

    let floats =
        vertsMatch.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
        |> Array.map (fun s -> float32 (Double.Parse(s.Trim(), CultureInfo.InvariantCulture)))

    let vertices =
        [| for i in 0 .. 3 .. floats.Length - 3 -> Vec3.create floats.[i] floats.[i + 1] floats.[i + 2] |]

    let polysMatch = Regex.Match(navBody, """polygons\s*=\s*\[(.*?)\]""", RegexOptions.Singleline)
    Assert.True(polysMatch.Success, "Expected baked NavigationMesh polygons")

    let polyRx = Regex("""PackedInt32Array\(([^)]+)\)""")

    let polygons =
        [| for m in polyRx.Matches(polysMatch.Groups.[1].Value) do
               let indices =
                   m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                   |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))

               if indices.Length >= 3 then
                   yield indices |]

    vertices, polygons

let private closestPointOnSegmentXZ (p: Vec3) (a: Vec3) (b: Vec3) : float32 =
    let abx = b.X - a.X
    let abz = b.Z - a.Z
    let denom = abx * abx + abz * abz
    let t =
        if denom <= 1e-6f then
            0.0f
        else
            Math.Clamp(((p.X - a.X) * abx + (p.Z - a.Z) * abz) / denom, 0.0f, 1.0f)

    let cx = a.X + t * abx
    let cz = a.Z + t * abz
    MathF.Sqrt((p.X - cx) * (p.X - cx) + (p.Z - cz) * (p.Z - cz))

let private pointInConvexPolygonXZ (p: Vec3) (polyPts: Vec3[]) : bool =
    let n = polyPts.Length
    let mutable pos = false
    let mutable neg = false

    for i in 0 .. n - 1 do
        let a = polyPts.[i]
        let b = polyPts.[(i + 1) % n]
        let cross = (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X)
        if cross > 1e-4f then pos <- true
        elif cross < -1e-4f then neg <- true

    not (pos && neg)

let private distanceToPolygonXZ (p: Vec3) (vertices: Vec3[]) (poly: int[]) : float32 =
    let pts = poly |> Array.map (fun idx -> vertices.[idx])
    if pointInConvexPolygonXZ p pts then
        0.0f
    else
        [| for i in 0 .. pts.Length - 1 -> closestPointOnSegmentXZ p pts.[i] pts.[(i + 1) % pts.Length] |]
        |> Array.min

let private nearestPolygonIndexXZ (p: Vec3) (vertices: Vec3[]) (polygons: int[][]) : int * float32 =
    let mutable bestIdx = -1
    let mutable bestDist = Single.MaxValue

    for i in 0 .. polygons.Length - 1 do
        let d = distanceToPolygonXZ p vertices polygons.[i]
        if d < bestDist then
            bestDist <- d
            bestIdx <- i

    bestIdx, bestDist

let private buildPolygonComponents (polygons: int[][]) : int[] =
    let vertToPolys = System.Collections.Generic.Dictionary<int, ResizeArray<int>>()

    for pIdx in 0 .. polygons.Length - 1 do
        for vIdx in polygons.[pIdx] do
            let list =
                match vertToPolys.TryGetValue(vIdx) with
                | true, existing -> existing
                | false, _ ->
                    let created = ResizeArray<int>()
                    vertToPolys.[vIdx] <- created
                    created

            list.Add(pIdx)

    let comp = Array.create polygons.Length -1
    let mutable nextComp = 0
    let queue = System.Collections.Generic.Queue<int>()

    for start in 0 .. polygons.Length - 1 do
        if comp.[start] = -1 then
            comp.[start] <- nextComp
            queue.Enqueue(start)

            while queue.Count > 0 do
                let cur = queue.Dequeue()
                for v in polygons.[cur] do
                    for nb in vertToPolys.[v] do
                        if comp.[nb] = -1 then
                            comp.[nb] <- nextComp
                            queue.Enqueue(nb)

            nextComp <- nextComp + 1

    comp

let private parseTscnWallBoxesAndCoverCells (tscnText: string) =
    let headerRx =
        Regex(
            """^\[node name="([^"]+)"(?:\s+type="([^"]+)")?(?:\s+parent="([^"]*)")?[^\]]*\]""",
            RegexOptions.Multiline
        )

    let matches = headerRx.Matches(tscnText)
    let nodes =
        [ for i in 0 .. matches.Count - 1 do
              let m = matches.[i]
              let startIdx = m.Index + m.Length
              let endIdx = if i + 1 < matches.Count then matches.[i + 1].Index else tscnText.Length
              yield m.Groups.[1].Value, m.Groups.[2].Value, m.Groups.[3].Value, tscnText.Substring(startIdx, endIdx - startIdx) ]

    let subRx = Regex("""\[sub_resource\s+type="([^"]+)"\s+id="([^"]+)"\]""")
    let subMatches = subRx.Matches(tscnText)
    let subResources =
        [ for i in 0 .. subMatches.Count - 1 do
              let m = subMatches.[i]
              let startIdx = m.Index + m.Length
              let endIdx = if i + 1 < subMatches.Count then subMatches.[i + 1].Index else tscnText.Length
              yield m.Groups.[2].Value, (m.Groups.[1].Value, tscnText.Substring(startIdx, endIdx - startIdx)) ]
        |> Map.ofList

    let tryParseTransform (body: string) =
        let m =
            Regex.Match(
                body,
                """transform\s*=\s*Transform3D\([^)]+,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*\)"""
            )
        if m.Success then
            Vec3.create
                (float32 (Double.Parse(m.Groups.[1].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[2].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[3].Value, CultureInfo.InvariantCulture)))
        else
            Vec3.zero

    let mutable parentOrigins = Map.ofList [ ".", Vec3.zero ]
    let fullPath name parent =
        match parent with
        | "" -> "."
        | "." -> name
        | p -> p + "/" + name

    for name, _, parent, body in nodes do
        let pOrigin =
            match parent with
            | ""
            | "." -> Vec3.zero
            | p -> parentOrigins |> Map.tryFind p |> Option.defaultValue Vec3.zero
        parentOrigins <- Map.add (fullPath name parent) (Vec3.add pOrigin (tryParseTransform body)) parentOrigins

    let wallBoxesXZ =
        nodes
        |> List.filter (fun (name, nType, parent, _) ->
            nType = "CollisionShape3D"
            && (parent.EndsWith("WallsBody") || parent.EndsWith("CompoundWalls"))
            && not (name.Contains("Lintel")))
        |> List.map (fun (_, _, parent, body) ->
            let shapeId = Regex.Match(body, """SubResource\("([^"]+)"\)""").Groups.[1].Value
            let _, sBody = subResources.[shapeId]
            let sizeM = Regex.Match(sBody, """size\s*=\s*Vector3\(([^,]+),\s*([^,]+),\s*([^)]+)\)""")
            let sx = float32 (Double.Parse(sizeM.Groups.[1].Value, CultureInfo.InvariantCulture))
            let sz = float32 (Double.Parse(sizeM.Groups.[3].Value, CultureInfo.InvariantCulture))
            let pOrigin = Map.find parent parentOrigins
            let c = Vec3.add pOrigin (tryParseTransform body)
            c.X - sx * 0.5f, c.X + sx * 0.5f, c.Z - sz * 0.5f, c.Z + sz * 0.5f)

    let coverCells =
        nodes
        |> List.tryFind (fun (name, nType, _, _) -> name = "CoverGridMap" && nType = "GridMap")
        |> Option.map (fun (_, _, _, body) ->
            let m = Regex.Match(body, """"cells":\s*PackedInt32Array\(([^)]+)\)""")
            if not m.Success then
                Set.empty
            else
                let ints =
                    m.Groups.[1].Value.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    |> Array.map (fun s -> Int32.Parse(s.Trim(), CultureInfo.InvariantCulture))
                [ for i in 0 .. 3 .. ints.Length - 3 do
                      let x = int (int16 (ints.[i] &&& 0xFFFF))
                      let z = int (int16 (ints.[i + 1] &&& 0xFFFF))
                      yield (x, z) ]
                |> Set.ofList)
        |> Option.defaultValue Set.empty

    let _, navBody = subResources.["NavigationMesh_roadside_relay"]
    let vertices, polygons = parseNavMesh navBody
    wallBoxesXZ, coverCells, vertices, polygons

[<Fact>]
let ``Sites_seed_asymmetric_Farmstead_and_RoadsideRelay_loot_pools_with_walkable_RoadsideRelay_nodes`` () =
    let op = Operation.createNew ()

    // AC-1: Farmstead seeds 4 containers preserving Phase 02 coords and barn/shed bundle contracts,
    // while placing RelayCodes in loot-west-yard and DemoParts in loot-east-yard
    let farmContainers = Logistics.seedFarmsteadContainers op.Seed
    Assert.Equal(4, farmContainers.Count)
    Assert.Equal<Map<NodeId, LootNode>>(farmContainers, op.Sites.[Farmstead].Containers)

    let barn = farmContainers.[NodeId "loot-barn"]
    let shed = farmContainers.[NodeId "loot-shed"]
    let westYard = farmContainers.[NodeId "loot-west-yard"]
    let eastYard = farmContainers.[NodeId "loot-east-yard"]

    Assert.Equal(Vec3.create 8.5f 0.0f -15.5f, barn.Position)
    Assert.Equal(Vec3.create -3.0f 0.0f -6.6f, shed.Position)
    Assert.Equal(Vec3.create -8.0f 0.0f -9.5f, westYard.Position)
    Assert.Equal(Vec3.create 12.2f 0.0f -10.5f, eastYard.Position)

    Assert.Equal(SupplyKind.Rations, barn.Contents.[0].Kind)
    Assert.Equal(SupplyKind.Meds, barn.Contents.[1].Kind)
    Assert.Single(shed.Contents) |> ignore
    Assert.Equal(SupplyKind.Fuel, shed.Contents.[0].Kind)
    Assert.DoesNotContain(shed.Contents, fun b -> b.Kind = SupplyKind.Batteries)

    Assert.Contains(westYard.Contents, fun b -> b.Kind = SupplyKind.Rations && b.Quantity >= 1)
    Assert.Contains(westYard.Contents, fun b -> b.Kind = SupplyKind.RelayCodes && b.Quantity = 1)
    Assert.Contains(eastYard.Contents, fun b -> b.Kind = SupplyKind.Fuel && b.Quantity >= 1)
    Assert.Contains(eastYard.Contents, fun b -> b.Kind = SupplyKind.DemoParts && b.Quantity = 1)
    Assert.Contains(eastYard.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)

    // AC-2: RoadsideRelay seeds 4 containers with pharmacy Meds/Batteries and roadside/relay DemoParts
    let relayContainers = op.Sites.[RoadsideRelay].Containers
    Assert.Equal(4, relayContainers.Count)
    Assert.Equal<Map<NodeId, LootNode>>(
        Logistics.seedRoadsideRelayContainers (op.Seed + 101u),
        relayContainers
    )

    let dispensary = relayContainers.[NodeId "loot-pharmacy-dispensary"]
    let backroom = relayContainers.[NodeId "loot-pharmacy-backroom"]
    let van = relayContainers.[NodeId "loot-roadside-van"]
    let cabinet = relayContainers.[NodeId "loot-relay-cabinet"]

    // Both pharmacy nodes sit inside RoadsidePharmacy interior bounds (center (-10.5, 0, 3), interior X [-14.1..-6.9], Z [-1.6..7.6])
    for pharmacyNode in [ dispensary; backroom ] do
        Assert.Equal(LootNodeKind.Container, pharmacyNode.Kind)
        Assert.InRange(pharmacyNode.Position.X, -13.9f, -7.1f)
        Assert.InRange(pharmacyNode.Position.Z, -1.4f, 7.4f)
        Assert.Contains(pharmacyNode.Contents, fun b -> b.Kind = SupplyKind.Meds && b.Quantity >= 1)
        Assert.Contains(pharmacyNode.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)

    Assert.Contains(van.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)
    Assert.Contains(cabinet.Contents, fun b -> b.Kind = SupplyKind.Batteries && b.Quantity >= 1)
    Assert.Contains(cabinet.Contents, fun b -> b.Kind = SupplyKind.DemoParts && b.Quantity = 1)

    // Asymmetric site loot check: RoadsideRelay carries no Rations, Fuel, or RelayCodes
    let relayKinds =
        relayContainers
        |> Map.toSeq
        |> Seq.collect (fun (_, n) -> n.Contents |> List.map (fun b -> b.Kind))
        |> Set.ofSeq
    Assert.DoesNotContain(SupplyKind.Rations, relayKinds)
    Assert.DoesNotContain(SupplyKind.Fuel, relayKinds)
    Assert.DoesNotContain(SupplyKind.RelayCodes, relayKinds)

    // Every RoadsideRelay container projects <= 0.6m XZ onto baked NavigationMesh_roadside_relay and clears walls/cover
    let repoRoot = findRepoRoot ()
    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Maps", "RoadsideRelay.tscn")
    let tscnText = File.ReadAllText(tscnPath)
    let wallBoxesXZ, coverCells, vertices, polygons = parseTscnWallBoxesAndCoverCells tscnText
    let components = buildPolygonComponents polygons
    let soldierPolyIdx, _ = nearestPolygonIndexXZ Simulation.RoadsideRelaySoldierSlots.[0].SpawnPosition vertices polygons
    let mainComp = components.[soldierPolyIdx]

    for KeyValue(NodeId idStr, node) in relayContainers do
        for minX, maxX, minZ, maxZ in wallBoxesXZ do
            let overlapsWall = node.Position.X >= minX && node.Position.X <= maxX && node.Position.Z >= minZ && node.Position.Z <= maxZ
            Assert.False(overlapsWall, $"RoadsideRelay container {idStr} at {node.Position} overlaps wall box")

        let gx = int (MathF.Floor(node.Position.X))
        let gz = int (MathF.Floor(node.Position.Z))
        Assert.False(coverCells.Contains((gx, gz)), $"RoadsideRelay container {idStr} overlaps CoverGridMap cell ({gx}, {gz})")

        let polyIdx, distXZ = nearestPolygonIndexXZ node.Position vertices polygons
        Assert.True(distXZ <= 0.6f, $"RoadsideRelay container {idStr} projected {distXZ:F3}m > 0.6m from NavigationMesh_roadside_relay")
        Assert.Equal(mainComp, components.[polyIdx])

[<Fact>]
let ``ResolveRaid_persists_per_site_container_depletion_across_visits_and_folds_DemoParts_and_RelayCodes`` () =
    let op0 = Operation.createNew ()
    Assert.Equal(Farmstead, op0.TargetSite)

    // 1. Day 1 on Farmstead: partial search in Fighting Order (takes RelayCodes, leaves Rations) + full search with bergen (DemoParts + Fuel)
    let raid1 = Operation.beginRaid op0
    Assert.Equal(4, raid1.LootNodes.Count)
    Assert.True(raid1.LootNodes.ContainsKey(NodeId "loot-west-yard"))
    Assert.True(raid1.LootNodes.ContainsKey(NodeId "loot-east-yard"))

    let westPos = raid1.LootNodes.[NodeId "loot-west-yard"].Position
    let eastPos = raid1.LootNodes.[NodeId "loot-east-yard"].Position

    let positionedRaid1 =
        { raid1 with
            Patrol = Map.empty
            LootNodes = Map.add (NodeId "corpse-patrol-1") (Logistics.createCorpseLootNode (ActorId "patrol-1") (Vec3.create 0.0f 0.0f -10.0f)) raid1.LootNodes
            Soldiers =
                raid1.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with Position = westPos; CarryingBergen = false; PocketItem = None; CarriedBergenLoot = [] }
                    elif id = ActorId "soldier-2" then
                        { s with Position = eastPos; CarryingBergen = true; PocketItem = None; CarriedBergenLoot = [] }
                    else
                        { s with CarryingBergen = true }) }

    // Complete 2.5s search at both containers
    let step1 = Interop.Step positionedRaid1 2.6f [| PlayerCommandDto.Interact("soldier-1", "loot-west-yard"); PlayerCommandDto.Interact("soldier-2", "loot-east-yard") |] emptySensors
    Assert.Equal(Some { Kind = SupplyKind.RelayCodes; Quantity = 1 }, step1.State.Soldiers.[ActorId "soldier-1"].PocketItem)
    Assert.Contains({ Kind = SupplyKind.Rations; Quantity = step1.State.LootNodes.[NodeId "loot-west-yard"].Contents.[0].Quantity }, step1.State.LootNodes.[NodeId "loot-west-yard"].Contents)
    Assert.DoesNotContain(step1.State.LootNodes.[NodeId "loot-west-yard"].Contents, fun b -> b.Kind = SupplyKind.RelayCodes)
    Assert.Empty(step1.State.LootNodes.[NodeId "loot-east-yard"].Contents)
    Assert.Contains({ Kind = SupplyKind.DemoParts; Quantity = 1 }, step1.State.Soldiers.[ActorId "soldier-2"].CarriedBergenLoot)

    // Cache bergens and extract (Victory)
    let cachePos = step1.State.Soldiers.[ActorId "soldier-2"].Position
    let readyExtract =
        { step1.State with
            BergenCache = CachedAt cachePos
            CachedBergenLoot = step1.State.Soldiers.[ActorId "soldier-2"].CarriedBergenLoot
            Soldiers =
                step1.State.Soldiers
                |> Map.map (fun _ s -> { s with Position = cachePos; CarryingBergen = false; CarriedBergenLoot = [] }) }
    let victory1 = Interop.Step readyExtract 0.1f [| PlayerCommandDto.ExtractSquad() |] emptySensors
    match victory1.State.Outcome with
    | Victory _ -> ()
    | other -> Assert.Fail($"Expected Victory, got {other}")

    let op1 = Operation.resolveRaid op0 victory1.State
    Assert.Equal(1, op1.Supplies.DemolitionParts)
    Assert.Equal(1, op1.Supplies.RelayCodes)
    Assert.True(op1.Supplies.Fuel >= 1)

    // Corpses are not persisted into site containers; container count remains 4
    let farmAfterDay1 = op1.Sites.[Farmstead].Containers
    Assert.Equal(4, farmAfterDay1.Count)
    Assert.False(farmAfterDay1.ContainsKey(NodeId "corpse-patrol-1"))
    Assert.Empty(farmAfterDay1.[NodeId "loot-east-yard"].Contents)
    Assert.Single(farmAfterDay1.[NodeId "loot-west-yard"].Contents) |> ignore
    Assert.Equal(SupplyKind.Rations, farmAfterDay1.[NodeId "loot-west-yard"].Contents.[0].Kind)
    Assert.NotEmpty(farmAfterDay1.[NodeId "loot-barn"].Contents)
    Assert.NotEmpty(farmAfterDay1.[NodeId "loot-shed"].Contents)

    // RoadsideRelay containers remain untouched
    Assert.Equal<Map<NodeId, LootNode>>(op0.Sites.[RoadsideRelay].Containers, op1.Sites.[RoadsideRelay].Containers)

    // 2. Day 2 on RoadsideRelay: loot dispensary & relay cabinet, leaving Farmstead containers untouched
    let op1Relay = Operation.selectTargetSite RoadsideRelay op1
    let raid2 = Operation.beginRaid op1Relay
    Assert.True(raid2.LootNodes.ContainsKey(NodeId "loot-pharmacy-dispensary"))
    Assert.True(raid2.LootNodes.ContainsKey(NodeId "loot-relay-cabinet"))

    let dispPos = raid2.LootNodes.[NodeId "loot-pharmacy-dispensary"].Position
    let cabPos = raid2.LootNodes.[NodeId "loot-relay-cabinet"].Position
    let positionedRaid2 =
        { raid2 with
            Patrol = Map.empty
            Soldiers =
                raid2.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with Position = dispPos; CarryingBergen = true; CarriedBergenLoot = [] }
                    elif id = ActorId "soldier-2" then
                        { s with Position = cabPos; CarryingBergen = true; CarriedBergenLoot = [] }
                    else
                        { s with CarryingBergen = true }) }

    let step2 = Interop.Step positionedRaid2 2.6f [| PlayerCommandDto.Interact("soldier-1", "loot-pharmacy-dispensary"); PlayerCommandDto.Interact("soldier-2", "loot-relay-cabinet") |] emptySensors
    let allIds2 = step2.State.Soldiers |> Map.toList |> List.map fst
    let op2 = Operation.resolveRaid op1Relay { step2.State with Outcome = Victory(allIds2, []) }

    Assert.Equal(2, op2.Supplies.DemolitionParts)
    Assert.Equal(1, op2.Supplies.RelayCodes)

    let relayAfterDay2 = op2.Sites.[RoadsideRelay].Containers
    Assert.Equal(4, relayAfterDay2.Count)
    Assert.Empty(relayAfterDay2.[NodeId "loot-pharmacy-dispensary"].Contents)
    Assert.Empty(relayAfterDay2.[NodeId "loot-relay-cabinet"].Contents)
    Assert.NotEmpty(relayAfterDay2.[NodeId "loot-pharmacy-backroom"].Contents)
    Assert.NotEmpty(relayAfterDay2.[NodeId "loot-roadside-van"].Contents)

    // Farmstead containers still reflect Day 1 depletion
    Assert.Equal<Map<NodeId, LootNode>>(farmAfterDay1, op2.Sites.[Farmstead].Containers)

    // 3. Day 3 returning to Farmstead sees persisted container states
    let raid3 = Operation.beginRaid (Operation.selectTargetSite Farmstead op2)
    Assert.Empty(raid3.LootNodes.[NodeId "loot-east-yard"].Contents)
    Assert.Single(raid3.LootNodes.[NodeId "loot-west-yard"].Contents) |> ignore
    Assert.Equal(SupplyKind.Rations, raid3.LootNodes.[NodeId "loot-west-yard"].Contents.[0].Kind)

    // 4. Pocket RelayCodes survives RetreatedMapEdge without double-counting on next raid
    let freshOp = Operation.createNew ()
    let retreatRaid0 = Operation.beginRaid freshOp
    let retreatRaid1 =
        { retreatRaid0 with
            Soldiers =
                retreatRaid0.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with Position = westPos; CarryingBergen = false; PocketItem = None }
                    else
                        s) }
    let afterPocketLoot = Interop.Step retreatRaid1 2.6f [| PlayerCommandDto.Interact("soldier-1", "loot-west-yard") |] emptySensors
    let livingIds = afterPocketLoot.State.Soldiers |> Map.toList |> List.map fst
    let opAfterRetreat = Operation.resolveRaid freshOp { afterPocketLoot.State with Outcome = RetreatedMapEdge(livingIds, []) }
    Assert.Equal(1, opAfterRetreat.Supplies.RelayCodes)
    Assert.Equal(Some { Kind = SupplyKind.RelayCodes; Quantity = 1 }, opAfterRetreat.Roster.[ActorId "soldier-1"].PocketItem)

    let followRaid = Operation.beginRaid opAfterRetreat
    let opAfterFollow = Operation.resolveRaid opAfterRetreat { followRaid with Outcome = Victory(livingIds, []) }
    Assert.Equal(1, opAfterFollow.Supplies.RelayCodes)

[<Fact>]
let ``HideoutScreen_displays_site_loot_intel_and_DemolitionParts_RelayCodes_readiness`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let txt = File.ReadAllText(fsFile)
        Assert.DoesNotContain("open Godot", txt)
        Assert.DoesNotContain("GodotSharp", txt)

    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let tscnPath = Path.Combine(gameDir, "Scenes", "Ui", "HideoutScreen.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    Assert.Contains("""[node name="DemolitionStatusLabel" type="Label" """, tscnText)
    Assert.Contains("""[node name="SiteLootIntelLabel" type="Label" """, tscnText)

    // Verify mouse_filter = 2 on all non-button controls and mouse_filter = 0 on buttons/checkboxes in HideoutScreen.tscn
    let controlNodes = Regex("""(?ms)^\[node name="([^"]+)" type="([^"]+)"[^\n]*\n(.*?)(?=\n\[|\z)""").Matches(tscnText)
    Assert.True(controlNodes.Count >= 20)
    for m in controlNodes do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if nodeType = "Button" || nodeType = "CheckBox" then
            Assert.True(body.Contains("mouse_filter = 0"), $"Interactive node {nodeName} ({nodeType}) in HideoutScreen.tscn must set mouse_filter = 0")
        else
            Assert.True(body.Contains("mouse_filter = 2"), $"Non-button Control {nodeName} ({nodeType}) in HideoutScreen.tscn must set mouse_filter = 2")

    // Verify legacy OperationSnapshotDto constructors remain intact
    let legacy7 = OperationSnapshotDto(1, 7, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active, Array.empty)
    Assert.Equal(0, legacy7.DemolitionParts)
    Assert.Equal(0, legacy7.RelayCodes)
    Assert.False(legacy7.IsDemolitionReady)

    let loadCtx, asm = loadStayBehindAssembly "StayBehindSiteLootIntelTest"
    try
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let cycleSiteMethod = coordType.GetMethod("CycleTargetSite", BindingFlags.Public ||| BindingFlags.Instance)

        // Fresh op on Farmstead
        let coord = Activator.CreateInstance(coordType)
        let snapFarm = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(0, snapFarm.DemolitionParts)
        Assert.Equal(0, snapFarm.RelayCodes)
        Assert.False(snapFarm.IsDemolitionReady)
        Assert.Equal(4, snapFarm.TargetSiteRemainingContainerCount)
        Assert.Equal(4, snapFarm.TargetSiteTotalContainerCount)

        let vmFarm = buildVmMethod.Invoke(null, [| box snapFarm |])
        Assert.Equal(0, vmType.GetProperty("DemolitionParts").GetValue(vmFarm) :?> int)
        Assert.Equal(0, vmType.GetProperty("RelayCodes").GetValue(vmFarm) :?> int)
        Assert.False(vmType.GetProperty("IsDemolitionReady").GetValue(vmFarm) :?> bool)
        let demoTextFarm = vmType.GetProperty("DemolitionStatusText").GetValue(vmFarm) :?> string
        Assert.Contains("DEMO PARTS: 0/1 | RELAY CODES: 0/1", demoTextFarm)
        Assert.Equal(4, vmType.GetProperty("SiteRemainingContainers").GetValue(vmFarm) :?> int)
        Assert.Equal(4, vmType.GetProperty("SiteTotalContainers").GetValue(vmFarm) :?> int)
        let intelFarm = vmType.GetProperty("SiteLootIntelText").GetValue(vmFarm) :?> string
        Assert.Contains("4/4", intelFarm)
        Assert.Contains("RATIONS", intelFarm)
        Assert.Contains("FUEL", intelFarm)
        Assert.Contains("RELAY CODES", intelFarm)
        Assert.Contains("DEMO PARTS", intelFarm)

        // Toggle to RoadsideRelay -> asymmetric loot profile
        let snapRelay = cycleSiteMethod.Invoke(coord, Array.empty) :?> OperationSnapshotDto
        let vmRelay = buildVmMethod.Invoke(null, [| box snapRelay |])
        let intelRelay = vmType.GetProperty("SiteLootIntelText").GetValue(vmRelay) :?> string
        Assert.Contains("4/4", intelRelay)
        Assert.Contains("MEDS", intelRelay)
        Assert.Contains("BATTERIES", intelRelay)
        Assert.Contains("DEMO PARTS", intelRelay)
        Assert.DoesNotContain("RATIONS", intelRelay)
        Assert.DoesNotContain("FUEL", intelRelay)
        Assert.DoesNotContain("RELAY CODES", intelRelay)

        // Operation with DemoParts = 1, RelayCodes = 1 and 2 depleted containers on Farmstead
        let op0 = Operation.createNew ()
        let depletedFarm =
            op0.Sites.[Farmstead].Containers
            |> Map.add (NodeId "loot-west-yard") { op0.Sites.[Farmstead].Containers.[NodeId "loot-west-yard"] with Contents = [] }
            |> Map.add (NodeId "loot-east-yard") { op0.Sites.[Farmstead].Containers.[NodeId "loot-east-yard"] with Contents = [] }
        let readyOp =
            { op0 with
                Supplies = { op0.Supplies with DemolitionParts = 1; RelayCodes = 1 }
                Sites = Map.add Farmstead { Site = Farmstead; Containers = depletedFarm } op0.Sites }
        let readyCoord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box readyOp |])
        let snapReady = currentSnapProp.GetValue(readyCoord) :?> OperationSnapshotDto
        Assert.Equal(1, snapReady.DemolitionParts)
        Assert.Equal(1, snapReady.RelayCodes)
        Assert.True(snapReady.IsDemolitionReady)
        Assert.Equal(2, snapReady.TargetSiteRemainingContainerCount)
        Assert.Equal(4, snapReady.TargetSiteTotalContainerCount)

        let vmReady = buildVmMethod.Invoke(null, [| box snapReady |])
        Assert.Equal(1, vmType.GetProperty("DemolitionParts").GetValue(vmReady) :?> int)
        Assert.Equal(1, vmType.GetProperty("RelayCodes").GetValue(vmReady) :?> int)
        Assert.True(vmType.GetProperty("IsDemolitionReady").GetValue(vmReady) :?> bool)
        let demoTextReady = vmType.GetProperty("DemolitionStatusText").GetValue(vmReady) :?> string
        Assert.Contains("DEMO PARTS: 1/1 | RELAY CODES: 1/1", demoTextReady)
        Assert.Contains("READY", demoTextReady)
        Assert.Equal(2, vmType.GetProperty("SiteRemainingContainers").GetValue(vmReady) :?> int)
        let intelReady = vmType.GetProperty("SiteLootIntelText").GetValue(vmReady) :?> string
        Assert.Contains("2/4", intelReady)
        Assert.DoesNotContain("RELAY CODES", intelReady)
        Assert.DoesNotContain("DEMO PARTS", intelReady)
    finally
        loadCtx.Unload()
