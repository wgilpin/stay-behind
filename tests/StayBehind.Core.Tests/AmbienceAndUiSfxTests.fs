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

    // Slice 2A extends StayBehind.Core (Domain.fs, Simulation.fs, Interop.fs, etc.), so the Slice 1 Phase 10
    // source-hash freeze is retired while the ADR 0001 Godot-free Core boundary remains enforced below.
    let fsFiles =
        Directory.GetFiles(coreDir, "*.fs")
    Assert.NotEmpty(fsFiles)
    for fsFile in fsFiles do
        let source = File.ReadAllText(fsFile)
        Assert.DoesNotContain("open Godot", source, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("GodotSharp", source, StringComparison.OrdinalIgnoreCase)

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
        [ "amb_weather_rain.wav"
          "amb_weather_fog.wav"
          "amb_weather_snow.wav" ]

    Assert.False(File.Exists(Path.Combine(audioDir, "amb_weather_clear.wav")), "Clear weather should stay silent with no loop asset")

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

    Assert.Equal(3, weatherDigests |> List.distinct |> List.length)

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
        Assert.Equal("", resolveWeather clearSnap)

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
        Assert.Equal("", resolveWeather cycleClearSnap)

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

[<Fact>]
let ``AmbienceAndUiAudioPresenter_emits_staggered_onscreen_3D_squad_movement_matched_to_stance_sprint_bergen_and_limp`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    // 1. AC-1: 8 distinct non-silent 16-bit PCM movement .wav files + .wav.import + PROVENANCE.md
    let movementFiles =
        [ "sfx_squad_footstep_1.wav"
          "sfx_squad_footstep_2.wav"
          "sfx_squad_footstep_3.wav"
          "sfx_squad_crouch_step_1.wav"
          "sfx_squad_crouch_step_2.wav"
          "sfx_squad_crawl_1.wav"
          "sfx_squad_crawl_2.wav"
          "sfx_squad_limp_scuff.wav" ]

    let wavDigests =
        movementFiles
        |> List.map (fun fileName ->
            let wavPath = Path.Combine(audioDir, fileName)
            assertValidPcm16NonSilentWav 0.08 0.75 wavPath
            let importPath = wavPath + ".import"
            Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
            let importText = File.ReadAllText(importPath)
            Assert.Contains("edit/loop_mode=0", importText)
            Assert.Contains(fileName, provenanceText)
            sha256Hex wavPath)

    Assert.Equal(8, wavDigests |> List.distinct |> List.length)

    // 2. AC-2 / AC-3: AmbienceAndUiAudioPresenter.cs source invariants
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "AmbienceAndUiAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("SquadSfx", presenterText)
    Assert.Contains("AudioStreamPlayer3D", presenterText)
    Assert.Contains("InverseDistance", presenterText)
    Assert.Contains("SquadMovementUnitSize", presenterText)
    Assert.Contains("SquadMovementMaxDistance", presenterText)
    Assert.Contains("SquadMovementPoolSize", presenterText)
    Assert.Contains("ActiveSquadMovement3DPlayerCount", presenterText)
    Assert.Contains("SquadMovementPlayers", presenterText)
    Assert.Contains("SquadMovementTrackerState", presenterText)
    Assert.Contains("SquadMovementCue", presenterText)
    Assert.Contains("EvaluateSquadMovementCues", presenterText)
    Assert.Contains("ComputeInitialMovementPhase", presenterText)
    Assert.Contains("ResolveSquadMovementIntervalSeconds", presenterText)
    Assert.Contains("ResolveSquadMovementVolumeDb", presenterText)
    for key in [ "sfx_squad_footstep_1"; "sfx_squad_footstep_2"; "sfx_squad_footstep_3"
                 "sfx_squad_crouch_step_1"; "sfx_squad_crouch_step_2"
                 "sfx_squad_crawl_1"; "sfx_squad_crawl_2"; "sfx_squad_limp_scuff" ] do
        Assert.Contains(key, presenterText)

    // 3. AC-2 / AC-3: Compiled StayBehind.dll reflection against real Interop snapshots
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindSquadMovementSfxTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)
        let trackerType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+SquadMovementTrackerState", throwOnError = true)
        let cueType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+SquadMovementCue", throwOnError = true)

        let computePhaseMethod = presenterType.GetMethod("ComputeInitialMovementPhase", BindingFlags.Public ||| BindingFlags.Static)
        let resolveIntervalMethod = presenterType.GetMethod("ResolveSquadMovementIntervalSeconds", BindingFlags.Public ||| BindingFlags.Static)
        let resolveVolumeMethod = presenterType.GetMethod("ResolveSquadMovementVolumeDb", BindingFlags.Public ||| BindingFlags.Static)
        let evaluateMethod = presenterType.GetMethod("EvaluateSquadMovementCues", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(computePhaseMethod)
        Assert.NotNull(resolveIntervalMethod)
        Assert.NotNull(resolveVolumeMethod)
        Assert.NotNull(evaluateMethod)

        let actorIdProp = cueType.GetProperty("ActorId")
        let cueKeyProp = cueType.GetProperty("CueKey")
        let intervalProp = cueType.GetProperty("IntervalSeconds")
        let volumeProp = cueType.GetProperty("VolumeDb")
        let isSprintProp = cueType.GetProperty("IsSprintCadence")
        let isLimpProp = cueType.GetProperty("IsLimpScuff")
        let stanceProp = cueType.GetProperty("Stance")
        let lastElapsedProp = trackerType.GetProperty("LastElapsedSeconds")
        Assert.NotNull(actorIdProp)
        Assert.NotNull(cueKeyProp)
        Assert.NotNull(intervalProp)
        Assert.NotNull(volumeProp)
        Assert.NotNull(isSprintProp)
        Assert.NotNull(isLimpProp)
        Assert.NotNull(stanceProp)
        Assert.NotNull(lastElapsedProp)

        let computePhase (actorId: string) (intervalSec: float32) =
            computePhaseMethod.Invoke(null, [| box actorId; box intervalSec |]) :?> float32

        let resolveInterval (soldier: SoldierSnapshotDto) (isDragLimpStep: bool) =
            resolveIntervalMethod.Invoke(null, [| box soldier; box isDragLimpStep |]) :?> float32

        let resolveVolume (soldier: SoldierSnapshotDto) (isLimpScuff: bool) =
            resolveVolumeMethod.Invoke(null, [| box soldier; box isLimpScuff |]) :?> float32

        let createTracker () = Activator.CreateInstance(trackerType)

        let evaluate (tracker: obj) (snap: SimulationSnapshotDto) (isOnScreenFn: Func<Vec3, bool>) =
            let rawList = evaluateMethod.Invoke(null, [| tracker; box snap; box isOnScreenFn |]) :?> System.Collections.IEnumerable
            [ for item in rawList do
                yield
                    (actorIdProp.GetValue(item) :?> string,
                     cueKeyProp.GetValue(item) :?> string,
                     intervalProp.GetValue(item) :?> float32,
                     volumeProp.GetValue(item) :?> float32,
                     isSprintProp.GetValue(item) :?> bool,
                     isLimpProp.GetValue(item) :?> bool,
                     stanceProp.GetValue(item) :?> SoldierStance) ]

        let cloneSnapWith (soldiers: SoldierSnapshotDto[]) (outcome: MissionOutcomeKind) (snap: SimulationSnapshotDto) =
            SimulationSnapshotDto(
                snap.ElapsedSeconds,
                soldiers,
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

        let sensorsForSoldiers (state: SimulationState) =
            let snap = Interop.ToSnapshot(state)
            let steers =
                snap.Soldiers
                |> Array.choose (fun s ->
                    if s.Hp > 0 && s.OrderKind = OrderKind.MoveTo then
                        let delta = Vec3.flattenXZ (Vec3.sub s.MoveTarget s.Position)
                        if Vec3.lengthSq delta > 1e-6f then
                            Some { ActorId = s.Id; Steer = Vec3.normalize delta }
                        else
                            None
                    else
                        None)
            SensorSnapshotDto(steers)

        let baseCfg = Interop.DefaultSlice1Config()
        let mutable simState = Interop.CreateSlice1Scenario(baseCfg)
        let initSnap = Interop.ToSnapshot(simState)
        let baseSoldier = initSnap.Soldiers.[0]

        // AC-3: Cadence and volume ordering across stance / sprint / bergen / 25%-HP limp
        let walkUnencumbered = { baseSoldier with CarryingBergen = false; IsSprinting = false; Stance = SoldierStance.Standing; Hp = 100; HpRatio = 1.0f }
        let walkBergen = { walkUnencumbered with CarryingBergen = true }
        let sprintUnencumbered = { walkUnencumbered with IsSprinting = true }
        let kneelUnencumbered = { walkUnencumbered with Stance = SoldierStance.Kneeling }
        let kneelBergen = { kneelUnencumbered with CarryingBergen = true }
        let proneUnencumbered = { walkUnencumbered with Stance = SoldierStance.Prone }
        let woundedHalf = { walkUnencumbered with Hp = 50; HpRatio = 0.5f }
        let revivedQuarter = { walkUnencumbered with Hp = 25; RevivedCap = 25; HpRatio = 0.25f }

        let walkInt = resolveInterval walkUnencumbered false
        let walkBergenInt = resolveInterval walkBergen false
        let sprintInt = resolveInterval sprintUnencumbered false
        let kneelInt = resolveInterval kneelUnencumbered false
        let kneelBergenInt = resolveInterval kneelBergen false
        let proneInt = resolveInterval proneUnencumbered false
        let halfPlantInt = resolveInterval woundedHalf false
        let quarterPlantInt = resolveInterval revivedQuarter false
        let quarterDragInt = resolveInterval revivedQuarter true

        Assert.True(sprintInt < walkInt, $"Expected sprint ({sprintInt}) faster than walk ({walkInt})")
        Assert.True(walkBergenInt > walkInt, $"Expected CarryingBergen walk ({walkBergenInt}) slower than unencumbered ({walkInt})")
        Assert.True(kneelBergenInt > kneelInt, $"Expected CarryingBergen kneel ({kneelBergenInt}) slower than unencumbered ({kneelInt})")
        Assert.True(kneelInt > walkInt, $"Expected Kneeling ({kneelInt}) slower than Standing ({walkInt})")
        Assert.True(proneInt > kneelInt, $"Expected Prone ({proneInt}) slower than Kneeling ({kneelInt})")
        Assert.True(quarterPlantInt > halfPlantInt, $"Expected 25%% HP ({quarterPlantInt}) slower than 50%% HP ({halfPlantInt})")
        Assert.True(quarterDragInt > quarterPlantInt, $"Expected limp dragging step ({quarterDragInt}) longer than planting step ({quarterPlantInt})")

        let standVol = resolveVolume walkUnencumbered false
        let kneelVol = resolveVolume kneelUnencumbered false
        let proneVol = resolveVolume proneUnencumbered false
        Assert.True(kneelVol < standVol, $"Expected Kneeling volume ({kneelVol}) quieter than Standing ({standVol})")
        Assert.True(proneVol <= kneelVol, $"Expected Prone volume ({proneVol}) at or below Kneeling ({kneelVol})")

        // AC-2: Deterministic distinct phase offsets for soldier-1..4
        let phases1 = [ 1 .. 4 ] |> List.map (fun i -> computePhase $"soldier-{i}" walkInt)
        let phases2 = [ 1 .. 4 ] |> List.map (fun i -> computePhase $"soldier-{i}" walkInt)
        Assert.Equal<float32 list>(phases1, phases2)
        Assert.True(phases1 |> List.forall (fun p -> p >= 0.0f && p < walkInt))
        Assert.Equal(4, phases1 |> List.distinct |> List.length)

        let onScreen = Func<Vec3, bool>(fun _ -> true)
        let offScreen = Func<Vec3, bool>(fun _ -> false)
        let noCmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> = Array.empty

        // AC-2: Stationary Hold / PilotDrone soldiers emit 0 cues; dt == 0 preview emits 0 cues
        let tracker = createTracker ()
        Assert.Empty(evaluate tracker initSnap onScreen)
        for _ in 1 .. 15 do
            let cmds =
                if simState.ElapsedSeconds = 0.0f then
                    [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -6.0f 0.0f 12.0f) |] :> System.Collections.Generic.IReadOnlyList<_>
                else
                    noCmds
            let res = Interop.Step simState 0.1f cmds (sensorsForSoldiers simState)
            simState <- res.State
            Assert.Empty(evaluate tracker res.Snapshot onScreen)

        let previewSnap = Interop.PreviewCommands simState [| PlayerCommandDto.Move("soldier-1", Vec3.create -6.0f 0.0f 15.0f) |]
        Assert.Empty(evaluate tracker previewSnap onScreen)

        // AC-2: Living on-screen moving soldiers emit staggered cues; off-screen / 0-HP downed / non-InProgress stay silent
        let moveCmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> =
            [| PlayerCommandDto.Move("soldier-1", Vec3.create -6.0f 0.0f -10.0f)
               PlayerCommandDto.Move("soldier-2", Vec3.create -2.0f 0.0f -10.0f)
               PlayerCommandDto.Move("soldier-3", Vec3.create 2.0f 0.0f -10.0f)
               PlayerCommandDto.Move("soldier-4", Vec3.create 6.0f 0.0f -10.0f) |]

        let tickFireCounts = ResizeArray<int>()
        let emittedBySoldier = System.Collections.Generic.Dictionary<string, int>()
        let walkCueKeys = Set.ofList [ "sfx_squad_footstep_1"; "sfx_squad_footstep_2"; "sfx_squad_footstep_3" ]

        for tick in 1 .. 40 do
            let cmds = if tick = 1 then moveCmds else noCmds
            let res = Interop.Step simState 0.05f cmds (sensorsForSoldiers simState)
            simState <- res.State
            // soldier-4 downed (Hp=0), soldier-3 off-screen
            let modifiedSoldiers =
                res.Snapshot.Soldiers
                |> Array.map (fun s -> if s.Id = "soldier-4" then { s with Hp = 0; HpRatio = 0.0f } else s)
            let modifiedSnap = cloneSnapWith modifiedSoldiers MissionOutcomeKind.InProgress res.Snapshot
            let screenGate = Func<Vec3, bool>(fun pos ->
                let s3 = modifiedSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
                abs (pos.X - s3.Position.X) + abs (pos.Z - s3.Position.Z) > 0.01f)
            let cues = evaluate tracker modifiedSnap screenGate
            if not (List.isEmpty cues) then
                tickFireCounts.Add(cues.Length)
            for (actorId, cueKey, _, _, _, isLimp, stance) in cues do
                Assert.NotEqual<string>("soldier-3", actorId)
                Assert.NotEqual<string>("soldier-4", actorId)
                Assert.Contains(cueKey, walkCueKeys)
                Assert.False(isLimp)
                Assert.Equal(SoldierStance.Standing, stance)
                let prev = match emittedBySoldier.TryGetValue(actorId) with true, v -> v | _ -> 0
                emittedBySoldier.[actorId] <- prev + 1

        Assert.True(emittedBySoldier.["soldier-1"] >= 2)
        Assert.True(emittedBySoldier.["soldier-2"] >= 2)
        Assert.True(tickFireCounts |> Seq.exists (fun c -> c < 2), "Expected staggered phases so soldier-1 and soldier-2 do not always fire on the same tick")

        // Outcome != InProgress emits 0 cues; offScreen emits 0 cues
        let nextRes = Interop.Step simState 0.6f noCmds (sensorsForSoldiers simState)
        Assert.Empty(evaluate tracker (cloneSnapWith nextRes.Snapshot.Soldiers MissionOutcomeKind.Victory nextRes.Snapshot) onScreen)
        Assert.Empty(evaluate tracker nextRes.Snapshot offScreen)

        // AC-2 / AC-3: Rewind resets cleanly + Kneeling, Prone, and 25%-HP revived limp cues
        let mutable stanceState = Interop.CreateSlice1Scenario(baseCfg)
        let stanceTracker = createTracker ()
        Assert.Empty(evaluate stanceTracker (Interop.ToSnapshot(stanceState)) onScreen)
        // Verify rewind on main tracker
        Assert.Empty(evaluate tracker (Interop.ToSnapshot(stanceState)) onScreen)
        Assert.Equal(0.0f, lastElapsedProp.GetValue(tracker) :?> float32, 4)

        let setupCmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> =
            [| PlayerCommandDto.CacheBergens("soldier-1")
               PlayerCommandDto.SetStance("soldier-1", SoldierStance.Kneeling)
               PlayerCommandDto.Move("soldier-1", Vec3.create -6.0f 0.0f -12.0f)
               PlayerCommandDto.Move("soldier-2", Vec3.create -2.0f 0.0f -12.0f)
               PlayerCommandDto.Move("soldier-3", Vec3.create 2.0f 0.0f -12.0f)
               PlayerCommandDto.Move("soldier-4", Vec3.create 6.0f 0.0f -12.0f) |]
        let sprintCmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> =
            [| PlayerCommandDto.SetSprint("soldier-2", true) |]

        let crouchKeys = Set.ofList [ "sfx_squad_crouch_step_1"; "sfx_squad_crouch_step_2" ]
        let crawlKeys = Set.ofList [ "sfx_squad_crawl_1"; "sfx_squad_crawl_2" ]
        let mutable sawCrouch = false
        let mutable sawSprint = false
        let mutable sawCrawl = false
        let mutable sawLimpScuff = false
        let mutable sawLimpNormalStep = false
        let limpIntervals = ResizeArray<float32>()

        for tick in 1 .. 60 do
            let cmds =
                if tick = 1 then setupCmds
                elif tick = 2 then sprintCmds
                else noCmds
            let res = Interop.Step stanceState 0.1f cmds (sensorsForSoldiers stanceState)
            stanceState <- res.State
            let tweakedSoldiers =
                res.Snapshot.Soldiers
                |> Array.map (fun s ->
                    if s.Id = "soldier-3" then
                        { s with CarryingBergen = false; Stance = SoldierStance.Prone }
                    elif s.Id = "soldier-4" then
                        { s with Hp = 25; RevivedCap = 25; HpRatio = 0.25f; Stance = SoldierStance.Standing; CarryingBergen = false }
                    else
                        s)
            let tweakedSnap = cloneSnapWith tweakedSoldiers MissionOutcomeKind.InProgress res.Snapshot
            let cues = evaluate stanceTracker tweakedSnap onScreen
            for (actorId, cueKey, intervalSec, _, isSprint, isLimp, stance) in cues do
                if actorId = "soldier-1" && stance = SoldierStance.Kneeling then
                    Assert.Contains(cueKey, crouchKeys)
                    sawCrouch <- true
                elif actorId = "soldier-2" && isSprint then
                    Assert.Contains(cueKey, walkCueKeys)
                    sawSprint <- true
                elif actorId = "soldier-3" then
                    Assert.Contains(cueKey, crawlKeys)
                    Assert.False(isLimp)
                    sawCrawl <- true
                elif actorId = "soldier-4" then
                    limpIntervals.Add(intervalSec)
                    if isLimp then
                        Assert.Equal("sfx_squad_limp_scuff", cueKey)
                        sawLimpScuff <- true
                    else
                        Assert.Contains(cueKey, walkCueKeys)
                        sawLimpNormalStep <- true

        Assert.True(sawCrouch, "Expected Kneeling soldier-1 to emit sfx_squad_crouch_step_*")
        Assert.True(sawSprint, "Expected sprinting soldier-2 to emit sprint cadence cues")
        Assert.True(sawCrawl, "Expected Prone soldier-3 to emit sfx_squad_crawl_*")
        Assert.True(sawLimpScuff, "Expected 25%-HP soldier-4 to emit sfx_squad_limp_scuff")
        Assert.True(sawLimpNormalStep, "Expected 25%-HP soldier-4 to alternate planting footstep and dragging scuff")
        Assert.True((limpIntervals |> Seq.distinct |> Seq.length) >= 2, "Expected uneven planting vs dragging intervals for 25%-HP limp")
    finally
        loadCtx.Unload()

[<Fact>]
let ``AmbienceAndUiAudioPresenter_drives_visible_3D_drone_takeoff_land_and_rotor_hum_across_Piloted_HoverLocked_and_Grounded`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    // 1. AC-1: Valid non-silent 16-bit PCM drone .wav assets + .wav.import + PROVENANCE.md
    let rotorLoopPath = Path.Combine(audioDir, "sfx_drone_rotor_loop.wav")
    assertValidPcm16NonSilentWav 1.0 5.0 rotorLoopPath
    let rotorLoopImportPath = rotorLoopPath + ".import"
    Assert.True(File.Exists(rotorLoopImportPath), $"Expected Godot import metadata at {rotorLoopImportPath}")
    Assert.Contains("edit/loop_mode=1", File.ReadAllText(rotorLoopImportPath))
    Assert.Contains("sfx_drone_rotor_loop.wav", provenanceText)

    let takeoffPath = Path.Combine(audioDir, "sfx_drone_takeoff.wav")
    assertValidPcm16NonSilentWav 0.20 1.50 takeoffPath
    let takeoffImportPath = takeoffPath + ".import"
    Assert.True(File.Exists(takeoffImportPath), $"Expected Godot import metadata at {takeoffImportPath}")
    Assert.Contains("edit/loop_mode=0", File.ReadAllText(takeoffImportPath))
    Assert.Contains("sfx_drone_takeoff.wav", provenanceText)

    let landPath = Path.Combine(audioDir, "sfx_drone_land.wav")
    assertValidPcm16NonSilentWav 0.20 1.50 landPath
    let landImportPath = landPath + ".import"
    Assert.True(File.Exists(landImportPath), $"Expected Godot import metadata at {landImportPath}")
    Assert.Contains("edit/loop_mode=0", File.ReadAllText(landImportPath))
    Assert.Contains("sfx_drone_land.wav", provenanceText)

    let droneDigests =
        [ rotorLoopPath; takeoffPath; landPath ]
        |> List.map sha256Hex
    Assert.Equal(3, droneDigests |> List.distinct |> List.length)

    // 2. AC-2 / AC-3: AmbienceAndUiAudioPresenter.cs source invariants
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "AmbienceAndUiAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    for token in [ "SquadSfx"; "AudioStreamPlayer3D"; "InverseDistance"; "DroneAltitude"
                   "IsPositionInFrustum"; "sfx_drone_rotor_loop"; "sfx_drone_takeoff"; "sfx_drone_land"
                   "DroneAudioTrackerState"; "DroneAudioEvaluation"; "EvaluateDroneAudioState"
                   "DroneRotorPlayer"; "DroneTransitionPlayer"; "IsDroneRotorPlaying"
                   "StreamPaused"; "PauseChanged" ] do
        Assert.Contains(token, presenterText)

    // 3. AC-2 / AC-3: Compiled StayBehind.dll reflection against real Interop snapshots
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindDroneRotorAudioTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)
        let trackerType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+DroneAudioTrackerState", throwOnError = true)
        let evalType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter+DroneAudioEvaluation", throwOnError = true)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)

        Assert.NotNull(presenterType.GetProperty("DroneRotorPlayer"))
        Assert.NotNull(presenterType.GetProperty("DroneTransitionPlayer"))
        Assert.NotNull(presenterType.GetProperty("IsDroneRotorPlaying"))

        let droneAltitude = sensorType.GetField("DroneAltitude", BindingFlags.Public ||| BindingFlags.Static).GetValue(null) :?> float32
        Assert.Equal(12.0f, droneAltitude, 3)

        let evaluateMethod = presenterType.GetMethod("EvaluateDroneAudioState", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(evaluateMethod)

        let isRotorActiveProp = evalType.GetProperty("IsRotorActive")
        let worldPosProp = evalType.GetProperty("WorldPosition")
        let pitchScaleProp = evalType.GetProperty("PitchScale")
        let transitionCueProp = evalType.GetProperty("TransitionCueKey")
        let flightModeProp = evalType.GetProperty("FlightMode")
        Assert.NotNull(isRotorActiveProp)
        Assert.NotNull(worldPosProp)
        Assert.NotNull(pitchScaleProp)
        Assert.NotNull(transitionCueProp)
        Assert.NotNull(flightModeProp)

        let createTracker () = Activator.CreateInstance(trackerType)

        let evaluate (tracker: obj) (snap: SimulationSnapshotDto) (isOnScreenFn: Func<Vec3, bool>) =
            let res = evaluateMethod.Invoke(null, [| tracker; box snap; box isOnScreenFn |])
            (isRotorActiveProp.GetValue(res) :?> bool,
             worldPosProp.GetValue(res) :?> Vec3,
             pitchScaleProp.GetValue(res) :?> float32,
             transitionCueProp.GetValue(res) :?> string,
             flightModeProp.GetValue(res) :?> DroneFlightMode)

        let cloneSnapWithDroneAndOutcome (drone: DroneSnapshotDto) (outcome: MissionOutcomeKind) (snap: SimulationSnapshotDto) =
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
                drone,
                snap.Weather,
                snap.EffectiveSightRange,
                snap.Roe,
                snap.PatrolGoal,
                snap.HasCampfire,
                snap.CampfirePosition,
                snap.PatrolFallbackState)

        let emptySensors = SensorSnapshotDto(Array.empty)
        let noCmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> = Array.empty
        let checkedAltitudes = ResizeArray<float32>()
        let onScreen = Func<Vec3, bool>(fun pos -> checkedAltitudes.Add(pos.Y); true)
        let offScreen = Func<Vec3, bool>(fun pos -> checkedAltitudes.Add(pos.Y); false)

        let cfg = Interop.DefaultSlice1Config()
        let mutable simState = Interop.CreateSlice1Scenario(cfg)
        let tracker = createTracker ()

        // Initial Grounded state (_Ready): silent, no takeoff or land cue
        let initSnap = Interop.ToSnapshot(simState)
        Assert.Equal(DroneFlightMode.Grounded, initSnap.Drone.FlightMode)
        let (initActive, _, _, initCue, initMode) = evaluate tracker initSnap onScreen
        Assert.False(initActive)
        Assert.Equal<string>("", initCue)
        Assert.Equal(DroneFlightMode.Grounded, initMode)

        // Pause-preview launch (dt == 0 via PreviewCommands): Grounded -> Piloted emits takeoff once and activates rotor at DroneAltitude
        let previewLaunchSnap = Interop.PreviewCommands simState [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -6.0f 0.0f 5.0f) |]
        Assert.Equal(DroneFlightMode.Piloted, previewLaunchSnap.Drone.FlightMode)
        let (launchActive, launchPos, pilotedPitch, launchCue, launchMode) = evaluate tracker previewLaunchSnap onScreen
        Assert.True(launchActive)
        Assert.Equal("sfx_drone_takeoff", launchCue)
        Assert.Equal(DroneFlightMode.Piloted, launchMode)
        Assert.Equal(droneAltitude, launchPos.Y, 3)
        Assert.Contains(droneAltitude, checkedAltitudes)

        // Duplicate dt == 0 snapshot evaluation guard: does not re-emit sfx_drone_takeoff
        let (dupActive, _, _, dupCue, _) = evaluate tracker previewLaunchSnap onScreen
        Assert.True(dupActive)
        Assert.Equal<string>("", dupCue)

        // Step forward while Piloted
        let step1 = Interop.Step simState 0.25f [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create 2.0f 0.0f 4.0f) |] emptySensors
        simState <- step1.State
        let (pilotedActive, pilotedPos, stepPilotedPitch, pilotedCue, _) = evaluate tracker step1.Snapshot onScreen
        Assert.True(pilotedActive)
        Assert.Equal<string>("", pilotedCue)
        Assert.Equal(step1.Snapshot.Drone.Position.X, pilotedPos.X, 4)
        Assert.Equal(droneAltitude, pilotedPos.Y, 4)
        Assert.Equal(step1.Snapshot.Drone.Position.Z, pilotedPos.Z, 4)

        // Ordering operator soldier-1 to Move transitions Piloted -> HoverLocked with lower pitch than Piloted
        let stepHover = Interop.Step simState 0.1f [| PlayerCommandDto.Move("soldier-1", Vec3.create -5.0f 0.0f 12.0f) |] emptySensors
        simState <- stepHover.State
        Assert.Equal(DroneFlightMode.HoverLocked, stepHover.Snapshot.Drone.FlightMode)
        let (hoverActive, _, hoverPitch, hoverCue, hoverMode) = evaluate tracker stepHover.Snapshot onScreen
        Assert.True(hoverActive)
        Assert.Equal<string>("", hoverCue)
        Assert.Equal(DroneFlightMode.HoverLocked, hoverMode)
        Assert.True(stepPilotedPitch > hoverPitch, $"Expected Piloted pitch ({stepPilotedPitch}) > HoverLocked pitch ({hoverPitch})")
        Assert.True(pilotedPitch > hoverPitch)

        // Panning camera off-screen mutes rotor loop without emitting land; panning back resumes without emitting takeoff
        let (offActive, _, _, offCue, _) = evaluate tracker stepHover.Snapshot offScreen
        Assert.False(offActive)
        Assert.Equal<string>("", offCue)
        let (backActive, _, _, backCue, _) = evaluate tracker stepHover.Snapshot onScreen
        Assert.True(backActive)
        Assert.Equal<string>("", backCue)

        // Grounding via GroundDrone while on-screen stops rotor immediately and emits sfx_drone_land once
        let stepGround = Interop.Step simState 0.1f [| PlayerCommandDto.GroundDrone("soldier-1") |] emptySensors
        simState <- stepGround.State
        Assert.Equal(DroneFlightMode.Grounded, stepGround.Snapshot.Drone.FlightMode)
        let (groundActive, _, _, groundCue, _) = evaluate tracker stepGround.Snapshot onScreen
        Assert.False(groundActive)
        Assert.Equal("sfx_drone_land", groundCue)
        let (groundRepeatActive, _, _, groundRepeatCue, _) = evaluate tracker stepGround.Snapshot onScreen
        Assert.False(groundRepeatActive)
        Assert.Equal<string>("", groundRepeatCue)

        // Re-launch, then switch weather to Rain -> auto-grounds drone and emits sfx_drone_land
        let stepRelaunch = Interop.Step simState 0.1f [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -4.0f 0.0f 8.0f) |] emptySensors
        simState <- stepRelaunch.State
        let (relaunchActive, _, _, relaunchCue, _) = evaluate tracker stepRelaunch.Snapshot onScreen
        Assert.True(relaunchActive)
        Assert.Equal("sfx_drone_takeoff", relaunchCue)

        let stepRain = Interop.Step simState 0.1f [| PlayerCommandDto.SetWeather(WeatherCondition.Rain) |] emptySensors
        simState <- stepRain.State
        Assert.Equal(DroneFlightMode.Grounded, stepRain.Snapshot.Drone.FlightMode)
        let (rainActive, _, _, rainCue, _) = evaluate tracker stepRain.Snapshot onScreen
        Assert.False(rainActive)
        Assert.Equal("sfx_drone_land", rainCue)

        // Switch back to Clear, re-launch, then test Fog auto-grounding
        let stepFogRelaunch =
            Interop.Step simState 0.1f
                [| PlayerCommandDto.SetWeather(WeatherCondition.Clear)
                   PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -4.0f 0.0f 8.0f) |]
                emptySensors
        simState <- stepFogRelaunch.State
        let (fogPreActive, _, _, fogPreCue, _) = evaluate tracker stepFogRelaunch.Snapshot onScreen
        Assert.True(fogPreActive)
        Assert.Equal("sfx_drone_takeoff", fogPreCue)

        let stepFog = Interop.Step simState 0.1f [| PlayerCommandDto.SetWeather(WeatherCondition.Fog) |] emptySensors
        simState <- stepFog.State
        Assert.Equal(DroneFlightMode.Grounded, stepFog.Snapshot.Drone.FlightMode)
        let (fogActive, _, _, fogCue, _) = evaluate tracker stepFog.Snapshot onScreen
        Assert.False(fogActive)
        Assert.Equal("sfx_drone_land", fogCue)

        // Switch back to Clear, re-launch, and verify Battery == 0 -> Grounded / silent + sfx_drone_land
        let stepBattRelaunch =
            Interop.Step simState 0.1f
                [| PlayerCommandDto.SetWeather(WeatherCondition.Clear)
                   PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -4.0f 0.0f 8.0f) |]
                emptySensors
        simState <- stepBattRelaunch.State
        let (battPreActive, _, _, _, _) = evaluate tracker stepBattRelaunch.Snapshot onScreen
        Assert.True(battPreActive)

        let zeroBatteryDrone = { stepBattRelaunch.Snapshot.Drone with Battery = 0.0f; FlightMode = DroneFlightMode.Piloted }
        let zeroBattSnap = cloneSnapWithDroneAndOutcome zeroBatteryDrone MissionOutcomeKind.InProgress stepBattRelaunch.Snapshot
        let (zeroBattActive, _, _, zeroBattCue, _) = evaluate tracker zeroBattSnap onScreen
        Assert.False(zeroBattActive)
        Assert.Equal("sfx_drone_land", zeroBattCue)

        // HasDrone == false and Outcome != InProgress keep rotor inactive
        let noDroneSnap = cloneSnapWithDroneAndOutcome DroneSnapshotDto.Empty MissionOutcomeKind.InProgress stepBattRelaunch.Snapshot
        let (noDroneActive, _, _, _, _) = evaluate tracker noDroneSnap onScreen
        Assert.False(noDroneActive)

        // Re-launch, then verify Victory/Defeat stops rotor without emitting land, and CyclePatrolGoal reset suppresses land
        let resetTracker = createTracker ()
        Assert.False(let (a, _, _, _, _) = evaluate resetTracker initSnap onScreen in a)
        let airborneSnap = Interop.PreviewCommands (Interop.CreateSlice1Scenario(cfg)) [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -4.0f 0.0f 8.0f) |]
        let (airActive, _, _, airCue, _) = evaluate resetTracker airborneSnap onScreen
        Assert.True(airActive)
        Assert.Equal("sfx_drone_takeoff", airCue)

        let victorySnap = cloneSnapWithDroneAndOutcome airborneSnap.Drone MissionOutcomeKind.Victory airborneSnap
        let (vicActive, _, _, vicCue, _) = evaluate resetTracker victorySnap onScreen
        Assert.False(vicActive)
        Assert.Equal<string>("", vicCue)

        // Rewind / CyclePatrolGoal scenario reset from airborne must NOT emit sfx_drone_land
        let resetTracker2 = createTracker ()
        evaluate resetTracker2 initSnap onScreen |> ignore
        let stepAir = Interop.Step (Interop.CreateSlice1Scenario(cfg)) 0.2f [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -4.0f 0.0f 8.0f) |] emptySensors
        Assert.True(let (a, _, _, _, _) = evaluate resetTracker2 stepAir.Snapshot onScreen in a)
        let cycledSnap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)))
        let (cycledActive, _, _, cycledCue, _) = evaluate resetTracker2 cycledSnap onScreen
        Assert.False(cycledActive)
        Assert.Equal<string>("", cycledCue)
    finally
        loadCtx.Unload()

