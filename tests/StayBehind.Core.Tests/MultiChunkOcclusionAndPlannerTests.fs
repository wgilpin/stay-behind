module StayBehind.Core.Tests.MultiChunkOcclusionAndPlannerTests

open System
open System.Collections.Generic
open System.IO
open System.Reflection
open System.Runtime.Loader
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
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let ctx = StayBehindAssemblyContext(binDir)
    try
        let asm = ctx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        ctx.Unload()

[<Fact>]
let ``FogOfWarRenderer_StaticBake_samples_multiple_HeightMapShapes_within_local_footprints_fixing_ISS_1`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let fogType = asm.GetType("StayBehind.Presentation.FogOfWarRenderer", throwOnError = true)
        let sliceInputType = asm.GetType("StayBehind.Presentation.HeightMapSliceInput", throwOnError = true)
        let bakeMethod = fogType.GetMethod("BakeHeightMapsIntoGrid", BindingFlags.Public ||| BindingFlags.Static)
        let computeLayoutMethod = fogType.GetMethod("ComputeGridLayout", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(bakeMethod)
        Assert.NotNull(computeLayoutMethod)

        let bounds = MapBounds.create -30.0f 30.0f -150.0f 30.0f
        let layout = computeLayoutMethod.Invoke(null, [| box bounds |])
        let layoutType = layout.GetType()
        let totalCells = layoutType.GetProperty("TotalCells").GetValue(layout) :?> int
        let worldToIdx = layoutType.GetMethod("WorldToGridIndex")

        let terrainHeights = Array.zeroCreate<float32> totalCells
        let mapW, mapD = 61, 61
        let dataChunk1 = Array.create (mapW * mapD) 1.2f
        let dataChunk2 = Array.create (mapW * mapD) 2.4f

        let hm1 =
            Activator.CreateInstance(
                sliceInputType,
                [| box mapW
                   box mapD
                   box dataChunk1
                   box (Vec3.create 0.0f 0.0f -60.0f)
                   box (Vec3.create 1.0f 1.0f 1.0f)
                   box 0 |])
        let hm2 =
            Activator.CreateInstance(
                sliceInputType,
                [| box mapW
                   box mapD
                   box dataChunk2
                   box (Vec3.create 0.0f 0.0f -120.0f)
                   box (Vec3.create 1.0f 1.0f 1.0f)
                   box 0 |])

        let listArr = Array.CreateInstance(sliceInputType, 2)
        listArr.SetValue(hm1, 0)
        listArr.SetValue(hm2, 1)

        bakeMethod.Invoke(null, [| box terrainHeights; layout; box listArr |]) |> ignore

        let idxAt (x: float32) (z: float32) =
            worldToIdx.Invoke(layout, [| box x; box z |]) :?> int

        // Flat chunk at Z = [-30..30] remains untouched at 0.0m for flat-collider sampling
        Assert.Equal(0.0f, terrainHeights.[idxAt 0.0f 0.0f], 3)
        Assert.Equal(0.0f, terrainHeights.[idxAt -25.0f 24.0f], 3)
        Assert.Equal(0.0f, terrainHeights.[idxAt 15.0f -25.0f], 3)

        // Chunk 1 at Z = [-90..-30] samples +1.2m
        Assert.Equal(1.2f, terrainHeights.[idxAt 0.0f -60.0f], 3)
        Assert.Equal(1.2f, terrainHeights.[idxAt -20.0f -35.0f], 3)
        Assert.Equal(1.2f, terrainHeights.[idxAt 20.0f -85.0f], 3)

        // Chunk 2 at Z = [-150..-90] samples +2.4m
        Assert.Equal(2.4f, terrainHeights.[idxAt 0.0f -120.0f], 3)
        Assert.Equal(2.4f, terrainHeights.[idxAt -20.0f -95.0f], 3)
        Assert.Equal(2.4f, terrainHeights.[idxAt 20.0f -145.0f], 3)

        // ISS-1 is marked fixed in docs/sdlc/issues.md
        let issuesText = File.ReadAllText(Path.Combine(repoRoot, "docs", "sdlc", "issues.md"))
        Assert.Contains("## ISS-1", issuesText)
        Assert.Contains("**Status:** fixed", issuesText))

[<Fact>]
let ``BuildingOcclusionController_discovers_cutaway_and_obstacle_buildings_inside_instanced_chunks_without_fading_chunk_roots_or_floors`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let ctrlType = asm.GetType("StayBehind.Presentation.BuildingOcclusionController", throwOnError = true)
        let nodeType = asm.GetType("StayBehind.Presentation.BuildingHierarchyNode", throwOnError = true)
        let discoverNamesMethod = ctrlType.GetMethod("DiscoverBuildingNames", BindingFlags.Public ||| BindingFlags.Static)
        let discoverMethod = ctrlType.GetMethod("DiscoverBuildings", BindingFlags.Public ||| BindingFlags.Instance)
        let partitionMethod = ctrlType.GetMethod("PartitionFloorAndWallTriangles", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(discoverNamesMethod)
        Assert.NotNull(discoverMethod)
        Assert.NotNull(partitionMethod)

        let mkNode
            (name: string)
            (isChunkRoot: bool)
            (exclude: bool)
            (hasCutaway: bool)
            (isObstacleBody: bool)
            (hasMesh: bool)
            (children: obj list) =
            let arr = Array.CreateInstance(nodeType, children.Length)
            children |> List.iteri (fun i c -> arr.SetValue(c, i))
            Activator.CreateInstance(
                nodeType,
                [| box name
                   box isChunkRoot
                   box exclude
                   box hasCutaway
                   box isObstacleBody
                   box hasMesh
                   box arr |])

        // 1. Stitched 3-chunk NavigationRegion3D hierarchy
        let woodlandChunk =
            mkNode "woodland_base" true false false false true
                [ mkNode "Ground" false false false false true []
                  mkNode "WoodlandTrees" false false false false true
                      [ mkNode "TreeSouthFlankW" false false false true true [] ]
                  mkNode "Anchors" false false false false false [] ]

        let hedgerowChunk =
            mkNode "hedgerow_lane" true false false false true
                [ mkNode "Ground" false false false false true []
                  mkNode "CoverGridMap" false false false false false [] ]

        let farmsteadChunk =
            mkNode "farmstead_poi" true false false false true
                [ mkNode "Ground" false false false false true []
                  mkNode "BarnOutbuilding" false false true false true []
                  mkNode "FarmShed" false false false true true []
                  mkNode "TreePoiEdge" false false false true true []
                  mkNode "TaggedProp" false true false true true [] ]

        let stitchedNavRoot =
            mkNode "NavigationRegion3D" false false false false false
                [ woodlandChunk; hedgerowChunk; farmsteadChunk ]

        let stitchedTracked =
            discoverNamesMethod.Invoke(null, [| stitchedNavRoot |]) :?> IReadOnlyList<string>
            |> Seq.toList

        Assert.Equal<string list>([ "TreeSouthFlankW"; "BarnOutbuilding"; "FarmShed"; "TreePoiEdge" ], stitchedTracked)

        // 1b. Standalone NavigationRegion3D -> WoodlandTrees -> [TreeA; TreeB] discovers individual trees
        let standaloneTreesNav =
            mkNode "NavigationRegion3D" false false false false false
                [ mkNode "WoodlandTrees" false false false false true
                      [ mkNode "TreeA" false false false true true []
                        mkNode "TreeB" false false false true true [] ]
                  mkNode "CommsRelayCompound" false false false false true
                      [ mkNode "CompoundWalls" false false false true true [] ] ]

        let standaloneTreeTracked =
            discoverNamesMethod.Invoke(null, [| standaloneTreesNav |]) :?> IReadOnlyList<string>
            |> Seq.toList

        Assert.Equal<string list>([ "TreeA"; "TreeB" ], standaloneTreeTracked)

        let aabbType = ctrlType.GetNestedType("OcclusionAabb", BindingFlags.Public)
        let isAnyOccludedMethod = ctrlType.GetMethod("IsAnyTargetOccluded", BindingFlags.Public ||| BindingFlags.Static)
        let mkBox (minV: Vec3) (maxV: Vec3) = Activator.CreateInstance(aabbType, [| box minV; box maxV |])
        let mkBoxArr (items: obj[]) =
            let arr = Array.CreateInstance(aabbType, items.Length)
            for i in 0 .. items.Length - 1 do arr.SetValue(items.[i], i)
            arr

        let camPos = Vec3.create 18.0f 18.0f 18.0f
        let camFwd = Vec3.create -0.57735f -0.57735f -0.57735f
        let treeAWalls = [| mkBox (Vec3.create -0.4f 0.0f -0.4f) (Vec3.create 0.4f 2.6f 0.4f) |]
        let treeACanopy = [| mkBox (Vec3.create -2.2f 2.1f -2.2f) (Vec3.create 2.2f 5.8f 2.2f) |]
        let treeBWalls = [| mkBox (Vec3.create 11.6f 0.0f -0.4f) (Vec3.create 12.4f 2.6f 0.4f) |]
        let treeBCanopy = [| mkBox (Vec3.create 9.8f 2.1f -2.2f) (Vec3.create 14.2f 5.8f 2.2f) |]
        let behindTreeASoldier = List<Vec3>([| Vec3.create -1.8f 0.0f -1.8f |])

        Assert.True(
            isAnyOccludedMethod.Invoke(null, [| box true; box camPos; box camFwd; box behindTreeASoldier; box (mkBoxArr treeAWalls); box (mkBoxArr treeACanopy); box true |]) :?> bool,
            "TreeA should fade when a soldier stands behind its canopy/trunk")
        Assert.False(
            isAnyOccludedMethod.Invoke(null, [| box true; box camPos; box camFwd; box behindTreeASoldier; box (mkBoxArr treeBWalls); box (mkBoxArr treeBCanopy); box true |]) :?> bool,
            "TreeB must stay opaque when only TreeA occludes the soldier")

        // 2. Legacy standalone direct-child hierarchy (FarmsteadSlice1 / RoadsideRelay)
        let legacyNavRoot =
            mkNode "NavigationRegion3D" false false false false false
                [ mkNode "Ground" false false false false true []
                  mkNode "SunkenLaneBankWest" false false false false true []
                  mkNode "FarmShed" false false false true true []
                  mkNode "BarnOutbuilding" false false true false true [] ]

        let legacyTracked =
            discoverNamesMethod.Invoke(null, [| legacyNavRoot |]) :?> IReadOnlyList<string>
            |> Seq.toList

        Assert.Equal<string list>([ "FarmShed"; "BarnOutbuilding" ], legacyTracked)

        // 3. ISS-32 floor partitioning remains active for cutaway building floors
        let ys = [| 0.0f; 0.0f; 0.0f; 0.2f; 2.2f; 2.2f |]
        let idxs = [| 0; 1; 2; 3; 4; 5 |]
        let partArgs: obj[] = [| box ys; box idxs; box 0.05f; null; null |]
        partitionMethod.Invoke(null, partArgs) |> ignore
        Assert.Equal(3, (partArgs.[3] :?> int[]).Length)
        Assert.Equal(3, (partArgs.[4] :?> int[]).Length)

        // 4. Preserve BuildingOcclusionTests source invariants
        let ctrlPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "BuildingOcclusionController.cs")
        let ctrlText = File.ReadAllText(ctrlPath)
        Assert.DoesNotContain("MaterialOverlay =", ctrlText)
        Assert.DoesNotContain(".Visible =", ctrlText)
        Assert.DoesNotContain("BoxMesh", ctrlText))

