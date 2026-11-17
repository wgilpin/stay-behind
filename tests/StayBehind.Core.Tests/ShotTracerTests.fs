module StayBehind.Core.Tests.ShotTracerTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open Xunit

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private findStayBehindAssemblyPath () : string =
    let root = findRepoRoot ()
    let candidates =
        [ Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug", "StayBehind.dll")
          Path.Combine(root, "src", "StayBehind", "bin", "Debug", "net9.0", "StayBehind.dll") ]

    match candidates |> List.tryFind File.Exists with
    | Some p -> p
    | None -> failwithf "StayBehind.dll not found in expected build output folders: %A" candidates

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

let private withStayBehindAssembly (action: Assembly -> 'T) : 'T =
    let dllPath = findStayBehindAssemblyPath ()
    let ctx = StayBehindAssemblyContext(Path.GetDirectoryName(dllPath))
    try
        let asm = ctx.LoadFromAssemblyPath(dllPath)
        action asm
    finally
        ctx.Unload()

let private makeGodotVector3 (vector3Type: Type) (x: float32) (y: float32) (z: float32) : obj =
    Activator.CreateInstance(vector3Type, [| box x; box y; box z |])

let private readFloatMember (instance: obj) (memberName: string) : float32 =
    let t = instance.GetType()
    match t.GetField(memberName, BindingFlags.Public ||| BindingFlags.Instance) with
    | f when not (isNull f) -> unbox<float32> (f.GetValue(instance))
    | _ ->
        let p = t.GetProperty(memberName, BindingFlags.Public ||| BindingFlags.Instance)
        if isNull p then
            failwithf "Missing member %s on %s" memberName t.FullName
        unbox<float32> (p.GetValue(instance))

let private readVec3Tuple (vecObj: obj) : float32 * float32 * float32 =
    (readFloatMember vecObj "X", readFloatMember vecObj "Y", readFloatMember vecObj "Z")

let private readSegment (segObj: obj) =
    let t = segObj.GetType()
    let startV = readVec3Tuple (t.GetProperty("Start").GetValue(segObj))
    let endV = readVec3Tuple (t.GetProperty("End").GetValue(segObj))
    let centerV = readVec3Tuple (t.GetProperty("Center").GetValue(segObj))
    let len = unbox<float32> (t.GetProperty("Length").GetValue(segObj))
    (startV, endV, centerV, len)

[<Fact>]
let ``ISS_28_ActorPresenter_replaces_BoxMesh_tracer_with_fine_CylinderMesh_and_animates_in_Process`` () =
    let repoRoot = findRepoRoot ()
    let presenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath) + File.ReadAllText(presenterPath.Replace("ActorPresenter.cs", "ActorPresenter.RigBindingsAndHealthBars.cs"))

    Assert.DoesNotContain("BoxMesh", presenterText)

    let spawnRx = Regex("""private void SpawnShotTracer[\s\S]*?\n    \}""")
    let spawnMatch = spawnRx.Match(presenterText)
    Assert.True(spawnMatch.Success, "Expected SpawnShotTracer method in ActorPresenter.cs")
    Assert.Contains("new CylinderMesh", spawnMatch.Value)
    Assert.Contains("TracerRadius", spawnMatch.Value)
    Assert.Contains("ComputeTracerSegment", spawnMatch.Value)
    Assert.Contains("ComputeTracerDuration", spawnMatch.Value)
    Assert.Contains("ShadowCastingSetting.Off", spawnMatch.Value)

    let processRx = Regex("""public override void _Process\(double delta\)[\s\S]*?\n    \}""")
    let processMatch = processRx.Match(presenterText)
    Assert.True(processMatch.Success, "Expected _Process method in ActorPresenter.cs")
    Assert.Contains("_activeTracers", processMatch.Value)
    Assert.Contains("ComputeTracerSegment", processMatch.Value)
    Assert.Contains("GlobalPosition", processMatch.Value)
    Assert.Contains("QueueFree()", processMatch.Value)