[<Fact>]
let ``SimulationHost_CommandEnqueued_and_AmbienceAndUiAudioPresenter_route_unpaused_UiSfx_for_selection_orders_pause_stance_and_roe`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    // 1. AC-1: Valid non-silent 16-bit PCM UI .wav files + .wav.import (edit/loop_mode=0) + PROVENANCE.md
    let uiWavFiles =
        [ "sfx_ui_select.wav"
          "sfx_ui_order_move.wav"
          "sfx_ui_order_attack.wav"
          "sfx_ui_stance.wav"
          "sfx_ui_roe.wav"
          "sfx_ui_pause_on.wav"
          "sfx_ui_pause_off.wav" ]

    let uiDigests =
        uiWavFiles
        |> List.map (fun fileName ->
            let wavPath = Path.Combine(audioDir, fileName)
            assertValidPcm16NonSilentWav 0.05 0.60 wavPath
            let importPath = wavPath + ".import"
            Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
            let importText = File.ReadAllText(importPath)
            Assert.Contains("edit/loop_mode=0", importText)
            Assert.Contains(fileName, provenanceText)
            sha256Hex wavPath)

    Assert.Equal(7, uiDigests |> List.distinct |> List.length)

    // 2. AC-1: TacticalHud.tscn preserves mouse_filter = 2 on non-button Controls and mouse_filter = 0 / focus_mode = 0 on ROE buttons
    let hudTscnText = File.ReadAllText(Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn"))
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

    // 3. AC-2 / AC-3: SimulationHost.cs & AmbienceAndUiAudioPresenter.cs source invariants
    let simHostPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs")
    let simHostText = File.ReadAllText(simHostPath)
    Assert.Contains("event System.Action<PlayerCommandDto> CommandEnqueued", simHostText)
    let enqueueRx = Regex("""public void EnqueueCommand\(PlayerCommandDto command\)[\s\S]*?\n    \}""")
    let enqueueMatch = enqueueRx.Match(simHostText)
    Assert.True(enqueueMatch.Success, "Expected EnqueueCommand in SimulationHost.cs")
    Assert.Contains("CommandEnqueued?.Invoke(command)", enqueueMatch.Value)

    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "AmbienceAndUiAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    for token in [ "UiSfxBusName"; "UiPoolSize"; "UiSfxPlayers"
                   "sfx_ui_select"; "sfx_ui_order_move"; "sfx_ui_order_attack"
                   "sfx_ui_stance"; "sfx_ui_roe"; "sfx_ui_pause_on"; "sfx_ui_pause_off"
                   "ResolveCommandUiCueKey"; "ResolveSelectionUiCueKey"; "ResolvePauseUiCueKey"
                   "CommandEnqueued"; "SelectionChanged"; "PauseChanged"
                   "StreamPaused = false" ] do
        Assert.Contains(token, presenterText)

    // 4. AC-2 / AC-3: Compiled StayBehind.dll reflection against real Interop snapshots and PlayerCommandKind cases
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindHudUiSfxTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let commandEnqueuedEvent = hostType.GetEvent("CommandEnqueued", BindingFlags.Public ||| BindingFlags.Instance)
        Assert.NotNull(commandEnqueuedEvent)
        Assert.Equal(typeof<Action<PlayerCommandDto>>, commandEnqueuedEvent.EventHandlerType)

        let presenterType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)
        let uiPoolSizeField = presenterType.GetField("UiPoolSize", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(uiPoolSizeField)
        Assert.Equal(6, uiPoolSizeField.GetValue(null) :?> int)
        Assert.NotNull(presenterType.GetProperty("UiSfxPlayers"))

        let resolveCmdMethod = presenterType.GetMethod("ResolveCommandUiCueKey", BindingFlags.Public ||| BindingFlags.Static)
        let resolveSelMethod = presenterType.GetMethod("ResolveSelectionUiCueKey", BindingFlags.Public ||| BindingFlags.Static)
        let resolvePauseMethod = presenterType.GetMethod("ResolvePauseUiCueKey", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveCmdMethod)
        Assert.NotNull(resolveSelMethod)
        Assert.NotNull(resolvePauseMethod)

        let resolveCmd (cmd: PlayerCommandDto) =
            resolveCmdMethod.Invoke(null, [| box cmd |]) :?> string
        let resolveSel (snap: SimulationSnapshotDto) (prevId: string) (nextId: string) =
            resolveSelMethod.Invoke(null, [| box snap; box prevId; box nextId |]) :?> string
        let resolvePause (isPaused: bool) =
            resolvePauseMethod.Invoke(null, [| box isPaused |]) :?> string

        // Every PlayerCommandKind case maps cleanly
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.Move("soldier-1", Vec3.create 1.0f 0.0f 2.0f)))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.SetSprint("soldier-1", true)))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.CacheBergens("soldier-1")))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.Revive("soldier-1", "soldier-2")))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.ExtractSquad()))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.RetreatSquad()))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.PilotDrone("soldier-1", Vec3.create 0.0f 0.0f 5.0f)))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.GroundDrone()))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.Interact("soldier-1", "loot-barn")))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.RetrieveBergens("soldier-1")))
        Assert.Equal("sfx_ui_order_move", resolveCmd (PlayerCommandDto.UseKitItem("soldier-1", "weapon:Sidearm9mm")))
        Assert.Equal("sfx_ui_order_attack", resolveCmd (PlayerCommandDto.Attack("soldier-1", "patrol-1")))
        Assert.Equal("sfx_ui_order_attack", resolveCmd (PlayerCommandDto.ThrowGrenade("soldier-1", Vec3.zero)))
        Assert.Equal("sfx_ui_stance", resolveCmd (PlayerCommandDto.SetStance("soldier-1", SoldierStance.Kneeling)))
        Assert.Equal("sfx_ui_roe", resolveCmd (PlayerCommandDto.SetSquadRoe(SquadRoe.WeaponsFree)))
        Assert.Equal<string>("", resolveCmd (PlayerCommandDto.SetWeather(WeatherCondition.Rain)))

        let allCommandKinds = Enum.GetValues(typeof<PlayerCommandKind>) :?> PlayerCommandKind[]
        Assert.Equal(16, allCommandKinds.Length)

        // Selection cue mapping against real Interop snapshot + 0-HP downed auto-deselect guard
        let snap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        Assert.Equal("sfx_ui_select", resolveSel snap "" "soldier-1")
        Assert.Equal("sfx_ui_select", resolveSel snap "soldier-1" "soldier-2")
        Assert.Equal<string>("", resolveSel snap "soldier-1" "soldier-1")
        Assert.Equal<string>("", resolveSel snap "" "")
        Assert.Equal<string>("", resolveSel snap "" "nonexistent")
        Assert.Equal("sfx_ui_select", resolveSel snap "soldier-1" "")

        let downedSoldiers =
            snap.Soldiers
            |> Array.map (fun s -> if s.Id = "soldier-1" then { s with Hp = 0; HpRatio = 0.0f } else s)
        let downedSnap =
            SimulationSnapshotDto(
                snap.ElapsedSeconds,
                downedSoldiers,
                snap.Patrol,
                snap.IsPatrolRouted,
                snap.Outcome,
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

        Assert.Equal<string>("", resolveSel downedSnap "" "soldier-1")
        Assert.Equal<string>("", resolveSel downedSnap "soldier-1" "")

        // Pause cue mapping
        Assert.Equal("sfx_ui_pause_on", resolvePause true)
        Assert.Equal("sfx_ui_pause_off", resolvePause false)
    finally
        loadCtx.Unload()

[<Fact>]
let ``AmbienceAndUiAudioPresenter_reduces_Rain_weather_ambience_volume_to_half_amplitude_while_preserving_Fog_and_Snow`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "AmbienceAndUiAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)

    Assert.Contains("WeatherAmbienceVolumeDb = -8.5f", presenterText)
    Assert.Contains("RainWeatherAmbienceVolumeDb = -14.5f", presenterText)
    Assert.Contains("ResolveWeatherAmbienceVolumeDb", presenterText)

    let readyRx = Regex("""public override void _Ready\(\)[\s\S]*?\n    \}""")
    let readyMatch = readyRx.Match(presenterText)
    Assert.True(readyMatch.Success, "Expected _Ready in AmbienceAndUiAudioPresenter.cs")
    Assert.Contains("ResolveWeatherAmbienceVolumeDb(", readyMatch.Value)

    let startPlaybackRx = Regex("""private void StartWeatherPlayback\([^\)]*\)[\s\S]*?\n    \}""")
    let startPlaybackMatch = startPlaybackRx.Match(presenterText)
    Assert.True(startPlaybackMatch.Success, "Expected StartWeatherPlayback in AmbienceAndUiAudioPresenter.cs")
    Assert.Contains("ResolveWeatherAmbienceVolumeDb(", startPlaybackMatch.Value)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindRainVolumeTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.AmbienceAndUiAudioPresenter", throwOnError = true)

        let baseVolField = presenterType.GetField("WeatherAmbienceVolumeDb", BindingFlags.Public ||| BindingFlags.Static)
        let rainVolField = presenterType.GetField("RainWeatherAmbienceVolumeDb", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(baseVolField)
        Assert.NotNull(rainVolField)
        Assert.Equal(-8.5f, baseVolField.GetValue(null) :?> float32, 3)
        Assert.Equal(-14.5f, rainVolField.GetValue(null) :?> float32, 3)

        let resolveVolumeMethod = presenterType.GetMethod("ResolveWeatherAmbienceVolumeDb", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveVolumeMethod)

        let resolveVolume (weather: WeatherCondition) =
            resolveVolumeMethod.Invoke(null, [| box weather |]) :?> float32

        let baseState = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
        let rainSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Rain) |]
        let fogSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Fog) |]
        let snowSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Snow) |]
        let clearSnap = Interop.PreviewCommands baseState [| PlayerCommandDto.SetWeather(WeatherCondition.Clear) |]

        Assert.Equal(-14.5f, resolveVolume rainSnap.Weather, 3)
        Assert.Equal(-8.5f, resolveVolume fogSnap.Weather, 3)
        Assert.Equal(-8.5f, resolveVolume snowSnap.Weather, 3)
        Assert.Equal(-8.5f, resolveVolume clearSnap.Weather, 3)
    finally
        loadCtx.Unload()
