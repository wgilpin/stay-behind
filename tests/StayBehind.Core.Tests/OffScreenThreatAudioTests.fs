module StayBehind.Core.Tests.OffScreenThreatAudioTests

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
            Assert.Equal(1us, audioFormat) // PCM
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
let ``StayBehind_Core_and_Interop_remain_unmodified_in_Phase_09`` () =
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
let ``ThreatCues_bus_campfire_wav_and_ThreatAudioPresenter_wire_Bivouac_campfire_loop_and_pause_sync`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // 1. AC-2: default_bus_layout.tres defines ThreatCues bus routed to Master alongside CombatSfx and Stings
    let busLayoutPath = Path.Combine(gameDir, "default_bus_layout.tres")
    Assert.True(File.Exists(busLayoutPath), $"Expected default_bus_layout.tres at {busLayoutPath}")
    let busText = File.ReadAllText(busLayoutPath)
    Assert.Contains("""[gd_resource type="AudioBusLayout" """, busText)
    Assert.Contains("CombatSfx", busText)
    Assert.Contains("Stings", busText)
    Assert.Contains("ThreatCues", busText)
    Assert.True(
        Regex.IsMatch(busText, """bus/(\d+)/name\s*=\s*&"ThreatCues"[\s\S]*?bus/\1/send\s*=\s*&"Master" """.TrimEnd()),
        "Expected ThreatCues bus routed to Master in default_bus_layout.tres")

    let projectGodotPath = Path.Combine(gameDir, "project.godot")
    let projectText = File.ReadAllText(projectGodotPath)
    Assert.Contains("""buses/default_bus_layout="res://default_bus_layout.tres" """.TrimEnd(), projectText)

    // 2. AC-2: Assets/Audio/sfx_campfire_crackle.wav + .import + PROVENANCE.md
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let campfireWavPath = Path.Combine(audioDir, "sfx_campfire_crackle.wav")
    assertValidPcm16NonSilentWav 1.5 6.0 campfireWavPath

    let campfireImportPath = campfireWavPath + ".import"
    Assert.True(File.Exists(campfireImportPath), $"Expected Godot import metadata at {campfireImportPath}")

    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)
    Assert.Contains("sfx_campfire_crackle.wav", provenanceText)

    // 3. AC-2: FarmsteadSlice1.tscn mounts ThreatAudioPresenter directly under root outside NavigationRegion3D
    let tscnPath = Path.Combine(gameDir, "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)
    Assert.DoesNotContain("BoxMesh", tscnText)
    Assert.Contains("""[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"]""", tscnText)
    Assert.Contains("res://Scripts/Presentation/ThreatAudioPresenter.cs", tscnText)

    let listenerRx = Regex("""\[node name="AudioListener3D" type="AudioListener3D" parent="IsometricCameraRig"\]([\s\S]*?)(?=\n\[node |\z)""")
    let listenerMatch = listenerRx.Match(tscnText)
    Assert.True(listenerMatch.Success, "Expected AudioListener3D under IsometricCameraRig in FarmsteadSlice1.tscn")
    Assert.Contains("current = true", listenerMatch.Value)

    let threatPresenterRx = Regex("""\[node name="ThreatAudioPresenter" type="Node3D" parent="\."\]([\s\S]*?)(?=\n\[node |\z)""")
    Assert.True(threatPresenterRx.Match(tscnText).Success, "Expected ThreatAudioPresenter Node3D directly under FarmsteadSlice1 root")
    Assert.DoesNotContain("""parent="NavigationRegion3D/ThreatAudioPresenter""", tscnText)

    let hudTscnPath = Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn")
    let hudText = File.ReadAllText(hudTscnPath)
    Assert.DoesNotContain("audio_listener_enable_3d = true", hudText)

    // 4. AC-3: ThreatAudioPresenter.cs wiring & invariants
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "ThreatAudioPresenter.cs")
    Assert.True(File.Exists(presenterPath), $"Expected ThreatAudioPresenter.cs at {presenterPath}")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("StepEventsDispatched", presenterText)
    Assert.Contains("SnapshotChanged", presenterText)
    Assert.Contains("PauseChanged", presenterText)
    Assert.Contains("StreamPaused", presenterText)
    Assert.Contains("AudioStreamPlayer3D", presenterText)
    Assert.Contains("ThreatCues", presenterText)
    Assert.Contains("InverseDistance", presenterText)
    Assert.Contains("IsCampfirePlaying", presenterText)
    Assert.Contains("ActiveThreat3DPlayerCount", presenterText)
    Assert.Contains("AreStreamsPaused", presenterText)
    Assert.Contains("PlayedThreatCueHistory", presenterText)
    Assert.Contains("ShouldPlayCampfireCrackle", presenterText)
    Assert.Contains("ResolveCampfirePosition", presenterText)
    Assert.DoesNotContain(".Visible =", presenterText)

    // 5. AC-3: Compiled StayBehind.dll reflection against real Interop.CreateSlice1Scenario snapshots
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindOffScreenThreatAudioTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter", throwOnError = true)
        let shouldPlayMethod = presenterType.GetMethod("ShouldPlayCampfireCrackle", BindingFlags.Public ||| BindingFlags.Static)
        let resolvePosMethod = presenterType.GetMethod("ResolveCampfirePosition", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldPlayMethod)
        Assert.NotNull(resolvePosMethod)

        let shouldPlay (snap: SimulationSnapshotDto) =
            shouldPlayMethod.Invoke(null, [| box snap |]) :?> bool

        let resolvePos (snap: SimulationSnapshotDto) (groundY: float32) =
            resolvePosMethod.Invoke(null, [| box snap; box groundY |]) :?> Vec3

        let bivouacState = Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac))
        let bivouacSnap = Interop.ToSnapshot(bivouacState)
        Assert.True(bivouacSnap.HasCampfire)
        Assert.Equal(MissionOutcomeKind.InProgress, bivouacSnap.Outcome)
        Assert.True(shouldPlay bivouacSnap, "Expected campfire crackle active for Bivouac InProgress")

        let firePos = resolvePos bivouacSnap 0.65f
        Assert.Equal(bivouacSnap.CampfirePosition.X, firePos.X, 4)
        Assert.Equal(0.65f + 0.35f, firePos.Y, 4)
        Assert.Equal(bivouacSnap.CampfirePosition.Z, firePos.Z, 4)

        let sweepState = Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep))
        let sweepSnap = Interop.ToSnapshot(sweepState)
        Assert.False(sweepSnap.HasCampfire)
        Assert.False(shouldPlay sweepSnap, "Expected campfire crackle inactive for VillageSweep")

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

        Assert.False(
            shouldPlay (withOutcome MissionOutcomeKind.Victory bivouacSnap),
            "Expected campfire crackle inactive on Victory")
        Assert.False(
            shouldPlay (withOutcome MissionOutcomeKind.Defeat bivouacSnap),
            "Expected campfire crackle inactive on Defeat")
    finally
        loadCtx.Unload()

[<Fact>]
let ``ThreatAudioPresenter_emits_staggered_3D_footsteps_only_for_moving_living_unseen_or_offscreen_patrol_members`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    // 1. AC-1: 3 distinct non-silent 16-bit PCM .wav footsteps + .wav.import + PROVENANCE.md
    let footstepFiles =
        [ "sfx_patrol_footstep_1.wav"
          "sfx_patrol_footstep_2.wav"
          "sfx_patrol_footstep_3.wav" ]

    let wavDigests =
        footstepFiles
        |> List.map (fun fileName ->
            let wavPath = Path.Combine(audioDir, fileName)
            assertValidPcm16NonSilentWav 0.05 0.60 wavPath
            let importPath = wavPath + ".import"
            Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
            Assert.Contains(fileName, provenanceText)
            sha256Hex wavPath)

    Assert.Equal(3, wavDigests |> List.distinct |> List.length)

    // 2. AC-2 / AC-3: ThreatAudioPresenter.cs source invariants
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "ThreatAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("FootstepUnitSize", presenterText)
    Assert.Contains("FootstepMaxDistance", presenterText)
    Assert.Contains("FootstepWalkIntervalSeconds", presenterText)
    Assert.Contains("FootstepSprintIntervalSeconds", presenterText)
    Assert.Contains("EvaluatePatrolFootsteps", presenterText)
    Assert.Contains("PatrolFootstepTrackerState", presenterText)
    Assert.Contains("PatrolFootstepCue", presenterText)
    Assert.Contains("ComputeInitialFootstepPhase", presenterText)
    Assert.Contains("ResolveFootstepIntervalSeconds", presenterText)
    Assert.Contains("sfx_patrol_footstep_1", presenterText)
    Assert.Contains("sfx_patrol_footstep_2", presenterText)
    Assert.Contains("sfx_patrol_footstep_3", presenterText)
    Assert.DoesNotContain(".Visible =", presenterText)

    // 3. AC-2 / AC-3: Compiled StayBehind.dll reflection against real Interop.CreateSlice1Scenario & Interop.Step snapshots
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindPatrolFootstepsTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter", throwOnError = true)
        let trackerType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter+PatrolFootstepTrackerState", throwOnError = true)
        let cueType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter+PatrolFootstepCue", throwOnError = true)

        let resolveIntervalMethod = presenterType.GetMethod("ResolveFootstepIntervalSeconds", BindingFlags.Public ||| BindingFlags.Static)
        let computePhaseMethod = presenterType.GetMethod("ComputeInitialFootstepPhase", BindingFlags.Public ||| BindingFlags.Static)
        let evaluateMethod = presenterType.GetMethod("EvaluatePatrolFootsteps", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveIntervalMethod)
        Assert.NotNull(computePhaseMethod)
        Assert.NotNull(evaluateMethod)

        let actorIdProp = cueType.GetProperty("ActorId")
        let cueKeyProp = cueType.GetProperty("CueKey")
        let intervalProp = cueType.GetProperty("IntervalSeconds")
        let isSprintProp = cueType.GetProperty("IsSprintCadence")
        let lastElapsedProp = trackerType.GetProperty("LastElapsedSeconds")
        Assert.NotNull(actorIdProp)
        Assert.NotNull(cueKeyProp)
        Assert.NotNull(intervalProp)
        Assert.NotNull(isSprintProp)
        Assert.NotNull(lastElapsedProp)

        let resolveInterval (posture: PatrolPostureKind) =
            resolveIntervalMethod.Invoke(null, [| box posture |]) :?> float32

        let computePhase (actorId: string) (intervalSec: float32) =
            computePhaseMethod.Invoke(null, [| box actorId; box intervalSec |]) :?> float32

        let createTracker () = Activator.CreateInstance(trackerType)

        let evaluate (tracker: obj) (snap: SimulationSnapshotDto) (isOnScreenFn: Func<Vec3, bool>) =
            let rawList = evaluateMethod.Invoke(null, [| tracker; box snap; box isOnScreenFn |]) :?> System.Collections.IEnumerable
            [ for item in rawList do
                yield
                    (actorIdProp.GetValue(item) :?> string,
                     cueKeyProp.GetValue(item) :?> string,
                     intervalProp.GetValue(item) :?> float32,
                     isSprintProp.GetValue(item) :?> bool) ]

        // Cadence interval verification
        let walkInterval = resolveInterval PatrolPostureKind.Patrolling
        let engagingInterval = resolveInterval PatrolPostureKind.Engaging
        let fallbackInterval = resolveInterval PatrolPostureKind.FallingBack
        let routingInterval = resolveInterval PatrolPostureKind.Routing
        Assert.InRange(float walkInterval, 0.40, 0.70)
        Assert.Equal(walkInterval, engagingInterval, 4)
        Assert.InRange(float fallbackInterval, 0.20, float walkInterval - 0.08)
        Assert.Equal(fallbackInterval, routingInterval, 4)

        // Deterministic staggered initial phases across patrol-1..patrol-6
        let phases1 = [ 1 .. 6 ] |> List.map (fun i -> computePhase $"patrol-{i}" walkInterval)
        let phases2 = [ 1 .. 6 ] |> List.map (fun i -> computePhase $"patrol-{i}" walkInterval)
        Assert.Equal<float32 list>(phases1, phases2)
        Assert.True(phases1 |> List.forall (fun p -> p >= 0.0f && p < walkInterval))
        Assert.True((phases1 |> List.distinct |> List.length) >= 5, "Expected distinct initial phase offsets across patrol-1..6")

        let offScreen = Func<Vec3, bool>(fun _ -> false)
        let onScreen = Func<Vec3, bool>(fun _ -> true)
        let tracker = createTracker ()
        let noCmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> = Array.empty

        let sensorsWithNav (extraSightlines: SightlineEntryDto[]) (state: SimulationState) =
            let snap = Interop.ToSnapshot(state)
            let steers =
                snap.Patrol
                |> Array.choose (fun p ->
                    if p.Hp > 0 && p.HasMoveTarget then
                        let delta = Vec3.flattenXZ (Vec3.sub p.MoveTarget p.Position)
                        if Vec3.lengthSq delta > 1e-6f then
                            Some { ActorId = p.Id; Steer = Vec3.normalize delta }
                        else
                            None
                    else
                        None)
            SensorSnapshotDto(steers, extraSightlines)

        // Bivouac: warmers (patrol-1..3) stay silent; sentries (patrol-4..6) emit staggered walking footsteps
        let mutable bivouacState = Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.Bivouac))
        let bivouacInitSnap = Interop.ToSnapshot(bivouacState)
        Assert.Empty(evaluate tracker bivouacInitSnap offScreen)

        let bivouacTickFireSets = ResizeArray<Set<string>>()
        let bivouacEmittedByActor = System.Collections.Generic.Dictionary<string, int>()
        let validCueKeys = Set.ofList [ "sfx_patrol_footstep_1"; "sfx_patrol_footstep_2"; "sfx_patrol_footstep_3" ]

        let getCount (dict: System.Collections.Generic.Dictionary<string, int>) (key: string) =
            match dict.TryGetValue(key) with
            | true, v -> v
            | false, _ -> 0

        for _ in 1 .. 100 do
            let stepRes = Interop.Step bivouacState 0.05f noCmds (sensorsWithNav Array.empty bivouacState)
            bivouacState <- stepRes.State
            let cues = evaluate tracker stepRes.Snapshot offScreen
            if not (List.isEmpty cues) then
                bivouacTickFireSets.Add(cues |> List.map (fun (id, _, _, _) -> id) |> Set.ofList)
            for (actorId, cueKey, intervalSec, isSprint) in cues do
                Assert.Contains(cueKey, validCueKeys)
                Assert.Equal(walkInterval, intervalSec, 4)
                Assert.False(isSprint)
                bivouacEmittedByActor.[actorId] <- getCount bivouacEmittedByActor actorId + 1

        Assert.False(bivouacEmittedByActor.ContainsKey("patrol-1"), "Campfire warmer patrol-1 must stay silent")
        Assert.False(bivouacEmittedByActor.ContainsKey("patrol-2"), "Campfire warmer patrol-2 must stay silent")
        Assert.False(bivouacEmittedByActor.ContainsKey("patrol-3"), "Campfire warmer patrol-3 must stay silent")
        Assert.True(getCount bivouacEmittedByActor "patrol-4" >= 2, "Sentry patrol-4 should step")
        Assert.True(getCount bivouacEmittedByActor "patrol-5" >= 2, "Sentry patrol-5 should step")
        Assert.True(getCount bivouacEmittedByActor "patrol-6" >= 2, "Sentry patrol-6 should step")
        Assert.True(
            bivouacTickFireSets |> Seq.exists (fun s -> s.Count < 3),
            "Expected staggered initial phases so sentries do not all fire on the exact same tick")

        // AC-2 / AC-3: dt == 0 command preview emits zero cues
        let previewSnap = Interop.PreviewCommands bivouacState [| PlayerCommandDto.Move("soldier-1", Vec3.create 0.0f 0.0f 10.0f) |]
        Assert.Empty(evaluate tracker previewSnap offScreen)

        // AC-3: Scenario reset (ElapsedSeconds jumps backwards to 0.0f) resets tracker cleanly without phantom teleport steps
        let mutable sweepState = Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep))
        let sweepInitSnap = Interop.ToSnapshot(sweepState)
        Assert.Empty(evaluate tracker sweepInitSnap offScreen)
        Assert.Equal(0.0f, lastElapsedProp.GetValue(tracker) :?> float32, 4)

        // VillageSweep: track marching vs dwelling silence
        let mutable sawDwellingSilence = false
        let sweepEmittedCount = System.Collections.Generic.Dictionary<string, int>()
        let sweepTickCounts = ResizeArray<int>()
        for _ in 1 .. 200 do
            let stepRes = Interop.Step sweepState 0.05f noCmds (sensorsWithNav Array.empty sweepState)
            sweepState <- stepRes.State
            let cues = evaluate tracker stepRes.Snapshot offScreen
            if not (List.isEmpty cues) then
                sweepTickCounts.Add(cues.Length)
            let cueActors = cues |> List.map (fun (id, _, _, _) -> id) |> Set.ofList
            for p in stepRes.Snapshot.Patrol do
                if not p.HasMoveTarget then
                    Assert.DoesNotContain(p.Id, cueActors)
                    sawDwellingSilence <- true
            for (actorId, _, _, _) in cues do
                sweepEmittedCount.[actorId] <- getCount sweepEmittedCount actorId + 1

        Assert.True(sawDwellingSilence, "Expected at least one sweeper to enter waypoint dwell with HasMoveTarget = false and emit 0 footsteps")
        for i in 1 .. 6 do
            Assert.True(getCount sweepEmittedCount $"patrol-{i}" >= 3, $"Expected patrol-{i} to emit footsteps during VillageSweep")
        Assert.True(sweepTickCounts |> Seq.exists (fun c -> c < 6), "Expected 6 VillageSweep patrol members to step out of phase")

        // Spotted & on-screen vs spotted & off-screen vs unspotted & on-screen vs downed
        let cloneSnapWithPatrol (patrolArr: PatrolMemberSnapshotDto[]) (snap: SimulationSnapshotDto) =
            SimulationSnapshotDto(
                snap.ElapsedSeconds,
                snap.Soldiers,
                patrolArr,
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

        let gateTracker = createTracker ()
        let gateCfg = Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)
        let mutable gateState = Interop.CreateSlice1Scenario(gateCfg)
        let gateInit = Interop.ToSnapshot(gateState)
        Assert.Empty(evaluate gateTracker gateInit offScreen)

        let mutPatrolsFor (isSpottedFn: string -> bool) (hpFn: string -> int -> int) (snap: SimulationSnapshotDto) =
            let updated =
                snap.Patrol
                |> Array.map (fun p ->
                    { p with
                        IsSpotted = isSpottedFn p.Id
                        Hp = hpFn p.Id p.Hp })
            cloneSnapWithPatrol updated snap

        let mutable spottedOffScreenCount = 0
        let mutable unspottedOnScreenCount = 0
        for _ in 1 .. 25 do
            let stepRes = Interop.Step gateState 0.05f noCmds (sensorsWithNav Array.empty gateState)
            gateState <- stepRes.State
            // patrol-1: spotted + on-screen (MUST be silent)
            // patrol-2: spotted + off-screen (MUST emit)
            // patrol-3: unspotted + on-screen (MUST emit)
            // patrol-4: downed Hp=0 (MUST be silent)
            let modified =
                stepRes.Snapshot
                |> mutPatrolsFor
                    (fun id -> id = "patrol-1" || id = "patrol-2")
                    (fun id hp -> if id = "patrol-4" then 0 else hp)
            let screenFn = Func<Vec3, bool>(fun pos ->
                let p1 = modified.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
                let p3 = modified.Patrol |> Array.find (fun p -> p.Id = "patrol-3")
                let d1 = abs (pos.X - p1.Position.X) + abs (pos.Z - p1.Position.Z)
                let d3 = abs (pos.X - p3.Position.X) + abs (pos.Z - p3.Position.Z)
                d1 < 0.01f || d3 < 0.01f)
            let cues = evaluate gateTracker modified screenFn
            for (actorId, _, _, _) in cues do
                Assert.NotEqual<string>("patrol-1", actorId)
                Assert.NotEqual<string>("patrol-4", actorId)
                if actorId = "patrol-2" then spottedOffScreenCount <- spottedOffScreenCount + 1
                if actorId = "patrol-3" then unspottedOnScreenCount <- unspottedOnScreenCount + 1

        Assert.True(spottedOffScreenCount >= 1, "Expected spotted off-screen patrol-2 to emit footsteps")
        Assert.True(unspottedOnScreenCount >= 1, "Expected unspotted on-screen patrol-3 to emit footsteps")

        // FallingBack cadence speedup via real Interop.Step combat (2 casualties trigger FallingBack)
        let baseCfg = Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)
        let ambushCfg =
            { baseCfg with
                WeaponDamage = 60
                SoldierWeaponCooldownSeconds = 0.25f
                Soldiers =
                    [| { Id = "soldier-1"; Position = Vec3.create -9.5f 0.0f -16.0f }
                       { Id = "soldier-2"; Position = Vec3.create -3.5f 0.0f -16.5f }
                       { Id = "soldier-3"; Position = Vec3.create 1.5f 0.0f -17.0f }
                       { Id = "soldier-4"; Position = Vec3.create 3.5f 0.0f -19.0f } |] }
        let mutable fbState = Interop.CreateSlice1Scenario(ambushCfg)
        let fbTracker = createTracker ()
        Assert.Empty(evaluate fbTracker (Interop.ToSnapshot(fbState)) offScreen)

        let sightlines =
            [| for s in ambushCfg.Soldiers do
                for p in ambushCfg.Patrol do
                    yield { ObserverId = s.Id; TargetId = p.Id; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 4.0f } |]
        let ambushSensors = SensorSnapshotDto(Array.empty, sightlines)

        let mutable sawFallbackSprintCue = false
        for tick in 1 .. 60 do
            let cmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> =
                if tick = 1 then
                    [| PlayerCommandDto.Attack("soldier-1", "patrol-1")
                       PlayerCommandDto.Attack("soldier-2", "patrol-2") |]
                else
                    Array.empty
            let stepRes = Interop.Step fbState 0.1f cmds (sensorsWithNav sightlines fbState)
            fbState <- stepRes.State
            let cues = evaluate fbTracker stepRes.Snapshot offScreen
            if stepRes.Snapshot.PatrolFallbackState = PatrolFallbackState.FallingBack then
                for (_, _, intervalSec, isSprint) in cues do
                    Assert.Equal(fallbackInterval, intervalSec, 4)
                    Assert.True(isSprint)
                    sawFallbackSprintCue <- true

        Assert.True(sawFallbackSprintCue, "Expected FallingBack survivors to emit faster sprint-cadence footsteps")

        // Routing posture cadence check
        let routingTracker = createTracker ()
        let r0 = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.VillageSweep)))
        Assert.Empty(evaluate routingTracker r0 offScreen)
        let routingPatrols =
            r0.Patrol
            |> Array.map (fun p ->
                { p with
                    Position = Vec3.create p.Position.X p.Position.Y (p.Position.Z - 2.5f)
                    Posture = PatrolPostureKind.Routing
                    HasMoveTarget = true
                    IsSpotted = false })
        let r1 =
            SimulationSnapshotDto(
                0.40f,
                r0.Soldiers,
                routingPatrols,
                true,
                MissionOutcomeKind.InProgress,
                r0.PatrolRetreatExit,
                r0.HasBergenCache,
                r0.BergenCachePosition,
                r0.FirstAidKits,
                r0.ExtractedSoldierIds,
                r0.LostSoldierIds,
                r0.Drone,
                r0.Weather,
                r0.EffectiveSightRange,
                r0.Roe,
                r0.PatrolGoal,
                r0.HasCampfire,
                r0.CampfirePosition,
                r0.PatrolFallbackState)
        let routingCues = evaluate routingTracker r1 offScreen
        Assert.NotEmpty(routingCues)
        for (_, _, intervalSec, isSprint) in routingCues do
            Assert.Equal(routingInterval, intervalSec, 4)
            Assert.True(isSprint)
    finally
        loadCtx.Unload()

