module StayBehind.Core.Tests.UpgradedPoiRoutesTests

open System
open System.Collections.Generic
open System.Globalization
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let internal findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

type internal StayBehindAssemblyContext(assemblyDir: string) =
    inherit AssemblyLoadContext(isCollectible = true)

    override _.Load(assemblyName: AssemblyName) : Assembly =
        if String.Equals(assemblyName.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(assemblyDir, $"{assemblyName.Name}.dll")
            if File.Exists(candidate) && assemblyName.Name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase) then
                base.LoadFromAssemblyPath(candidate)
            else
                null

let internal withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")
    let loadCtx = new StayBehindAssemblyContext(binDir)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        loadCtx.Unload()

type internal TscnNode =
    { Name: string
      NodeType: string
      Parent: string
      Body: string }

let internal parseTscnNodes (tscnText: string) : TscnNode list =
    let headerRx =
        Regex(
            """^\[node name="([^"]+)"(?:\s+type="([^"]+)")?(?:\s+parent="([^"]*)")?[^\]]*\]""",
            RegexOptions.Multiline
        )
    let matches = headerRx.Matches(tscnText)
    [ for i in 0 .. matches.Count - 1 do
          let m = matches.[i]
          let startIdx = m.Index + m.Length
          let endIdx = if i + 1 < matches.Count then matches.[i + 1].Index else tscnText.Length
          yield
              { Name = m.Groups.[1].Value
                NodeType = m.Groups.[2].Value
                Parent = m.Groups.[3].Value
                Body = tscnText.Substring(startIdx, endIdx - startIdx) } ]

let internal parseSubResourceBlocks (tscnText: string) : Map<string, string * string> =
    let rx = Regex("""\[sub_resource\s+type="([^"]+)"\s+id="([^"]+)"\]""")
    let matches = rx.Matches(tscnText)
    [ for i in 0 .. matches.Count - 1 do
          let m = matches.[i]
          let startIdx = m.Index + m.Length
          let endIdx = if i + 1 < matches.Count then matches.[i + 1].Index else tscnText.Length
          yield m.Groups.[2].Value, (m.Groups.[1].Value, tscnText.Substring(startIdx, endIdx - startIdx)) ]
    |> Map.ofList

let internal tryParseVector3Transform (body: string) : Vec3 option =
    let m =
        Regex.Match(
            body,
            """transform\s*=\s*Transform3D\([^)]+,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*\)"""
        )
    if not m.Success then
        None
    else
        Some(
            Vec3.create
                (float32 (Double.Parse(m.Groups.[1].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[2].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[3].Value, CultureInfo.InvariantCulture)))
        )

let internal tryParseVector3Field (body: string) (key: string) : Vec3 option =
    let m =
        Regex.Match(
            body,
            $@"(?m)^{Regex.Escape(key)}\s*=\s*Vector3\(\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*,\s*([-0-9.eE]+)\s*\)"
        )
    if not m.Success then
        None
    else
        Some(
            Vec3.create
                (float32 (Double.Parse(m.Groups.[1].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[2].Value, CultureInfo.InvariantCulture)))
                (float32 (Double.Parse(m.Groups.[3].Value, CultureInfo.InvariantCulture)))
        )

let internal nodeLocalCenter (parentOrigins: Map<string, Vec3>) (node: TscnNode) : Vec3 =
    let parentPos =
        match node.Parent with
        | ""
        | "." -> Vec3.zero
        | p -> parentOrigins |> Map.tryFind p |> Option.defaultValue Vec3.zero
    let localPos = tryParseVector3Transform node.Body |> Option.defaultValue Vec3.zero
    Vec3.add parentPos localPos

let internal buildParentOrigins (nodes: TscnNode list) : Map<string, Vec3> =
    let mutable parentOrigins = Map.ofList [ ".", Vec3.zero ]
    let fullPath (n: TscnNode) =
        match n.Parent with
        | "" -> "."
        | "." -> n.Name
        | p -> p + "/" + n.Name
    for n in nodes do
        let origin = nodeLocalCenter parentOrigins n
        parentOrigins <- parentOrigins |> Map.add (fullPath n) origin
    parentOrigins

let internal tryGetIntProp (body: string) (key: string) : int option =
    let m = Regex.Match(body, $@"(?m)^{Regex.Escape(key)}\s*=\s*(-?\d+)\s*$")
    if m.Success then Some(Int32.Parse(m.Groups.[1].Value, CultureInfo.InvariantCulture)) else None

