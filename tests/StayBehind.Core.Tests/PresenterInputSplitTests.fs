module StayBehind.Core.Tests.PresenterInputSplitTests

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

    let loadCtx = AssemblyLoadContext("StayBehindPresenterInputSplitTest", isCollectible = true)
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
let ``ActorPresenter_CommandController_TacticalHud_and_HideoutScreenController_partial_files_stay_under_750_lines_and_preserve_reflection_and_source_contracts`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let presentationDir = Path.Combine(gameDir, "Scripts", "Presentation")
    let inputDir = Path.Combine(gameDir, "Scripts", "Input")

    let expectedActorFiles =
        [ "ActorPresenter.cs"
          "ActorPresenter.PatrolAndProps.cs"
          "ActorPresenter.RigAndTracers.cs" ]
        |> List.map (fun name -> Path.Combine(presentationDir, name))

    let expectedCommandFiles =
        [ "CommandController.cs"
          "CommandController.RaycastAndSelection.cs"
          "CommandController.Extraction.cs" ]
        |> List.map (fun name -> Path.Combine(inputDir, name))

    let expectedHudFiles =
        [ "TacticalHud.cs"
          "TacticalHud.BannersAndWiring.cs"
          "TacticalHud.Panels.cs"
          "TacticalHud.Formatting.cs" ]
        |> List.map (fun name -> Path.Combine(presentationDir, name))

    let expectedHideoutFiles =
        [ "HideoutScreenController.cs"
          "HideoutScreenController.Bindings.cs"
          "HideoutScreenController.Formatting.cs" ]
        |> List.map (fun name -> Path.Combine(presentationDir, name))

    for file in expectedActorFiles @ expectedCommandFiles @ expectedHudFiles @ expectedHideoutFiles do
        Assert.True(File.Exists(file), $"Expected partial file at {file}")

    let discoveredActorFiles = Directory.GetFiles(presentationDir, "ActorPresenter*.cs")
    let discoveredCommandFiles = Directory.GetFiles(inputDir, "CommandController*.cs")
    let discoveredHudFiles = Directory.GetFiles(presentationDir, "TacticalHud*.cs")
    let discoveredHideoutFiles = Directory.GetFiles(presentationDir, "HideoutScreenController*.cs")

    for file in Array.concat [| discoveredActorFiles; discoveredCommandFiles; discoveredHudFiles; discoveredHideoutFiles |] do
        let lineCount = File.ReadAllLines(file).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetFileName(file)} to be strictly < 750 lines, found {lineCount}")
        let content = File.ReadAllText(file)
        Assert.False(content.Contains("BoxMesh"), $"BoxMesh forbidden in {Path.GetFileName(file)}")

    for file in Array.append discoveredHudFiles discoveredHideoutFiles do
        let content = File.ReadAllText(file)
        Assert.False(content.Contains("ChangeSceneToFile"), $"ChangeSceneToFile forbidden in {Path.GetFileName(file)}")
        Assert.False(content.Contains("res://Scenes/"), $"res://Scenes/ forbidden in {Path.GetFileName(file)}")
        Assert.False(content.Contains("FarmsteadScenePath"), $"FarmsteadScenePath forbidden in {Path.GetFileName(file)}")
        Assert.False(content.Contains("RoadsideRelayScenePath"), $"RoadsideRelayScenePath forbidden in {Path.GetFileName(file)}")

    let hideoutTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "HideoutScreen.tscn"))
    let hudTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
    let farmsteadTscn = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Maps", "FarmsteadSlice1.tscn"))
    Assert.Contains("res://Scripts/Presentation/HideoutScreenController.cs", hideoutTscn)
    Assert.Contains("res://Scripts/Presentation/TacticalHud.cs", hudTscn)
    Assert.Contains("res://Scripts/Presentation/ActorPresenter.cs", farmsteadTscn)
    Assert.Contains("res://Scripts/Input/CommandController.cs", farmsteadTscn)

    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    withStayBehindAssembly (fun _ asm ->
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let cmdType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let hideoutType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)

        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        for name in
            [ "FormatPatrolStatusSuffix"
              "ShouldCampfireBeVisible"
              "FormatBergenStashText"
              "ShouldHighlightPatrolDownedTorso"
              "IsPatrolTorsoBoneName"
              "ComputeMoveSpeedScale"
              "ResolveTargetAnimState"
              "ComputeRigOffsetY"
              "ShouldShowHealthBar"
              "ComputeHealthBarFillRatio"
              "ComputeTracerSegment"
              "ComputeTracerDuration" ] do
            Assert.NotNull(actorType.GetMethod(name, publicStatic))

        for name in
            [ "Present"
              "SetSelectedSoldier"
              "GetSoldierNode"
              "GetPatrolNode"
              "GetActorAnimState"
              "GetActorMoveSpeedScale"
              "GetBergenStashNode"
              "GetDroneNode"
              "GetCampfireNode" ] do
            Assert.NotNull(actorType.GetMethod(name, publicInstance))

        for name in
            [ "NextStanceForCycle"
              "TryResolveToggleProne"
              "CanTriggerRetreatSquad"
              "TryResolveLeftClickSelection"
              "ResolveRightClickHit"
              "TryResolveRightClickCommand"
              "CanInteractWithLootNode"
              "CanTriggerRetreatSquadForSnapshot"
              "TryResolveBaseEntranceRightClick"
              "TryResolveBergenCacheRightClick" ] do
            Assert.NotNull(cmdType.GetMethod(name, publicStatic))

        for name in
            [ "SelectSoldier"
              "ClearSelection"
              "HandleToggleDroneControl"
              "HandleCycleWeather"
              "HandleCyclePatrolGoal"
              "HandleRetrieveBergens"
              "HandleGroundDrone"
              "HandleToggleStance"
              "HandleToggleProne"
              "HandleSetSquadRoe"
              "HandleToggleSprint"
              "HandleCacheBergens"
              "HandleExtractSquad"
              "HandleRetreatSquad"
              "HandleLeftClickAt"
              "HandleRightClickAt" ] do
            Assert.NotNull(cmdType.GetMethod(name, publicInstance))

        for name in
            [ "ShouldShowReturnToHideoutButton"
              "ShouldShowReturnToHideoutButtonForOperation"
              "FormatRetreatSummaryText"
              "FormatScatterSummaryText"
              "FormatQrfStatusText"
              "ShouldShowQrfCountdownBanner"
              "IsQrfCountdownCritical"
              "FormatQrfCountdownHeaderText"
              "FormatQrfCountdownClockText"
              "ComputeQrfCountdownProgressPercent"
              "FormatPatrolStatusText"
              "FormatRelayObjectiveText"
              "FormatCalibreLabel"
              "FormatAmmoReadout"
              "FormatSelectedAmmoText"
              "FormatSupplyKindLabel"
              "FormatSupplyBundleSummary"
              "FormatStashLootText"
              "FormatPocketLootText"
              "FormatBergenLootText"
              "FormatSquadBergenStatusText"
              "FormatSelectedBergenStatusText"
              "FormatSquadExtractionStatusText"
              "FormatVictoryExtractionSummaryText"
              "FormatRoeStatusText"
              "FormatPatrolGoalTag"
              "FormatSoldierStanceTag"
              "FormatSoldierStanceLabel"
              "FormatBergenStatusText"
              "FormatSearchProgressText" ] do
            Assert.NotNull(hudType.GetMethod(name, publicStatic))

        for name in [ "ReturnToHideout"; "GetSquadRosterRowText" ] do
            Assert.NotNull(hudType.GetMethod(name, publicInstance))

        for name in
            [ "ResolveRaidScenePath"
              "FormatDayHeaderText"
              "FormatRosterRowText"
              "FormatCalibreButtonText"
              "CanToggleSoldierCalibre"
              "FormatStockpileSummaryText"
              "FormatDemolitionStatusText"
              "FormatSiteLootIntelText"
              "FormatFirstAidText"
              "FormatTargetSiteText"
              "FormatParishAlertText"
              "FormatHideoutCompromiseText"
              "FormatPatrolForecastText"
              "FormatQrfForecastText"
              "FormatPatrolGoalLabel"
              "FormatTreatButtonText"
              "FormatDroneChargeText"
              "FormatSoldierReadinessText"
              "FormatRelocationCarryText"
              "FormatSignaturePreviewText"
              "BuildViewModel"
              "BuildDayPlanViewModel" ] do
            Assert.NotNull(hideoutType.GetMethod(name, publicStatic))

        for name in
            [ "RestDayColdAndDark"
              "SetCookHotMeal"
              "SetDryKit"
              "SetChargeDrone"
              "SetRadioMode"
              "ExecuteDayPlan"
              "RelocateHideout"
              "StartNewOperation"
              "ToggleSoldierCalibre"
              "SelectTargetSite"
              "CycleTargetSite"
              "LaunchRaid" ] do
            Assert.NotNull(hideoutType.GetMethod(name, publicInstance)))
