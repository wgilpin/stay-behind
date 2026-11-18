module StayBehind.Core.Tests.HideoutHatchTests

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

    let loadCtx = AssemblyLoadContext("StayBehindHideoutHatchTest", isCollectible = true)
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
let ``BaseEntrancePresenter_builds_150cm_hinged_grass_hatch_and_shaft_without_BoxMesh_or_flag_ring`` () =
    withStayBehindAssembly (fun root asm ->
        let presentationDir = Path.Combine(root, "src", "StayBehind", "Scripts", "Presentation")
        let presenterFiles = Directory.GetFiles(presentationDir, "BaseEntrancePresenter*.cs")
        Assert.True(presenterFiles.Length >= 2, "Expected BaseEntrancePresenter.cs and BaseEntrancePresenter.Hatch.cs")

        let mainPath = Path.Combine(presentationDir, "BaseEntrancePresenter.cs")
        let mainLines = File.ReadAllLines(mainPath)
        Assert.True(mainLines.Length < 250, $"BaseEntrancePresenter.cs must stay < 250 lines, found {mainLines.Length}")

        let combinedSource =
            presenterFiles
            |> Array.map File.ReadAllText
            |> String.concat "\n"

        Assert.DoesNotContain("BoxMesh", combinedSource)
        Assert.DoesNotContain("PerimeterRing", combinedSource)
        Assert.DoesNotContain("MarkerPost", combinedSource)
        Assert.DoesNotContain("MarkerBeaconCap", combinedSource)
        Assert.DoesNotContain("MarkerPennant", combinedSource)

        Assert.Contains("HatchHingePivot", combinedSource)
        Assert.Contains("HatchLid", combinedSource)
        Assert.Contains("HatchGrassTop", combinedSource)
        Assert.Contains("ShaftOpeningVoid", combinedSource)
        Assert.Contains("WOODLAND BASE [E / RMB]", combinedSource)
        Assert.Contains("base_entrance", combinedSource)

        let presenterType = asm.GetType("StayBehind.Presentation.BaseEntrancePresenter", throwOnError = true)
        let hatchSizeField = presenterType.GetField("HatchSizeMeters", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(hatchSizeField)
        Assert.Equal(1.5f, hatchSizeField.GetValue(null) :?> float32, 4)

        let openAngleField = presenterType.GetField("HatchOpenAngleDegrees", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(openAngleField)
        Assert.True((openAngleField.GetValue(null) :?> float32) >= 90.0f)

        let layerField = presenterType.GetField("InteractablesCollisionLayer", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(layerField)
        Assert.Equal(32u, layerField.GetValue(null) :?> uint32)

        let computeHingeMethod = presenterType.GetMethod("ComputeHingePitchDegrees", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(computeHingeMethod)
        Assert.Equal(0.0f, computeHingeMethod.Invoke(null, [| box 0.0f |]) :?> float32, 4)
        Assert.True((computeHingeMethod.Invoke(null, [| box 1.0f |]) :?> float32) >= 90.0f))

[<Fact>]
let ``Hideout_hatch_intro_starts_closed_hidden_opens_climbs_four_soldiers_out_and_closes`` () =
    withStayBehindAssembly (fun _ asm ->
        let seqType = asm.GetType("StayBehind.Presentation.HatchSequenceState", throwOnError = true)
        let phaseType = asm.GetType("StayBehind.Presentation.HatchSequencePhase", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)

        Assert.NotNull(hostType.GetProperty("IsHatchIntroActive", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hostType.GetProperty("CurrentHatchPhase", BindingFlags.Public ||| BindingFlags.Instance))

        let seq = Activator.CreateInstance(seqType)
        let beginIntro = seqType.GetMethod("BeginIntro", BindingFlags.Public ||| BindingFlags.Instance)
        let stepMethod = seqType.GetMethod("Step", BindingFlags.Public ||| BindingFlags.Instance)
        let phaseProp = seqType.GetProperty("Phase", BindingFlags.Public ||| BindingFlags.Instance)
        let openProp = seqType.GetProperty("HatchOpenFraction", BindingFlags.Public ||| BindingFlags.Instance)
        let holdProp = seqType.GetProperty("ShouldHoldSimulation", BindingFlags.Public ||| BindingFlags.Instance)
        let tryPose = seqType.GetMethod("TryGetSoldierPose", BindingFlags.Public ||| BindingFlags.Instance)

        Assert.NotNull(beginIntro)
        Assert.NotNull(stepMethod)
        Assert.NotNull(tryPose)

        let ids = [| "soldier-1"; "soldier-2"; "soldier-3"; "soldier-4" |]
        let hatchCenter = Vec3.create 0.0f 0.0f 24.0f
        let spawns =
            [| Vec3.create -4.5f 0.0f 20.0f
               Vec3.create -1.5f 0.0f 20.0f
               Vec3.create 1.5f 0.0f 20.0f
               Vec3.create 4.5f 0.0f 20.0f |]

        beginIntro.Invoke(seq, [| box ids; box hatchCenter; box spawns |]) |> ignore

        let phaseName () = Enum.GetName(phaseType, phaseProp.GetValue(seq))
        let getPose (id: string) =
            let args: obj[] = [| box id; null |]
            let found = tryPose.Invoke(seq, args) :?> bool
            found, args.[1]

        // At t = 0: hatch is closed, simulation held, all 4 soldiers hidden
        Assert.Equal("IntroOpening", phaseName ())
        Assert.Equal(0.0f, openProp.GetValue(seq) :?> float32, 4)
        Assert.True(holdProp.GetValue(seq) :?> bool)
        for id in ids do
            let found, pose = getPose id
            Assert.True(found)
            let vis = pose.GetType().GetProperty("IsVisible").GetValue(pose) :?> bool
            Assert.False(vis, $"Expected {id} hidden while hatch is closed at start")

        // After opening (0.35s): hatch open, emerging begins
        stepMethod.Invoke(seq, [| box 0.35f |]) |> ignore
        Assert.Equal("IntroEmerging", phaseName ())
        Assert.Equal(1.0f, openProp.GetValue(seq) :?> float32, 4)

        // Advance through rapid emergence (~1.1s): all 4 visible at spawns, hatch begins closing
        stepMethod.Invoke(seq, [| box 1.05f |]) |> ignore
        Assert.Equal("IntroClosing", phaseName ())
        Assert.False(holdProp.GetValue(seq) :?> bool)

        // Finish closing (~0.35s): back to IdleClosed, hatch closed
        stepMethod.Invoke(seq, [| box 0.35f |]) |> ignore
        Assert.Equal("IdleClosed", phaseName ())
        Assert.Equal(0.0f, openProp.GetValue(seq) :?> float32, 4))

[<Fact>]
let ``Hideout_hatch_extraction_opens_climbs_survivors_down_and_closes_keeping_survivors_hidden`` () =
    withStayBehindAssembly (fun root asm ->
        let seqType = asm.GetType("StayBehind.Presentation.HatchSequenceState", throwOnError = true)
        let phaseType = asm.GetType("StayBehind.Presentation.HatchSequencePhase", throwOnError = true)

        let seq = Activator.CreateInstance(seqType)
        let beginExtract = seqType.GetMethod("BeginExtraction", BindingFlags.Public ||| BindingFlags.Instance)
        let stepMethod = seqType.GetMethod("Step", BindingFlags.Public ||| BindingFlags.Instance)
        let phaseProp = seqType.GetProperty("Phase", BindingFlags.Public ||| BindingFlags.Instance)
        let openProp = seqType.GetProperty("HatchOpenFraction", BindingFlags.Public ||| BindingFlags.Instance)
        let tryPose = seqType.GetMethod("TryGetSoldierPose", BindingFlags.Public ||| BindingFlags.Instance)

        Assert.NotNull(beginExtract)

        let survivorIds = [| "soldier-1"; "soldier-2"; "soldier-3" |]
        let hatchCenter = Vec3.create 0.0f 0.0f 24.0f
        let extractPositions =
            [| Vec3.create -1.8f 0.0f 22.5f
               Vec3.create 0.0f 0.0f 22.0f
               Vec3.create 1.8f 0.0f 22.5f |]

        beginExtract.Invoke(seq, [| box survivorIds; box hatchCenter; box extractPositions |]) |> ignore

        let phaseName () = Enum.GetName(phaseType, phaseProp.GetValue(seq))
        let getPose (id: string) =
            let args: obj[] = [| box id; null |]
            let found = tryPose.Invoke(seq, args) :?> bool
            found, args.[1]

        // At t = 0 of extraction: hatch begins opening, survivors still visible at extract spots
        Assert.Equal("OutroOpening", phaseName ())
        Assert.Equal(0.0f, openProp.GetValue(seq) :?> float32, 4)
        for id in survivorIds do
            let found, pose = getPose id
            Assert.True(found)
            let vis = pose.GetType().GetProperty("IsVisible").GetValue(pose) :?> bool
            Assert.True(vis, $"Expected {id} visible while hatch opens for descent")

        // After opening (0.35s): hatch open, survivors descending
        stepMethod.Invoke(seq, [| box 0.35f |]) |> ignore
        Assert.Equal("OutroDescending", phaseName ())
        Assert.Equal(1.0f, openProp.GetValue(seq) :?> float32, 4)

        // Advance through rapid descent (~0.95s): survivors hidden, hatch closing
        stepMethod.Invoke(seq, [| box 0.95f |]) |> ignore
        Assert.Equal("OutroClosing", phaseName ())
        for id in survivorIds do
            let found, pose = getPose id
            Assert.True(found)
            let vis = pose.GetType().GetProperty("IsVisible").GetValue(pose) :?> bool
            Assert.False(vis, $"Expected {id} hidden inside shaft once descended")

        // Finish closing (~0.35s): hatch closed and survivors remain hidden
        stepMethod.Invoke(seq, [| box 0.35f |]) |> ignore
        Assert.Equal("IdleClosed", phaseName ())
        Assert.Equal(0.0f, openProp.GetValue(seq) :?> float32, 4)
        for id in survivorIds do
            let found, pose = getPose id
            Assert.True(found)
            let vis = pose.GetType().GetProperty("IsVisible").GetValue(pose) :?> bool
            Assert.False(vis, $"Expected {id} to remain hidden after hatch closes")

        let hostSource = File.ReadAllText(Path.Combine(root, "src", "StayBehind", "Scripts", "CoreBridge", "SimulationHost.cs"))
        Assert.Contains("StartHatchExtraction", hostSource))
