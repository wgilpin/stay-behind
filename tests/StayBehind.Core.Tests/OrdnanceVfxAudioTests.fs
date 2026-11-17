module StayBehind.Core.Tests.OrdnanceVfxAudioTests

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

    let loadCtx = AssemblyLoadContext("StayBehindOrdnanceVfxAudioTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        action repoRoot (loadCtx.LoadFromAssemblyPath(stayBehindDll))
    finally
        loadCtx.Unload()

let private presentationDir (repoRoot: string) =
    Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")

let private lineCount (path: string) = File.ReadAllLines(path).Length

[<Fact>]
let ``CovertOrdnance_presenter_builds_smoke_and_claymore_visuals_without_BoxMesh`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let dir = presentationDir repoRoot
        let src = File.ReadAllText(Path.Combine(dir, "ActorPresenter.CovertOrdnance.cs"))
        Assert.DoesNotContain("BoxMesh", src)
        Assert.Contains("SmokeClouds", src)
        Assert.Contains("EmplacedClaymores", src)
        Assert.Contains("SimEventKind.ClaymoreDetonated", src)
        Assert.Contains("SphereMesh", src)
        Assert.Contains("PrismMesh", src)
        Assert.Contains("QueueFree", src)

        // The main presenter gains only the single delegating call.
        let main = File.ReadAllText(Path.Combine(dir, "ActorPresenter.cs"))
        Assert.Contains("PresentCovertOrdnance(snapshot, events);", main)
        Assert.DoesNotContain("BoxMesh", main)

        let t = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let flags = BindingFlags.Public ||| BindingFlags.Static

        // Smoke opacity: full when young, zero when expired, fading in between.
        let alpha = t.GetMethod("ComputeSmokeCloudAlpha", flags)
        Assert.NotNull(alpha)
        let alphaOf (remaining: float32) (total: float32) =
            alpha.Invoke(null, [| box remaining; box total |]) :?> float32
        let young = alphaOf 14.0f 14.0f
        let fading = alphaOf 1.5f 14.0f
        Assert.True(young > 0.3f)
        Assert.True(fading > 0.0f && fading < young)
        Assert.Equal(0.0f, alphaOf 0.0f 14.0f)

        // Claymore yaw rotates local +Z onto the sim facing.
        let yaw = t.GetMethod("ComputeClaymoreYawRadians", flags)
        Assert.NotNull(yaw)
        let yawOf (x: float32) (z: float32) =
            yaw.Invoke(null, [| box (Vec3.create x 0.0f z) |]) :?> float32
        Assert.Equal(0.0f, yawOf 0.0f 1.0f, 3)
        Assert.Equal(float32 (Math.PI / 2.0), yawOf 1.0f 0.0f, 3)
        Assert.Equal(float32 Math.PI, abs (yawOf 0.0f -1.0f), 3)
        Assert.Equal(0.0f, yawOf 0.0f 0.0f, 3)

        // Only Tripwire-mode mines draw the tripwire line.
        let shows = t.GetMethod("ClaymoreShowsTripwire", flags)
        Assert.NotNull(shows)
        Assert.True(shows.Invoke(null, [| box ClaymoreTriggerMode.Tripwire |]) :?> bool)
        Assert.False(shows.Invoke(null, [| box ClaymoreTriggerMode.Command |]) :?> bool))

[<Fact>]
let ``CovertCues_return_byte_cues_for_smoke_and_claymore_events_and_keep_partial_counts`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let dir = presentationDir repoRoot
        let t = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)

        let build = t.GetMethod("BuildCovertProceduralPcm16Data", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(build)
        for key in [ "sfx_smoke_pop"; "sfx_claymore_arm"; "sfx_claymore_blast" ] do
            let pcm = build.Invoke(null, [| box key |]) :?> byte[]
            Assert.True(pcm.Length > 0, $"{key} must synthesise a non-empty byte[]")
            Assert.True(pcm |> Array.exists (fun b -> b <> 0uy), $"{key} must not be silent")

        let resolve = t.GetMethod("TryResolveActionOrStingCue", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolve)
        let resolveKind (kind: SimEventKind) =
            let ev : SimEventDto =
                { Kind = kind
                  ActorId = "soldier-1"
                  TargetId = "1"
                  Position = Vec3.create 0.0f 0.0f 0.0f
                  TargetPosition = Vec3.create 0.0f 0.0f 0.0f
                  Hit = true
                  Damage = 0
                  RemainingHp = 0
                  AcousticTier = AcousticTier.MeleeSilent }
            let args : obj[] = [| box ev; null; box false |]
            let ok = resolve.Invoke(null, args) :?> bool
            ok, args.[1] :?> string, args.[2] :?> bool

        Assert.Equal((true, "sfx_smoke_pop", false), resolveKind SimEventKind.SmokeThrown)
        Assert.Equal((true, "sfx_claymore_arm", false), resolveKind SimEventKind.ClaymoreEmplaced)
        Assert.Equal((true, "sfx_claymore_blast", false), resolveKind SimEventKind.ClaymoreDetonated)
        // Unrelated dissipation stays silent.
        let ok, _, _ = resolveKind SimEventKind.SmokeDissipated
        Assert.False(ok)

        // Partial counts and size caps.
        Assert.Equal(3, Directory.GetFiles(dir, "AmbienceAndUiAudioPresenter*.cs").Length)
        Assert.Equal(2, Directory.GetFiles(dir, "ThreatAudioPresenter*.cs").Length)
        for name in
            [ "ActorPresenter.cs"
              "ActorPresenter.Grenades.cs"
              "ActorPresenter.CovertOrdnance.cs"
              "ActorPresenter.RigBindingsAndHealthBars.cs"
              "CombatAudioPresenter.cs"
              "CombatAudioPresenter.CovertCues.cs"
              "CombatAudioPresenter.CueResolvers.cs" ] do
            let n = lineCount (Path.Combine(dir, name))
            Assert.True(n <= 600, $"{name} has {n} lines (cap 600)"))
