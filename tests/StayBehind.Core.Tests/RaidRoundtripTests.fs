module StayBehind.Core.Tests.RaidRoundtripTests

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

let private loadStayBehindAssembly (contextName: string) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
    loadCtx, asm

let private runOpenExtractionToCache (initialState: SimulationState) : SimulationState =
    let cachedStep =
        Interop.Step
            initialState
            0.25f
            [| PlayerCommandDto.CacheBergens("soldier-1") |]
            (SensorSnapshotDto(Array.empty))

    Assert.True(cachedStep.Snapshot.HasBergenCache)
    Assert.True(cachedStep.Snapshot.CanExtract)

    let mutable state = cachedStep.State
    let mutable extractIssued = false
    let mutable ticks = 0
    while state.Outcome = InProgress && ticks < 50 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let cachePos = snap.BergenCachePosition
        let steers =
            [| for s in snap.Soldiers do
                   if s.Hp > 0 then
                       let delta = Vec3.sub cachePos s.Position
                       let steer =
                           if Vec3.lengthSq delta > 1e-6f then Vec3.normalize delta else Vec3.zero
                       yield { ActorId = s.Id; Steer = steer } |]
        let cmds =
            if not extractIssued then
                extractIssued <- true
                [| PlayerCommandDto.ExtractSquad() |]
            else
                Array.empty
        let stepRes = Interop.Step state 0.5f cmds (SensorSnapshotDto(steers))
        state <- stepRes.State

    state

