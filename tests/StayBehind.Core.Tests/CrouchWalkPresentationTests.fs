module StayBehind.Core.Tests.CrouchWalkPresentationTests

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

[<Fact>]
let ``Moving_kneeling_soldier_preserves_cover_layer_occlusion_and_crouch_animation_scaling`` () =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindCrouchWalkTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)

        // AC-3: SpatialSensorService sightline height and collision mask for kneeling vs standing
        let eyeHeightMethod = sensorType.GetMethod("GetSightlineEyeHeight", BindingFlags.Public ||| BindingFlags.Static)
        let losMaskMethod = sensorType.GetMethod("GetSightlineCollisionMask", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(eyeHeightMethod)
        Assert.NotNull(losMaskMethod)

        let eyeHeight (stance: SoldierStance) =
            eyeHeightMethod.Invoke(null, [| box stance |]) :?> float32

        let losMask (stance: SoldierStance) =
            losMaskMethod.Invoke(null, [| box stance |]) :?> uint32

        Assert.Equal(0.85f, eyeHeight SoldierStance.Kneeling, 4)
        Assert.Equal(1.5f, eyeHeight SoldierStance.Standing, 4)
        Assert.Equal(1u ||| 4u ||| 16u, losMask SoldierStance.Kneeling)
        Assert.Equal(1u ||| 4u, losMask SoldierStance.Standing)

        // Verify FogOfWarRenderer reuses SpatialSensorService.GetSightlineEyeHeight and triggers recompute on Stance or movement
        let fogText =
            File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "FogOfWarRenderer.cs"))
        Assert.Contains("GetSightlineEyeHeight", fogText)
        Assert.Contains("prev.Stance != s.Stance", fogText)
        Assert.Contains("ObserverMoveEpsilonSq", fogText)
        Assert.Contains("_coverMaxY", fogText)

        // AC-4: ActorPresenter crouch-walk animation state, move speed scaling (0.65f), and lowered crouch offset
        let moveScaleMethod = presenterType.GetMethod("ComputeMoveSpeedScale", BindingFlags.Public ||| BindingFlags.Static)
        let animStateMethod = presenterType.GetMethod("ResolveTargetAnimState", BindingFlags.Public ||| BindingFlags.Static)
        let rigOffsetYMethod = presenterType.GetMethod("ComputeRigOffsetY", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(moveScaleMethod)
        Assert.NotNull(animStateMethod)
        Assert.NotNull(rigOffsetYMethod)

        let computeScale (hpRatio: float32) (isSprinting: bool) (stance: SoldierStance) =
            moveScaleMethod.Invoke(null, [| box hpRatio; box isSprinting; box stance |]) :?> float32

        let resolveAnim (isDowned: bool) (isFiring: bool) (isMoving: bool) (inCover: bool) (stance: SoldierStance) =
            animStateMethod.Invoke(null, [| box isDowned; box isFiring; box isMoving; box inCover; box stance |]) :?> string

        let computeRigOffsetY (stance: SoldierStance) (animState: string) =
            rigOffsetYMethod.Invoke(null, [| box stance; box animState |]) :?> float32

        Assert.Equal(0.65f, computeScale 1.0f false SoldierStance.Kneeling, 4)
        Assert.Equal(0.65f, computeScale 1.0f true SoldierStance.Kneeling, 4)
        Assert.Equal(1.0f, computeScale 1.0f false SoldierStance.Standing, 4)
        Assert.Equal(1.45f, computeScale 1.0f true SoldierStance.Standing, 4)

        Assert.Equal("move", resolveAnim false false true false SoldierStance.Kneeling)
        Assert.Equal("cover", resolveAnim false false false false SoldierStance.Kneeling)
        Assert.Equal("idle", resolveAnim false false false false SoldierStance.Standing)

        Assert.True(computeRigOffsetY SoldierStance.Kneeling "move" < -0.25f)
        Assert.Equal(0.0f, computeRigOffsetY SoldierStance.Kneeling "cover", 4)
        Assert.Equal(0.0f, computeRigOffsetY SoldierStance.Standing "move", 4)

        // AC-4: Label3D [KNEEL] + TacticalHud STANCE: KNEEL + paused PreviewCommands propagation
        let presenterText =
            File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs"))
        let hudText =
            File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "TacticalHud.cs"))
        let hostText =
            File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "CoreBridge", "SimulationHost.cs"))
        Assert.Contains(" [KNEEL]", presenterText)
        Assert.Contains(" [KNEEL]", hudText)
        Assert.Contains("STANCE: KNEEL", hudText)
        Assert.Contains("Interop.PreviewCommands", hostText)

        let baseCfg = Interop.DefaultSlice1Config()
        let initial = Interop.CreateSlice1Scenario baseCfg
        let pausedPreview =
            Interop.PreviewCommands
                initial
                [| PlayerCommandDto.Move("soldier-1", Vec3.create 0.0f 0.0f -8.0f)
                   PlayerCommandDto.SetStance("soldier-1", SoldierStance.Kneeling) |]
        let s1Preview = pausedPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        Assert.Equal(SoldierStance.Kneeling, s1Preview.Stance)
        Assert.Equal(OrderKind.MoveTo, s1Preview.OrderKind)
    finally
        loadCtx.Unload()
