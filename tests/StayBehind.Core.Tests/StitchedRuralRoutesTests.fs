module StayBehind.Core.Tests.StitchedRuralRoutesTests

open System
open System.Collections.Generic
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

type private StayBehindAssemblyContext(assemblyDir: string) =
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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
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

type private TscnNode =
    { Name: string
      NodeType: string
      Parent: string
      ScriptExtId: string option
      Body: string }

let private parseTscnNodes (tscnText: string) : TscnNode list =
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
          let body = tscnText.Substring(startIdx, endIdx - startIdx)
          let scriptM = Regex.Match(body, """script\s*=\s*ExtResource\("([^"]+)"\)""")
          yield
              { Name = m.Groups.[1].Value
                NodeType = m.Groups.[2].Value
                Parent = m.Groups.[3].Value
                ScriptExtId = if scriptM.Success then Some scriptM.Groups.[1].Value else None
                Body = body } ]

let private parseSubResourceBlocks (tscnText: string) : Map<string, string * string> =
    let rx = Regex("""\[sub_resource\s+type="([^"]+)"\s+id="([^"]+)"\]""")
    let matches = rx.Matches(tscnText)
    [ for i in 0 .. matches.Count - 1 do
          let m = matches.[i]
          let startIdx = m.Index + m.Length
          let endIdx = if i + 1 < matches.Count then matches.[i + 1].Index else tscnText.Length
          yield m.Groups.[2].Value, (m.Groups.[1].Value, tscnText.Substring(startIdx, endIdx - startIdx)) ]
    |> Map.ofList

let private tryParseVector3Transform (body: string) : Vec3 option =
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

let private tryParseVector3Field (body: string) (key: string) : Vec3 option =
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

let private nodeLocalCenter (parentOrigins: Map<string, Vec3>) (node: TscnNode) : Vec3 =
    let parentPos =
        match node.Parent with
        | ""
        | "." -> Vec3.zero
        | p -> parentOrigins |> Map.tryFind p |> Option.defaultValue Vec3.zero
    let localPos = tryParseVector3Transform node.Body |> Option.defaultValue Vec3.zero
    Vec3.add parentPos localPos

let private buildParentOrigins (nodes: TscnNode list) : Map<string, Vec3> =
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

let private tryGetIntProp (body: string) (key: string) : int option =
    let m = Regex.Match(body, $@"(?m)^{Regex.Escape(key)}\s*=\s*(-?\d+)\s*$")
    if m.Success then Some(Int32.Parse(m.Groups.[1].Value, CultureInfo.InvariantCulture)) else None

let private tryGetStringProp (body: string) (key: string) : string option =
    let m = Regex.Match(body, $@"(?m)^{Regex.Escape(key)}\s*=\s*""([^""]*)""\s*$")
    if m.Success then Some(m.Groups.[1].Value) else None

let private extractDescriptorFromTscn (chunkId: string) (scenePath: string) (tscnText: string) (asm: Assembly) : obj =
    let nodes = parseTscnNodes tscnText
    let parentOrigins = buildParentOrigins nodes

    let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
    let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
    let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
    let soldierType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
    let patrolType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
    let lootType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)

    let mkArr (elemType: Type) (items: obj list) =
        let arr = Array.CreateInstance(elemType, items.Length)
        items |> List.iteri (fun i x -> arr.SetValue(x, i))
        box arr

    let fullPath (n: TscnNode) =
        match n.Parent with
        | "" -> "."
        | "." -> n.Name
        | p -> p + "/" + n.Name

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

    for n in nodes do
        match tryGetIntProp n.Body "Kind" with
        | Some kind when kind <> 11 ->
            let pos = nodeLocalCenter parentOrigins n
            let anchorId = tryGetStringProp n.Body "AnchorId" |> Option.defaultValue n.Name
            let nodePath = fullPath n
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
           box scenePath |])

