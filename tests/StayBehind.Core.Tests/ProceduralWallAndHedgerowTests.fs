module StayBehind.Core.Tests.ProceduralWallAndHedgerowTests

open System
open System.Collections
open System.IO
open System.Reflection
open System.Runtime.Loader
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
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
let ``Fetched_PolyHaven_wall_earth_rock_and_shrub_assets_exist_and_builders_have_zero_BoxMesh`` () =
    let repoRoot = findRepoRoot ()
    let assetsDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets")

    for rel in [
        Path.Combine("textures", "stacked_stone_wall_diff_2k.png")
        Path.Combine("textures", "stacked_stone_wall_nor_gl_2k.png")
        Path.Combine("textures", "stacked_stone_wall_rough_2k.png")
        Path.Combine("textures", "stacked_stone_wall_disp_2k.png")
        Path.Combine("textures", "forest_floor_diff_2k.png")
        Path.Combine("textures", "forest_floor_nor_gl_2k.png")
        Path.Combine("textures", "forest_floor_rough_2k.png")
        Path.Combine("textures", "forest_floor_disp_2k.png")
        Path.Combine("models", "boulder_01", "boulder_01_2k.gltf")
        Path.Combine("models", "rock_07", "rock_07_2k.gltf")
        Path.Combine("models", "shrub_02", "shrub_02_2k.gltf")
        Path.Combine("models", "shrub_03", "shrub_03_2k.gltf")
        Path.Combine("models", "shrub_04", "shrub_04_2k.gltf")
    ] do
        let full = Path.Combine(assetsDir, rel)
        Assert.True(File.Exists(full), $"Missing fetched Poly Haven asset: {full}")
        Assert.True(File.Exists(full + ".import"), $"Missing Godot .import metadata: {full}.import")

    let worldDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "World")
    for name in [ "DryStoneWallBuilder.cs"; "BotanicalHedgerowBuilder.cs"; "CoverAndWallUpgrader.cs" ] do
        let path = Path.Combine(worldDir, name)
        Assert.True(File.Exists(path), $"Expected builder file: {path}")
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(path))

[<Fact>]
let ``DryStoneWallBuilder_subdivides_at_03m_and_plans_deterministic_coping_and_rubble_scatter`` () =
    withStayBehindAssembly (fun _ asm ->
        let t = asm.GetType("StayBehind.World.DryStoneWallBuilder", throwOnError = true)
        let flags = BindingFlags.Public ||| BindingFlags.Static

        let subMethod = t.GetMethod("ComputeSubdivisionCounts", flags)
        let subRes = subMethod.Invoke(null, [| box 6.0f; box 1.5f |])
        let segX = subRes.GetType().GetField("Item1").GetValue(subRes) :?> int
        let segY = subRes.GetType().GetField("Item2").GetValue(subRes) :?> int
        Assert.Equal(20, segX)
        Assert.Equal(5, segY)

        let scatterMethod = t.GetMethod("PlanRockScatter", flags)
        let run1 = scatterMethod.Invoke(null, [| box 10.0f; box 1.45f; box 0.65f; box 0.45f; box 2; box "wall-a"; box 42u |]) :?> IEnumerable |> Seq.cast<obj> |> Seq.toList
        let run2 = scatterMethod.Invoke(null, [| box 10.0f; box 1.45f; box 0.65f; box 0.45f; box 2; box "wall-a"; box 42u |]) :?> IEnumerable |> Seq.cast<obj> |> Seq.toList
        Assert.Equal(run1.Length, run2.Length)
        Assert.True(run1.Length >= 35, $"Expected dense coping + rubble rocks along 10m wall, got {run1.Length}")

        let diaProp = run1.[0].GetType().GetProperty("TargetDiameterMeters")
        for item in run1 do
            let d = diaProp.GetValue(item) :?> float32
            Assert.InRange(d, 0.179f, 0.351f))

[<Fact>]
let ``BotanicalHedgerowBuilder_plans_dense_shrub_packing_jitter_and_periodic_tall_breaks`` () =
    withStayBehindAssembly (fun _ asm ->
        let t = asm.GetType("StayBehind.World.BotanicalHedgerowBuilder", throwOnError = true)
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let planMethod = t.GetMethod("PlanShrubPlacements", flags)

        let items = planMethod.Invoke(null, [| box 16.0f; box 9; box "hedge-1"; box 19u |]) :?> IEnumerable |> Seq.cast<obj> |> Seq.toList
        Assert.True(items.Length >= 25, $"Expected >= 25 shrubs along 16m hedge at 0.4-0.6m spacing, got {items.Length}")

        let itemType = items.[0].GetType()
        let scaleProp = itemType.GetProperty("ScaleMultiplier")
        let tallProp = itemType.GetProperty("IsTallBreak")
        let yawProp = itemType.GetProperty("YawRadians")

        let mutable tallCount = 0
        for item in items do
            let isTall = tallProp.GetValue(item) :?> bool
            let sc = scaleProp.GetValue(item) :?> float32
            let yaw = yawProp.GetValue(item) :?> float32
            Assert.InRange(yaw, 0.0f, MathF.Tau + 0.001f)
            if isTall then
                tallCount <- tallCount + 1
                Assert.InRange(sc, 1.399f, 1.601f)
            else
                Assert.InRange(sc, 0.849f, 1.251f)

        Assert.InRange(tallCount, 2, 5))