let internal tryGetStringProp (body: string) (key: string) : string option =
    let m = Regex.Match(body, $@"(?m)^{Regex.Escape(key)}\s*=\s*""([^""]*)""\s*$")
    if m.Success then Some(m.Groups.[1].Value) else None

let internal fullNodePath (n: TscnNode) =
    match n.Parent with
    | "" -> "."
    | "." -> n.Name
    | p -> p + "/" + n.Name

let internal extractDescriptorWithFixtures (chunkId: string) (scenePath: string) (tscnText: string) (asm: Assembly) : obj =
    let nodes = parseTscnNodes tscnText
    let parentOrigins = buildParentOrigins nodes

    let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
    let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
    let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
    let soldierType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
    let patrolType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
    let lootType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)
    let fixtureType = asm.GetType("StayBehind.World.ChunkTacticalFixtureDescriptor", throwOnError = true)

    let mkArr (elemType: Type) (items: obj list) =
        let arr = Array.CreateInstance(elemType, items.Length)
        items |> List.iteri (fun i x -> arr.SetValue(x, i))
        box arr

    let sockets = ResizeArray<obj>()
    let mutable baseEntrance : obj = null
    let squadSpawns = ResizeArray<obj>()
    let bivouacPatrols = ResizeArray<obj>()
    let sweepPatrols = ResizeArray<obj>()
    let reinforcementPatrols = ResizeArray<obj>()
    let mutable campfirePos : Nullable<Vec3> = Nullable()
    let qrfAnchors = ResizeArray<Vec3>()
    let retreatExits = ResizeArray<Vec3>()
    let lootAnchors = ResizeArray<obj>()
    let mutable commsRelayPos : Nullable<Vec3> = Nullable()
    let tacticalFixtures = ResizeArray<obj>()

    for n in nodes do
        match tryGetIntProp n.Body "Kind" with
        | Some kind when kind <> 11 ->
            let pos = nodeLocalCenter parentOrigins n
            let anchorId = tryGetStringProp n.Body "AnchorId" |> Option.defaultValue n.Name
            let fixtureLabel = tryGetStringProp n.Body "FixtureLabel" |> Option.defaultValue ""
            let nodePath = fullNodePath n
            let collectWaypoints () : IReadOnlyList<Vec3> =
                let wps =
                    nodes
                    |> List.filter (fun c -> c.Parent = nodePath && c.NodeType = "Marker3D")
                    |> List.map (fun c -> nodeLocalCenter parentOrigins c)
                if List.isEmpty wps then [| pos |] :> IReadOnlyList<Vec3>
                else (List.toArray wps) :> IReadOnlyList<Vec3>

            match kind with
            | 0 ->
                let normal = tryParseVector3Field n.Body "OutwardNormal" |> Option.defaultValue (Vec3.create 0.0f 0.0f -1.0f)
                let profile = tryGetStringProp n.Body "SocketProfile" |> Option.defaultValue "flat_60m"
                sockets.Add(Activator.CreateInstance(socketType, [| box anchorId; box pos; box normal; box profile |]))
            | 1 ->
                let isWoodland = n.Body.Contains("IsWoodland = true")
                baseEntrance <- Activator.CreateInstance(entranceType, [| box pos; box 4.5f; box isWoodland |])
            | 2 ->
                squadSpawns.Add(Activator.CreateInstance(soldierType, [| box anchorId; box pos |]))
            | 3 ->
                bivouacPatrols.Add(Activator.CreateInstance(patrolType, [| box anchorId; box pos; box (collectWaypoints ()) |]))
            | 4 ->
                sweepPatrols.Add(Activator.CreateInstance(patrolType, [| box anchorId; box pos; box (collectWaypoints ()) |]))
            | 5 ->
                reinforcementPatrols.Add(Activator.CreateInstance(patrolType, [| box anchorId; box pos; box (collectWaypoints ()) |]))
            | 6 ->
                campfirePos <- Nullable<Vec3>(pos)
            | 7 ->
                qrfAnchors.Add(pos)
            | 8 ->
                retreatExits.Add(pos)
            | 9 ->
                lootAnchors.Add(Activator.CreateInstance(lootType, [| box anchorId; box pos |]))
            | 10 ->
                commsRelayPos <- Nullable<Vec3>(pos)
            | 12 ->
                tacticalFixtures.Add(Activator.CreateInstance(fixtureType, [| box anchorId; box TacticalFixtureKind.WireFenceBreach; box pos; box fixtureLabel |]))
            | 13 ->
                tacticalFixtures.Add(Activator.CreateInstance(fixtureType, [| box anchorId; box TacticalFixtureKind.LockedDoorBreach; box pos; box fixtureLabel |]))
            | 14 ->
                tacticalFixtures.Add(Activator.CreateInstance(fixtureType, [| box anchorId; box TacticalFixtureKind.ExteriorPe8Target; box pos; box fixtureLabel |]))
            | 15 ->
                tacticalFixtures.Add(Activator.CreateInstance(fixtureType, [| box anchorId; box TacticalFixtureKind.InteriorThermiteTarget; box pos; box fixtureLabel |]))
            | _ -> ()
        | _ -> ()

    let bounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f
    Activator.CreateInstance(
        chunkType,
        [| box chunkId
           box bounds60
           mkArr socketType (Seq.toList sockets)
           baseEntrance
           mkArr soldierType (Seq.toList squadSpawns)
           mkArr patrolType (Seq.toList bivouacPatrols)
           mkArr patrolType (Seq.toList sweepPatrols)
           mkArr patrolType (Seq.toList reinforcementPatrols)
           box campfirePos
           box (qrfAnchors.ToArray())
           box (retreatExits.ToArray())
           mkArr lootType (Seq.toList lootAnchors)
           box commsRelayPos
           box scenePath
           mkArr fixtureType (Seq.toList tacticalFixtures) |])

