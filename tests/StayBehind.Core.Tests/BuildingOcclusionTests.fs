module StayBehind.Core.Tests.BuildingOcclusionTests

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
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private loadStayBehindAssembly (binDir: string) =
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let loadCtx = AssemblyLoadContext("StayBehindBuildingOcclusionTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    loadCtx, loadCtx.LoadFromAssemblyPath(stayBehindDll)

[<Fact>]
let ``ISS_26_BuildingOcclusionController_shader_and_maps_wire_occlusion_transparency_preserving_MaterialOverlay_and_RoofCutaway`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let controllerPath = Path.Combine(gameDir, "Scripts", "Presentation", "BuildingOcclusionController.cs")
    let shaderPath = Path.Combine(gameDir, "Shaders", "fog_of_war.gdshader")

    Assert.True(File.Exists(controllerPath), $"Expected BuildingOcclusionController.cs at {controllerPath}")
    let controllerText = File.ReadAllText(controllerPath)
    Assert.Contains("occlusion_opacity", controllerText)
    Assert.Contains("SetInstanceShaderParameter", controllerText)
    Assert.Contains("mesh.Transparency", controllerText)
    Assert.Contains("IsVisibleAt", controllerText)
    Assert.Contains("IsVisibleInTree()", controllerText)
    Assert.DoesNotContain("MaterialOverlay =", controllerText)
    Assert.DoesNotContain(".Visible =", controllerText)
    Assert.DoesNotContain("BoxMesh", controllerText)

    let shaderText = File.ReadAllText(shaderPath)
    Assert.Contains("instance uniform float occlusion_opacity", shaderText)
    Assert.Contains("occlusion_opacity", shaderText)

    for sceneName in [ "FarmsteadSlice1.tscn"; "RoadsideRelay.tscn" ] do
        let tscnPath = Path.Combine(gameDir, "Scenes", "Maps", sceneName)
        let tscnText = File.ReadAllText(tscnPath)
        Assert.DoesNotContain("BoxMesh", tscnText)
        Assert.Contains("res://Scripts/Presentation/BuildingOcclusionController.cs", tscnText)
        let nodeRx = Regex("""\[node name="BuildingOcclusionController" type="Node" parent="\."\]([\s\S]*?)(?=\n\[node |\z)""")
        Assert.True(nodeRx.Match(tscnText).Success, $"Expected BuildingOcclusionController directly under root in {sceneName}")
        Assert.DoesNotContain("""parent="NavigationRegion3D/BuildingOcclusionController""", tscnText)

[<Fact>]
let ``ISS_26_CollectVisibleTargetPositions_includes_living_soldiers_spotted_enemies_bergen_cache_and_in_LOS_objects_only`` () =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let loadCtx, asm = loadStayBehindAssembly binDir

    try
        let ctrlType = asm.GetType("StayBehind.Presentation.BuildingOcclusionController", throwOnError = true)
        let collectMethod =
            ctrlType.GetMethod(
                "CollectVisibleTargetPositions",
                BindingFlags.Public ||| BindingFlags.Static,
                null,
                [| typeof<SimulationSnapshotDto>; typeof<Func<float32, float32, bool>> |],
                null)
        Assert.NotNull(collectMethod)

        let baseRaid = Interop.BeginRaid(Interop.CreateNewOperation())
        let livingSoldierPos = Vec3.create -4.0f 0.0f -13.0f
        let downedVisiblePos = Vec3.create -5.0f 0.0f -14.0f
        let downedHiddenPos = Vec3.create 20.0f 0.0f -20.0f

        let soldiers =
            baseRaid.Soldiers
            |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 100; Position = livingSoldierPos }))
            |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0; Position = downedVisiblePos }))
            |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0; Position = downedHiddenPos }))
            |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 80; Position = Vec3.create -3.0f 0.0f 15.0f }))

        let spottedPatrolPos = Vec3.create 8.5f 0.0f -18.5f
        let unspottedPatrolPos = Vec3.create -2.0f 0.0f -14.0f
        let deadPatrolPos = Vec3.create 9.0f 0.0f -19.0f
        let escapedPatrolPos = Vec3.create 10.0f 0.0f -25.0f

        let patrol =
            baseRaid.Patrol
            |> Map.map (fun (ActorId pid) p ->
                match pid with
                | "patrol-1" -> { p with Hp = 60; IsSpotted = true; Position = spottedPatrolPos }
                | "patrol-2" -> { p with Hp = 60; IsSpotted = false; Position = unspottedPatrolPos }
                | "patrol-3" -> { p with Hp = 0; IsSpotted = true; Position = deadPatrolPos }
                | "patrol-4" -> { p with Hp = 60; IsSpotted = true; Posture = EscapedOffMap; Position = escapedPatrolPos }
                | _ -> { p with Hp = 60; IsSpotted = false; Position = Vec3.create 25.0f 0.0f 25.0f })

        let visibleLootPos = Vec3.create 8.5f 0.0f -15.5f
        let hiddenLootPos = Vec3.create -8.0f 0.0f -9.5f
        let emptyVisibleLootPos = Vec3.create 12.2f 0.0f -10.5f
        let bergenPos = Vec3.create -2.5f 0.0f -13.2f
        let visibleCampfirePos = Vec3.create 14.0f 0.0f -14.0f

        let lootNodes =
            Map.ofList
                [ NodeId "loot-barn",
                  { Id = NodeId "loot-barn"
                    Kind = LootNodeKind.Container
                    Position = visibleLootPos
                    Label = "Barn Crate"
                    Contents = [ { Kind = SupplyKind.Meds; Quantity = 1 } ]
                    SearchDurationSeconds = 2.0f }
                  NodeId "loot-west-yard",
                  { Id = NodeId "loot-west-yard"
                    Kind = LootNodeKind.Container
                    Position = hiddenLootPos
                    Label = "Yard Box"
                    Contents = [ { Kind = SupplyKind.Rations; Quantity = 1 } ]
                    SearchDurationSeconds = 2.0f }
                  NodeId "loot-empty",
                  { Id = NodeId "loot-empty"
                    Kind = LootNodeKind.Container
                    Position = emptyVisibleLootPos
                    Label = "Empty Crate"
                    Contents = []
                    SearchDurationSeconds = 2.0f } ]

        let raid =
            { baseRaid with
                Soldiers = soldiers
                Patrol = patrol
                LootNodes = lootNodes
                BergenCache = CachedAt bergenPos
                CampfirePosition = Some visibleCampfirePos }

        let snapshot = Interop.ToSnapshot raid
        let isFogVisible =
            Func<float32, float32, bool>(fun x z ->
                (abs (x - downedVisiblePos.X) < 0.1f && abs (z - downedVisiblePos.Z) < 0.1f)
                || (abs (x - visibleLootPos.X) < 0.1f && abs (z - visibleLootPos.Z) < 0.1f)
                || (abs (x - emptyVisibleLootPos.X) < 0.1f && abs (z - emptyVisibleLootPos.Z) < 0.1f)
                || (abs (x - visibleCampfirePos.X) < 0.1f && abs (z - visibleCampfirePos.Z) < 0.1f))

        let targets = collectMethod.Invoke(null, [| box snapshot; box isFogVisible |]) :?> List<Vec3>
        let containsPos (expected: Vec3) =
            targets |> Seq.exists (fun p -> Vec3.distance p expected < 0.05f)

        Assert.True(containsPos livingSoldierPos, "Living soldier should be included")
        Assert.True(containsPos downedVisiblePos, "Downed soldier in LOS should be included")
        Assert.False(containsPos downedHiddenPos, "Downed soldier in fog should be excluded")
        Assert.True(containsPos spottedPatrolPos, "Spotted living patrol should be included")
        Assert.False(containsPos unspottedPatrolPos, "Unspotted patrol should be excluded")
        Assert.False(containsPos deadPatrolPos, "Dead patrol without loot node should be excluded")
        Assert.False(containsPos escapedPatrolPos, "Escaped patrol should be excluded")
        Assert.True(containsPos bergenPos, "Bergen cache should be included when cached")
        Assert.True(containsPos visibleLootPos, "Visible non-empty loot node should be included")
        Assert.False(containsPos hiddenLootPos, "Fog-shrouded loot node should be excluded")
        Assert.False(containsPos emptyVisibleLootPos, "Empty loot node should be excluded")
        Assert.True(containsPos visibleCampfirePos, "Visible campfire should be included")
    finally
        loadCtx.Unload()

[<Fact>]
let ``ISS_26_camera_ray_occlusion_detects_targets_behind_buildings_and_respects_cutaway_roof_visibility`` () =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let loadCtx, asm = loadStayBehindAssembly binDir

    try
        let ctrlType = asm.GetType("StayBehind.Presentation.BuildingOcclusionController", throwOnError = true)
        let aabbType = ctrlType.GetNestedType("OcclusionAabb", BindingFlags.Public)
        let isAnyOccludedMethod = ctrlType.GetMethod("IsAnyTargetOccluded", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(aabbType)
        Assert.NotNull(isAnyOccludedMethod)

        let mkBox (minV: Vec3) (maxV: Vec3) =
            Activator.CreateInstance(aabbType, [| box minV; box maxV |])
        let mkBoxArr (items: obj[]) =
            let arr = Array.CreateInstance(aabbType, items.Length)
            for i in 0 .. items.Length - 1 do arr.SetValue(items.[i], i)
            arr

        // Isometric orthographic camera looking along (-1, -1, -1) from (18, 18, 18)
        let camPos = Vec3.create 18.0f 18.0f 18.0f
        let camFwd = Vec3.create -0.57735f -0.57735f -0.57735f

        let invokeOccluded (targets: Vec3[]) (walls: obj[]) (roofs: obj[]) (roofVisible: bool) =
            let targetList = List<Vec3>(targets)
            isAnyOccludedMethod.Invoke(
                null,
                [| box true; box camPos; box camFwd; box targetList; box (mkBoxArr walls); box (mkBoxArr roofs); box roofVisible |]) :?> bool

        // 1. Solid building (FarmShed at (-3, 0.19, -10), X [-6..0], Y [0..3.2], Z [-12.25..-7.75])
        let shedWalls = [| mkBox (Vec3.create -6.0f 0.0f -12.25f) (Vec3.create 0.0f 3.2f -7.75f) |]
        let shedRoofs = [| mkBox (Vec3.create -6.27f -0.16f -12.55f) (Vec3.create 0.27f 3.87f -7.45f) |]

        Assert.True(
            invokeOccluded [| Vec3.create -4.2f 0.2f -13.1f |] shedWalls shedRoofs true,
            "Target behind FarmShed should occlude FarmShed")

        Assert.False(
            invokeOccluded [| Vec3.create -3.0f 0.2f -6.5f |] shedWalls shedRoofs true,
            "Target in front (camera side) of FarmShed must NOT occlude FarmShed")

        // 2. Cutaway building (BarnOutbuilding at (8.5, 0.21, -15.5))
        let barnWalls =
            [| mkBox (Vec3.create 5.0f 0.21f -18.0f) (Vec3.create 12.0f 2.41f -17.6f)   // NorthWall
               mkBox (Vec3.create 5.0f 0.21f -17.6f) (Vec3.create 5.4f 2.41f -13.4f)    // WestWall
               mkBox (Vec3.create 11.6f 0.21f -17.6f) (Vec3.create 12.0f 2.41f -13.4f)  // EastWall
               mkBox (Vec3.create 5.0f 0.21f -13.4f) (Vec3.create 7.4f 2.41f -13.0f)    // SouthWestWall
               mkBox (Vec3.create 9.6f 0.21f -13.4f) (Vec3.create 12.0f 2.41f -13.0f) |] // SouthEastWall
        let barnRoof = [| mkBox (Vec3.create 4.68f 2.22f -18.35f) (Vec3.create 12.32f 3.90f -12.65f) |]

        // Center interior object (loot-barn) when roof IS visible -> occluded by roof
        Assert.True(
            invokeOccluded [| Vec3.create 8.5f 0.21f -15.5f |] barnWalls barnRoof true,
            "Interior object under visible roof should mark building occluded")

        // Center interior soldier when roof IS hidden (RoofCutawayController active) -> NOT occluded
        Assert.False(
            invokeOccluded [| Vec3.create 8.5f 0.21f -16.0f |] barnWalls barnRoof false,
            "Interior soldier in center with hidden cutaway roof should leave shell opaque")

        // Interior soldier tucked behind SouthEastWall even when roof is hidden -> occluded by SouthEastWall
        Assert.True(
            invokeOccluded [| Vec3.create 10.6f 0.21f -13.9f |] barnWalls barnRoof false,
            "Soldier tucked behind SouthEastWall must fade shell even when roof is cutaway")
    finally
        loadCtx.Unload()
