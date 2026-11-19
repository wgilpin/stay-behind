module StayBehind.Core.Tests.SquadRoeTests

open System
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

let private createRoeTestScenario (initialRoe: SquadRoe) : SimulationState =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = initialRoe
            WeaponDamage = 10
            PatrolWeaponDamage = 5
            PatrolHp = 100
            WeaponCooldownSeconds = 0.5f
            SoldierWeaponCooldownSeconds = 0.25f
            Seed = 42u
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -2.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 2.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -8.0f; Waypoints = Array.empty } |] }
    Interop.CreateSlice1Scenario cfg

[<Fact>]
let ``WeaponsHold_suppresses_all_autonomous_fire_while_allowing_explicit_AttackTarget`` () =
    let initial = createRoeTestScenario SquadRoe.WeaponsHold
    Assert.Equal(SquadRoe.WeaponsHold, (Interop.ToSnapshot initial).Roe)

    // Spotted patrol-1 in weapon range AND actively engaging/shooting at soldiers
    let mutualSightlines =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.2f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.2f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.2f } |])

    let mutable state = initial
    let mutable patrolShotsSeen = 0
    let mutable patrolEngagedSeen = false
    for _ in 1 .. 10 do
        let stepRes = Interop.Step state 0.3f Array.empty mutualSightlines
        state <- stepRes.State
        let snap = stepRes.Snapshot
        let p1 = snap.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
        Assert.True(p1.IsSpotted)
        if p1.Posture = PatrolPostureKind.Engaging then
            patrolEngagedSeen <- true

        // Stationary Hold soldiers must never auto-fire under WeaponsHold
        Assert.DoesNotContain(
            stepRes.Events,
            fun e ->
                e.Kind = SimEventKind.ShotFired
                && (e.ActorId = "soldier-1" || e.ActorId = "soldier-2"))

        patrolShotsSeen <-
            patrolShotsSeen
            + (stepRes.Events
               |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-1")
               |> Array.length)

    Assert.True(patrolEngagedSeen, "Expected patrol-1 to reach Engaging posture under continuous LOS")
    Assert.True(patrolShotsSeen > 0, "Expected engaging patrol-1 to fire at soldiers while soldiers hold fire")

    // Explicit OrderAttackTarget still fires at patrol-1 under WeaponsHold
    let attackStep =
        Interop.Step
            state
            0.3f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            mutualSightlines

    Assert.Contains(
        attackStep.Events,
        fun e ->
            e.Kind = SimEventKind.ShotFired
            && e.ActorId = "soldier-1"
            && e.TargetId = "patrol-1")
    Assert.DoesNotContain(
        attackStep.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-2")

[<Fact>]
let ``WeaponsTight_holds_fire_while_unspotted_and_returns_fire_on_viable_shots_once_compromised`` () =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsTight
            WeaponDamage = 10
            PatrolWeaponDamage = 5
            PatrolHp = 100
            WeaponCooldownSeconds = 0.5f
            SoldierWeaponCooldownSeconds = 0.25f
            Seed = 99u
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 2.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -10.0f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 2.0f 0.0f -12.0f; Waypoints = Array.empty } |] }
    let initial = Interop.CreateSlice1Scenario cfg

    // Prone soldiers at 10m-12m are outside 7.0m Prone detection range, so patrol stays Patrolling and unalerted
    let stealthSetup =
        Interop.Step
            initial
            0.1f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Prone)
               PlayerCommandDto.SetStance("soldier-2", SoldierStance.Prone) |]
            (SensorSnapshotDto(Array.empty))

    let unspottedSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.2f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f } |])

    let mutable stealthState = stealthSetup.State
    for _ in 1 .. 4 do
        let stepRes = Interop.Step stealthState 0.3f Array.empty unspottedSensors
        stealthState <- stepRes.State
        let p1 = stepRes.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
        Assert.True(p1.IsSpotted)
        Assert.Equal(PatrolPostureKind.Patrolling, p1.Posture)
        Assert.Empty(stepRes.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Once compromised (patrol-1 detects standing soldier-1 at 6.5m or enters Engaging),
    // WeaponsTight skips sub-0.25 hit-chance potshots (High cover -> <= 0.20)
    let standStep =
        Interop.Step
            stealthState
            0.05f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Standing) |]
            (SensorSnapshotDto(Array.empty))

    let highCoverOnlySensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.High
                 Distance = 10.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.High
                 Distance = 10.2f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f } |])

    let mutable lowOddsStep = Interop.Step standStep.State 0.3f Array.empty highCoverOnlySensors
    let mutable alertWaitTicks = 1
    while (lowOddsStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Posture <> PatrolPostureKind.Engaging && alertWaitTicks < 6 do
        alertWaitTicks <- alertWaitTicks + 1
        Assert.DoesNotContain(
            lowOddsStep.Events,
            fun e -> e.Kind = SimEventKind.ShotFired && (e.ActorId = "soldier-1" || e.ActorId = "soldier-2"))
        lowOddsStep <- Interop.Step lowOddsStep.State 0.3f Array.empty highCoverOnlySensors

    let p1Engaging = lowOddsStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, p1Engaging.Posture)
    Assert.DoesNotContain(
        lowOddsStep.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && (e.ActorId = "soldier-1" || e.ActorId = "soldier-2"))

    // With patrol-1 already Engaging (even without a patrol->soldier sightline on this tick),
    // soldiers skip nearer High-cover patrol-1 (< 0.25) and fire at farther None-cover patrol-2 (>= 0.25)
    let mixedOddsSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.High
                 Distance = 8.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.High
                 Distance = 8.2f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f } |])

    let returnFireStep = Interop.Step lowOddsStep.State 0.3f Array.empty mixedOddsSensors
    Assert.Contains(
        returnFireStep.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1" && e.TargetId = "patrol-2")
    Assert.Contains(
        returnFireStep.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-2" && e.TargetId = "patrol-2")
    Assert.DoesNotContain(
        returnFireStep.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && e.TargetId = "patrol-1")

[<Fact>]
let ``WeaponsFree_opens_synchronized_volley_and_PreviewCommands_updates_Roe_while_paused`` () =
    let defaultCfg = Interop.DefaultSlice1Config()
    Assert.Equal(SquadRoe.WeaponsTight, defaultCfg.InitialRoe)
    let defaultState = Interop.CreateSlice1Scenario defaultCfg
    Assert.Equal(SquadRoe.WeaponsTight, (Interop.ToSnapshot defaultState).Roe)

    let legacyState = Interop.CreateCombatScenario(Interop.DefaultCombatConfig())
    Assert.Equal(SquadRoe.WeaponsFree, (Interop.ToSnapshot legacyState).Roe)

    let ambushInitial = createRoeTestScenario SquadRoe.WeaponsTight
    let setupProne =
        Interop.Step
            ambushInitial
            0.1f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Prone)
               PlayerCommandDto.SetStance("soldier-2", SoldierStance.Prone) |]
            (SensorSnapshotDto(Array.empty))

    // Even with patrol in High cover (hit chance < 0.25) and unalerted (Patrolling),
    // PreviewCommands immediately reflects SetSquadRoe(WeaponsFree) while paused,
    // and stepping fires a synchronized volley from both stationary soldiers.
    let preview =
        Interop.PreviewCommands
            setupProne.State
            [| PlayerCommandDto.SetSquadRoe(SquadRoe.WeaponsFree) |]
    Assert.Equal(SquadRoe.WeaponsFree, preview.Roe)
    Assert.Equal(setupProne.Snapshot.ElapsedSeconds, preview.ElapsedSeconds, 4)

    let ambushSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.High
                 Distance = 12.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.High
                 Distance = 12.2f } |])

    let silenceStep = Interop.Step setupProne.State 0.25f Array.empty ambushSensors
    Assert.Empty(silenceStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    let volleyStep =
        Interop.Step
            silenceStep.State
            0.25f
            [| PlayerCommandDto.SetSquadRoe(SquadRoe.WeaponsFree) |]
            ambushSensors
    Assert.Equal(SquadRoe.WeaponsFree, volleyStep.Snapshot.Roe)
    Assert.Contains(
        volleyStep.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1" && e.TargetId = "patrol-1")
    Assert.Contains(
        volleyStep.Events,
        fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-2" && e.TargetId = "patrol-1")

[<Fact>]
let ``TacticalHud_ROE_buttons_and_hotkeys_switch_posture_without_world_click_leak`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let projectGodotText = File.ReadAllText(Path.Combine(gameDir, "project.godot"))
    let hudTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    let hostText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs"))
    let cmdText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.cs"))
    let hudCsText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs"))

    // 1. project.godot binds 1/2/3 actions
    Assert.Contains("set_roe_hold=", projectGodotText)
    Assert.Contains("set_roe_tight=", projectGodotText)
    Assert.Contains("set_roe_free=", projectGodotText)

    // 2. TacticalHud.tscn defines ROE label, 3 clickable non-focusable buttons, and legend hint
    Assert.Contains("""[node name="RoeStatusLabel" type="Label" """, hudTscnText)
    Assert.Contains("""[node name="RoeButtonBar" type="HBoxContainer" """, hudTscnText)
    Assert.Contains("1/2/3 ROE", hudTscnText)

    for btnName, btnLabel in [ "RoeHoldButton", "HOLD"; "RoeTightButton", "TIGHT"; "RoeFreeButton", "FREE" ] do
        let btnRx = Regex($"""\[node name="{btnName}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let btnMatch = btnRx.Match(hudTscnText)
        Assert.True(btnMatch.Success, $"Expected Button node {btnName} in TacticalHud.tscn")
        let block = btnMatch.Value
        Assert.Contains("mouse_filter = 0", block)
        Assert.Contains("focus_mode = 0", block)
        Assert.Contains($"text = \"{btnLabel}\"", block)

    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    let nodeBlockRx = Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    for m in nodeBlockRx.Matches(hudTscnText) do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if not (nonControlTypes.Contains(nodeType)) && nodeType <> "Button" then
            Assert.True(body.Contains("mouse_filter = 2"), $"Non-button Control {nodeName} ({nodeType}) must retain mouse_filter = 2")

    // 3. C# shell wiring preserves selection and supports paused updates
    Assert.Contains("CurrentRoe", hostText)
    Assert.Contains("SetSquadRoe", hostText)
    Assert.Contains("set_roe_hold", cmdText)
    Assert.Contains("set_roe_tight", cmdText)
    Assert.Contains("set_roe_free", cmdText)
    Assert.Contains("Key.Key1", cmdText)
    Assert.Contains("Key.Key2", cmdText)
    Assert.Contains("Key.Key3", cmdText)
    Assert.Contains("HandleSetSquadRoe", cmdText)

    // Ensure HandleSetSquadRoe does not touch _selectedSoldierId or ClearSelection
    let handleRoeRx = Regex("""public bool HandleSetSquadRoe\([\s\S]*?\n    \}""")
    let handleRoeMatch = handleRoeRx.Match(cmdText)
    Assert.True(handleRoeMatch.Success, "Expected HandleSetSquadRoe in CommandController.cs")
    Assert.DoesNotContain("_selectedSoldierId", handleRoeMatch.Value)
    Assert.DoesNotContain("ClearSelection", handleRoeMatch.Value)
    Assert.DoesNotContain("RaycastFromScreen", handleRoeMatch.Value)

    Assert.Contains("RoeHoldButton", hudCsText)
    Assert.Contains("RoeTightButton", hudCsText)
    Assert.Contains("RoeFreeButton", hudCsText)
    Assert.Contains("ROE: HOLD", hudCsText)
    Assert.Contains("ROE: TIGHT", hudCsText)
    Assert.Contains("ROE: FREE", hudCsText)

    // 4. Reflection check on compiled StayBehind.dll
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindSquadRoeTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        Assert.NotNull(hostType.GetProperty("CurrentRoe", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hostType.GetMethod("SetSquadRoe", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(cmdType.GetMethod("HandleSetSquadRoe", BindingFlags.Public ||| BindingFlags.Instance))

        let formatRoeMethod = hudType.GetMethod("FormatRoeStatusText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatRoeMethod)
        Assert.Equal("ROE: HOLD", formatRoeMethod.Invoke(null, [| box SquadRoe.WeaponsHold |]) :?> string)
        Assert.Equal("ROE: TIGHT", formatRoeMethod.Invoke(null, [| box SquadRoe.WeaponsTight |]) :?> string)
        Assert.Equal("ROE: FREE", formatRoeMethod.Invoke(null, [| box SquadRoe.WeaponsFree |]) :?> string)
        Assert.NotNull(hudType.GetProperty("RoeStatusText", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("ActiveHighlightedRoe", BindingFlags.Public ||| BindingFlags.Instance))
    finally
        loadCtx.Unload()



