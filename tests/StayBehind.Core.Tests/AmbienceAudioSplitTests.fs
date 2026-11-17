module StayBehind.Core.Tests.AmbienceAudioSplitTests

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

    let loadCtx = AssemblyLoadContext("StayBehindAmbienceAudioSplitTest", isCollectible = true)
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
let ``AmbienceAndUiAudioPresenter_partial_files_and_all_repo_source_files_stay_under_750_lines_preserving_audio_contracts`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let scriptsDir = Path.Combine(gameDir, "Scripts")
    let presentationDir = Path.Combine(scriptsDir, "Presentation")

    // AC-1: AmbienceAndUiAudioPresenter split into 3 partial files, each strictly < 750 lines
    let expectedFiles =
        [ "AmbienceAndUiAudioPresenter.cs"
          "AmbienceAndUiAudioPresenter.SquadMovement.cs"
          "AmbienceAndUiAudioPresenter.DroneAndUi.cs" ]
        |> List.map (fun name -> Path.Combine(presentationDir, name))

    for file in expectedFiles do
        Assert.True(File.Exists(file), $"Expected AmbienceAndUiAudioPresenter partial file at {file}")

    let discovered = Directory.GetFiles(presentationDir, "AmbienceAndUiAudioPresenter*.cs")
    Assert.Equal(3, discovered.Length)
    for file in discovered do
        let lineCount = File.ReadAllLines(file).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetFileName(file)} strictly < 750 lines, found {lineCount}")
        let text = File.ReadAllText(file)
        Assert.DoesNotContain("BoxMesh", text)

    // AC-2: Every .fs file in src/StayBehind.Core/ and every .cs file recursively under src/StayBehind/Scripts/ < 750 lines
    let coreFsFiles = Directory.GetFiles(coreDir, "*.fs", SearchOption.TopDirectoryOnly)
    Assert.NotEmpty(coreFsFiles)
    for fsFile in coreFsFiles do
        let lineCount = File.ReadAllLines(fsFile).Length
        Assert.True(lineCount < 750, $"Expected {Path.GetFileName(fsFile)} strictly < 750 lines, found {lineCount}")

    let scriptCsFiles = Directory.GetFiles(scriptsDir, "*.cs", SearchOption.AllDirectories)
    Assert.NotEmpty(scriptCsFiles)
    for csFile in scriptCsFiles do
        let lineCount = File.ReadAllLines(csFile).Length
        let relPath = Path.GetRelativePath(scriptsDir, csFile)
        Assert.True(lineCount < 750, $"Expected {relPath} strictly < 750 lines, found {lineCount}")

    // AC-3: .tscn script bindings and zero BoxMesh + PlayerCommandKind = 16 invariant
    for sceneRelPath in
        [ Path.Combine("Scenes", "Maps", "FarmsteadSlice1.tscn")
          Path.Combine("Scenes", "Maps", "RoadsideRelay.tscn")
          Path.Combine("Scenes", "Maps", "RaidHost.tscn") ] do
        let tscnText = File.ReadAllText(Path.Combine(gameDir, sceneRelPath))
        Assert.Contains("res://Scripts/Presentation/AmbienceAndUiAudioPresenter.cs", tscnText)
        Assert.DoesNotContain("BoxMesh", tscnText)

    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    // AC-3: Compiled StayBehind.dll reflection contracts without AmbiguousMatchException
    withStayBehindAssembly (fun _ asm ->
        let presenterType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)
        Assert.NotNull(asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+DroneAudioTrackerState", throwOnError = true))
        Assert.NotNull(asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+DroneAudioEvaluation", throwOnError = true))
        Assert.NotNull(asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+SquadMovementTrackerState", throwOnError = true))
        Assert.NotNull(asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+SquadMovementCue", throwOnError = true))

        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        for methodName in
            [ "ResolveWeatherAmbienceCueKey"
              "ResolveWeatherAmbienceVolumeDb"
              "ResolveCommandUiCueKey"
              "ResolveUiCueKeyForCommand"
              "ResolveSelectionUiCueKey"
              "ResolvePauseUiCueKey"
              "ComputeInitialMovementPhase"
              "ResolveSquadMovementIntervalSeconds"
              "ResolveSquadMovementVolumeDb"
              "EvaluateSquadMovementCues"
              "EvaluateDroneAudioState" ] do
            Assert.NotNull(presenterType.GetMethod(methodName, publicStatic))

        for methodName in [ "GetPlayedCueHistory"; "_Ready"; "_Process"; "_ExitTree" ] do
            Assert.NotNull(presenterType.GetMethod(methodName, publicInstance))

        for propName in
            [ "ActiveWeatherCueKey"
              "IsWeatherAmbiencePlaying"
              "ActiveSquadMovement3DPlayerCount"
              "SquadMovementPlayers"
              "UiSfxPlayers"
              "AreWorldStreamsPaused"
              "PlayedCueHistory"
              "WeatherPlayer"
              "DroneRotorPlayer"
              "DroneTransitionPlayer"
              "IsDroneRotorPlaying" ] do
            Assert.NotNull(presenterType.GetProperty(propName, publicInstance))

        let snap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        let resolveWeather = presenterType.GetMethod("ResolveWeatherAmbienceCueKey", publicStatic)
        Assert.Equal("", resolveWeather.Invoke(null, [| box snap |]) :?> string)
        let resolveCmd = presenterType.GetMethod("ResolveCommandUiCueKey", publicStatic)
        Assert.Equal("sfx_ui_order_move", resolveCmd.Invoke(null, [| box (PlayerCommandDto.Move("soldier-1", Vec3.create 1.0f 0.0f 2.0f)) |]) :?> string)
    )
