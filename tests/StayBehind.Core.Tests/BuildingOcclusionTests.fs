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
                    SearchDurationSeconds = 2.0f
                    IsCorpseDiscovered = false
                    CheckInRemainingSeconds = None }
                  NodeId "loot-west-yard",
                  { Id = NodeId "loot-west-yard"
                    Kind = LootNodeKind.Container
                    Position = hiddenLootPos
                    Label = "Yard Box"
                    Contents = [ { Kind = SupplyKind.Rations; Quantity = 1 } ]
                    SearchDurationSeconds = 2.0f
                    IsCorpseDiscovered = false
                    CheckInRemainingSeconds = None }
                  NodeId "loot-empty",
                  { Id = NodeId "loot-empty"
                    Kind = LootNodeKind.Container
                    Position = emptyVisibleLootPos
                    Label = "Empty Crate"
                    Contents = []
                    SearchDurationSeconds = 2.0f
                    IsCorpseDiscovered = false
                    CheckInRemainingSeconds = None } ]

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

let private readGlbPrimitives (glbPath: string) =
    use fs = File.OpenRead(glbPath)
    use br = new BinaryReader(fs)
    let _magic = br.ReadUInt32()
    let _ver = br.ReadUInt32()
    let _len = br.ReadUInt32()
    let jsonLen = br.ReadInt32()
    let _jsonType = br.ReadUInt32()
    let jsonBytes = br.ReadBytes(jsonLen)
    let _binLen = br.ReadInt32()
    let _binType = br.ReadUInt32()
    let binData = br.ReadBytes(int (fs.Length - fs.Position))

    use doc = System.Text.Json.JsonDocument.Parse(jsonBytes)
    let root = doc.RootElement
    let materials =
        [| for m in root.GetProperty("materials").EnumerateArray() -> m.GetProperty("name").GetString() |]
    let accessors = [| for a in root.GetProperty("accessors").EnumerateArray() -> a |]
    let bufferViews = [| for bv in root.GetProperty("bufferViews").EnumerateArray() -> bv |]

    let readVertexYs (accIdx: int) =
        let acc = accessors.[accIdx]
        let bv = bufferViews.[acc.GetProperty("bufferView").GetInt32()]
        let bvOffset = let mutable v = Unchecked.defaultof<_> in if bv.TryGetProperty("byteOffset", &v) then v.GetInt32() else 0
        let accOffset = let mutable v = Unchecked.defaultof<_> in if acc.TryGetProperty("byteOffset", &v) then v.GetInt32() else 0
        let stride = let mutable v = Unchecked.defaultof<_> in if bv.TryGetProperty("byteStride", &v) then v.GetInt32() else 12
        let count = acc.GetProperty("count").GetInt32()
        let start = bvOffset + accOffset
        [| for i in 0 .. count - 1 -> BitConverter.ToSingle(binData, start + i * stride + 4) |]

    let readIndices (accIdx: int) =
        let acc = accessors.[accIdx]
        let bv = bufferViews.[acc.GetProperty("bufferView").GetInt32()]
        let bvOffset = let mutable v = Unchecked.defaultof<_> in if bv.TryGetProperty("byteOffset", &v) then v.GetInt32() else 0
        let accOffset = let mutable v = Unchecked.defaultof<_> in if acc.TryGetProperty("byteOffset", &v) then v.GetInt32() else 0
        let count = acc.GetProperty("count").GetInt32()
        let compType = acc.GetProperty("componentType").GetInt32()
        let start = bvOffset + accOffset
        [| for i in 0 .. count - 1 ->
            match compType with
            | 5121 -> int binData.[start + i]
            | 5123 -> int (BitConverter.ToUInt16(binData, start + i * 2))
            | 5125 -> BitConverter.ToInt32(binData, start + i * 4)
            | other -> failwith $"Unsupported componentType {other}" |]

    [ for prim in root.GetProperty("meshes").[0].GetProperty("primitives").EnumerateArray() ->
        let matName = materials.[prim.GetProperty("material").GetInt32()]
        let ys = readVertexYs (prim.GetProperty("attributes").GetProperty("POSITION").GetInt32())
        let idxs = readIndices (prim.GetProperty("indices").GetInt32())
        matName, ys, idxs ]