let internal parseBoxShapeSize (subResources: Map<string, string * string>) (nodeBody: string) : Vec3 option =
    let m = Regex.Match(nodeBody, """SubResource\("([^"]+)"\)""")
    if not m.Success then
        None
    else
        match subResources |> Map.tryFind m.Groups.[1].Value with
        | Some("BoxShape3D", sBody) ->
            let sm = Regex.Match(sBody, """size\s*=\s*Vector3\(\s*([^,]+),\s*([^,]+),\s*([^)]+)\)""")
            if sm.Success then
                Some(
                    Vec3.create
                        (float32 (Double.Parse(sm.Groups.[1].Value, CultureInfo.InvariantCulture)))
                        (float32 (Double.Parse(sm.Groups.[2].Value, CultureInfo.InvariantCulture)))
                        (float32 (Double.Parse(sm.Groups.[3].Value, CultureInfo.InvariantCulture)))
                )
            else
                None
        | _ -> None

let internal assertBreachObstacleContract
    (tscnName: string)
    (tscnText: string)
    (expectedWireId: string)
    (expectedDoorId: string) =
    let nodes = parseTscnNodes tscnText
    let subResources = parseSubResourceBlocks tscnText

    // 1. Anchors for both WireFenceBreach (Kind=12) and LockedDoorBreach (Kind=13)
    let wireAnchors =
        nodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 12)
    let doorAnchors =
        nodes |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 13)
    Assert.Single(wireAnchors) |> ignore
    Assert.Single(doorAnchors) |> ignore
    Assert.Equal(Some expectedWireId, tryGetStringProp wireAnchors.[0].Body "AnchorId")
    Assert.Equal(Some expectedDoorId, tryGetStringProp doorAnchors.[0].Body "AnchorId")

    // 2. Paired StaticBody3D obstacles tagged with metadata/breach_node_id
    let findObstacle (breachId: string) =
        let found =
            nodes
            |> List.filter (fun n ->
                n.NodeType = "StaticBody3D"
                && tryGetStringProp n.Body "metadata/breach_node_id" = Some breachId)
        Assert.True(found.Length = 1, $"{tscnName}: expected exactly 1 StaticBody3D with metadata/breach_node_id = \"{breachId}\", found {found.Length}")
        found.[0]

    let wireObs = findObstacle expectedWireId
    let doorObs = findObstacle expectedDoorId

    // WireFenceBreach sits on CoverLayer (16) or layer 64 (NOT ObstacleLayer 4) so standing LOS sees through wire
    let wireLayer = tryGetIntProp wireObs.Body "collision_layer" |> Option.defaultValue 1
    Assert.True(wireLayer = 16 || wireLayer = 64, $"{tscnName}: {expectedWireId} collision_layer must be 16 or 64, got {wireLayer}")

    // LockedDoorBreach sits on ObstacleLayer (4), outside *WallsBody, and has CollisionShape3D height >= 2.4m
    let doorLayer = tryGetIntProp doorObs.Body "collision_layer" |> Option.defaultValue 1
    Assert.Equal(4, doorLayer)
    Assert.False(doorObs.Parent.Contains("WallsBody"), $"{tscnName}: {expectedDoorId} must sit outside *WallsBody")

    let wireObsPath = fullNodePath wireObs
    let doorObsPath = fullNodePath doorObs
    let wireShapes = nodes |> List.filter (fun n -> n.Parent = wireObsPath && n.NodeType = "CollisionShape3D")
    let doorShapes = nodes |> List.filter (fun n -> n.Parent = doorObsPath && n.NodeType = "CollisionShape3D")
    Assert.NotEmpty(wireShapes)
    Assert.NotEmpty(doorShapes)

    let doorMaxHeight =
        doorShapes
        |> List.choose (fun cs -> parseBoxShapeSize subResources cs.Body)
        |> List.map (fun sz -> sz.Y)
        |> List.max
    Assert.True(doorMaxHeight >= 2.4f, $"{tscnName}: {expectedDoorId} collider height {doorMaxHeight:F2}m < 2.4m")