let private assertDoorwayClearance (tscnName: string) (buildingName: string) (tscnText: string) =
    let nodes = parseTscnNodes tscnText
    let subResources = parseSubResourceBlocks tscnText
    let parentOrigins = buildParentOrigins nodes

    let floorTopY =
        nodes
        |> List.filter (fun n -> n.Parent.EndsWith($"{buildingName}/FloorBody") && n.NodeType = "CollisionShape3D")
        |> List.map (fun n ->
            let shapeId = Regex.Match(n.Body, """SubResource\("([^"]+)"\)""").Groups.[1].Value
            let _, sBody = subResources.[shapeId]
            let sizeM = Regex.Match(sBody, """size\s*=\s*Vector3\(([^,]+),\s*([^,]+),\s*([^)]+)\)""")
            let h = float32 (Double.Parse(sizeM.Groups.[2].Value, CultureInfo.InvariantCulture))
            let c = nodeLocalCenter parentOrigins n
            c.Y + h * 0.5f)
        |> List.max

    let lintels =
        nodes
        |> List.filter (fun n -> n.Parent.EndsWith($"{buildingName}/WallsBody") && n.Name.Contains("Lintel"))
    Assert.NotEmpty(lintels)

    for lintel in lintels do
        let shapeId = Regex.Match(lintel.Body, """SubResource\("([^"]+)"\)""").Groups.[1].Value
        let _, sBody = subResources.[shapeId]
        let sizeM = Regex.Match(sBody, """size\s*=\s*Vector3\(([^,]+),\s*([^,]+),\s*([^)]+)\)""")
        let sx = float32 (Double.Parse(sizeM.Groups.[1].Value, CultureInfo.InvariantCulture))
        let sy = float32 (Double.Parse(sizeM.Groups.[2].Value, CultureInfo.InvariantCulture))
        let sz = float32 (Double.Parse(sizeM.Groups.[3].Value, CultureInfo.InvariantCulture))
        let c = nodeLocalCenter parentOrigins lintel
        let lintelBottomY = c.Y - sy * 0.5f
        let clearance = lintelBottomY - floorTopY
        Assert.True(clearance >= 2.35f, $"{tscnName}/{buildingName}/{lintel.Name} lintel clearance {clearance:F3}m < 2.35m")
        let doorwaySpan = max sx sz
        Assert.True(doorwaySpan >= 1.4f, $"{tscnName}/{buildingName}/{lintel.Name} doorway width {doorwaySpan:F2}m < 1.4m")