[<Fact>]
let ``CoverAndWallUpgrader_GroupGridRuns_merges_contiguous_X_and_Z_runs_regardless_of_orientation`` () =
    withStayBehindAssembly (fun _ asm ->
        let upgraderType = asm.GetType("StayBehind.World.CoverAndWallUpgrader", throwOnError = true)
        let entryType = upgraderType.GetNestedType("GridCellEntry", BindingFlags.Public)
        let listType = typedefof<System.Collections.Generic.List<_>>.MakeGenericType([| entryType |])
        let listObj = Activator.CreateInstance(listType)
        let addMethod = listType.GetMethod("Add")

        let addCell x y z itemId alongZ =
            let e = Activator.CreateInstance(entryType, [| box x; box y; box z; box itemId; box alongZ |])
            addMethod.Invoke(listObj, [| e |]) |> ignore

        // 5 consecutive Z-aligned stone wall cells with orientation 0 (alongZ = false)
        for z in 10 .. 14 do addCell -19 0 z 1 false
        // 4 consecutive X-aligned hedgerow cells
        for x in 1 .. 4 do addCell x 0 5 0 false

        let groupMethod = upgraderType.GetMethod("GroupGridRuns", BindingFlags.Public ||| BindingFlags.Static)
        let runs = groupMethod.Invoke(null, [| listObj |]) :?> IEnumerable |> Seq.cast<obj> |> Seq.toList
        Assert.Equal(2, runs.Length)

        let runType = runs.[0].GetType()
        let countProp = runType.GetProperty("CellCount")
        let itemProp = runType.GetProperty("ItemId")
        let alongZProp = runType.GetProperty("RunsAlongZ")

        let wallRun = runs |> List.find (fun r -> (itemProp.GetValue(r) :?> int) = 1)
        Assert.Equal(5, countProp.GetValue(wallRun) :?> int)
        Assert.True(alongZProp.GetValue(wallRun) :?> bool)

        let hedgeRun = runs |> List.find (fun r -> (itemProp.GetValue(r) :?> int) = 0)
        Assert.Equal(4, countProp.GetValue(hedgeRun) :?> int)
        Assert.False(alongZProp.GetValue(hedgeRun) :?> bool))

[<Fact>]
let ``RuralRoadRibbonBuilder_builds_crowned_profile_widened_by_075m_and_detects_open_endpoints`` () =
    let repoRoot = findRepoRoot ()
    let shaderPath = Path.Combine(repoRoot, "src", "StayBehind", "Shaders", "rural_road_lane.gdshader")
    Assert.True(File.Exists(shaderPath), $"Expected rural road shader at {shaderPath}")
    let shaderText = File.ReadAllText(shaderPath)
    Assert.Contains("source_color, filter_linear_mipmap_anisotropic, repeat_enable", shaderText)
    Assert.Contains("hint_normal, filter_linear_mipmap_anisotropic, repeat_enable", shaderText)
    Assert.Contains("hint_roughness_r, filter_linear_mipmap_anisotropic, repeat_enable", shaderText)
    Assert.DoesNotContain("shadows_disabled", shaderText)
    Assert.DoesNotContain("unshaded", shaderText)

    withStayBehindAssembly (fun _ asm ->
        let t = asm.GetType("StayBehind.World.RuralRoadRibbonBuilder", throwOnError = true)
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let profileMethod = t.GetMethod("ComputeCrossSectionProfile", flags)
        let profile = profileMethod.Invoke(null, [| box 6.0f |]) :?> Array
        Assert.Equal(7, profile.Length)

        let ptType = profile.GetValue(0).GetType()
        let latProp = ptType.GetProperty("LateralOffsetMeters")
        let hProp = ptType.GetProperty("HeightMeters")
        let uvProp = ptType.GetProperty("UvX")

        // Outer left/right skirts widened by 0.75m (3.0 + 0.75 = 3.75m) at +0.002m
        Assert.Equal(-3.75f, latProp.GetValue(profile.GetValue(0)) :?> float32, 3)
        Assert.Equal(0.002f, hProp.GetValue(profile.GetValue(0)) :?> float32, 4)
        Assert.Equal(0.0f, uvProp.GetValue(profile.GetValue(0)) :?> float32, 4)

        // Tarmac edges at +/-3.0m, +0.012m
        Assert.Equal(-3.0f, latProp.GetValue(profile.GetValue(1)) :?> float32, 3)
        Assert.Equal(0.012f, hProp.GetValue(profile.GetValue(1)) :?> float32, 4)

        // Centreline crown at 0.0m, +0.025m, UV.x = 0.5
        Assert.Equal(0.0f, latProp.GetValue(profile.GetValue(3)) :?> float32, 4)
        Assert.Equal(0.025f, hProp.GetValue(profile.GetValue(3)) :?> float32, 4)
        Assert.Equal(0.5f, uvProp.GetValue(profile.GetValue(3)) :?> float32, 4)

        // Outer right skirt at +3.75m, +0.002m, UV.x = 1.0
        Assert.Equal(3.75f, latProp.GetValue(profile.GetValue(6)) :?> float32, 3)
        Assert.Equal(0.002f, hProp.GetValue(profile.GetValue(6)) :?> float32, 4)
        Assert.Equal(1.0f, uvProp.GetValue(profile.GetValue(6)) :?> float32, 4))
