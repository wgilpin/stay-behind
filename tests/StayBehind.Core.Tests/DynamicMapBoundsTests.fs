module StayBehind.Core.Tests.DynamicMapBoundsTests

open System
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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindDynamicMapBoundsTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        loadCtx.Unload()

[<Fact>]
let ``SpatialSensorService_partial_files_stay_under_750_lines_and_cull_distant_sightlines_while_preserving_30m_bergen_and_drone_envelopes`` () =
    let repoRoot = findRepoRoot ()
    let sensorsDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors")
    let sensorMainPath = Path.Combine(sensorsDir, "SpatialSensorService.cs")
    let sensorCoverPath = Path.Combine(sensorsDir, "SpatialSensorService.Cover.cs")
    let sensorSightlinesPath = Path.Combine(sensorsDir, "SpatialSensorService.Sightlines.cs")

    for path in [ sensorMainPath; sensorCoverPath; sensorSightlinesPath ] do
        Assert.True(File.Exists(path), $"Expected partial sensor file at {path}")
        let lineCount = File.ReadAllLines(path).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetFileName(path)} to stay strictly < 750 lines, got {lineCount}")

    let sightlinesText = File.ReadAllText(sensorSightlinesPath)
    Assert.Contains("ShouldSampleSightlinePair", sightlinesText)

    withStayBehindAssembly (fun _ asm ->
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let shouldSampleMethod = sensorType.GetMethod("ShouldSampleSightlinePair", BindingFlags.Public ||| BindingFlags.Static)
        let groundEnvMethod = sensorType.GetMethod("ComputeGroundSightlineEnvelope", BindingFlags.Public ||| BindingFlags.Static)
        let pairEnvMethod = sensorType.GetMethod("ComputePairSightlineEnvelope", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(shouldSampleMethod)
        Assert.NotNull(groundEnvMethod)
        Assert.NotNull(pairEnvMethod)

        let maxGroundEnvelope = groundEnvMethod.Invoke(null, [| box 28.0f |]) :?> float32
        Assert.Equal(42.0f, maxGroundEnvelope, 3)

        let baseSnap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        let baseSoldier = baseSnap.Soldiers.[0]
        let bergenSoldier = { baseSoldier with CarryingBergen = true; Stance = SoldierStance.Standing }
        let clearSnap =
            SimulationSnapshotDto(
                baseSnap.ElapsedSeconds,
                [| bergenSoldier |],
                baseSnap.Patrol,
                baseSnap.IsPatrolRouted,
                baseSnap.Outcome,
                baseSnap.PatrolRetreatExit,
                baseSnap.HasBergenCache,
                baseSnap.BergenCachePosition,
                baseSnap.FirstAidKits,
                baseSnap.ExtractedSoldierIds,
                baseSnap.LostSoldierIds,
                baseSnap.Drone,
                WeatherCondition.Clear,
                28.0f)

        let bergenEnvelope = pairEnvMethod.Invoke(null, [| box clearSnap; box bergenSoldier |]) :?> float32
        Assert.Equal(35.0f, bergenEnvelope, 3)

        let shouldSample (a: Vec3) (b: Vec3) (env: float32) =
            shouldSampleMethod.Invoke(null, [| box a; box b; box env |]) :?> bool

        let origin = Vec3.create 0.0f 0.0f 0.0f
        // 30.0m bergen carrier is sampled; >42.0m ground pair is culled (even with Y difference).
        Assert.True(shouldSample origin (Vec3.create 0.0f 0.0f -30.0f) bergenEnvelope)
        Assert.False(shouldSample origin (Vec3.create 0.0f 0.0f -42.5f) maxGroundEnvelope)
        Assert.False(shouldSample origin (Vec3.create 30.0f 5.0f -30.0f) maxGroundEnvelope)

        // Airborne drone recon radius envelope.
        let droneReconRadius = Simulation.DefaultDroneReconRadius
        Assert.True(shouldSample origin (Vec3.create droneReconRadius 0.0f 0.0f) droneReconRadius)
        Assert.False(shouldSample origin (Vec3.create (droneReconRadius + 0.5f) 0.0f 0.0f) droneReconRadius))

[<Fact>]
let ``FogOfWarRenderer_partial_files_stay_under_750_lines_and_allocate_non_square_half_meter_grid_and_shader_bounds`` () =
    let repoRoot = findRepoRoot ()
    let presDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")
    let fogMainPath = Path.Combine(presDir, "FogOfWarRenderer.cs")
    let fogBakePath = Path.Combine(presDir, "FogOfWarRenderer.StaticBake.cs")

    for path in [ fogMainPath; fogBakePath ] do
        Assert.True(File.Exists(path), $"Expected fog renderer file at {path}")
        let lineCount = File.ReadAllLines(path).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetFileName(path)} to stay strictly < 750 lines, got {lineCount}")

    let fogMainText = File.ReadAllText(fogMainPath)
    Assert.DoesNotContain("clear_inner_radius", fogMainText)
    Assert.Contains("Duplicate(", fogMainText)
    Assert.Contains("\"map_min\"", fogMainText)
    Assert.Contains("\"map_size\"", fogMainText)
    Assert.Contains("ConfigureMapBounds", fogMainText)

    withStayBehindAssembly (fun _ asm ->
        let fogType = asm.GetType("StayBehind.Presentation.FogOfWarRenderer", throwOnError = true)
        let configureMethod = fogType.GetMethod("ConfigureMapBounds", BindingFlags.Public ||| BindingFlags.Instance)
        let worldToGridIdxMethod = fogType.GetMethod("WorldToGridIndex", BindingFlags.Public ||| BindingFlags.Instance)
        let computeLayoutMethod = fogType.GetMethod("ComputeGridLayout", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(configureMethod)
        Assert.NotNull(worldToGridIdxMethod)
        Assert.NotNull(computeLayoutMethod)
        Assert.NotNull(fogType.GetProperty("CellsX", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(fogType.GetProperty("CellsZ", BindingFlags.Public ||| BindingFlags.Instance))

        let stitchedBounds = MapBounds.create -30.0f 30.0f -90.0f 30.0f
        let layout = computeLayoutMethod.Invoke(null, [| box stitchedBounds |])
        let layoutType = layout.GetType()

        let cellsX = layoutType.GetProperty("CellsX").GetValue(layout) :?> int
        let cellsZ = layoutType.GetProperty("CellsZ").GetValue(layout) :?> int
        let totalCells = layoutType.GetProperty("TotalCells").GetValue(layout) :?> int
        let cellWidth = layoutType.GetProperty("CellWidth").GetValue(layout) :?> float32
        let cellDepth = layoutType.GetProperty("CellDepth").GetValue(layout) :?> float32
        let mapMin = layoutType.GetMethod("GetShaderMapMin").Invoke(layout, Array.empty) :?> Vec2
        let mapSize = layoutType.GetMethod("GetShaderMapSize").Invoke(layout, Array.empty) :?> Vec2
        let layoutWorldToIdx = layoutType.GetMethod("WorldToGridIndex")

        Assert.Equal(120, cellsX)
        Assert.Equal(240, cellsZ)
        Assert.Equal(120 * 240, totalCells)
        Assert.Equal(0.5f, cellWidth, 4)
        Assert.Equal(0.5f, cellDepth, 4)
        Assert.Equal(Vec2.create -30.0f -90.0f, mapMin)
        Assert.Equal(Vec2.create 60.0f 120.0f, mapSize)

        let idx (wx: float32) (wz: float32) =
            layoutWorldToIdx.Invoke(layout, [| box wx; box wz |]) :?> int

        Assert.Equal(0, idx -30.0f -90.0f)
        Assert.Equal(119, idx 29.9f -90.0f)
        Assert.Equal(120 * 120, idx -30.0f -30.0f)
        Assert.Equal(239 * 120, idx -30.0f 29.9f)
        Assert.Equal(239 * 120 + 119, idx 29.9f 29.9f)

        let legacyBounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f
        let legacyLayout = computeLayoutMethod.Invoke(null, [| box legacyBounds |])
        Assert.Equal(120, layoutType.GetProperty("CellsX").GetValue(legacyLayout) :?> int)
        Assert.Equal(120, layoutType.GetProperty("CellsZ").GetValue(legacyLayout) :?> int)
        Assert.Equal(Vec2.create -30.0f -30.0f, layoutType.GetMethod("GetShaderMapMin").Invoke(legacyLayout, Array.empty) :?> Vec2)
        Assert.Equal(Vec2.create 60.0f 60.0f, layoutType.GetMethod("GetShaderMapSize").Invoke(legacyLayout, Array.empty) :?> Vec2))

[<Fact>]
let ``IsometricCameraRig_ConfigureMapBounds_expands_stitched_pan_clamps_and_preserves_legacy_defaults`` () =
    let repoRoot = findRepoRoot ()
    let rigPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Camera", "IsometricCameraRig.cs")
    Assert.True(File.Exists(rigPath), $"Expected IsometricCameraRig.cs at {rigPath}")
    let lineCount = File.ReadAllLines(rigPath).Length
    Assert.True(lineCount < 750, $"Expected IsometricCameraRig.cs to stay strictly < 750 lines, got {lineCount}")

    withStayBehindAssembly (fun _ asm ->
        let rigType = asm.GetType("StayBehind.Camera.IsometricCameraRig", throwOnError = true)
        let configureMethod = rigType.GetMethod("ConfigureMapBounds", BindingFlags.Public ||| BindingFlags.Instance)
        let getBoundsMethod = rigType.GetMethod("GetMapBounds", BindingFlags.Public ||| BindingFlags.Instance)
        let insetBoundsMethod = rigType.GetMethod("InsetMapBounds", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(configureMethod)
        Assert.NotNull(getBoundsMethod)
        Assert.NotNull(insetBoundsMethod)

        let stitchedRaw = MapBounds.create -30.0f 30.0f -90.0f 30.0f
        let stitchedClamped = insetBoundsMethod.Invoke(null, [| box stitchedRaw; box 2.0f |]) :?> MapBounds
        Assert.Equal(-28.0f, stitchedClamped.MinX, 4)
        Assert.Equal(28.0f, stitchedClamped.MaxX, 4)
        Assert.Equal(-88.0f, stitchedClamped.MinZ, 4)
        Assert.Equal(28.0f, stitchedClamped.MaxZ, 4)

        let mutable target = Vec3.create 0.0f 0.0f -28.0f
        for _ in 1..20 do
            target <- Interop.CameraMath.StepPan target (Vec2.create 1.0f 1.0f) 45.0f 18.0f 0.5f stitchedClamped
        Assert.Equal(-88.0f, target.Z, 4)

        let legacyDefault = Interop.CameraMath.DefaultConfig().Bounds
        let legacyInset = insetBoundsMethod.Invoke(null, [| box (MapBounds.create -30.0f 30.0f -30.0f 30.0f); box 2.0f |]) :?> MapBounds
        Assert.Equal(legacyDefault, legacyInset))

[<Fact>]
let ``ISS_18_raid_start_focuses_camera_rig_on_squad_spawns_within_map_bounds`` () =
    let repoRoot = findRepoRoot ()
    let parishAssemblerText =
        File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "World", "ParishSceneAssembler.cs"))
    let raidAssemblerText =
        File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "World", "RaidSceneAssembler.cs"))

    Assert.Contains("FocusOnSquadSpawns(", parishAssemblerText)
    Assert.Contains("FocusOnSquadSpawns(", raidAssemblerText)

    withStayBehindAssembly (fun _ asm ->
        let rigType = asm.GetType("StayBehind.Camera.IsometricCameraRig", throwOnError = true)
        let focusMethod = rigType.GetMethod("FocusOnSquadSpawns", BindingFlags.Public ||| BindingFlags.Instance)
        let computeMethod = rigType.GetMethod("ComputeFocusTarget", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(focusMethod)
        Assert.NotNull(computeMethod)

        let parishInset = MapBounds.create -88.0f 88.0f -118.0f 118.0f
        let spawns: SoldierSpawnDto[] =
            [| { Id = "s1"; Position = Vec3.create -64.0f 0.0f 82.0f }
               { Id = "s2"; Position = Vec3.create -60.0f 0.0f 84.0f }
               { Id = "s3"; Position = Vec3.create -64.0f 0.0f 88.0f }
               { Id = "s4"; Position = Vec3.create -60.0f 0.0f 86.0f } |]

        let centroid =
            computeMethod.Invoke(null, [| box spawns; box (Vec3.create 0.0f 0.0f 0.0f); box parishInset |]) :?> Vec3
        Assert.Equal(-62.0f, centroid.X, 4)
        Assert.Equal(0.0f, centroid.Y, 4)
        Assert.Equal(85.0f, centroid.Z, 4)

        let fallback =
            computeMethod.Invoke(null, [| box (Array.empty<SoldierSpawnDto>); box (Vec3.create -120.0f 1.5f 150.0f); box parishInset |]) :?> Vec3
        Assert.Equal(-88.0f, fallback.X, 4)
        Assert.Equal(0.0f, fallback.Y, 4)
        Assert.Equal(118.0f, fallback.Z, 4))
