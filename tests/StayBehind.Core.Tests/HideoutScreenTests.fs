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