[<Fact>]
let ``RaidLayoutPlanner_merges_three_chunk_routes_preserving_POI_campfire_northernmost_retreat_exit_and_unique_patrol_ids`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let plannerType = asm.GetType("StayBehind.World.RaidLayoutPlanner", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
        let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
        let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
        let soldierType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
        let patrolType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
        let lootType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)

        let mkSocket (name: string) (pos: Vec3) (normal: Vec3) =
            Activator.CreateInstance(socketType, [| box name; box pos; box normal; box "flat_60m" |])
        let mkSoldier (id: string) (pos: Vec3) =
            Activator.CreateInstance(soldierType, [| box id; box pos |])
        let mkPatrol (id: string) (pos: Vec3) (wps: Vec3[]) =
            Activator.CreateInstance(patrolType, [| box id; box pos; box (wps :> IReadOnlyList<Vec3>) |])
        let mkLoot (id: string) (pos: Vec3) =
            Activator.CreateInstance(lootType, [| box id; box pos |])
        let mkArr (elemType: Type) (items: obj list) =
            let arr = Array.CreateInstance(elemType, items.Length)
            items |> List.iteri (fun i x -> arr.SetValue(x, i))
            box arr

        let bounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f

        let woodland =
            Activator.CreateInstance(
                chunkType,
                [| box "woodland_base"
                   box bounds60
                   mkArr socketType [ mkSocket "North" (Vec3.create 0.0f 0.0f -30.0f) (Vec3.create 0.0f 0.0f -1.0f) ]
                   Activator.CreateInstance(entranceType, [| box (Vec3.create 0.0f 0.0f 24.0f); box 4.5f; box true |])
                   mkArr soldierType
                       [ mkSoldier "soldier-1" (Vec3.create -4.5f 0.0f 20.0f)
                         mkSoldier "soldier-2" (Vec3.create -1.5f 0.0f 20.0f)
                         mkSoldier "soldier-3" (Vec3.create 1.5f 0.0f 20.0f)
                         mkSoldier "soldier-4" (Vec3.create 4.5f 0.0f 20.0f) ]
                   null; null; null; null; null; null; null; null
                   box "res://Scenes/Chunks/WoodlandBaseChunk.tscn" |])

        let connector =
            Activator.CreateInstance(
                chunkType,
                [| box "connector"
                   box bounds60
                   mkArr socketType
                       [ mkSocket "South" (Vec3.create 0.0f 0.0f 30.0f) (Vec3.create 0.0f 0.0f 1.0f)
                         mkSocket "North" (Vec3.create 0.0f 0.0f -30.0f) (Vec3.create 0.0f 0.0f -1.0f) ]
                   null; null
                   mkArr patrolType [ mkPatrol "patrol-1" (Vec3.create 4.0f 0.0f 0.0f) [| Vec3.create 4.0f 0.0f 0.0f |] ]
                   mkArr patrolType [ mkPatrol "sweep-1" (Vec3.create -4.0f 0.0f 0.0f) [| Vec3.create -4.0f 0.0f 0.0f |] ]
                   null
                   box (Nullable<Vec3>(Vec3.create 2.0f 0.0f -12.0f)) // world (2, 0, -72)
                   box [| Vec3.create 20.0f 0.0f -20.0f |]
                   box [| Vec3.create 0.0f 0.0f -26.0f |] // world (0, 0, -86)
                   mkArr lootType [ mkLoot "loot-lane" (Vec3.create 8.0f 0.0f 4.0f) ]
                   null
                   box "res://Scenes/Chunks/ConnectorChunk.tscn" |])

        let poi =
            Activator.CreateInstance(
                chunkType,
                [| box "poi"
                   box bounds60
                   mkArr socketType [ mkSocket "South" (Vec3.create 0.0f 0.0f 30.0f) (Vec3.create 0.0f 0.0f 1.0f) ]
                   null; null
                   mkArr patrolType
                       [ mkPatrol "patrol-1" (Vec3.create -3.0f 0.0f -5.0f) [| Vec3.create -3.0f 0.0f -5.0f |]
                         mkPatrol "patrol-2" (Vec3.create 6.0f 0.0f -8.0f) [| Vec3.create 6.0f 0.0f -8.0f |] ]
                   mkArr patrolType [ mkPatrol "sweep-1" (Vec3.create 0.0f 0.0f -10.0f) [| Vec3.create 0.0f 0.0f -10.0f |] ]
                   null
                   box (Nullable<Vec3>(Vec3.create -1.0f 0.0f -4.0f)) // world (-1, 0, -124)
                   box [| Vec3.create -18.0f 0.0f -22.0f |]
                   box [| Vec3.create 0.0f 0.0f -26.0f |] // world (0, 0, -146)
                   mkArr lootType [ mkLoot "loot-poi" (Vec3.create 5.0f 0.0f -2.0f) ]
                   box (Nullable<Vec3>(Vec3.create 0.0f 0.0f -14.0f))
                   box "res://Scenes/Chunks/PoiChunk.tscn" |])

        let catalog = mkArr chunkType [ woodland; connector; poi ]
        let parseMethod = loaderType.GetMethod("ParseJson", BindingFlags.Public ||| BindingFlags.Static)
        let planMethod =
            plannerType.GetMethods(BindingFlags.Public ||| BindingFlags.Static)
            |> Array.find (fun m ->
                m.Name = "Plan"
                && m.GetParameters().Length = 2
                && m.GetParameters().[1].ParameterType.Name.StartsWith("IEnumerable", StringComparison.Ordinal))

        let invokePlan (json: string) =
            let recipe = parseMethod.Invoke(null, [| box json |])
            try
                planMethod.Invoke(null, [| recipe; catalog |]) :?> RaidMapDefinitionDto
            with
            | :? TargetInvocationException as ex when not (isNull ex.InnerException) ->
                raise ex.InnerException

        // Case 1: Implicit northernmost POI chunk at Z = -120
        let recipeImplicit =
            """
            {
              "siteId": "farmstead_3chunk",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "lane", "chunkId": "connector", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 0 },
                { "instanceId": "farm_poi", "chunkId": "poi", "origin": { "x": 0, "y": 0, "z": -120 }, "rotationDegrees": 0 }
              ],
              "connections": [
                { "fromInstanceId": "base", "fromSocket": "North", "toInstanceId": "lane", "toSocket": "South" },
                { "fromInstanceId": "lane", "fromSocket": "North", "toInstanceId": "farm_poi", "toSocket": "South" }
              ]
            }
            """

        let defImplicit = invokePlan recipeImplicit
        Assert.Equal(MapBounds.create -30.0f 30.0f -150.0f 30.0f, defImplicit.Bounds)
        Assert.True(defImplicit.HasCampfire)
        Assert.Equal(Vec3.create -1.0f 0.0f -124.0f, defImplicit.CampfirePosition)
        Assert.True(defImplicit.RetreatExits.Length >= 2)
        Assert.Equal(Vec3.create 0.0f 0.0f -146.0f, defImplicit.RetreatExits.[0])

        let allPatrolIds =
            Array.concat
                [ defImplicit.BivouacPatrolSpawns |> Array.map (fun p -> p.Id)
                  defImplicit.SweepPatrolSpawns |> Array.map (fun p -> p.Id)
                  defImplicit.ReinforcementSpawns |> Array.map (fun p -> p.Id) ]
        Assert.Equal(5, allPatrolIds.Length)
        Assert.Equal(allPatrolIds.Length, (allPatrolIds |> Array.distinct).Length)
        Assert.Contains("lane:patrol-1", allPatrolIds)
        Assert.Contains("farm_poi:patrol-1", allPatrolIds)
        Assert.Contains("patrol-2", allPatrolIds)
        Assert.Contains("lane:sweep-1", allPatrolIds)
        Assert.Contains("farm_poi:sweep-1", allPatrolIds)

        let simState = Interop.CreateScenarioFromMapDefinition defImplicit
        Assert.Equal(Vec3.create 0.0f 0.0f -146.0f, simState.PatrolRetreatExit)
        Assert.Equal(Some(Vec3.create -1.0f 0.0f -124.0f), simState.CampfirePosition)

        // Case 2: Explicit isPrimaryPoi overrides even when connector is placed further north
        let recipeExplicitPrimary =
            """
            {
              "siteId": "explicit_primary_poi",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "target_mid", "chunkId": "connector", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 0, "isPrimaryPoi": true },
                { "instanceId": "far_north", "chunkId": "poi", "origin": { "x": 0, "y": 0, "z": -120 }, "rotationDegrees": 0 }
              ],
              "connections": [
                { "fromInstanceId": "base", "fromSocket": "North", "toInstanceId": "target_mid", "toSocket": "South" },
                { "fromInstanceId": "target_mid", "fromSocket": "North", "toInstanceId": "far_north", "toSocket": "South" }
              ]
            }
            """
        let defExplicit = invokePlan recipeExplicitPrimary
        Assert.Equal(Vec3.create 2.0f 0.0f -72.0f, defExplicit.CampfirePosition)
        Assert.Equal(Vec3.create 0.0f 0.0f -86.0f, defExplicit.RetreatExits.[0])

        // Case 3: Multiple isPrimaryPoi flags rejected
        let recipeDuplicatePrimary =
            """
            {
              "siteId": "dup_primary",
              "chunks": [
                { "instanceId": "base", "chunkId": "woodland_base", "origin": { "x": 0, "y": 0, "z": 0 }, "rotationDegrees": 0 },
                { "instanceId": "lane", "chunkId": "connector", "origin": { "x": 0, "y": 0, "z": -60 }, "rotationDegrees": 0, "isPrimaryPoi": true },
                { "instanceId": "farm_poi", "chunkId": "poi", "origin": { "x": 0, "y": 0, "z": -120 }, "rotationDegrees": 0, "isPrimaryPoi": true }
              ],
              "connections": []
            }
            """
        Assert.ThrowsAny<InvalidOperationException>(fun () -> invokePlan recipeDuplicatePrimary |> ignore) |> ignore

        // AC-4: Every modified .cs file stays strictly < 750 lines
        let csFiles =
            [ yield! Directory.GetFiles(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation"), "FogOfWarRenderer*.cs")
              yield! Directory.GetFiles(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation"), "BuildingOcclusionController*.cs")
              Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "World", "MapRecipeLoader.cs")
              Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "World", "RaidLayoutPlanner.cs") ]
        for f in csFiles do
            let lineCount = File.ReadAllLines(f).Length
            Assert.True(lineCount < 750, $"Expected {Path.GetFileName(f)} < 750 lines, got {lineCount}"))