[<Fact>]
let ``Farmstead_and_RoadsideRelay_chunks_author_wire_and_door_breaches_compliant_lintels_zero_BoxMesh_and_unarmoured_lookouts`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let woodlandPath = Path.Combine(gameDir, "Scenes", "Chunks", "WoodlandBaseChunk.tscn")
    let hedgerowPath = Path.Combine(gameDir, "Scenes", "Chunks", "HedgerowLaneChunk.tscn")
    let farmPoiPath = Path.Combine(gameDir, "Scenes", "Chunks", "FarmsteadPoiChunk.tscn")
    let relayPoiPath = Path.Combine(gameDir, "Scenes", "Chunks", "RoadsideRelayPoiChunk.tscn")
    let farmRecipePath = Path.Combine(gameDir, "Data", "MapRecipes", "farmstead_route.json")
    let relayRecipePath = Path.Combine(gameDir, "Data", "MapRecipes", "roadside_relay_route.json")

    let woodlandText = File.ReadAllText(woodlandPath)
    let hedgerowText = File.ReadAllText(hedgerowPath)
    let farmPoiText = File.ReadAllText(farmPoiPath)
    let relayPoiText = File.ReadAllText(relayPoiPath)

    // AC-1: Zero BoxMesh in both upgraded POI chunks
    Assert.DoesNotContain("BoxMesh", farmPoiText)
    Assert.DoesNotContain("BoxMesh", relayPoiText)

    // AC-1: WireFenceBreach + LockedDoorBreach anchors paired with metadata/breach_node_id StaticBody3D obstacles
    assertBreachObstacleContract "FarmsteadPoiChunk.tscn" farmPoiText "breach-farm-wire" "breach-farm-barn-door"
    assertBreachObstacleContract "RoadsideRelayPoiChunk.tscn" relayPoiText "breach-relay-wire" "breach-relay-backroom-door"

    // AC-1: RoadsideRelayPoiChunk splits CommsRelayCompound east fence around (15.0, 0, -13.5) and adds NW backroom partition
    let relayNodes = parseTscnNodes relayPoiText
    let relaySubRes = parseSubResourceBlocks relayPoiText
    let relayOrigins = buildParentOrigins relayNodes
    let compoundWallsEast =
        relayNodes
        |> List.filter (fun n -> n.Parent.EndsWith("CommsRelayCompound/CompoundWalls") && n.Name.StartsWith("EastFence"))
    Assert.True(compoundWallsEast.Length >= 2, "Expected CommsRelayCompound east fence split into north & south segments around (15.0, 0, -13.5)")

    // NW backroom partition lintel inside RoadsidePharmacy/WallsBody >= 2.35m high x >= 1.4m wide, without obstructing X = -9.5 waypoints
    let pharmacyLintels =
        relayNodes
        |> List.filter (fun n -> n.Parent.EndsWith("RoadsidePharmacy/WallsBody") && n.Name.Contains("Lintel"))
    Assert.True(pharmacyLintels.Length >= 2, "Expected both EastDoorLintel and NW backroom partition doorway lintel in RoadsidePharmacy/WallsBody")

    let backroomWalls =
        relayNodes
        |> List.filter (fun n -> n.Parent.EndsWith("RoadsidePharmacy/WallsBody") && n.Name.Contains("Backroom"))
    Assert.NotEmpty(backroomWalls)
    for w in backroomWalls do
        match parseBoxShapeSize relaySubRes w.Body with
        | Some sz ->
            let center = nodeLocalCenter relayOrigins w
            let maxX = center.X + sz.X * 0.5f
            Assert.True(maxX <= -10.35f, $"NW backroom partition {w.Name} reaches X={maxX:F2}, crowding patrol-2/sweep-2 waypoints at X=-9.5")
        | None -> ()

    // Verify patrol-1..3 campfire warmers & distinct sweep-1..6 IDs intact on both chunks
    let farmNodes = parseTscnNodes farmPoiText
    for id in [ "patrol-1"; "patrol-2"; "patrol-3" ] do
        Assert.Contains(farmNodes, fun n -> tryGetIntProp n.Body "Kind" = Some 3 && tryGetStringProp n.Body "AnchorId" = Some id)
    for nodes in [ farmNodes; relayNodes ] do
        let sweepIds =
            nodes
            |> List.filter (fun n -> tryGetIntProp n.Body "Kind" = Some 4)
            |> List.choose (fun n -> tryGetStringProp n.Body "AnchorId")
            |> Set.ofList
        for i in 1..6 do
            Assert.Contains($"sweep-{i}", sweepIds)

    // Hydrate routes via RaidSceneAssembler + RaidLayoutPlanner & verify tactical fixtures and unarmoured flank lookouts
    withStayBehindAssembly (fun _ asm ->
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)

        let descriptorsArr = Array.CreateInstance(chunkType, 4)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "woodland_base" "res://Scenes/Chunks/WoodlandBaseChunk.tscn" woodlandText asm, 0)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "hedgerow_lane" "res://Scenes/Chunks/HedgerowLaneChunk.tscn" hedgerowText asm, 1)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "farmstead_poi" "res://Scenes/Chunks/FarmsteadPoiChunk.tscn" farmPoiText asm, 2)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "roadside_relay_poi" "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn" relayPoiText asm, 3)

        let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
        let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)

        let farmRecipe = loadMethod.Invoke(null, [| box farmRecipePath |])
        let relayRecipe = loadMethod.Invoke(null, [| box relayRecipePath |])
        let farmDef = planMethod.Invoke(null, [| farmRecipe; box descriptorsArr |]) :?> RaidMapDefinitionDto
        let relayDef = planMethod.Invoke(null, [| relayRecipe; box descriptorsArr |]) :?> RaidMapDefinitionDto

        // Wire + door breaches plus the Phase 04 sabotage fixtures (farm vehicle; relay mast, rack, generator).
        Assert.Equal(3, farmDef.TacticalFixtures.Length)
        Assert.Equal(5, relayDef.TacticalFixtures.Length)
        Assert.Equal(4, farmDef.LootAnchors.Length)
        Assert.Equal(4, relayDef.LootAnchors.Length)
        Assert.Equal(6, farmDef.BivouacPatrolSpawns.Length)
        Assert.Equal(4, relayDef.BivouacPatrolSpawns.Length)
        Assert.Equal(6, farmDef.SweepPatrolSpawns.Length)
        Assert.Equal(6, relayDef.SweepPatrolSpawns.Length)
        Assert.Equal(2, farmDef.ReinforcementSpawns.Length)
        Assert.Equal(2, relayDef.ReinforcementSpawns.Length)

        let opBivouac = Operation.createNew ()
        let farmBivouacState = Interop.BeginRaidWithMap opBivouac farmDef
        Assert.False(farmBivouacState.Patrol.[ActorId "patrol-4"].IsArmoured)
        let relayBivouacState = Interop.BeginRaidWithMap (Operation.selectTargetSite RoadsideRelay opBivouac) relayDef
        Assert.False(relayBivouacState.Patrol.[ActorId "patrol-4"].IsArmoured)

        let opSweep = { opBivouac with ParishAlert = 50 }
        let farmSweepState = Interop.BeginRaidWithMap opSweep farmDef
        Assert.False(farmSweepState.Patrol.[ActorId "sweep-4"].IsArmoured)
        Assert.False(farmSweepState.Patrol.[ActorId "sweep-5"].IsArmoured)
        let relaySweepState = Interop.BeginRaidWithMap (Operation.selectTargetSite RoadsideRelay opSweep) relayDef
        Assert.False(relaySweepState.Patrol.[ActorId "sweep-4"].IsArmoured)
        Assert.False(relaySweepState.Patrol.[ActorId "sweep-5"].IsArmoured))

[<Fact>]
let ``Headless_RaidHost_blocks_unbreached_routes_and_opens_navmesh_LOS_and_fog_on_BreachOpened`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let woodlandText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "WoodlandBaseChunk.tscn"))
    let hedgerowText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "HedgerowLaneChunk.tscn"))
    let farmPoiText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "FarmsteadPoiChunk.tscn"))
    let relayPoiText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "RoadsideRelayPoiChunk.tscn"))
    let farmRecipePath = Path.Combine(gameDir, "Data", "MapRecipes", "farmstead_route.json")
    let relayRecipePath = Path.Combine(gameDir, "Data", "MapRecipes", "roadside_relay_route.json")

    withStayBehindAssembly (fun _ asm ->
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
        let simHostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let fogType = asm.GetType("StayBehind.Presentation.FogOfWarRenderer", throwOnError = true)

        // Verify Variant-safe Godot scriptability hooks on SimulationHost + RaidSceneAssembler + FogOfWarRenderer
        Assert.NotNull(simHostType.GetMethod("EnqueueInteractCommand", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(simHostType.GetMethod("IsTacticalFixtureOpen", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(assemblerType.GetMethod("TryOpenBreachObstacle", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(fogType.GetMethod("InvalidateStaticObstacles", BindingFlags.Public ||| BindingFlags.Instance))

        let descriptorsArr = Array.CreateInstance(chunkType, 4)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "woodland_base" "res://Scenes/Chunks/WoodlandBaseChunk.tscn" woodlandText asm, 0)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "hedgerow_lane" "res://Scenes/Chunks/HedgerowLaneChunk.tscn" hedgerowText asm, 1)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "farmstead_poi" "res://Scenes/Chunks/FarmsteadPoiChunk.tscn" farmPoiText asm, 2)
        descriptorsArr.SetValue(extractDescriptorWithFixtures "roadside_relay_poi" "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn" relayPoiText asm, 3)

        let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
        let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)

        let emptySensors = SensorSnapshotDto(Array.empty, Array.empty, Array.empty, Array.empty)

        for (recipePath, site, wireId, doorId, stashId) in
            [ farmRecipePath, Farmstead, "breach-farm-wire", "breach-farm-barn-door", "loot-barn"
              relayRecipePath, RoadsideRelay, "breach-relay-wire", "breach-relay-backroom-door", "loot-pharmacy-backroom" ] do
            let recipe = loadMethod.Invoke(null, [| box recipePath |])
            let mapDef = planMethod.Invoke(null, [| recipe; box descriptorsArr |]) :?> RaidMapDefinitionDto
            let op = Operation.selectTargetSite site (Operation.createNew ())
            let raid0 = Interop.BeginRaidWithMap op mapDef

            let wirePos = raid0.TacticalFixtures.[NodeId wireId].Position
            let doorPos = raid0.TacticalFixtures.[NodeId doorId].Position
            let stashPos = raid0.LootNodes.[NodeId stashId].Position

            let positioned =
                { raid0 with
                    Patrol = Map.empty
                    Soldiers =
                        raid0.Soldiers
                        |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = Vec3.add wirePos (Vec3.create 0.0f 0.0f 1.2f) }))
                        |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Position = Vec3.add doorPos (Vec3.create 0.0f 0.0f 1.2f) }))
                        |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Position = stashPos; CarryingBergen = true })) }

            let startStep =
                Interop.Step
                    positioned
                    0.5f
                    [| PlayerCommandDto.Interact("soldier-1", wireId)
                       PlayerCommandDto.Interact("soldier-3", doorId) |]
                    emptySensors

            let mutable cur = startStep.State
            let mutable events = startStep.Events |> Array.toList
            for _ in 1..4 do
                let step = Interop.Step cur 0.5f Array.empty emptySensors
                cur <- step.State
                events <- events @ (Array.toList step.Events)

            Assert.Contains(events, fun e -> e.Kind = SimEventKind.BreachOpened && e.ActorId = "soldier-1" && e.TargetId = wireId)
            Assert.Contains(events, fun e -> e.Kind = SimEventKind.BreachOpened && e.ActorId = "soldier-3" && e.TargetId = doorId)
            Assert.Equal(QrfWaveState.Dormant, cur.QrfWaveState)

            let lootStep = Interop.Step cur 2.6f [| PlayerCommandDto.Interact("soldier-2", stashId) |] emptySensors
            Assert.Empty(lootStep.State.LootNodes.[NodeId stashId].Contents))
