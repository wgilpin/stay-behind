module StayBehind.Core.Tests.AmbienceAndUiSfxTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Security.Cryptography
open System.Text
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

let private sha256Hex (filePath: string) =
    use sha = SHA256.Create()
    use stream = File.OpenRead(filePath)
    let hash = sha.ComputeHash(stream)
    BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant()

let private assertValidPcm16NonSilentWav (minDurationSec: float) (maxDurationSec: float) (wavPath: string) =
    Assert.True(File.Exists(wavPath), $"Missing WAV file: {wavPath}")
    let bytes = File.ReadAllBytes(wavPath)
    Assert.True(bytes.Length >= 44, $"WAV file too short for RIFF/WAVE header: {wavPath}")

    use ms = new MemoryStream(bytes)
    use br = new BinaryReader(ms)
    let riff = Encoding.ASCII.GetString(br.ReadBytes(4))
    Assert.Equal("RIFF", riff)
    let _fileSize = br.ReadUInt32()
    let wave = Encoding.ASCII.GetString(br.ReadBytes(4))
    Assert.Equal("WAVE", wave)

    let mutable channels = 0us
    let mutable sampleRate = 0u
    let mutable bitsPerSample = 0us
    let mutable foundFmt = false
    let mutable dataBytes : byte[] = Array.empty
    let mutable foundData = false

    while ms.Position + 8L <= ms.Length do
        let chunkId = Encoding.ASCII.GetString(br.ReadBytes(4))
        let chunkSize = br.ReadInt32()
        Assert.True(chunkSize >= 0 && ms.Position + int64 chunkSize <= ms.Length, $"Invalid chunk size in {wavPath}")

        if chunkId = "fmt " then
            let audioFormat = br.ReadUInt16()
            Assert.Equal(1us, audioFormat)
            channels <- br.ReadUInt16()
            Assert.True(channels = 1us || channels = 2us, $"Expected mono or stereo in {wavPath}, got {channels}")
            sampleRate <- br.ReadUInt32()
            Assert.True(sampleRate >= 22050u, $"Expected sample rate >= 22050 in {wavPath}, got {sampleRate}")
            let _byteRate = br.ReadUInt32()
            let _blockAlign = br.ReadUInt16()
            bitsPerSample <- br.ReadUInt16()
            Assert.Equal(16us, bitsPerSample)
            let remaining = chunkSize - 16
            if remaining > 0 then
                br.ReadBytes(remaining) |> ignore
            foundFmt <- true
        elif chunkId = "data" then
            dataBytes <- br.ReadBytes(chunkSize)
            foundData <- true
        else
            br.ReadBytes(chunkSize) |> ignore

        if chunkSize % 2 = 1 && ms.Position < ms.Length then
            br.ReadByte() |> ignore

    Assert.True(foundFmt, $"Missing 'fmt ' chunk in {wavPath}")
    Assert.True(foundData, $"Missing 'data' chunk in {wavPath}")
    Assert.True(dataBytes.Length > 0, $"Empty 'data' chunk in {wavPath}")

    let sampleCount = dataBytes.Length / 2
    let frameCount = sampleCount / int channels
    let durationSec = float frameCount / float sampleRate
    Assert.True(
        durationSec >= minDurationSec && durationSec <= maxDurationSec,
        $"Unexpected WAV duration {durationSec:F3}s (expected [{minDurationSec:F2}s, {maxDurationSec:F2}s]) in {wavPath}")

    let mutable maxAbs = 0.0
    let mutable sumSq = 0.0
    for i in 0 .. sampleCount - 1 do
        let sample = BitConverter.ToInt16(dataBytes, i * 2)
        let norm = abs (float sample) / 32768.0
        if norm > maxAbs then maxAbs <- norm
        sumSq <- sumSq + norm * norm

    let rms = sqrt (sumSq / float sampleCount)
    Assert.True(maxAbs >= 0.05, $"WAV peak amplitude too low ({maxAbs:F4}) in {wavPath}")
    Assert.True(rms >= 0.005, $"WAV RMS too low ({rms:F4}) in {wavPath}")