[<Fact>]
let ``OperationSession_roundtrip_folds_open_extraction_and_wipe_outcomes_into_next_hideout_day`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // 1. TacticalHud.tscn places RETURN TO HIDEOUT buttons inside both outcome banners while preserving mouse_filter = 2 on non-button controls
    let hudTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    for btnName, expectedParent in
        [ "ReturnToHideoutButton", "TopCenter/BannerStack/MissionCompleteBanner/MarginContainer/BannerContent"
          "DefeatReturnToHideoutButton", "TopCenter/BannerStack/SquadWipedBanner/MarginContainer/BannerContent" ] do
        let btnRx =
            Regex($"""\[node name="{btnName}" type="Button" parent="{Regex.Escape(expectedParent)}"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let btnMatch = btnRx.Match(hudTscnText)
        Assert.True(btnMatch.Success, $"Expected Button node {btnName} under {expectedParent} in TacticalHud.tscn")
        let block = btnMatch.Value
        Assert.Contains("visible = false", block)
        Assert.Contains("mouse_filter = 0", block)
        Assert.Contains("focus_mode = 0", block)
        Assert.Contains("text = \"RETURN TO HIDEOUT\"", block)

    let nonControlTypes = Set.ofList [ "CanvasLayer"; "SubViewport"; "Camera3D" ]
    let nodeBlockRx = Regex("""\[node name="([^"]+)" type="([^"]+)"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    for m in nodeBlockRx.Matches(hudTscnText) do
        let nodeName = m.Groups.[1].Value
        let nodeType = m.Groups.[2].Value
        let body = m.Groups.[3].Value
        if not (nonControlTypes.Contains(nodeType)) && nodeType <> "Button" then
            Assert.True(body.Contains("mouse_filter = 2"), $"Non-button Control {nodeName} ({nodeType}) must retain mouse_filter = 2")

    let hudCsText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs"))
    Assert.Contains("CompleteCampaignRaid", hudCsText)
    Assert.Contains("ReturnToHideout", hudCsText)
    Assert.DoesNotContain("ChangeSceneToFile", hudCsText)

    let sessionCsText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.cs"))
    Assert.Contains("HideoutScenePath", sessionCsText)
    Assert.Contains("ReturnToHideout", sessionCsText)

    let loadCtx, asm = loadStayBehindAssembly "StayBehindRaidRoundtripTest"
    try
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let hideoutControllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let hideoutSceneField = hideoutControllerType.GetField("HideoutScenePath", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(hideoutSceneField)
        Assert.Equal("res://Scenes/Ui/HideoutScreen.tscn", hideoutSceneField.GetValue(null) :?> string)

        Assert.NotNull(hostType.GetProperty("IsCampaignRaid", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hostType.GetMethod("CompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("IsReturnToHideoutVisible", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetMethod("ReturnToHideout", BindingFlags.Public ||| BindingFlags.Instance))

        let shouldShowMethod = hudType.GetMethod("ShouldShowReturnToHideoutButton", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldShowMethod)
        Assert.False(shouldShowMethod.Invoke(null, [| box true; box MissionOutcomeKind.InProgress |]) :?> bool)
        Assert.True(shouldShowMethod.Invoke(null, [| box true; box MissionOutcomeKind.Victory |]) :?> bool)
        Assert.True(shouldShowMethod.Invoke(null, [| box true; box MissionOutcomeKind.Defeat |]) :?> bool)
        Assert.False(shouldShowMethod.Invoke(null, [| box false; box MissionOutcomeKind.Victory |]) :?> bool)
        Assert.False(shouldShowMethod.Invoke(null, [| box false; box MissionOutcomeKind.Defeat |]) :?> bool)

        // 2. AC-1: Day 1 with wounded (60 HP), revived (25/25), KIA soldier-3, and 100/100 soldier-4
        let baseOp = Operation.createNew ()
        let customOp : OperationState =
            { baseOp with
                Day = 1
                Supplies = { baseOp.Supplies with Meds = 2 }
                Roster =
                    baseOp.Roster
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 60 }))
                    |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 25; RevivedCap = 25 }))
                    |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }

        let opCtor = coordType.GetConstructor([| typeof<OperationState> |])
        Assert.NotNull(opCtor)
        let coord = opCtor.Invoke([| box customOp |])

        let queueMethod = coordType.GetMethod("QueueRaid", BindingFlags.Public ||| BindingFlags.Instance)
        let hasPendingProp = coordType.GetProperty("HasPendingRaid", BindingFlags.Public ||| BindingFlags.Instance)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let resolveBootMethod = hostType.GetMethod("ResolveBootScenario", BindingFlags.Public ||| BindingFlags.Static)
        let tryCompleteMethod = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let buildVmMethod = hideoutControllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(tryCompleteMethod)

        Assert.NotNull(queueMethod.Invoke(coord, Array.empty))
        Assert.True(hasPendingProp.GetValue(coord) :?> bool)

        let bootSelection = resolveBootMethod.Invoke(null, [| coord |])
        let bootType = bootSelection.GetType()
        let day1Raid = bootType.GetProperty("State").GetValue(bootSelection) :?> SimulationState
        let isCampaignRaid = bootType.GetProperty("IsCampaignRaid").GetValue(bootSelection) :?> bool

        Assert.True(isCampaignRaid)
        Assert.False(hasPendingProp.GetValue(coord) :?> bool)
        Assert.True(day1Raid.AllowOpenExtraction)

        let bootSnap = Interop.ToSnapshot day1Raid
        Assert.Equal(3, bootSnap.Soldiers.Length)
        Assert.True(bootSnap.HasDrone)
        Assert.Equal("soldier-1", bootSnap.Drone.OperatorId)
        Assert.Equal(60, (bootSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")).Hp)
        Assert.Equal(25, (bootSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")).Hp)
        Assert.Equal(25, (bootSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")).RevivedCap)
        Assert.Equal(100, (bootSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")).Hp)
        Assert.DoesNotContain(bootSnap.Soldiers, fun s -> s.Id = "soldier-3")

        // In-progress raid cannot be completed prematurely
        Assert.False(tryCompleteMethod.Invoke(null, [| coord; box day1Raid; box isCampaignRaid |]) :?> bool)

        // 3. AC-2 & AC-3: Down soldier-2 (then revive -> 25/25, 1 kit left), down soldier-4 (unrevived), open-extract at cache
        let midCombatRaid =
            { day1Raid with
                Soldiers =
                    day1Raid.Soldiers
                    |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0; Position = Vec3.create -4.2f 0.0f 19.5f }))
                    |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0 })) }

        let revivedStep =
            Interop.Step
                midCombatRaid
                0.25f
                [| PlayerCommandDto.Revive("soldier-1", "soldier-2") |]
                (SensorSnapshotDto(Array.empty))

        let extractedRaid = runOpenExtractionToCache revivedStep.State
        Assert.Equal(MissionOutcomeKind.Victory, (Interop.ToSnapshot extractedRaid).Outcome)
        Assert.True(shouldShowMethod.Invoke(null, [| box isCampaignRaid; box MissionOutcomeKind.Victory |]) :?> bool)

        Assert.True(tryCompleteMethod.Invoke(null, [| coord; box extractedRaid; box isCampaignRaid |]) :?> bool)

        let day2Snap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(2, day2Snap.Day)
        Assert.Equal(1, day2Snap.FirstAidKits)
        Assert.Equal(OperationOutcomeKind.Active, day2Snap.Outcome)

        let day2Vm = buildVmMethod.Invoke(null, [| box day2Snap |])
        Assert.Equal("DAY 2 / 7", vmType.GetProperty("DayHeaderText").GetValue(day2Vm) :?> string)
        Assert.Equal("FIRST AID: 1", vmType.GetProperty("FirstAidText").GetValue(day2Vm) :?> string)
        Assert.False(vmType.GetProperty("IsDefeatBannerVisible").GetValue(day2Vm) :?> bool)
        let day2Rows = vmType.GetProperty("RosterRows").GetValue(day2Vm) :?> string[]
        Assert.Equal("soldier-1 | HP 60/100", day2Rows.[0])
        Assert.Equal("soldier-2 | HP 25/25", day2Rows.[1])
        Assert.Equal("soldier-3 | KIA", day2Rows.[2])
        Assert.Equal("soldier-4 | KIA", day2Rows.[3])

        // Day 2 launch excludes newly KIA soldier-4 as well
        Assert.NotNull(queueMethod.Invoke(coord, Array.empty))
        let day2Boot = resolveBootMethod.Invoke(null, [| coord |])
        let day2Raid = bootType.GetProperty("State").GetValue(day2Boot) :?> SimulationState
        let day2RaidSnap = Interop.ToSnapshot day2Raid
        Assert.Equal(2, day2RaidSnap.Soldiers.Length)
        Assert.Equal(1, day2RaidSnap.FirstAidKits)

        // 4. Squad wipe (Defeat) -> OperationOutcomeKind.Defeat on Day 3
        let wipedRaid =
            { day2Raid with
                Outcome = Defeat
                Soldiers = day2Raid.Soldiers |> Map.map (fun _ s -> { s with Hp = 0 }) }
        Assert.True(shouldShowMethod.Invoke(null, [| box true; box MissionOutcomeKind.Defeat |]) :?> bool)
        Assert.True(tryCompleteMethod.Invoke(null, [| coord; box wipedRaid; box true |]) :?> bool)

        let wipeSnap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(3, wipeSnap.Day)
        Assert.Equal(OperationOutcomeKind.Defeat, wipeSnap.Outcome)
        let wipeVm = buildVmMethod.Invoke(null, [| box wipeSnap |])
        Assert.True(vmType.GetProperty("IsDefeatBannerVisible").GetValue(wipeVm) :?> bool)
        Assert.False(vmType.GetProperty("CanRestOrLaunch").GetValue(wipeVm) :?> bool)
        Assert.Null(queueMethod.Invoke(coord, Array.empty))

        // 5. Day limit defeat (Day 7 extraction -> Day 8 -> OperationDefeat)
        let day7Op = { baseOp with Day = 7 }
        let day7Coord = opCtor.Invoke([| box day7Op |])
        let day7Raid = queueMethod.Invoke(day7Coord, Array.empty) :?> SimulationState
        let day7Finished =
            { day7Raid with
                Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ], []) }
        Assert.True(tryCompleteMethod.Invoke(null, [| day7Coord; box day7Finished; box true |]) :?> bool)
        let day8Snap = currentSnapProp.GetValue(day7Coord) :?> OperationSnapshotDto
        Assert.Equal(8, day8Snap.Day)
        Assert.Equal(OperationOutcomeKind.Defeat, day8Snap.Outcome)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Standalone_FarmsteadSlice1_without_queued_session_falls_back_to_DefaultSlice1Config`` () =
    let loadCtx, asm = loadStayBehindAssembly "StayBehindStandaloneFallbackTest"
    try
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        let resolveBootMethod = hostType.GetMethod("ResolveBootScenario", BindingFlags.Public ||| BindingFlags.Static)
        let tryCompleteMethod = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let shouldShowMethod = hudType.GetMethod("ShouldShowReturnToHideoutButton", BindingFlags.Public ||| BindingFlags.Static)
        let hasPendingProp = coordType.GetProperty("HasPendingRaid", BindingFlags.Public ||| BindingFlags.Instance)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let queueMethod = coordType.GetMethod("QueueRaid", BindingFlags.Public ||| BindingFlags.Instance)

        // 1. Both null coordinator and active coordinator without queued raid fall back to standalone DefaultSlice1Config
        let emptyCoord = Activator.CreateInstance(coordType)
        Assert.False(hasPendingProp.GetValue(emptyCoord) :?> bool)

        for label, arg in [ "null", null; "unqueued", emptyCoord ] do
            let bootSelection = resolveBootMethod.Invoke(null, [| arg |])
            let bootType = bootSelection.GetType()
            let state = bootType.GetProperty("State").GetValue(bootSelection) :?> SimulationState
            let isCampaignRaid = bootType.GetProperty("IsCampaignRaid").GetValue(bootSelection) :?> bool

            Assert.False(isCampaignRaid, $"{label} boot should not be a campaign raid")
            Assert.False(state.AllowOpenExtraction, $"{label} standalone boot must keep AllowOpenExtraction = false")

            let snap = Interop.ToSnapshot state
            Assert.Equal(4, snap.Soldiers.Length)
            Assert.True(snap.HasDrone)
            Assert.Equal("soldier-1", snap.Drone.OperatorId)
            Assert.Equal(2, snap.FirstAidKits)
            for s in snap.Soldiers do
                Assert.Equal(100, s.Hp)
                Assert.Equal(100, s.RevivedCap)

            // RETURN TO HIDEOUT stays hidden even after standalone Victory or Defeat
            Assert.False(shouldShowMethod.Invoke(null, [| box false; box MissionOutcomeKind.InProgress |]) :?> bool)
            Assert.False(shouldShowMethod.Invoke(null, [| box false; box MissionOutcomeKind.Victory |]) :?> bool)
            Assert.False(shouldShowMethod.Invoke(null, [| box false; box MissionOutcomeKind.Defeat |]) :?> bool)

        // Completing a non-campaign raid never mutates OperationSessionCoordinator
        let standaloneVictory =
            { (Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())) with
                Outcome = Victory([ ActorId "soldier-1" ], []) }
        Assert.False(tryCompleteMethod.Invoke(null, [| emptyCoord; box standaloneVictory; box false |]) :?> bool)
        let untouchedOp = currentSnapProp.GetValue(emptyCoord) :?> OperationSnapshotDto
        Assert.Equal(1, untouchedOp.Day)

        // 2. Edge case: soldier-1 (drone operator) KIA -> HasDrone = false, remaining 3 soldiers deploy and can open-extract
        let baseOp = Operation.createNew ()
        let noOperatorOp : OperationState =
            { baseOp with
                Roster =
                    baseOp.Roster
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }
        let opCtor = coordType.GetConstructor([| typeof<OperationState> |])
        let noOpCoord = opCtor.Invoke([| box noOperatorOp |])
        Assert.NotNull(queueMethod.Invoke(noOpCoord, Array.empty))

        let noOpBoot = resolveBootMethod.Invoke(null, [| noOpCoord |])
        let bootType = noOpBoot.GetType()
        let noOpState = bootType.GetProperty("State").GetValue(noOpBoot) :?> SimulationState
        Assert.True(bootType.GetProperty("IsCampaignRaid").GetValue(noOpBoot) :?> bool)
        Assert.True(noOpState.AllowOpenExtraction)
        Assert.True(noOpState.Drone.IsNone)

        let noOpSnap = Interop.ToSnapshot noOpState
        Assert.False(noOpSnap.HasDrone)
        Assert.Equal(3, noOpSnap.Soldiers.Length)
        Assert.DoesNotContain(noOpSnap.Soldiers, fun s -> s.Id = "soldier-1")

        let cachedStep =
            Interop.Step
                noOpState
                0.25f
                [| PlayerCommandDto.CacheBergens("soldier-2") |]
                (SensorSnapshotDto(Array.empty))
        Assert.True(cachedStep.Snapshot.HasBergenCache)
        Assert.True(cachedStep.Snapshot.CanExtract)
    finally
        loadCtx.Unload()

[<Fact>]
let ``ISS_13_HideoutScreen_fits_720p_and_TacticalHud_ReturnToHideout_buttons_define_visible_styles`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // 1. TacticalHud.tscn styles all four RETURN TO HIDEOUT buttons with visible normal/hover/pressed StyleBoxes
    let hudTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    for btnName in
        [ "DefeatReturnToHideoutButton"
          "ReturnToHideoutButton"
          "RetreatReturnToHideoutButton"
          "ScatterReturnToHideoutButton" ] do
        let btnMatch =
            Regex.Match(
                hudTscnText,
                $"""\[node name="{btnName}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        Assert.True(btnMatch.Success, $"Expected {btnName} in TacticalHud.tscn")
        let block = btnMatch.Value
        Assert.Contains("theme_override_styles/normal =", block)
        Assert.Contains("theme_override_styles/hover =", block)
        Assert.Contains("theme_override_styles/pressed =", block)
        Assert.Contains("mouse_filter = 0", block)
        Assert.Contains("focus_mode = 0", block)

    // 2. HideoutScreen.tscn keeps compact MainStack separation (<= 10) and ActionBar button height (<= 38) for 1280x720 fit
    let hideoutTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "HideoutScreen.tscn"))
    let mainStackMatch =
        Regex.Match(
            hideoutTscnText,
            """\[node name="MainStack" type="VBoxContainer"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    Assert.True(mainStackMatch.Success, "Expected MainStack in HideoutScreen.tscn")
    let sepMatch = Regex.Match(mainStackMatch.Value, """theme_override_constants/separation = (\d+)""")
    Assert.True(sepMatch.Success, "Expected MainStack separation constant")
    Assert.True(int sepMatch.Groups.[1].Value <= 10, $"Expected compact MainStack separation <= 10 for 720p, got {sepMatch.Groups.[1].Value}")

    let launchMatch =
        Regex.Match(
            hideoutTscnText,
            """\[node name="LaunchRaidButton" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    Assert.True(launchMatch.Success, "Expected LaunchRaidButton in HideoutScreen.tscn")
    let sizeMatch = Regex.Match(launchMatch.Value, """custom_minimum_size = Vector2\(\d+,\s*(\d+)\)""")
    Assert.True(sizeMatch.Success, "Expected LaunchRaidButton custom_minimum_size")
    Assert.True(int sizeMatch.Groups.[1].Value <= 38, $"Expected compact LaunchRaidButton height <= 38 for 720p, got {sizeMatch.Groups.[1].Value}")


