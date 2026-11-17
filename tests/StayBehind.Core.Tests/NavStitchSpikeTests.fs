module StayBehind.Core.Tests.NavStitchSpikeTests

open System
open System.Collections.Generic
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

[<Fact>]
let ``WoodlandBase_and_RuralApproach_chunks_enforce_flat_seam_collars_woodland_concealment_zero_BoxMesh_and_ADR_0003_nav_contract`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let woodlandPath = Path.Combine(gameDir, "Scenes", "Chunks", "WoodlandBaseChunk.tscn")
    let approachPath = Path.Combine(gameDir, "Scenes", "Chunks", "RuralApproachChunk.tscn")
    let anchorScriptPath = Path.Combine(gameDir, "Scripts", "World", "ChunkAnchorNode.cs")
    let adrPath = Path.Combine(repoRoot, "docs", "adr", "0003-multi-chunk-navigation-stitching.md")

    Assert.True(File.Exists(woodlandPath), $"Expected WoodlandBaseChunk.tscn at {woodlandPath}")
    Assert.True(File.Exists(approachPath), $"Expected RuralApproachChunk.tscn at {approachPath}")
    Assert.True(File.Exists(anchorScriptPath), $"Expected ChunkAnchorNode.cs at {anchorScriptPath}")
    Assert.True(File.Exists(adrPath), $"Expected ADR 0003 at {adrPath}")

    let woodlandText = File.ReadAllText(woodlandPath)
    let approachText = File.ReadAllText(approachPath)
    let anchorText = File.ReadAllText(anchorScriptPath)
    let adrText = File.ReadAllText(adrPath)

    // Zero BoxMesh anywhere in chunks or anchor script
    Assert.DoesNotContain("BoxMesh", woodlandText)
    Assert.DoesNotContain("BoxMesh", approachText)
    Assert.DoesNotContain("BoxMesh", anchorText)

    // ChunkAnchorNode script stays under 750 lines
    Assert.True(File.ReadAllLines(anchorScriptPath).Length < 750)

    // 60m x 60m terrain floors using PlaneMesh/QuadMesh + BoxShape3D/ConcavePolygonShape3D (not HeightMapShape3D)
    for (name, text) in [ "WoodlandBaseChunk.tscn", woodlandText; "RuralApproachChunk.tscn", approachText ] do
        Assert.DoesNotContain("HeightMapShape3D", text)
        Assert.True(
            text.Contains("PlaneMesh") || text.Contains("QuadMesh"),
            $"{name} should use PlaneMesh or QuadMesh for flat-collared 60m x 60m terrain")
        Assert.Contains("collision_layer = 1", text)
        Assert.Contains("ChunkAnchorNode.cs", text)

    // WoodlandBaseChunk anchors & woodland canopy cover around BaseEntranceZone
    Assert.Contains("WoodlandBase", woodlandText)
    Assert.Contains("IsWoodland = true", woodlandText)
    Assert.Contains("North", woodlandText)
    Assert.Contains("flat_60m", woodlandText)
    Assert.Contains("soldier-1", woodlandText)
    Assert.Contains("soldier-4", woodlandText)
    Assert.DoesNotContain("SphereMesh", woodlandText)
    Assert.Contains("res://Assets/Environment/uk_oak_tree.glb", woodlandText)
    Assert.Contains("res://Assets/Environment/uk_beech_tree.glb", woodlandText)
    Assert.Contains("res://Assets/Environment/uk_scots_pine.glb", woodlandText)

    let treeMatches =
        Regex.Matches(
            woodlandText,
            """\[node name="([^"]+)" type="StaticBody3D" parent="WoodlandTrees"\]\s*transform = Transform3D\((?:[^,)]+,\s*){9}([^,)]+),\s*[^,)]+,\s*([^,)]+)\)""")
    Assert.True(treeMatches.Count >= 10, $"Expected 10+ asymmetric UK woodland trees under WoodlandTrees, got {treeMatches.Count}")
    let treeCoords =
        [| for m in treeMatches do
               let x = Single.Parse(m.Groups.[2].Value.Trim(), System.Globalization.CultureInfo.InvariantCulture)
               let z = Single.Parse(m.Groups.[3].Value.Trim(), System.Globalization.CultureInfo.InvariantCulture)
               yield m.Groups.[1].Value, x, z |]
    for i in 0 .. treeCoords.Length - 1 do
        let n1, x1, z1 = treeCoords.[i]
        for j in i + 1 .. treeCoords.Length - 1 do
            let n2, x2, z2 = treeCoords.[j]
            Assert.False(
                MathF.Abs(x1 + x2) < 0.5f && MathF.Abs(z1 - z2) < 0.5f,
                $"Trees {n1} ({x1}, {z1}) and {n2} ({x2}, {z2}) must not be bilaterally mirrored")

    // RuralApproachChunk anchors & rural lane/cover
    Assert.Contains("RuralApproach", approachText)
    Assert.Contains("South", approachText)
    Assert.Contains("flat_60m", approachText)
    Assert.Contains("patrol-1", approachText)
    Assert.Contains("RuralCoverMeshLibrary.tres", approachText)

    // ADR 0003 accepted & documents empirical comparison between NavigationLink3D and unified BakeNavigationMesh
    Assert.Contains("**Status:** accepted", adrText)
    Assert.Contains("NavigationLink3D", adrText)
    Assert.Contains("BakeNavigationMesh", adrText)
    Assert.Contains("MapGetPath", adrText)
    Assert.Contains("ComputeNavSteer", adrText)

[<Fact>]
let ``RaidHost_tscn_and_RaidSceneAssembler_boot_stitched_woodland_approach_recipe_and_step_across_seam`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let recipePath = Path.Combine(gameDir, "Data", "MapRecipes", "spike_woodland_approach.json")
    let raidHostPath = Path.Combine(gameDir, "Scenes", "Maps", "RaidHost.tscn")
    let assemblerPath = Path.Combine(gameDir, "Scripts", "World", "RaidSceneAssembler.cs")
    let simHostPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs")

    Assert.True(File.Exists(recipePath), $"Expected recipe at {recipePath}")
    Assert.True(File.Exists(raidHostPath), $"Expected RaidHost.tscn at {raidHostPath}")
    Assert.True(File.Exists(assemblerPath), $"Expected RaidSceneAssembler.cs at {assemblerPath}")
    Assert.True(File.Exists(simHostPath), $"Expected SimulationHost.cs at {simHostPath}")

    Assert.True(File.ReadAllLines(assemblerPath).Length < 750, "RaidSceneAssembler.cs must stay < 750 lines")
    Assert.True(File.ReadAllLines(simHostPath).Length < 750, "SimulationHost.cs must stay < 750 lines")

    let raidHostText = File.ReadAllText(raidHostPath)
    let assemblerText = File.ReadAllText(assemblerPath)
    Assert.DoesNotContain("BoxMesh", raidHostText)
    Assert.DoesNotContain("BoxMesh", assemblerText)

    // Non-geometry presenters sit under RaidHost root outside NavigationRegion3D; TacticalHud instanced unmodified
    for presenter in
        [ "CombatAudioPresenter"
          "ThreatAudioPresenter"
          "AmbienceAndUiAudioPresenter"
          "WeatherAtmosphere"
          "FogOfWarRenderer"
          "BuildingOcclusionController" ] do
        let rx = Regex($"""\[node name="{presenter}"[^\]]*parent="\."\]""")
        Assert.True(rx.Match(raidHostText).Success, $"Expected {presenter} directly under RaidHost root outside NavigationRegion3D")

    Assert.Contains("TacticalHud.tscn", raidHostText)
    Assert.Contains("RaidSceneAssembler.cs", raidHostText)
    Assert.Contains("spike_woodland_approach.json", raidHostText)

    withStayBehindAssembly (fun _ asm ->
        let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)

        let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
        let recipe = loadMethod.Invoke(null, [| box recipePath |])
        Assert.NotNull(recipe)

        let resolveCatalogMethod = assemblerType.GetMethod("BuildDefaultChunkSceneCatalog", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveCatalogMethod)
        let catalog = resolveCatalogMethod.Invoke(null, Array.empty) :?> IReadOnlyDictionary<string, string>
        Assert.Equal("res://Scenes/Chunks/WoodlandBaseChunk.tscn", catalog.["woodland_base"])
        Assert.Equal("res://Scenes/Chunks/RuralApproachChunk.tscn", catalog.["rural_approach"])

        // Build stitched RaidMapDefinitionDto from recipe + chunk descriptors and boot SimulationHost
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

        let bounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f
        let woodlandDesc =
            Activator.CreateInstance(
                chunkType,
                [| box "woodland_base"
                   box bounds60
                   mkArr socketType [ Activator.CreateInstance(socketType, [| box "North"; box (Vec3.create 0.0f 0.0f -30.0f); box (Vec3.create 0.0f 0.0f -1.0f); box "flat_60m" |]) ]
                   Activator.CreateInstance(entranceType, [| box (Vec3.create 0.0f 0.0f 24.0f); box 4.5f; box true |])
                   mkArr soldierType
                       [ Activator.CreateInstance(soldierType, [| box "soldier-1"; box (Vec3.create -4.5f 0.0f 20.0f) |])
                         Activator.CreateInstance(soldierType, [| box "soldier-2"; box (Vec3.create -1.5f 0.0f 20.0f) |])
                         Activator.CreateInstance(soldierType, [| box "soldier-3"; box (Vec3.create 1.5f 0.0f 20.0f) |])
                         Activator.CreateInstance(soldierType, [| box "soldier-4"; box (Vec3.create 4.5f 0.0f 20.0f) |]) ]
                   null; null; null; null; null; null; null; null
                   box "res://Scenes/Chunks/WoodlandBaseChunk.tscn" |])

        let approachDesc =
            Activator.CreateInstance(
                chunkType,
                [| box "rural_approach"
                   box bounds60
                   mkArr socketType [ Activator.CreateInstance(socketType, [| box "South"; box (Vec3.create 0.0f 0.0f 30.0f); box (Vec3.create 0.0f 0.0f 1.0f); box "flat_60m" |]) ]
                   null; null
                   mkArr patrolType [ Activator.CreateInstance(patrolType, [| box "patrol-1"; box (Vec3.create 5.0f 0.0f -10.0f); box ([| Vec3.create 5.0f 0.0f -10.0f; Vec3.create 10.0f 0.0f -15.0f |] :> IReadOnlyList<Vec3>) |]) ]
                   null; null
                   box (Nullable<Vec3>(Vec3.create 2.0f 0.0f -12.0f))
                   box [| Vec3.create 20.0f 0.0f -20.0f |]
                   box [| Vec3.create 0.0f 0.0f -26.0f |]
                   mkArr lootType [ Activator.CreateInstance(lootType, [| box "loot-approach-crate"; box (Vec3.create 8.0f 0.0f 4.0f) |]) ]
                   null
                   box "res://Scenes/Chunks/RuralApproachChunk.tscn" |])

        let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(planMethod)
        let mapDef = planMethod.Invoke(null, [| recipe; mkArr chunkType [ woodlandDesc; approachDesc ] |]) :?> RaidMapDefinitionDto
        Assert.Equal("spike_woodland_approach", mapDef.SiteId)
        Assert.Equal(-30.0f, mapDef.Bounds.MinX, 3)
        Assert.Equal(30.0f, mapDef.Bounds.MaxX, 3)
        Assert.Equal(-90.0f, mapDef.Bounds.MinZ, 3)
        Assert.Equal(30.0f, mapDef.Bounds.MaxZ, 3)

        let resolveFromDef = hostType.GetMethod("ResolveBootScenarioFromMapDefinition", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveFromDef)
        let boot = resolveFromDef.Invoke(null, [| null; box RaidSiteKind.Farmstead; box mapDef |])
        let simState = boot.GetType().GetProperty("State").GetValue(boot) :?> SimulationState
        let isCampaign = boot.GetType().GetProperty("IsCampaignRaid").GetValue(boot) :?> bool

        Assert.False(isCampaign)
        Assert.Equal("spike_woodland_approach", simState.SiteId)
        Assert.Equal(MapBounds.create -30.0f 30.0f -90.0f 30.0f, simState.MapBounds)
        Assert.True(simState.BaseEntrance.IsSome)
        Assert.True(simState.BaseEntrance.Value.IsWoodland)

        // Step MoveSoldier across Z = -30.0m into RuralApproachChunk (Z < -35.0m)
        let mutable cur = simState
        let cmd = PlayerCommandDto.Move("soldier-1", Vec3.create 0.0f 0.0f -45.0f)
        let navSteer = { NavSteerEntryDto.ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f -1.0f }
        let sensors = SensorSnapshotDto([| navSteer |], Array.empty, Array.empty)
        let firstStep = Interop.Step cur 0.1f [| cmd |] sensors
        cur <- firstStep.State
        for _ in 1..200 do
            let step = Interop.Step cur 0.1f Array.empty sensors
            cur <- step.State

        let snapAfter = Interop.ToSnapshot cur
        let s1 = snapAfter.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        Assert.True(s1.Position.Z < -35.0f, $"Expected soldier-1 to cross Z = -30m seam into RuralApproachChunk (Z < -35m), got Z={s1.Position.Z}"))