[<Fact>]
let ``StayBehind_Core_and_Interop_remain_unmodified_in_Phase_10`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")

    let expectedDigests =
        Map.ofList
            [ "Ai.fs", "d458e8cafbb6c892accdc6e8f84f238629b20f2fb29592d72707a83e50fbd55b"
              "Combat.fs", "6de829813908ee75bece7f968c9635ab195e498daf1a8e75ce6c98a5e50e069a"
              "Domain.fs", "860d12020effdb82b1eee22f45c0e858f21af9af67a4f505abf2a466bacf321a"
              "Interop.fs", "40d67c6073539b263baf64b1cb45907fd76f9c6d7a1aa535a24c294f2d3e681a"
              "Primitives.fs", "9f566292cdeeb50d692be932ae12e9407f03fffea176c458e0ac87b00670d940"
              "Readiness.fs", "12cfc71e9202b8cb4f84010afea25c9f51fb08541deb596247044950deec5764"
              "Simulation.fs", "0e0731781c16c0051b03c43e56bc108f9d779cf9e7a0a57700d56168593be079"
              "Weather.fs", "48d0b9aac7817cf54aaa8e52993021eef7711402d76b85dd58efaef4641a1499"
              "StayBehind.Core.fsproj", "da40b6aadbf91f1f67dd8b17f2a39cb8d095ffde82a04f3f935778d107a4d5d2" ]

    let actualFiles =
        Directory.GetFiles(coreDir)
        |> Array.filter (fun p ->
            let ext = Path.GetExtension(p)
            ext = ".fs" || ext = ".fsproj")
        |> Array.map Path.GetFileName
        |> Set.ofArray

    let expectedFiles = expectedDigests |> Map.keys |> Set.ofSeq
    Assert.Equal<Set<string>>(expectedFiles, actualFiles)

    for KeyValue(fileName, expectedHash) in expectedDigests do
        let fullPath = Path.Combine(coreDir, fileName)
        let actualHash = sha256Hex fullPath
        Assert.Equal(expectedHash, actualHash)

    let fsprojText = File.ReadAllText(Path.Combine(coreDir, "StayBehind.Core.fsproj"))
    Assert.DoesNotContain("GodotSharp", fsprojText, StringComparison.OrdinalIgnoreCase)
    Assert.DoesNotContain("Godot", fsprojText, StringComparison.OrdinalIgnoreCase)

    let coreAssembly = typeof<SimulationState>.Assembly
    let referencedNames =
        coreAssembly.GetReferencedAssemblies()
        |> Array.map (fun a -> a.Name)

    Assert.DoesNotContain(
        referencedNames,
        fun name -> not (isNull name) && name.Contains("Godot", StringComparison.OrdinalIgnoreCase))

[<Fact>]
let ``Audio_buses_weather_wav_loops_and_AmbienceAndUiAudioPresenter_wire_Clear_Rain_Fog_Snow_and_pause_sync`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // 1. AC-2: default_bus_layout.tres defines Ambience, SquadSfx, and UiSfx routed to Master alongside CombatSfx, Stings, and ThreatCues
    let busLayoutPath = Path.Combine(gameDir, "default_bus_layout.tres")
    Assert.True(File.Exists(busLayoutPath), $"Expected default_bus_layout.tres at {busLayoutPath}")
    let busText = File.ReadAllText(busLayoutPath)
    Assert.Contains("""[gd_resource type="AudioBusLayout" """, busText)
    for requiredBus in [ "CombatSfx"; "Stings"; "ThreatCues"; "Ambience"; "SquadSfx"; "UiSfx" ] do
        Assert.Contains(requiredBus, busText)
        Assert.True(
            Regex.IsMatch(busText, $"""bus/(\d+)/name\s*=\s*&"{requiredBus}"[\s\S]*?bus/\1/send\s*=\s*&"Master" """.TrimEnd()),
            $"Expected {requiredBus} bus routed to Master in default_bus_layout.tres")

    let projectGodotPath = Path.Combine(gameDir, "project.godot")
    let projectText = File.ReadAllText(projectGodotPath)
    Assert.Contains("""buses/default_bus_layout="res://default_bus_layout.tres" """.TrimEnd(), projectText)

    // 2. AC-2: Assets/Audio/amb_weather_*.wav + .wav.import + PROVENANCE.md
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    let weatherWavFiles =
        [ "amb_weather_clear.wav"
          "amb_weather_rain.wav"
          "amb_weather_fog.wav"
          "amb_weather_snow.wav" ]

    let weatherDigests =
        weatherWavFiles
        |> List.map (fun fileName ->
            let wavPath = Path.Combine(audioDir, fileName)
            assertValidPcm16NonSilentWav 2.0 8.0 wavPath
            let importPath = wavPath + ".import"
            Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
            let importText = File.ReadAllText(importPath)
            Assert.Contains("edit/loop_mode=1", importText)
            Assert.Contains(fileName, provenanceText)
            sha256Hex wavPath)

    Assert.Equal(4, weatherDigests |> List.distinct |> List.length)

    // 3. AC-2: FarmsteadSlice1.tscn mounts AmbienceAndUiAudioPresenter directly under root outside NavigationRegion3D
    let tscnPath = Path.Combine(gameDir, "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)
    Assert.DoesNotContain("BoxMesh", tscnText)
    Assert.Contains("""[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"]""", tscnText)
    Assert.Contains("res://Scripts/Presentation/AmbienceAndUiAudioPresenter.cs", tscnText)

    let listenerRx = Regex("""\[node name="AudioListener3D" type="AudioListener3D" parent="IsometricCameraRig"\]([\s\S]*?)(?=\n\[node |\z)""")
    let listenerMatch = listenerRx.Match(tscnText)
    Assert.True(listenerMatch.Success, "Expected AudioListener3D under IsometricCameraRig in FarmsteadSlice1.tscn")
    Assert.Contains("current = true", listenerMatch.Value)

    let presenterNodeRx = Regex("""\[node name="AmbienceAndUiAudioPresenter" type="Node3D" parent="\."\]([\s\S]*?)(?=\n\[node |\z)""")
    Assert.True(presenterNodeRx.Match(tscnText).Success, "Expected AmbienceAndUiAudioPresenter Node3D directly under FarmsteadSlice1 root")
    Assert.DoesNotContain("""parent="NavigationRegion3D/AmbienceAndUiAudioPresenter""", tscnText)

    let hudTscnPath = Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn")
    let hudText = File.ReadAllText(hudTscnPath)
    Assert.DoesNotContain("audio_listener_enable_3d = true", hudText)

    // 4. AC-3: AmbienceAndUiAudioPresenter.cs wiring & invariants
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "AmbienceAndUiAudioPresenter.cs")
    Assert.True(File.Exists(presenterPath), $"Expected AmbienceAndUiAudioPresenter.cs at {presenterPath}")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("StepEventsDispatched", presenterText)
    Assert.Contains("SnapshotChanged", presenterText)
    Assert.Contains("PauseChanged", presenterText)
    Assert.Contains("StreamPaused", presenterText)
    Assert.Contains("AudioStreamPlayer", presenterText)
    Assert.Contains("Ambience", presenterText)
    Assert.Contains("LoopModeEnum.Forward", presenterText)
    Assert.Contains("ActiveWeatherCueKey", presenterText)
    Assert.Contains("IsWeatherAmbiencePlaying", presenterText)
    Assert.Contains("AreWorldStreamsPaused", presenterText)
    Assert.Contains("PlayedCueHistory", presenterText)
    Assert.Contains("ResolveWeatherAmbienceCueKey", presenterText)

    // 5. AC-3: Compiled StayBehind.dll reflection against real Interop.CreateSlice1Scenario and SetWeather snapshots
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindAmbienceAndUiSfxTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)
        let resolveWeatherMethod = presenterType.GetMethod("ResolveWeatherAmbienceCueKey", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveWeatherMethod)

        Assert.NotNull(presenterType.GetProperty("ActiveWeatherCueKey"))
        Assert.NotNull(presenterType.GetProperty("IsWeatherAmbiencePlaying"))
        Assert.NotNull(presenterType.GetProperty("AreWorldStreamsPaused"))
        Assert.NotNull(presenterType.GetProperty("PlayedCueHistory"))

        let resolveWeather (snap: SimulationSnapshotDto) =
            resolveWeatherMethod.Invoke(null, [| box snap |]) :?> string

        let baseState = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
        let clearSnap = Interop.ToSnapshot(baseState)
        Assert.Equal(WeatherCondition.Clear, clearSnap.Weather)
        Assert.Equal(MissionOutcomeKind.InProgress, clearSnap.Outcome)
        Assert.Equal("amb_weather_clear", resolveWeather clearSnap)

        let rainSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Rain) |]
        Assert.Equal(WeatherCondition.Rain, rainSnap.Weather)
        Assert.Equal("amb_weather_rain", resolveWeather rainSnap)

        let fogSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Fog) |]
        Assert.Equal(WeatherCondition.Fog, fogSnap.Weather)
        Assert.Equal("amb_weather_fog", resolveWeather fogSnap)

        let snowSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Snow) |]
        Assert.Equal(WeatherCondition.Snow, snowSnap.Weather)
        Assert.Equal("amb_weather_snow", resolveWeather snowSnap)

        let cycleClearSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Clear) |]
        Assert.Equal("amb_weather_clear", resolveWeather cycleClearSnap)

        let withOutcome (outcome: MissionOutcomeKind) (snap: SimulationSnapshotDto) =
            SimulationSnapshotDto(
                snap.ElapsedSeconds,
                snap.Soldiers,
                snap.Patrol,
                snap.IsPatrolRouted,
                outcome,
                snap.PatrolRetreatExit,
                snap.HasBergenCache,
                snap.BergenCachePosition,
                snap.FirstAidKits,
                snap.ExtractedSoldierIds,
                snap.LostSoldierIds,
                snap.Drone,
                snap.Weather,
                snap.EffectiveSightRange,
                snap.Roe,
                snap.PatrolGoal,
                snap.HasCampfire,
                snap.CampfirePosition,
                snap.PatrolFallbackState)

        Assert.Equal("", resolveWeather (withOutcome MissionOutcomeKind.Victory clearSnap))
        Assert.Equal("", resolveWeather (withOutcome MissionOutcomeKind.Defeat rainSnap))
    finally
        loadCtx.Unload()