[<Fact>]
let ``HedgerowLane_FarmsteadPoi_and_RoadsideRelayPoi_chunks_enforce_flat_seams_235m_doorways_zero_BoxMesh_and_three_chunk_recipe_bounds`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let woodlandPath = Path.Combine(gameDir, "Scenes", "Chunks", "WoodlandBaseChunk.tscn")
    let hedgerowPath = Path.Combine(gameDir, "Scenes", "Chunks", "HedgerowLaneChunk.tscn")
    let farmPoiPath = Path.Combine(gameDir, "Scenes", "Chunks", "FarmsteadPoiChunk.tscn")
    let relayPoiPath = Path.Combine(gameDir, "Scenes", "Chunks", "RoadsideRelayPoiChunk.tscn")
    let farmRecipePath = Path.Combine(gameDir, "Data", "MapRecipes", "farmstead_route.json")
    let relayRecipePath = Path.Combine(gameDir, "Data", "MapRecipes", "roadside_relay_route.json")

    for p in [ hedgerowPath; farmPoiPath; relayPoiPath; farmRecipePath; relayRecipePath ] do
        Assert.True(File.Exists(p), $"Expected phase 03 epic 03 file at {p}")

    let woodlandText = File.ReadAllText(woodlandPath)
    let hedgerowText = File.ReadAllText(hedgerowPath)
    let farmPoiText = File.ReadAllText(farmPoiPath)
    let relayPoiText = File.ReadAllText(relayPoiPath)

    // Zero BoxMesh, zero HeightMapShape3D, 60m x 60m flat ground collar
    for (name, text) in
        [ "HedgerowLaneChunk.tscn", hedgerowText
          "FarmsteadPoiChunk.tscn", farmPoiText
          "RoadsideRelayPoiChunk.tscn", relayPoiText ] do
        Assert.DoesNotContain("BoxMesh", text)
        Assert.DoesNotContain("HeightMapShape3D", text)
        Assert.True(text.Contains("PlaneMesh") || text.Contains("QuadMesh"), $"{name} must use PlaneMesh/QuadMesh")
        Assert.Contains("size = Vector2(60, 60)", text)
        Assert.Contains("metadata/bounds_min = Vector2(-30, -30)", text)
        Assert.Contains("metadata/bounds_max = Vector2(30, 30)", text)
        Assert.Contains("flat_60m", text)

    // Doorway clearance >= 2.35m high x >= 1.4m wide on both POI cutaway buildings
    assertDoorwayClearance "FarmsteadPoiChunk.tscn" "BarnOutbuilding" farmPoiText
    assertDoorwayClearance "RoadsideRelayPoiChunk.tscn" "RoadsidePharmacy" relayPoiText

    // Exact Logistics.fs container NodeId parity on both POIs + CommsRelay on RoadsideRelayPoi
    let expectedFarmIds =
        Logistics.seedFarmsteadContainers DeterministicRng.DefaultSeed
        |> Map.toList
        |> List.map (fun (NodeId id, _) -> id)
    for id in expectedFarmIds do
        Assert.Contains($"AnchorId = \"{id}\"", farmPoiText)

    let expectedRelayIds =
        Logistics.seedRoadsideRelayContainers (DeterministicRng.DefaultSeed + 101u)
        |> Map.toList
        |> List.map (fun (NodeId id, _) -> id)
    for id in expectedRelayIds do
        Assert.Contains($"AnchorId = \"{id}\"", relayPoiText)
    Assert.Contains("AnchorId = \"relay-comms\"", relayPoiText)

    withStayBehindAssembly (fun _ asm ->
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
        let fogType = asm.GetType("StayBehind.Presentation.FogOfWarRenderer", throwOnError = true)

        let catalogMethod = assemblerType.GetMethod("BuildDefaultChunkSceneCatalog", BindingFlags.Public ||| BindingFlags.Static)
        let catalog = catalogMethod.Invoke(null, Array.empty) :?> IReadOnlyDictionary<string, string>
        Assert.Equal("res://Scenes/Chunks/WoodlandBaseChunk.tscn", catalog.["woodland_base"])
        Assert.Equal("res://Scenes/Chunks/HedgerowLaneChunk.tscn", catalog.["hedgerow_lane"])
        Assert.Equal("res://Scenes/Chunks/FarmsteadPoiChunk.tscn", catalog.["farmstead_poi"])
        Assert.Equal("res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn", catalog.["roadside_relay_poi"])

        let woodlandDesc = extractDescriptorFromTscn "woodland_base" catalog.["woodland_base"] woodlandText asm
        let hedgerowDesc = extractDescriptorFromTscn "hedgerow_lane" catalog.["hedgerow_lane"] hedgerowText asm
        let farmPoiDesc = extractDescriptorFromTscn "farmstead_poi" catalog.["farmstead_poi"] farmPoiText asm
        let relayPoiDesc = extractDescriptorFromTscn "roadside_relay_poi" catalog.["roadside_relay_poi"] relayPoiText asm

        let descriptorsArr = Array.CreateInstance(chunkType, 4)
        descriptorsArr.SetValue(woodlandDesc, 0)
        descriptorsArr.SetValue(hedgerowDesc, 1)
        descriptorsArr.SetValue(farmPoiDesc, 2)
        descriptorsArr.SetValue(relayPoiDesc, 3)

        let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
        let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)
        let computeLayout = fogType.GetMethod("ComputeGridLayout", BindingFlags.Public ||| BindingFlags.Static)

        let expectedBounds = MapBounds.create -30.0f 30.0f -150.0f 30.0f

        for (recipePath, expectedSiteId, expectedBasePatrols, expectRelay) in
            [ farmRecipePath, SiteManifest.FarmsteadId, 6, false
              relayRecipePath, SiteManifest.RoadsideRelayId, 4, true ] do
            let recipe = loadMethod.Invoke(null, [| box recipePath |])
            let mapDef = planMethod.Invoke(null, [| recipe; box descriptorsArr |]) :?> RaidMapDefinitionDto
            Assert.Equal(expectedSiteId, mapDef.SiteId)
            Assert.Equal(expectedBounds, mapDef.Bounds)
            Assert.True(mapDef.BaseEntranceZone.IsWoodland)
            Assert.Equal(Vec3.create 0.0f 0.0f 24.0f, mapDef.BaseEntranceZone.Center)
            Assert.Equal(4, mapDef.SquadSpawns.Length)
            Assert.Equal(expectedBasePatrols, mapDef.BivouacPatrolSpawns.Length)
            Assert.Equal(6, mapDef.SweepPatrolSpawns.Length)
            Assert.Equal(2, mapDef.ReinforcementSpawns.Length)
            Assert.True(mapDef.HasCampfire)
            Assert.True(mapDef.CampfirePosition.Z < -90.0f, $"Expected POI campfire in northern chunk (Z < -90), got {mapDef.CampfirePosition.Z}")
            Assert.NotEmpty(mapDef.QrfEntryAnchors)
            Assert.NotEmpty(mapDef.RetreatExits)
            Assert.True(mapDef.RetreatExits.[0].Z < -120.0f, $"Expected POI retreat exit in northern chunk (Z < -120), got {mapDef.RetreatExits.[0].Z}")
            Assert.Equal(4, mapDef.LootAnchors.Length)
            Assert.Equal(expectRelay, mapDef.HasCommsRelay)

            let layout = computeLayout.Invoke(null, [| box mapDef.Bounds |])
            let layoutType = layout.GetType()
            Assert.Equal(120, layoutType.GetProperty("CellsX").GetValue(layout) :?> int)
            Assert.Equal(360, layoutType.GetProperty("CellsZ").GetValue(layout) :?> int))

[<Fact>]
let ``SiteManifest_routes_Farmstead_and_RoadsideRelay_through_RaidHost_recipes_and_completes_scavenge_relay_rig_and_woodland_extract_victory`` () =
    Assert.Equal(SiteManifest.RaidHostScenePath, SiteManifest.farmsteadManifest.ScenePath)
    Assert.Equal("res://Data/MapRecipes/farmstead_route.json", SiteManifest.farmsteadManifest.RecipePath)
    Assert.Equal(SiteManifest.RaidHostScenePath, SiteManifest.roadsideRelayManifest.ScenePath)
    Assert.Equal("res://Data/MapRecipes/roadside_relay_route.json", SiteManifest.roadsideRelayManifest.RecipePath)

    withStayBehindAssembly (fun repoRoot asm ->
        let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
        let woodlandText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "WoodlandBaseChunk.tscn"))
        let hedgerowText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "HedgerowLaneChunk.tscn"))
        let farmPoiText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "FarmsteadPoiChunk.tscn"))
        let relayPoiText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Chunks", "RoadsideRelayPoiChunk.tscn"))

        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)

        let descriptorsArr = Array.CreateInstance(chunkType, 4)
        descriptorsArr.SetValue(extractDescriptorFromTscn "woodland_base" "res://Scenes/Chunks/WoodlandBaseChunk.tscn" woodlandText asm, 0)
        descriptorsArr.SetValue(extractDescriptorFromTscn "hedgerow_lane" "res://Scenes/Chunks/HedgerowLaneChunk.tscn" hedgerowText asm, 1)
        descriptorsArr.SetValue(extractDescriptorFromTscn "farmstead_poi" "res://Scenes/Chunks/FarmsteadPoiChunk.tscn" farmPoiText asm, 2)
        descriptorsArr.SetValue(extractDescriptorFromTscn "roadside_relay_poi" "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn" relayPoiText asm, 3)

        let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
        let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)
        let farmRecipe = loadMethod.Invoke(null, [| box (Path.Combine(gameDir, "Data", "MapRecipes", "farmstead_route.json")) |])
        let relayRecipe = loadMethod.Invoke(null, [| box (Path.Combine(gameDir, "Data", "MapRecipes", "roadside_relay_route.json")) |])
        let farmMapDef = planMethod.Invoke(null, [| farmRecipe; box descriptorsArr |]) :?> RaidMapDefinitionDto
        let relayMapDef = planMethod.Invoke(null, [| relayRecipe; box descriptorsArr |]) :?> RaidMapDefinitionDto

        let coord = Activator.CreateInstance(coordType)
        let tryQueueScene = coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
        let cycleSite = coordType.GetMethod("CycleTargetSite", BindingFlags.Public ||| BindingFlags.Instance)
        let currentOpProp = coordType.GetProperty("CurrentOperation", BindingFlags.Public ||| BindingFlags.Instance)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let resolveFromDef = hostType.GetMethod("ResolveBootScenarioFromMapDefinition", BindingFlags.Public ||| BindingFlags.Static)
        let tryComplete = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)

        let stepUntil (maxSteps: int) (dt: float32) (sensorsFn: SimulationState -> SensorSnapshotDto) (predicate: SimulationState -> bool) (initial: SimulationState) : SimulationState =
            let mutable cur = initial
            let mutable steps = 0
            while steps < maxSteps && not (predicate cur) do
                cur <- (Interop.Step cur dt Array.empty (sensorsFn cur)).State
                steps <- steps + 1
            cur

        let blindSensors (_: SimulationState) = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)

        // Day 1: Launch stitched Farmstead, loot RelayCodes ("loot-west-yard") + DemoParts ("loot-east-yard"), extract at Woodland Base
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coord, Array.empty) :?> string)
        let bootFarm = resolveFromDef.Invoke(null, [| coord; box RaidSiteKind.Farmstead; box farmMapDef |])
        let farmState0 = bootFarm.GetType().GetProperty("State").GetValue(bootFarm) :?> SimulationState
        let farmIsCampaign = bootFarm.GetType().GetProperty("IsCampaignRaid").GetValue(bootFarm) :?> bool
        Assert.True(farmIsCampaign)
        Assert.Equal(4, farmState0.LootNodes.Count)

        let westYardPos = farmState0.LootNodes.[NodeId "loot-west-yard"].Position
        let eastYardPos = farmState0.LootNodes.[NodeId "loot-east-yard"].Position
        Assert.True(westYardPos.Z < -90.0f && eastYardPos.Z < -90.0f)

        let atWest = { farmState0 with Soldiers = farmState0.Soldiers |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = westYardPos })) }
        let afterWestStart = (Interop.Step atWest 0.1f [| PlayerCommandDto.Interact("soldier-1", "loot-west-yard") |] (blindSensors atWest)).State
        let afterWest = stepUntil 40 0.25f blindSensors (fun st -> List.isEmpty st.LootNodes.[NodeId "loot-west-yard"].Contents) afterWestStart

        let atEast = { afterWest with Soldiers = afterWest.Soldiers |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = eastYardPos })) }
        let afterEastStart = (Interop.Step atEast 0.1f [| PlayerCommandDto.Interact("soldier-1", "loot-east-yard") |] (blindSensors atEast)).State
        let afterEast = stepUntil 40 0.25f blindSensors (fun st -> List.isEmpty st.LootNodes.[NodeId "loot-east-yard"].Contents) afterEastStart

        // Extract back at woodland BaseEntranceZone (Z = +24) with bergens intact -> DemoParts & RelayCodes carry over
        let zoneCenter = farmMapDef.BaseEntranceZone.Center
        let farmReadyExtract =
            { afterEast with
                Soldiers = afterEast.Soldiers |> Map.map (fun _ s -> { s with Position = zoneCenter })
                Patrol = afterEast.Patrol |> Map.map (fun _ m -> { m with Position = Vec3.create 0.0f 0.0f -140.0f; Waypoints = []; MoveTarget = None }) }
        let farmExtracted = Interop.Step farmReadyExtract 0.25f [| PlayerCommandDto.ExtractSquad() |] (blindSensors farmReadyExtract)
        Assert.Equal(MissionOutcomeKind.Victory, farmExtracted.Snapshot.Outcome)
        Assert.True(tryComplete.Invoke(null, [| coord; farmExtracted.State; box true |]) :?> bool)

        let opSnapAfterFarm = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(OperationOutcomeKind.Active, opSnapAfterFarm.Outcome)
        Assert.True(opSnapAfterFarm.Supplies.DemolitionParts >= 1)
        Assert.True(opSnapAfterFarm.Supplies.RelayCodes >= 1)

        // Day 2: Cycle to Roadside Relay, launch stitched raid, rig Comms Relay ("relay-comms"), extract at Woodland Base -> OperationVictory
        let relayOpSnap = cycleSite.Invoke(coord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(SiteManifest.RoadsideRelayId, relayOpSnap.TargetSiteId)
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coord, Array.empty) :?> string)
        let bootRelay = resolveFromDef.Invoke(null, [| coord; box RaidSiteKind.RoadsideRelay; box relayMapDef |])
        let relayState0 = bootRelay.GetType().GetProperty("State").GetValue(bootRelay) :?> SimulationState
        Assert.True(relayState0.LootNodes.ContainsKey(Logistics.CommsRelayNodeId))
        let relayPos = relayState0.LootNodes.[Logistics.CommsRelayNodeId].Position
        Assert.True(relayPos.Z < -120.0f)

        // Scene authoring adds the relay mast fixture in epic 05; inject it so soldier-1's delay-fuzed PE8 can arm it.
        let mast =
            Sabotage.createInitialFixture
                (NodeId Sabotage.RelayMastPe8FixtureId)
                TacticalFixtureKind.ExteriorPe8Target
                (Vec3.create (relayPos.X + 1.0f) 0.0f relayPos.Z)
                "Relay Mast"
        let atRelay =
            { relayState0 with
                TacticalFixtures = Map.add mast.Id mast relayState0.TacticalFixtures
                Soldiers =
                    relayState0.Soldiers
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = relayPos; Loadout = { s.Loadout with DelayPe8Charges = 1 } })) }
        let rigged = (Interop.Step atRelay 0.1f [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", mast.Position) |] (blindSensors atRelay)).State
        Assert.True(rigged.IsRelayRigged)
        Assert.True(rigged.QrfRemainingSeconds.IsNone)

        let relayReadyExtract =
            { rigged with
                Soldiers = rigged.Soldiers |> Map.map (fun _ s -> { s with Position = relayMapDef.BaseEntranceZone.Center })
                Patrol = rigged.Patrol |> Map.map (fun _ m -> { m with Position = Vec3.create 0.0f 0.0f -140.0f; Waypoints = []; MoveTarget = None }) }
        let relayExtracted = Interop.Step relayReadyExtract 0.25f [| PlayerCommandDto.ExtractSquad() |] (blindSensors relayReadyExtract)
        Assert.Equal(MissionOutcomeKind.Victory, relayExtracted.Snapshot.Outcome)
        Assert.True(tryComplete.Invoke(null, [| coord; relayExtracted.State; box true |]) :?> bool)
        let opFinal = currentOpProp.GetValue(coord) :?> OperationState
        Assert.Equal(OperationOutcome.OperationVictory, opFinal.Outcome)

        // Verify field BergenCache forfeiture & BaseExposure compromise also fold on stitched Farmstead RaidHost
        let coordExposure = Activator.CreateInstance(coordType)
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coordExposure, Array.empty) :?> string)
        let bootExp = resolveFromDef.Invoke(null, [| coordExposure; box RaidSiteKind.Farmstead; box farmMapDef |])
        let expState0 = bootExp.GetType().GetProperty("State").GetValue(bootExp) :?> SimulationState
        let atWestExp = { expState0 with Soldiers = expState0.Soldiers |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = westYardPos })) }
        let lootWestStart = (Interop.Step atWestExp 0.1f [| PlayerCommandDto.Interact("soldier-1", "loot-west-yard") |] (blindSensors atWestExp)).State
        let lootWestDone = stepUntil 40 0.25f blindSensors (fun st -> List.isEmpty st.LootNodes.[NodeId "loot-west-yard"].Contents) lootWestStart
        let cachedField = (Interop.Step lootWestDone 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] (blindSensors lootWestDone)).State
        let zoneCenterExp = farmMapDef.BaseEntranceZone.Center
        let expReady =
            { cachedField with
                Soldiers = cachedField.Soldiers |> Map.map (fun _ s -> { s with Position = zoneCenterExp })
                Patrol =
                    Map.ofList
                        [ ActorId "patrol-1",
                          { cachedField.Patrol.[ActorId "patrol-1"] with
                                Position = Vec3.create 0.0f 0.0f 4.0f
                                Waypoints = []
                                MoveTarget = None } ] }
        let exposedSensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 20.0f } |],
                Array.empty)
        let expExtracted = Interop.Step expReady 0.25f [| PlayerCommandDto.ExtractSquad() |] exposedSensors
        Assert.Equal(MissionOutcomeKind.Victory, expExtracted.Snapshot.Outcome)
        Assert.True(expExtracted.Snapshot.HasBaseExposure)
        Assert.Equal(47, expExtracted.Snapshot.BaseExposure.CompromiseDelta)
        Assert.True(tryComplete.Invoke(null, [| coordExposure; expExtracted.State; box true |]) :?> bool)
        let opAfterExp = currentOpProp.GetValue(coordExposure) :?> OperationState
        Assert.Equal(47, opAfterExp.HideoutCompromise)
        Assert.Equal(0, opAfterExp.Supplies.RelayCodes))

[<Fact>]
let ``Standalone_FarmsteadSlice1_RoadsideRelay_and_WoodlandApproach_contracts_remain_green`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")

    // Core stays Godot-free and < 750 lines; PlayerCommandKind stays 14
    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let lines = File.ReadAllLines(fsFile)
        Assert.True(lines.Length < 750, $"Expected {Path.GetFileName(fsFile)} < 750 lines, found {lines.Length}")
        Assert.DoesNotContain("Godot", File.ReadAllText(fsFile), StringComparison.OrdinalIgnoreCase)

    Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)

    for relPath in
        [ Path.Combine("Scenes", "Maps", "FarmsteadSlice1.tscn")
          Path.Combine("Scenes", "Maps", "RoadsideRelay.tscn")
          Path.Combine("Scenes", "Maps", "RaidHost.tscn")
          Path.Combine("Scenes", "Chunks", "HedgerowLaneChunk.tscn")
          Path.Combine("Scenes", "Chunks", "FarmsteadPoiChunk.tscn")
          Path.Combine("Scenes", "Chunks", "RoadsideRelayPoiChunk.tscn") ] do
        let fullPath = Path.Combine(gameDir, relPath)
        Assert.True(File.Exists(fullPath), $"Expected scene at {fullPath}")
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(fullPath))

    for csPath in
        [ Path.Combine(gameDir, "Scripts", "World", "RaidSceneAssembler.cs")
          Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.cs") ] do
        Assert.True(File.ReadAllLines(csPath).Length < 750)
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(csPath))

    withStayBehindAssembly (fun _ asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let resolveByKind = coordType.GetMethod("ResolveRaidScenePath", BindingFlags.Public ||| BindingFlags.Static)
        let resolveForSite = hostType.GetMethod("ResolveBootScenarioForSite", BindingFlags.Public ||| BindingFlags.Static)

        Assert.Equal("res://Scenes/Maps/FarmsteadSlice1.tscn", resolveByKind.Invoke(null, [| box RaidSiteKind.Farmstead |]) :?> string)
        Assert.Equal("res://Scenes/Maps/RoadsideRelay.tscn", resolveByKind.Invoke(null, [| box RaidSiteKind.RoadsideRelay |]) :?> string)

        for site in [ RaidSiteKind.Farmstead; RaidSiteKind.RoadsideRelay ] do
            let boot = resolveForSite.Invoke(null, [| null; box site |])
            let simState = boot.GetType().GetProperty("State").GetValue(boot) :?> SimulationState
            let isCampaign = boot.GetType().GetProperty("IsCampaignRaid").GetValue(boot) :?> bool
            Assert.False(isCampaign)
            Assert.Equal(MapBounds.create -30.0f 30.0f -30.0f 30.0f, simState.MapBounds)

        // WoodlandApproach remains intact in 3-site cycle
        let op0 = Operation.createNew ()
        let op1 = Operation.cycleTargetSite op0
        let op2 = Operation.cycleTargetSite op1
        Assert.Equal("spike_woodland_approach", op2.TargetSiteId)
        let snap2 = Interop.ToOperationSnapshot op2
        Assert.Equal("res://Data/MapRecipes/spike_woodland_approach.json", snap2.TargetRecipePath))

