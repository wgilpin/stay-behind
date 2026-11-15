module StayBehind.Core.Tests.HideoutScreenTests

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
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
    loadCtx, asm

[<Fact>]
let ``Project_godot_and_HideoutScreen_tscn_configure_OperationSession_autoload_main_scene_and_roster_controls`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let projectGodot = File.ReadAllText(Path.Combine(gameDir, "project.godot"))
    Assert.Contains("run/main_scene=\"res://Scenes/Ui/HideoutScreen.tscn\"", projectGodot)

    let autoloadRx = Regex("""\[autoload\][\s\S]*?(?=\n\[|\z)""")
    let autoloadMatch = autoloadRx.Match(projectGodot)
    Assert.True(autoloadMatch.Success, "Expected [autoload] section in project.godot")
    Assert.Contains("""OperationSession="*res://Scripts/CoreBridge/OperationSession.cs" """, autoloadMatch.Value.Replace("\r", "").TrimEnd() + " ")

    let tscnPath = Path.Combine(gameDir, "Scenes", "Ui", "HideoutScreen.tscn")
    Assert.True(File.Exists(tscnPath), $"Expected HideoutScreen.tscn at {tscnPath}")
    let tscnText = File.ReadAllText(tscnPath)

    Assert.Contains("""path="res://Scripts/Presentation/HideoutScreenController.cs" """, tscnText)
    Assert.Contains("""[node name="DayHeaderLabel" type="Label" """, tscnText)
    Assert.Contains("DAY 1 / 7", tscnText)

    for i in 0 .. 3 do
        Assert.Contains($"""[node name="RosterRow{i}" type="Label" """, tscnText)

    Assert.Contains("""[node name="FirstAidLabel" type="Label" """, tscnText)
    Assert.Contains("FIRST AID: 2", tscnText)
    Assert.Contains("""[node name="TargetSiteLabel" type="Label" """, tscnText)
    Assert.Contains("Farmstead", tscnText)
    Assert.Contains("""[node name="WeatherLabel" type="Label" """, tscnText)

    Assert.Contains("""[node name="RestDayButton" type="Button" """, tscnText)
    Assert.Contains("REST DAY (COLD & DARK)", tscnText)
    Assert.Contains("""[node name="LaunchRaidButton" type="Button" """, tscnText)
    Assert.Contains("LAUNCH RAID", tscnText)

    let bannerRx = Regex("""\[node name="OperationFailedBanner" type="PanelContainer"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    let bannerMatch = bannerRx.Match(tscnText)
    Assert.True(bannerMatch.Success, "Expected OperationFailedBanner PanelContainer in HideoutScreen.tscn")
    Assert.Contains("visible = false", bannerMatch.Value)
    Assert.Contains("OPERATION FAILED", tscnText)
    Assert.Contains("""[node name="NewOperationButton" type="Button" """, tscnText)
    Assert.Contains("NEW OPERATION", tscnText)

    let loadCtx, asm = loadStayBehindAssembly "StayBehindHideoutSceneTest"
    try
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)

        Assert.NotNull(sessionType.GetMethod("RestDayColdAndDark", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(sessionType.GetMethod("StartNewOperation", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(coordType.GetMethod("RestDayColdAndDark", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(coordType.GetMethod("StartNewOperation", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(controllerType.GetMethod("RestDayColdAndDark", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(controllerType.GetMethod("StartNewOperation", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(controllerType.GetMethod("LaunchRaid", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static))
    finally
        loadCtx.Unload()

[<Fact>]
let ``StepHideoutColdRest_advances_day_preserving_roster_until_day_limit_defeat_and_NewOperation_resets`` () =
    let loadCtx, asm = loadStayBehindAssembly "StayBehindHideoutRestLoopTest"
    try
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let coord = Activator.CreateInstance(coordType)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let restMethod = coordType.GetMethod("RestDayColdAndDark", BindingFlags.Public ||| BindingFlags.Instance)
        let newOpMethod = coordType.GetMethod("StartNewOperation", BindingFlags.Public ||| BindingFlags.Instance)
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)

        let dayHeaderProp = vmType.GetProperty("DayHeaderText", BindingFlags.Public ||| BindingFlags.Instance)
        let rosterRowsProp = vmType.GetProperty("RosterRows", BindingFlags.Public ||| BindingFlags.Instance)
        let firstAidProp = vmType.GetProperty("FirstAidText", BindingFlags.Public ||| BindingFlags.Instance)
        let targetSiteProp = vmType.GetProperty("TargetSiteText", BindingFlags.Public ||| BindingFlags.Instance)
        let defeatVisibleProp = vmType.GetProperty("IsDefeatBannerVisible", BindingFlags.Public ||| BindingFlags.Instance)
        let canActProp = vmType.GetProperty("CanRestOrLaunch", BindingFlags.Public ||| BindingFlags.Instance)

        let initialSnap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(1, initialSnap.Day)
        Assert.Equal(7, initialSnap.MaxDays)
        Assert.Equal(2, initialSnap.FirstAidKits)
        Assert.Equal(OperationOutcomeKind.Active, initialSnap.Outcome)
        Assert.Equal(4, initialSnap.Roster.Length)

        let initialVm = buildVmMethod.Invoke(null, [| box initialSnap |])
        Assert.Equal("DAY 1 / 7", dayHeaderProp.GetValue(initialVm) :?> string)
        Assert.Equal("FIRST AID: 2", firstAidProp.GetValue(initialVm) :?> string)
        Assert.Contains("Farmstead", targetSiteProp.GetValue(initialVm) :?> string)
        Assert.False(defeatVisibleProp.GetValue(initialVm) :?> bool)
        Assert.True(canActProp.GetValue(initialVm) :?> bool)
        let initialRows = rosterRowsProp.GetValue(initialVm) :?> string[]
        Assert.Equal(4, initialRows.Length)
        for row in initialRows do
            Assert.Contains("100/100", row)

        // Advance Day 1 -> 2 -> ... -> 7 via RestDayColdAndDark()
        for expectedDay in 2 .. 7 do
            let snap = restMethod.Invoke(coord, Array.empty) :?> OperationSnapshotDto
            Assert.Equal(expectedDay, snap.Day)
            Assert.Equal(OperationOutcomeKind.Active, snap.Outcome)
            for s in snap.Roster do
                Assert.Equal(100, s.Hp)
                Assert.Equal(100, s.RevivedCap)
                Assert.False(s.IsDead)
            let vm = buildVmMethod.Invoke(null, [| box snap |])
            Assert.Equal($"DAY {expectedDay} / 7", dayHeaderProp.GetValue(vm) :?> string)
            Assert.False(defeatVisibleProp.GetValue(vm) :?> bool)

        // Resting on Day 7 advances past MaxDays -> OperationDefeat
        let defeatSnap = restMethod.Invoke(coord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(OperationOutcomeKind.Defeat, defeatSnap.Outcome)
        Assert.True(defeatSnap.Day > defeatSnap.MaxDays)
        let defeatVm = buildVmMethod.Invoke(null, [| box defeatSnap |])
        Assert.True(defeatVisibleProp.GetValue(defeatVm) :?> bool)
        Assert.False(canActProp.GetValue(defeatVm) :?> bool)

        // StartNewOperation resets back to DAY 1 / 7 with four 100/100 HP soldiers
        let resetSnap = newOpMethod.Invoke(coord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(1, resetSnap.Day)
        Assert.Equal(7, resetSnap.MaxDays)
        Assert.Equal(2, resetSnap.FirstAidKits)
        Assert.Equal(OperationOutcomeKind.Active, resetSnap.Outcome)
        Assert.Equal(4, resetSnap.Roster.Length)
        for s in resetSnap.Roster do
            Assert.Equal(100, s.Hp)
            Assert.Equal(100, s.RevivedCap)
            Assert.False(s.IsDead)

        let resetVm = buildVmMethod.Invoke(null, [| box resetSnap |])
        Assert.Equal("DAY 1 / 7", dayHeaderProp.GetValue(resetVm) :?> string)
        Assert.False(defeatVisibleProp.GetValue(resetVm) :?> bool)
        Assert.True(canActProp.GetValue(resetVm) :?> bool)
    finally
        loadCtx.Unload()

[<Fact>]
let ``ISS_11_OperationSession_uses_OperationOutcomeKind_and_QueueRaid_rejects_non_active_outcomes`` () =
    let repoRoot = findRepoRoot ()
    let sessionPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "CoreBridge", "OperationSession.cs")
    let sessionText = File.ReadAllText(sessionPath)

    Assert.DoesNotContain("OperationOutcome.", sessionText)
    Assert.DoesNotContain(".OperationActive", sessionText)
    Assert.Contains("OperationOutcomeKind.Active", sessionText)

    let loadCtx, asm = loadStayBehindAssembly "StayBehindIss11OperationSessionTest"
    try
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let ctor = coordType.GetConstructor([| typeof<OperationState> |])
        Assert.NotNull(ctor)

        let queueMethod = coordType.GetMethod("QueueRaid", Type.EmptyTypes)
        let consumeMethod = coordType.GetMethod("ConsumePendingRaid", Type.EmptyTypes)
        let restMethod = coordType.GetMethod("RestDayColdAndDark", Type.EmptyTypes)
        let newOpMethod = coordType.GetMethod("StartNewOperation", Type.EmptyTypes)
        let isActiveProp = coordType.GetProperty("IsOperationActive", BindingFlags.Public ||| BindingFlags.Instance)
        let hasPendingProp = coordType.GetProperty("HasPendingRaid", BindingFlags.Public ||| BindingFlags.Instance)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)

        let baseOp = Interop.CreateNewOperation()

        // 1. Active operation allows QueueRaid
        let activeCoord = ctor.Invoke([| box baseOp |])
        Assert.Equal(OperationOutcomeKind.Active, (currentSnapProp.GetValue(activeCoord) :?> OperationSnapshotDto).Outcome)
        Assert.True(isActiveProp.GetValue(activeCoord) :?> bool)
        let queued = queueMethod.Invoke(activeCoord, Array.empty)
        Assert.NotNull(queued)
        Assert.True(hasPendingProp.GetValue(activeCoord) :?> bool)
        Assert.NotNull(consumeMethod.Invoke(activeCoord, Array.empty))

        // Transitioning active -> defeat via RestDayColdAndDark keeps CurrentSnapshot fresh and blocks QueueRaid
        for _ in 1 .. baseOp.MaxDays do
            restMethod.Invoke(activeCoord, Array.empty) |> ignore
        Assert.Equal(OperationOutcomeKind.Defeat, (currentSnapProp.GetValue(activeCoord) :?> OperationSnapshotDto).Outcome)
        Assert.False(isActiveProp.GetValue(activeCoord) :?> bool)
        Assert.Null(queueMethod.Invoke(activeCoord, Array.empty))
        Assert.False(hasPendingProp.GetValue(activeCoord) :?> bool)

        // StartNewOperation restores Active and allows QueueRaid again
        let resetSnap = newOpMethod.Invoke(activeCoord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(OperationOutcomeKind.Active, resetSnap.Outcome)
        Assert.NotNull(queueMethod.Invoke(activeCoord, Array.empty))

        // 2. Defeat operation refuses QueueRaid
        let defeatCoord = ctor.Invoke([| box { baseOp with Outcome = OperationOutcome.OperationDefeat } |])
        Assert.Equal(OperationOutcomeKind.Defeat, (currentSnapProp.GetValue(defeatCoord) :?> OperationSnapshotDto).Outcome)
        Assert.False(isActiveProp.GetValue(defeatCoord) :?> bool)
        Assert.Null(queueMethod.Invoke(defeatCoord, Array.empty))
        Assert.False(hasPendingProp.GetValue(defeatCoord) :?> bool)

        // 3. Victory operation refuses QueueRaid
        let victoryCoord = ctor.Invoke([| box { baseOp with Outcome = OperationOutcome.OperationVictory } |])
        Assert.Equal(OperationOutcomeKind.Victory, (currentSnapProp.GetValue(victoryCoord) :?> OperationSnapshotDto).Outcome)
        Assert.False(isActiveProp.GetValue(victoryCoord) :?> bool)
        Assert.Null(queueMethod.Invoke(victoryCoord, Array.empty))
        Assert.False(hasPendingProp.GetValue(victoryCoord) :?> bool)
    finally
        loadCtx.Unload()

[<Fact>]
let ``ISS_12_OperationSession_owns_scene_transitions_and_HideoutScreenController_delegates_LaunchRaid`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let controllerPath = Path.Combine(gameDir, "Scripts", "Presentation", "HideoutScreenController.cs")
    let formattingPath = Path.Combine(gameDir, "Scripts", "Presentation", "HideoutScreenController.Formatting.cs")
    let hudPath = Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs")
    let sessionPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.cs")

    let controllerText = File.ReadAllText(controllerPath)
    let formattingText = File.ReadAllText(formattingPath)
    let hudText = File.ReadAllText(hudPath)
    let sessionText = File.ReadAllText(sessionPath)

    // HideoutScreenController & TacticalHud must not hardcode raid scene paths or call ChangeSceneToFile directly
    for pathLabel, text in [ "HideoutScreenController.cs", controllerText; "HideoutScreenController.Formatting.cs", formattingText ] do
        Assert.DoesNotContain("ChangeSceneToFile", text)
        Assert.DoesNotContain("FarmsteadScenePath", text)
        Assert.DoesNotContain("RoadsideRelayScenePath", text)
        Assert.DoesNotContain("res://Scenes/", text)

    Assert.Contains(".LaunchRaid()", controllerText)
    Assert.DoesNotContain("ChangeSceneToFile", hudText)
    Assert.Contains(".ReturnToHideout()", hudText)

    Assert.Contains("ChangeSceneToFile", sessionText)
    Assert.Contains("FarmsteadScenePath", sessionText)
    Assert.Contains("RoadsideRelayScenePath", sessionText)
    Assert.Contains("HideoutScenePath", sessionText)

    let loadCtx, asm = loadStayBehindAssembly "StayBehindIss12SceneRoutingTest"
    try
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)

        Assert.NotNull(sessionType.GetMethod("LaunchRaid", BindingFlags.Public ||| BindingFlags.Instance, null, Type.EmptyTypes, null))
        Assert.NotNull(sessionType.GetMethod("ReturnToHideout", BindingFlags.Public ||| BindingFlags.Instance, null, Type.EmptyTypes, null))
        Assert.NotNull(sessionType.GetMethod("ResolveTargetRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance, null, Type.EmptyTypes, null))

        let expectedHideoutPath = "res://Scenes/Ui/HideoutScreen.tscn"
        let expectedFarmsteadPath = "res://Scenes/Maps/FarmsteadSlice1.tscn"
        let expectedRelayPath = "res://Scenes/Maps/RoadsideRelay.tscn"

        for targetType in [ coordType; sessionType ] do
            Assert.Equal(expectedHideoutPath, targetType.GetField("HideoutScenePath", BindingFlags.Public ||| BindingFlags.Static).GetValue(null) :?> string)
            Assert.Equal(expectedFarmsteadPath, targetType.GetField("FarmsteadScenePath", BindingFlags.Public ||| BindingFlags.Static).GetValue(null) :?> string)
            Assert.Equal(expectedRelayPath, targetType.GetField("RoadsideRelayScenePath", BindingFlags.Public ||| BindingFlags.Static).GetValue(null) :?> string)

            let resolveBySite = targetType.GetMethod("ResolveRaidScenePath", BindingFlags.Public ||| BindingFlags.Static, null, [| typeof<RaidSiteKind> |], null)
            Assert.NotNull(resolveBySite)
            Assert.Equal(expectedFarmsteadPath, resolveBySite.Invoke(null, [| box RaidSiteKind.Farmstead |]) :?> string)
            Assert.Equal(expectedRelayPath, resolveBySite.Invoke(null, [| box RaidSiteKind.RoadsideRelay |]) :?> string)

            let resolveBySnapshot = targetType.GetMethod("ResolveRaidScenePathForSnapshot", BindingFlags.Public ||| BindingFlags.Static, null, [| typeof<OperationSnapshotDto> |], null)
            Assert.NotNull(resolveBySnapshot)
            Assert.Equal(expectedFarmsteadPath, resolveBySnapshot.Invoke(null, [| null |]) :?> string)

            let farmSnap = Interop.ToOperationSnapshot(Interop.CreateNewOperation())
            let relaySnap = Interop.ToOperationSnapshot(Operation.selectTargetSite RoadsideRelay (Operation.createNew ()))
            Assert.Equal(expectedFarmsteadPath, resolveBySnapshot.Invoke(null, [| box farmSnap |]) :?> string)
            Assert.Equal(expectedRelayPath, resolveBySnapshot.Invoke(null, [| box relaySnap |]) :?> string)

        // Pure C# coordinator TryQueueRaidScenePath queues raid and resolves active target scene path
        let ctor = coordType.GetConstructor([| typeof<OperationState> |])
        let baseOp = Interop.CreateNewOperation()
        let coord = ctor.Invoke([| box baseOp |])

        let resolveTargetMethod = coordType.GetMethod("ResolveTargetRaidScenePath", Type.EmptyTypes)
        let tryQueueSceneMethod = coordType.GetMethod("TryQueueRaidScenePath", Type.EmptyTypes)
        let selectSiteMethod = coordType.GetMethod("SelectTargetSite", [| typeof<RaidSiteKind> |])
        let consumeMethod = coordType.GetMethod("ConsumePendingRaid", Type.EmptyTypes)
        let hasPendingProp = coordType.GetProperty("HasPendingRaid", BindingFlags.Public ||| BindingFlags.Instance)

        Assert.Equal(expectedFarmsteadPath, resolveTargetMethod.Invoke(coord, Array.empty) :?> string)
        Assert.Equal(expectedFarmsteadPath, tryQueueSceneMethod.Invoke(coord, Array.empty) :?> string)
        Assert.True(hasPendingProp.GetValue(coord) :?> bool)
        Assert.NotNull(consumeMethod.Invoke(coord, Array.empty))
        Assert.False(hasPendingProp.GetValue(coord) :?> bool)

        ignore (selectSiteMethod.Invoke(coord, [| box RaidSiteKind.RoadsideRelay |]))
        Assert.Equal(expectedRelayPath, resolveTargetMethod.Invoke(coord, Array.empty) :?> string)
        Assert.Equal(expectedRelayPath, tryQueueSceneMethod.Invoke(coord, Array.empty) :?> string)
        Assert.True(hasPendingProp.GetValue(coord) :?> bool)
        Assert.NotNull(consumeMethod.Invoke(coord, Array.empty))

        // Inactive operations refuse raid launch scene transitions without queueing a raid
        let defeatCoord = ctor.Invoke([| box { baseOp with Outcome = OperationOutcome.OperationDefeat } |])
        Assert.Null(tryQueueSceneMethod.Invoke(defeatCoord, Array.empty))
        Assert.False(hasPendingProp.GetValue(defeatCoord) :?> bool)
    finally
        loadCtx.Unload()
