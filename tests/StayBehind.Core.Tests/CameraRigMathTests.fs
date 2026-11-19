module StayBehind.Core.Tests.CameraRigMathTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

[<Fact>]
let ``StepPan_rotates_screen_input_to_isometric_xz_axes_with_normalized_diagonals`` () =
    let origin = Vec3.create 0.0f 1.5f 0.0f
    let bounds = { MinX = -26.0f; MaxX = 26.0f; MinZ = -26.0f; MaxZ = 26.0f }
    let yawDegrees = 45.0f
    let panSpeed = 10.0f
    let dt = 1.0f
    let invSqrt2 = 1.0f / MathF.Sqrt(2.0f)

    let pannedRight =
        Interop.CameraMath.StepPan origin (Vec2.create 1.0f 0.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(panSpeed * invSqrt2, pannedRight.X, 4)
    Assert.Equal(1.5f, pannedRight.Y, 4)
    Assert.Equal(-panSpeed * invSqrt2, pannedRight.Z, 4)

    let pannedUp =
        Interop.CameraMath.StepPan origin (Vec2.create 0.0f 1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(-panSpeed * invSqrt2, pannedUp.X, 4)
    Assert.Equal(1.5f, pannedUp.Y, 4)
    Assert.Equal(-panSpeed * invSqrt2, pannedUp.Z, 4)

    let pannedDiag =
        Interop.CameraMath.StepPan origin (Vec2.create 1.0f 1.0f) yawDegrees panSpeed dt bounds

    let diagDistance = Vec3.distance origin pannedDiag
    Assert.Equal(panSpeed, diagDistance, 4)
    Assert.Equal(0.0f, pannedDiag.X, 4)
    Assert.Equal(1.5f, pannedDiag.Y, 4)
    Assert.Equal(-panSpeed, pannedDiag.Z, 4)

    let pannedIdle =
        Interop.CameraMath.StepPan origin Vec2.zero yawDegrees panSpeed dt bounds

    Assert.Equal(origin, pannedIdle)

[<Fact>]
let ``StepPan_clamps_camera_target_within_map_bounds`` () =
    let bounds = { MinX = -26.0f; MaxX = 26.0f; MinZ = -26.0f; MaxZ = 26.0f }
    let yawDegrees = 45.0f
    let panSpeed = 10.0f
    let dt = 1.0f
    let elevation = 2.25f

    let atMinX =
        Interop.CameraMath.StepPan (Vec3.create -25.0f elevation 0.0f) (Vec2.create -1.0f 1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MinX, atMinX.X, 4)
    Assert.Equal(elevation, atMinX.Y, 4)

    let atMaxX =
        Interop.CameraMath.StepPan (Vec3.create 25.0f elevation 0.0f) (Vec2.create 1.0f -1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MaxX, atMaxX.X, 4)
    Assert.Equal(elevation, atMaxX.Y, 4)

    let atMinZ =
        Interop.CameraMath.StepPan (Vec3.create 0.0f elevation -25.0f) (Vec2.create 1.0f 1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MinZ, atMinZ.Z, 4)
    Assert.Equal(elevation, atMinZ.Y, 4)

    let atMaxZ =
        Interop.CameraMath.StepPan (Vec3.create 0.0f elevation 25.0f) (Vec2.create -1.0f -1.0f) yawDegrees panSpeed dt bounds

    Assert.Equal(bounds.MaxZ, atMaxZ.Z, 4)
    Assert.Equal(elevation, atMaxZ.Y, 4)

[<Fact>]
let ``StepZoom_clamps_orthographic_size_between_min_and_max`` () =
    let minOrtho = 8.0f
    let maxOrtho = 40.0f

    let mutable size = 24.0f
    let zoomInSteps = ResizeArray<float32>()
    for _ in 1..5 do
        let nextSize = Interop.CameraMath.StepZoom size -6.0f minOrtho maxOrtho
        Assert.True(nextSize <= size, $"Expected monotonic zoom-in: {nextSize} <= {size}")
        Assert.InRange(nextSize, minOrtho, maxOrtho)
        zoomInSteps.Add(nextSize)
        size <- nextSize

    Assert.Equal(18.0f, zoomInSteps.[0], 4)
    Assert.Equal(12.0f, zoomInSteps.[1], 4)
    Assert.Equal(8.0f, zoomInSteps.[2], 4)
    Assert.Equal(8.0f, zoomInSteps.[4], 4)

    let zoomOutSteps = ResizeArray<float32>()
    for _ in 1..6 do
        let nextSize = Interop.CameraMath.StepZoom size 8.0f minOrtho maxOrtho
        Assert.True(nextSize >= size, $"Expected monotonic zoom-out: {nextSize} >= {size}")
        Assert.InRange(nextSize, minOrtho, maxOrtho)
        zoomOutSteps.Add(nextSize)
        size <- nextSize

    Assert.Equal(16.0f, zoomOutSteps.[0], 4)
    Assert.Equal(40.0f, zoomOutSteps.[3], 4)
    Assert.Equal(40.0f, zoomOutSteps.[5], 4)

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

    let loadCtx = AssemblyLoadContext("StayBehindCameraRigTest", isCollectible = true)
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
let ``EdgePanInput_scrolls_at_edges_and_corners_only_when_fullscreen`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let rigType = asm.GetType("StayBehind.Camera.IsometricCameraRig", throwOnError = true)
        let edgePanMethod = rigType.GetMethod("ComputeFullscreenEdgePan", BindingFlags.Public ||| BindingFlags.Static)
        let combineMethod = rigType.GetMethod("CombinePanInput", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(edgePanMethod)
        Assert.NotNull(combineMethod)

        let invokeEdgePan (isFullscreen: bool) (mousePos: Vec2) (viewportSize: Vec2) (margin: float32) =
            edgePanMethod.Invoke(null, [| box isFullscreen; box mousePos; box viewportSize; box margin |]) :?> Vec2

        let invokeCombine (keyboard: Vec2) (edge: Vec2) =
            combineMethod.Invoke(null, [| box keyboard; box edge |]) :?> Vec2

        let viewport = Vec2.create 1280.0f 720.0f
        let margin = 16.0f

        Assert.Equal(Vec2.create -1.0f 0.0f, invokeEdgePan true (Vec2.create 0.0f 360.0f) viewport margin)
        Assert.Equal(Vec2.create 1.0f 0.0f, invokeEdgePan true (Vec2.create 1280.0f 360.0f) viewport margin)
        Assert.Equal(Vec2.create 0.0f 1.0f, invokeEdgePan true (Vec2.create 640.0f 0.0f) viewport margin)
        Assert.Equal(Vec2.create 0.0f -1.0f, invokeEdgePan true (Vec2.create 640.0f 720.0f) viewport margin)
        Assert.Equal(Vec2.create 1.0f 1.0f, invokeEdgePan true (Vec2.create 1275.0f 5.0f) viewport margin)
        Assert.Equal(Vec2.create -1.0f -1.0f, invokeEdgePan true (Vec2.create 5.0f 715.0f) viewport margin)

        Assert.Equal(Vec2.zero, invokeEdgePan true (Vec2.create 640.0f 360.0f) viewport margin)
        Assert.Equal(Vec2.zero, invokeEdgePan true (Vec2.create 17.0f 17.0f) viewport margin)
        Assert.Equal(Vec2.zero, invokeEdgePan true (Vec2.create -5.0f 360.0f) viewport margin)
        Assert.Equal(Vec2.zero, invokeEdgePan true (Vec2.create 1285.0f 360.0f) viewport margin)

        Assert.Equal(Vec2.zero, invokeEdgePan false (Vec2.create 0.0f 360.0f) viewport margin)
        Assert.Equal(Vec2.zero, invokeEdgePan false (Vec2.create 1280.0f 720.0f) viewport margin)

        let combined = invokeCombine (Vec2.create 0.0f 1.0f) (Vec2.create 1.0f 1.0f)
        Assert.Equal(Vec2.create 1.0f 1.0f, combined)

        let bounds = { MinX = -26.0f; MaxX = 26.0f; MinZ = -26.0f; MaxZ = 26.0f }
        let origin = Vec3.zero
        let edgeUp = invokeEdgePan true (Vec2.create 640.0f 0.0f) viewport margin
        let panned = Interop.CameraMath.StepPan origin edgeUp 45.0f 10.0f 1.0f bounds
        let expectedUp = Interop.CameraMath.StepPan origin (Vec2.create 0.0f 1.0f) 45.0f 10.0f 1.0f bounds
        Assert.Equal(expectedUp.X, panned.X, 4)
        Assert.Equal(expectedUp.Z, panned.Z, 4)

        let rigPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Camera", "IsometricCameraRig.cs")
        let rigText = File.ReadAllText(rigPath)
        Assert.Contains("SampleFullscreenEdgePan", rigText)
        Assert.Contains("CombinePanInput", rigText)
        Assert.Contains("Window.ModeEnum.Fullscreen", rigText)
        Assert.Contains("Window.ModeEnum.ExclusiveFullscreen", rigText))

[<Fact>]
let ``Project_godot_boots_in_fullscreen_and_camera_rig_recognizes_DisplayServer_WindowMode_Fullscreen`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let projectGodotPath = Path.Combine(repoRoot, "src", "StayBehind", "project.godot")
        let projectGodotText = File.ReadAllText(projectGodotPath)
        let displaySectionMatch = Regex.Match(projectGodotText, """(?m)^\[display\]\r?\n([\s\S]*?)(?=\r?\n\[|\z)""")
        Assert.True(displaySectionMatch.Success, "Expected [display] section in src/StayBehind/project.godot")
        Assert.Matches("""(?m)^window/size/mode\s*=\s*3\s*$""", displaySectionMatch.Groups.[1].Value)

        let rigType = asm.GetType("StayBehind.Camera.IsometricCameraRig", throwOnError = true)
        let displayModeMethod = rigType.GetMethod("IsFullscreenDisplayMode", BindingFlags.Public ||| BindingFlags.Static)
        let windowModeMethod = rigType.GetMethod("IsFullscreenWindowMode", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(displayModeMethod)
        Assert.NotNull(windowModeMethod)

        let displayModeEnumType = displayModeMethod.GetParameters().[0].ParameterType
        let displayFullscreen = Enum.Parse(displayModeEnumType, "Fullscreen")
        let displayExclusive = Enum.Parse(displayModeEnumType, "ExclusiveFullscreen")
        let displayWindowed = Enum.Parse(displayModeEnumType, "Windowed")
        let displayMinimized = Enum.Parse(displayModeEnumType, "Minimized")
        let displayMaximized = Enum.Parse(displayModeEnumType, "Maximized")

        Assert.Equal(3, Convert.ToInt32(displayFullscreen))
        Assert.True(displayModeMethod.Invoke(null, [| displayFullscreen |]) :?> bool)
        Assert.True(displayModeMethod.Invoke(null, [| displayExclusive |]) :?> bool)
        Assert.False(displayModeMethod.Invoke(null, [| displayWindowed |]) :?> bool)
        Assert.False(displayModeMethod.Invoke(null, [| displayMinimized |]) :?> bool)
        Assert.False(displayModeMethod.Invoke(null, [| displayMaximized |]) :?> bool)

        let windowModeEnumType = windowModeMethod.GetParameters().[0].ParameterType
        let windowFullscreen = Enum.Parse(windowModeEnumType, "Fullscreen")
        let windowExclusive = Enum.Parse(windowModeEnumType, "ExclusiveFullscreen")
        let windowWindowed = Enum.Parse(windowModeEnumType, "Windowed")

        Assert.Equal(3, Convert.ToInt32(windowFullscreen))
        Assert.True(windowModeMethod.Invoke(null, [| windowFullscreen |]) :?> bool)
        Assert.True(windowModeMethod.Invoke(null, [| windowExclusive |]) :?> bool)
        Assert.False(windowModeMethod.Invoke(null, [| windowWindowed |]) :?> bool))

[<Fact>]
let ``ISS_23_project_godot_disables_keep_screen_on_under_single_display_section`` () =
    withStayBehindAssembly (fun repoRoot _ ->
        let projectGodotPath = Path.Combine(repoRoot, "src", "StayBehind", "project.godot")
        let projectGodotText = File.ReadAllText(projectGodotPath)
        let displayHeaders = Regex.Matches(projectGodotText, """(?m)^\[display\]\r?$""")
        Assert.Equal(1, displayHeaders.Count)

        let displaySectionMatch = Regex.Match(projectGodotText, """(?m)^\[display\]\r?\n([\s\S]*?)(?=\r?\n\[|\z)""")
        Assert.True(displaySectionMatch.Success, "Expected [display] section in src/StayBehind/project.godot")
        Assert.Matches("""(?m)^window/energy_saving/keep_screen_on\s*=\s*false\s*$""", displaySectionMatch.Groups.[1].Value))