[<Fact>]
let ``Standalone_FarmsteadSlice1_and_RoadsideRelay_preserve_legacy_boot_and_bounds`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    for relPath in
        [ Path.Combine("Scenes", "Maps", "FarmsteadSlice1.tscn")
          Path.Combine("Scenes", "Maps", "RoadsideRelay.tscn")
          Path.Combine("Scenes", "Ui", "HideoutScreen.tscn") ] do
        let fullPath = Path.Combine(gameDir, relPath)
        Assert.True(File.Exists(fullPath), $"Expected scene at {fullPath}")
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(fullPath))

    withStayBehindAssembly (fun _ asm ->
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let fogType = asm.GetType("StayBehind.Presentation.FogOfWarRenderer", throwOnError = true)
        let rigType = asm.GetType("StayBehind.Camera.IsometricCameraRig", throwOnError = true)

        let resolveBootForSite = hostType.GetMethod("ResolveBootScenarioForSite", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveBootForSite)

        for site in [ RaidSiteKind.Farmstead; RaidSiteKind.RoadsideRelay ] do
            let boot = resolveBootForSite.Invoke(null, [| null; box site |])
            let simState = boot.GetType().GetProperty("State").GetValue(boot) :?> SimulationState
            let isCampaign = boot.GetType().GetProperty("IsCampaignRaid").GetValue(boot) :?> bool
            Assert.False(isCampaign)
            Assert.Equal(MapBounds.create -30.0f 30.0f -30.0f 30.0f, simState.MapBounds)

        let computeLayout = fogType.GetMethod("ComputeGridLayout", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(computeLayout)
        let defaultBounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f
        let layout = computeLayout.Invoke(null, [| box defaultBounds60 |])
        let layoutType = layout.GetType()
        Assert.Equal(120, layoutType.GetProperty("CellsX").GetValue(layout) :?> int)
        Assert.Equal(120, layoutType.GetProperty("CellsZ").GetValue(layout) :?> int)

        let insetMethod = rigType.GetMethod("InsetMapBounds", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(insetMethod)
        let defaultRigBounds = insetMethod.Invoke(null, [| box defaultBounds60; box 2.0f |]) :?> MapBounds
        Assert.Equal(MapBounds.create -28.0f 28.0f -28.0f 28.0f, defaultRigBounds))