[<Fact>]
let ``ThreatAudioPresenter_routes_distant_3D_gunfire_only_for_unspotted_or_offscreen_patrol_ShotFired_events`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    // 1. AC-1: 2 distinct non-silent 16-bit PCM .wav distant rifle report files + .wav.import + PROVENANCE.md
    let distantFireFiles =
        [ "sfx_patrol_distant_fire.wav"
          "sfx_patrol_distant_fire_2.wav" ]

    let wavDigests =
        distantFireFiles
        |> List.map (fun fileName ->
            let wavPath = Path.Combine(audioDir, fileName)
            assertValidPcm16NonSilentWav 0.20 2.50 wavPath
            let importPath = wavPath + ".import"
            Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
            Assert.Contains(fileName, provenanceText)
            sha256Hex wavPath)

    Assert.Equal(2, wavDigests |> List.distinct |> List.length)

    // 2. AC-2 / AC-3: ThreatAudioPresenter.cs source invariants & CombatAudioPresenter untouched
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "ThreatAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("DistantGunfireUnitSize", presenterText)
    Assert.Contains("DistantGunfireMaxDistance", presenterText)
    Assert.Contains("DistantGunfireHeightOffsetY", presenterText)
    Assert.Contains("ResolveDistantPatrolShotCueKeys", presenterText)
    Assert.Contains("ResolveThreatShooterWorldPosition", presenterText)
    Assert.Contains("ActiveDistantGunfire3DPlayerCount", presenterText)
    Assert.Contains("DistantGunfirePlayers", presenterText)
    Assert.Contains("sfx_patrol_distant_fire", presenterText)
    Assert.Contains("sfx_patrol_distant_fire_2", presenterText)
    Assert.Contains("SimEventKind.ShotFired", presenterText)
    Assert.DoesNotContain(".Visible =", presenterText)

    // 3. AC-2 / AC-3: Compiled StayBehind.dll reflection against real Interop.Step ShotFired events
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindDistantGunfireTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter", throwOnError = true)
        let combatPresenterType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)

        let maxDistField = presenterType.GetField("DistantGunfireMaxDistance", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(maxDistField)
        let maxDistance = maxDistField.GetValue(null) :?> float32
        Assert.True(maxDistance >= 75.0f, $"Expected DistantGunfireMaxDistance >= 75.0f, got {maxDistance}")

        let resolveDistantMethod =
            presenterType.GetMethod("ResolveDistantPatrolShotCueKeys", BindingFlags.Public ||| BindingFlags.Static)
        let resolveShooterPosMethod =
            presenterType.GetMethod("ResolveThreatShooterWorldPosition", BindingFlags.Public ||| BindingFlags.Static)
        let combatResolveMethod =
            combatPresenterType.GetMethod("ResolveShotFiredCueKeys", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveDistantMethod)
        Assert.NotNull(resolveShooterPosMethod)
        Assert.NotNull(combatResolveMethod)

        let resolveDistant (snapshot: SimulationSnapshotDto) (ev: SimEventDto) (isOnScreen: bool) =
            resolveDistantMethod.Invoke(null, [| box snapshot; box ev; box isOnScreen |]) :?> string[]

        let resolveShooterPos (ev: SimEventDto) (groundY: float32) =
            resolveShooterPosMethod.Invoke(null, [| box ev; box groundY |]) :?> Vec3

        let resolveCombat (snapshot: SimulationSnapshotDto) (ev: SimEventDto) (isOnScreen: bool) =
            combatResolveMethod.Invoke(null, [| box snapshot; box ev; box isOnScreen |]) :?> string[]

        // Run real Interop.Step to produce soldier-* and patrol-* ShotFired events
        let cfg : CombatScenarioConfigDto =
            { BaseMoveSpeed = 4.0f
              ArrivalRadius = 0.25f
              MaxSightRange = 30.0f
              WeaponRange = 25.0f
              WeaponCooldownSeconds = 0.5f
              WeaponDamage = 15
              Seed = 77u
              Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 5.0f } |]
              Patrol = [| { Id = "patrol-1"; Position = Vec3.create 3.0f 0.0f -12.0f } |] }

        let mutable state = Interop.CreateCombatScenario(cfg)
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"; TargetId = "patrol-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 17.26f }
                   { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 17.26f } |])

        let mutable soldierShot : SimEventDto option = None
        let mutable patrolShot : SimEventDto option = None
        let mutable latestSnapshot = Interop.ToSnapshot(state)

        for _ in 1 .. 25 do
            let step = Interop.Step state 0.1f Array.empty sensors
            state <- step.State
            latestSnapshot <- step.Snapshot
            for ev in step.Events do
                if ev.Kind = SimEventKind.ShotFired then
                    if ev.ActorId.StartsWith("soldier-", StringComparison.Ordinal) && soldierShot.IsNone then
                        soldierShot <- Some ev
                    elif ev.ActorId.StartsWith("patrol-", StringComparison.Ordinal) && patrolShot.IsNone then
                        patrolShot <- Some ev

        Assert.True(soldierShot.IsSome, "Expected Interop.Step to produce a soldier ShotFired event")
        Assert.True(patrolShot.IsSome, "Expected Interop.Step to produce a patrol ShotFired event")

        let sEv = soldierShot.Value
        let pEv = patrolShot.Value

        let withPatrolSpotted (isSpotted: bool) (snap: SimulationSnapshotDto) =
            let updatedPatrol =
                snap.Patrol
                |> Array.map (fun p -> { p with IsSpotted = isSpotted })
            SimulationSnapshotDto(
                snap.ElapsedSeconds,
                snap.Soldiers,
                updatedPatrol,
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

        let unspottedSnap = withPatrolSpotted false latestSnapshot
        let spottedSnap = withPatrolSpotted true latestSnapshot
        let validDistantKeys = Set.ofList [ "sfx_patrol_distant_fire"; "sfx_patrol_distant_fire_2" ]

        // Soldier ShotFired: always suppressed in ThreatAudioPresenter
        Assert.Empty(resolveDistant unspottedSnap sEv false)
        Assert.Empty(resolveDistant spottedSnap sEv true)

        // Patrol ShotFired:
        // 1) Unspotted + on-screen -> plays distant cue
        let unspottedOnScreenCues = resolveDistant unspottedSnap pEv true
        Assert.Single(unspottedOnScreenCues) |> ignore
        Assert.Contains(unspottedOnScreenCues.[0], validDistantKeys)

        // 2) Spotted + off-screen -> plays distant cue
        let spottedOffScreenCues = resolveDistant spottedSnap pEv false
        Assert.Single(spottedOffScreenCues) |> ignore
        Assert.Contains(spottedOffScreenCues.[0], validDistantKeys)

        // 3) Unspotted + off-screen -> plays distant cue
        let unspottedOffScreenCues = resolveDistant unspottedSnap pEv false
        Assert.Single(unspottedOffScreenCues) |> ignore
        Assert.Contains(unspottedOffScreenCues.[0], validDistantKeys)

        // 4) Spotted + on-screen -> suppressed (no duplicate distant cue)
        Assert.Empty(resolveDistant spottedSnap pEv true)

        // Non-ShotFired events -> suppressed
        let nonShotEv = { pEv with Kind = SimEventKind.ActorDamaged }
        Assert.Empty(resolveDistant unspottedSnap nonShotEv false)

        // Shooter origin resolution at ev.Position + muzzle height
        let worldPos = resolveShooterPos pEv 0.75f
        Assert.Equal(pEv.Position.X, worldPos.X, 4)
        Assert.Equal(0.75f + 1.1f, worldPos.Y, 4)
        Assert.Equal(pEv.Position.Z, worldPos.Z, 4)

        // CombatAudioPresenter remains unchanged (returns only inbound impact for patrol-*, rifle for soldier-*)
        let expectedImpact = if pEv.Hit then "sfx_impact_hit" else "sfx_impact_miss"
        Assert.Equal<string[]>([| expectedImpact |], resolveCombat unspottedSnap pEv false)
        Assert.Equal<string[]>([| "sfx_rifle_uk" |], resolveCombat spottedSnap sEv true)
    finally
        loadCtx.Unload()