[<Fact>]
let ``ISS_32_BuildingOcclusionController_keeps_cutaway_building_floors_opaque_with_original_floor_material`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let loadCtx, asm = loadStayBehindAssembly binDir

    try
        let ctrlType = asm.GetType("StayBehind.Presentation.BuildingOcclusionController", throwOnError = true)
        let partitionMethod =
            ctrlType.GetMethod(
                "PartitionFloorAndWallTriangles",
                BindingFlags.Public ||| BindingFlags.Static)
        Assert.True(
            not (isNull partitionMethod),
            "Expected BuildingOcclusionController.PartitionFloorAndWallTriangles so cutaway floors stay opaque")

        let maxFloorYField = ctrlType.GetField("FloorTriangleMaxY", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(maxFloorYField)
        let maxFloorY = maxFloorYField.GetValue(null) :?> float32

        let invokePartition (ys: float32[]) (idxs: int[]) =
            let args: obj[] = [| box ys; box idxs; box maxFloorY; null; null |]
            partitionMethod.Invoke(null, args) |> ignore
            (args.[3] :?> int[]), (args.[4] :?> int[])

        let barnGlb = Path.Combine(gameDir, "Assets", "Environment", "uk_cutaway_outbuilding_shell.glb")
        let barnPrims = readGlbPrimitives barnGlb
        let barnStoneFloor, barnStoneWalls =
            barnPrims
            |> List.find (fun (mat, _, _) -> mat = "mat_uk_farm_stone")
            |> fun (_, ys, idxs) -> invokePartition ys idxs
        Assert.True(barnStoneFloor.Length >= 72, $"Expected BarnOutbuilding stone floor + threshold (>= 24 tris), got {barnStoneFloor.Length / 3} tris")
        Assert.True(barnStoneWalls.Length > 0, "Expected BarnOutbuilding stone walls to remain occludable")

        let pharmacyGlb = Path.Combine(gameDir, "Assets", "Environment", "uk_pharmacy_shell.glb")
        let pharmacyPrims = readGlbPrimitives pharmacyGlb
        let pharmPadFloor, pharmPadWalls =
            pharmacyPrims
            |> List.find (fun (mat, _, _) -> mat = "mat_uk_concrete_pad")
            |> fun (_, ys, idxs) -> invokePartition ys idxs
        Assert.Equal(72, pharmPadFloor.Length)
        Assert.Empty(pharmPadWalls)

        let pharmRenderFloor, pharmRenderWalls =
            pharmacyPrims
            |> List.find (fun (mat, _, _) -> mat = "mat_uk_pharmacy_render")
            |> fun (_, ys, idxs) -> invokePartition ys idxs
        Assert.True(pharmRenderWalls.Length > 0, "Expected RoadsidePharmacy render walls to remain occludable")
        Assert.True(pharmRenderFloor.Length < pharmRenderWalls.Length, "Expected RoadsidePharmacy walls not to be treated as floor")
    finally
        loadCtx.Unload()

[<Fact>]
let ``ISS_4_trees_are_not_excluded_by_name_and_fade_only_when_sightline_hits_trunk_or_elevated_canopy`` () =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let loadCtx, asm = loadStayBehindAssembly binDir

    try
        let ctrlType = asm.GetType("StayBehind.Presentation.BuildingOcclusionController", throwOnError = true)
        let shouldExcludeMethod = ctrlType.GetMethod("ShouldExcludeFromBuildingOcclusion", BindingFlags.Public ||| BindingFlags.Static)
        let isTreeGroupMethod = ctrlType.GetMethod("IsTreeGroupContainer", BindingFlags.Public ||| BindingFlags.Static)
        let aabbType = ctrlType.GetNestedType("OcclusionAabb", BindingFlags.Public)
        let isAnyOccludedMethod = ctrlType.GetMethod("IsAnyTargetOccluded", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(shouldExcludeMethod)
        Assert.NotNull(isTreeGroupMethod)
        Assert.NotNull(aabbType)
        Assert.NotNull(isAnyOccludedMethod)

        Assert.False(shouldExcludeMethod.Invoke(null, [| box "WoodlandTrees"; box false |]) :?> bool)
        Assert.False(shouldExcludeMethod.Invoke(null, [| box "TreeWest1"; box false |]) :?> bool)
        Assert.True(shouldExcludeMethod.Invoke(null, [| box "TaggedProp"; box true |]) :?> bool)
        Assert.True(isTreeGroupMethod.Invoke(null, [| box "WoodlandTrees" |]) :?> bool)
        Assert.False(isTreeGroupMethod.Invoke(null, [| box "CommsRelayCompound" |]) :?> bool)

        let mkBox (minV: Vec3) (maxV: Vec3) = Activator.CreateInstance(aabbType, [| box minV; box maxV |])
        let mkBoxArr (items: obj[]) =
            let arr = Array.CreateInstance(aabbType, items.Length)
            for i in 0 .. items.Length - 1 do arr.SetValue(items.[i], i)
            arr

        // Isometric orthographic camera looking along (-1, -1, -1) from (18, 18, 18)
        let camPos = Vec3.create 18.0f 18.0f 18.0f
        let camFwd = Vec3.create -0.57735f -0.57735f -0.57735f

        // Tree centered at (0, 0, 0): narrow trunk (Y: 0..2.6), elevated canopy (Y: 2.1..5.8)
        let trunkBox = [| mkBox (Vec3.create -0.4f 0.0f -0.4f) (Vec3.create 0.4f 2.6f 0.4f) |]
        let canopyBox = [| mkBox (Vec3.create -2.2f 2.1f -2.2f) (Vec3.create 2.2f 5.8f 2.2f) |]

        let invokeOccluded (pos: Vec3) =
            let targets = List<Vec3>([| pos |])
            isAnyOccludedMethod.Invoke(
                null,
                [| box true; box camPos; box camFwd; box targets; box (mkBoxArr trunkBox); box (mkBoxArr canopyBox); box true |]) :?> bool

        Assert.True(
            invokeOccluded (Vec3.create -2.4f 0.0f -2.4f),
            "Soldier or spotted patrol behind canopy/trunk must occlude the tree")

        Assert.False(
            invokeOccluded (Vec3.create 1.5f 0.0f 1.5f),
            "Soldier standing on the camera-facing side under the elevated canopy must NOT occlude the tree")
    finally
        loadCtx.Unload()