[<Fact>]
let ``ISS_28_ComputeTracerSegment_advances_progressively_with_fine_radius_and_clamped_streak`` () =
    withStayBehindAssembly (fun asm ->
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let tracerRadius = unbox<float32> (actorType.GetField("TracerRadius", BindingFlags.Public ||| BindingFlags.Static).GetValue(null))
        let maxStreak = unbox<float32> (actorType.GetField("TracerMaxStreakLength", BindingFlags.Public ||| BindingFlags.Static).GetValue(null))
        let minDur = unbox<float32> (actorType.GetField("MinTracerDurationSeconds", BindingFlags.Public ||| BindingFlags.Static).GetValue(null))
        let maxDur = unbox<float32> (actorType.GetField("TracerDurationSeconds", BindingFlags.Public ||| BindingFlags.Static).GetValue(null))

        Assert.InRange(tracerRadius, 0.004f, 0.015f)
        Assert.InRange(maxStreak, 0.5f, 3.0f)

        let computeMethod = actorType.GetMethod("ComputeTracerSegment", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(computeMethod)
        let vector3Type = computeMethod.GetParameters().[0].ParameterType

        let fromV = makeGodotVector3 vector3Type 0.0f 1.1f 0.0f
        let toV = makeGodotVector3 vector3Type 0.0f 1.1f 20.0f

        let seg0 = readSegment (computeMethod.Invoke(null, [| fromV; toV; box 0.0f; box maxStreak |]))
        let segMid = readSegment (computeMethod.Invoke(null, [| fromV; toV; box 0.5f; box maxStreak |]))
        let seg1 = readSegment (computeMethod.Invoke(null, [| fromV; toV; box 1.0f; box maxStreak |]))

        let ((s0x, s0y, s0z), (e0x, e0y, e0z), (c0x, c0y, c0z), len0) = seg0
        let ((smx, smy, smz), (emx, emy, emz), (cmx, cmy, cmz), lenMid) = segMid
        let ((s1x, s1y, s1z), (e1x, e1y, e1z), (c1x, c1y, c1z), len1) = seg1

        // Finite streak length at all progress values (never spanning the full 20m shot)
        Assert.Equal(maxStreak, len0, 4)
        Assert.Equal(maxStreak, lenMid, 4)
        Assert.Equal(maxStreak, len1, 4)
        Assert.True(len0 < 20.0f)

        // progress = 0 starts at muzzle (from)
        Assert.Equal(0.0f, s0x, 4)
        Assert.Equal(1.1f, s0y, 4)
        Assert.Equal(0.0f, s0z, 4)
        Assert.Equal(maxStreak, e0z, 4)
        Assert.Equal(maxStreak * 0.5f, c0z, 4)

        // progress = 0.5 sits halfway along trajectory with finite streak
        Assert.Equal(10.0f - maxStreak * 0.5f, smz, 4)
        Assert.Equal(10.0f + maxStreak * 0.5f, emz, 4)
        Assert.Equal(10.0f, cmz, 4)

        // progress = 1.0 ends cleanly at target (to) without overshooting
        Assert.Equal(20.0f - maxStreak, s1z, 4)
        Assert.Equal(20.0f, e1z, 4)
        Assert.Equal(20.0f - maxStreak * 0.5f, c1z, 4)

        // Strictly advances from muzzle toward target
        Assert.True(s0z < smz && smz < s1z)
        Assert.True(e0z < emz && emz < e1z)
        Assert.True(c0z < cmz && cmz < c1z)

        // Diagonal 3D shot preserves collinearity and bounds
        let dFrom = makeGodotVector3 vector3Type 1.0f 1.2f -2.0f
        let dTo = makeGodotVector3 vector3Type 13.0f 2.4f 14.0f
        let (_, _, (dc0x, dc0y, dc0z), dLen0) = readSegment (computeMethod.Invoke(null, [| dFrom; dTo; box 0.0f; box maxStreak |]))
        let (_, _, (dcMidX, dcMidY, dcMidZ), dLenMid) = readSegment (computeMethod.Invoke(null, [| dFrom; dTo; box 0.5f; box maxStreak |]))
        let (_, (de1x, de1y, de1z), (dc1x, dc1y, dc1z), dLen1) = readSegment (computeMethod.Invoke(null, [| dFrom; dTo; box 1.0f; box maxStreak |]))
        Assert.Equal(maxStreak, dLen0, 4)
        Assert.Equal(maxStreak, dLenMid, 4)
        Assert.Equal(maxStreak, dLen1, 4)
        Assert.True(dc0x < dcMidX && dcMidX < dc1x)
        Assert.True(dc0y < dcMidY && dcMidY < dc1y)
        Assert.True(dc0z < dcMidZ && dcMidZ < dc1z)
        Assert.Equal(13.0f, de1x, 4)
        Assert.Equal(2.4f, de1y, 4)
        Assert.Equal(14.0f, de1z, 4)

        // Clamping for out-of-range progress
        let segNeg = readSegment (computeMethod.Invoke(null, [| fromV; toV; box -0.5f; box maxStreak |]))
        let segOver = readSegment (computeMethod.Invoke(null, [| fromV; toV; box 1.5f; box maxStreak |]))
        Assert.Equal(seg0, segNeg)
        Assert.Equal(seg1, segOver)

        // Short shot shorter than maxStreakLength clamps cleanly to [from, to]
        let shortTo = makeGodotVector3 vector3Type 0.0f 1.1f 0.8f
        let ((ss0x, ss0y, ss0z), (se0x, se0y, se0z), _, sLen0) = readSegment (computeMethod.Invoke(null, [| fromV; shortTo; box 0.0f; box maxStreak |]))
        let ((ss1x, ss1y, ss1z), (se1x, se1y, se1z), _, sLen1) = readSegment (computeMethod.Invoke(null, [| fromV; shortTo; box 1.0f; box maxStreak |]))
        Assert.Equal(0.8f, sLen0, 4)
        Assert.Equal(0.8f, sLen1, 4)
        Assert.Equal(0.0f, ss0z, 4)
        Assert.Equal(0.8f, se0z, 4)
        Assert.Equal(0.0f, ss1z, 4)
        Assert.Equal(0.8f, se1z, 4)
        ignore (s0x, s0y, smx, smy, s1x, s1y, e0x, e0y, emx, emy, e1x, e1y, c0x, c0y, cmx, cmy, c1x, c1y, ss0x, ss0y, se0x, se0y, ss1x, ss1y, se1x, se1y)

        // Duration helper clamps within [MinTracerDurationSeconds, TracerDurationSeconds]
        let durMethod = actorType.GetMethod("ComputeTracerDuration", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(durMethod)
        let shortDur = unbox<float32> (durMethod.Invoke(null, [| box 1.0f |]))
        let midDur = unbox<float32> (durMethod.Invoke(null, [| box 11.0f |]))
        let longDur = unbox<float32> (durMethod.Invoke(null, [| box 25.0f |]))
        Assert.Equal(minDur, shortDur, 4)
        Assert.InRange(midDur, minDur, maxDur)
        Assert.Equal(maxDur, longDur, 4)
    )
