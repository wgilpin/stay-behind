module StayBehind.Core.Tests.CombatSfxTests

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

let private sha256Hex (path: string) =
    use stream = File.OpenRead(path)
    use sha = SHA256.Create()
    let hash = sha.ComputeHash(stream)
    BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant()

let private assertValidPcm16NonSilentWav (wavPath: string) =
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
    Assert.True(durationSec >= 0.05 && durationSec <= 3.0, $"Unexpected WAV duration {durationSec:F3}s in {wavPath}")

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
let ``StayBehind_Core_and_Interop_remain_unmodified_in_Phase_08`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")

    let expectedDigests =
        Map.ofList
            [ "Ai.fs", "f201bb77e0edc5737347c90505fffd094728e76a7f358b00dbc13045bc74567a"
              "Combat.fs", "dc4cd462693bbb0c5d25e9aa7dca8b20ca2311e1b3ae171fabe8449e8086d9b3"
              "Domain.fs", "5ea679a7f3670623e6094b669bc3fb12d37c84e080f2b0350a63e95e29c082ac"
              "Interop.fs", "e54adaeafe910dbb2c5d9c1e7081349ca12475be34a1dbaa91802da7cf161c65"
              "Primitives.fs", "9f566292cdeeb50d692be932ae12e9407f03fffea176c458e0ac87b00670d940"
              "Readiness.fs", "12cfc71e9202b8cb4f84010afea25c9f51fb08541deb596247044950deec5764"
              "Simulation.fs", "85b35965d11ed99428fb23a9ea35003945dde728d79e4ae8b869b3b47eb22391"
              "Weather.fs", "48d0b9aac7817cf54aaa8e52993021eef7711402d76b85dd58efaef4641a1499"
              "StayBehind.Core.fsproj", "da40b6aadbf91f1f67dd8b17f2a39cb8d095ffde82a04f3f935778d107a4d5d2" ]

    let actualFiles =
        Directory.GetFiles(coreDir)
        |> Array.filter (fun p -> p.EndsWith(".fs", StringComparison.Ordinal) || p.EndsWith(".fsproj", StringComparison.Ordinal))
        |> Array.map Path.GetFileName
        |> Set.ofArray

    let expectedFiles = expectedDigests |> Map.keys |> Set.ofSeq
    Assert.Equal<Set<string>>(expectedFiles, actualFiles)

    for KeyValue(fileName, expectedSha) in expectedDigests do
        let fullPath = Path.Combine(coreDir, fileName)
        Assert.Equal(expectedSha, sha256Hex fullPath)

    let coreAssembly = typeof<SimulationState>.Assembly
    let referencedNames =
        coreAssembly.GetReferencedAssemblies()
        |> Array.map (fun a -> a.Name)

    Assert.DoesNotContain(referencedNames, fun name -> not (isNull name) && name.Contains("GodotSharp"))

[<Fact>]
let ``Audio_bus_listener_wav_assets_and_CombatAudioPresenter_wire_ShotFired_gunshots_impacts_and_pause_sync`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // 1. AC-2: default_bus_layout.tres and project.godot registration
    let busLayoutPath = Path.Combine(gameDir, "default_bus_layout.tres")
    Assert.True(File.Exists(busLayoutPath), $"Expected default_bus_layout.tres at {busLayoutPath}")
    let busText = File.ReadAllText(busLayoutPath)
    Assert.Contains("""[gd_resource type="AudioBusLayout" """, busText)
    Assert.Contains("CombatSfx", busText)
    Assert.Contains("Stings", busText)
    Assert.Contains("Master", busText)

    let projectGodotPath = Path.Combine(gameDir, "project.godot")
    let projectText = File.ReadAllText(projectGodotPath)
    Assert.Contains("[audio]", projectText)
    Assert.Contains("""buses/default_bus_layout="res://default_bus_layout.tres" """.TrimEnd(), projectText)

    // 2. AC-2: Assets/Audio/*.wav, .wav.import, PROVENANCE.md
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    Assert.True(Directory.Exists(audioDir), $"Expected audio directory at {audioDir}")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    let requiredWavs =
        [ "sfx_rifle_uk.wav"
          "sfx_rifle_patrol.wav"
          "sfx_impact_hit.wav"
          "sfx_impact_miss.wav" ]

    for wavName in requiredWavs do
        let wavPath = Path.Combine(audioDir, wavName)
        assertValidPcm16NonSilentWav wavPath
        let importPath = wavPath + ".import"
        Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
        Assert.Contains(wavName, provenanceText)

    // 3. AC-2: FarmsteadSlice1.tscn AudioListener3D + CombatAudioPresenter + zero BoxMesh + untouched NavMesh
    let tscnPath = Path.Combine(gameDir, "Scenes", "Maps", "FarmsteadSlice1.tscn")
    let tscnText = File.ReadAllText(tscnPath)
    Assert.DoesNotContain("BoxMesh", tscnText)
    Assert.Contains("""[sub_resource type="NavigationMesh" id="NavigationMesh_farmstead"]""", tscnText)
    Assert.Contains("res://Scripts/Presentation/CombatAudioPresenter.cs", tscnText)

    let listenerRx = Regex("""\[node name="AudioListener3D" type="AudioListener3D" parent="IsometricCameraRig"\]([\s\S]*?)(?=\n\[node |\z)""")
    let listenerMatch = listenerRx.Match(tscnText)
    Assert.True(listenerMatch.Success, "Expected AudioListener3D under IsometricCameraRig in FarmsteadSlice1.tscn")
    Assert.Contains("current = true", listenerMatch.Value)
    Assert.Contains("0.707107", listenerMatch.Value)

    let audioPresenterRx = Regex("""\[node name="CombatAudioPresenter" type="Node3D" parent="\."\]([\s\S]*?)(?=\n\[node |\z)""")
    Assert.True(audioPresenterRx.Match(tscnText).Success, "Expected CombatAudioPresenter Node3D directly under FarmsteadSlice1 root")
    Assert.DoesNotContain("""parent="NavigationRegion3D/CombatAudioPresenter""", tscnText)

    let hudTscnPath = Path.Combine(gameDir, "Scenes", "Ui", "TacticalHud.tscn")
    let hudText = File.ReadAllText(hudTscnPath)
    Assert.DoesNotContain("audio_listener_enable_3d = true", hudText)

    // 4. AC-3: SimulationHost.cs StepEventsDispatched + CombatAudioPresenter.cs wiring
    let simHostPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs")
    let simHostText = File.ReadAllText(simHostPath)
    Assert.Contains("StepEventsDispatched", simHostText)

    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "CombatAudioPresenter.cs")
    Assert.True(File.Exists(presenterPath), $"Expected CombatAudioPresenter.cs at {presenterPath}")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("StepEventsDispatched", presenterText)
    Assert.Contains("PauseChanged", presenterText)
    Assert.Contains("StreamPaused", presenterText)
    Assert.Contains("AudioStreamPlayer3D", presenterText)
    Assert.Contains("CombatSfx", presenterText)
    Assert.Contains("Active3DPlayerCount", presenterText)
    Assert.Contains("AreStreamsPaused", presenterText)
    Assert.Contains("PlayedCueHistory", presenterText)
    Assert.Contains("ResolveShotFiredCueKeys", presenterText)

    // 5. AC-3: Compiled StayBehind.dll reflection + real Interop.Step ShotFired events
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindCombatSfxTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let resolveMethod = presenterType.GetMethod("ResolveShotFiredCueKeys", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveMethod)

        let resolve (snapshot: SimulationSnapshotDto) (ev: SimEventDto) (isPatrolOnScreen: bool) =
            resolveMethod.Invoke(null, [| box snapshot; box ev; box isPatrolOnScreen |]) :?> string[]

        // Run real Interop.Step to produce a ShotFired event
        let cfg : CombatScenarioConfigDto =
            { BaseMoveSpeed = 4.0f
              ArrivalRadius = 0.25f
              MaxSightRange = 30.0f
              WeaponRange = 25.0f
              WeaponCooldownSeconds = 0.5f
              WeaponDamage = 15
              Seed = 42u
              Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
              Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -10.0f } |] }

        let mutable state = Interop.CreateCombatScenario(cfg)
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"; TargetId = "patrol-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f } |])

        let mutable soldierShot : SimEventDto option = None
        let mutable patrolShot : SimEventDto option = None
        let mutable latestSnapshot = Interop.ToSnapshot(state)

        for _ in 1 .. 20 do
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

        // Soldier shot: UK rifle + hit/miss impact regardless of isPatrolOnScreen
        let sEv = soldierShot.Value
        let sCues = resolve latestSnapshot sEv false
        Assert.Equal(2, sCues.Length)
        Assert.Equal("sfx_rifle_uk", sCues.[0])
        Assert.Equal((if sEv.Hit then "sfx_impact_hit" else "sfx_impact_miss"), sCues.[1])

        // Spotted & on-screen patrol shot: patrol AK + hit/miss impact
        let pEv = patrolShot.Value
        let pCuesVisible = resolve latestSnapshot pEv true
        Assert.Equal(2, pCuesVisible.Length)
        Assert.Equal("sfx_rifle_patrol", pCuesVisible.[0])
        Assert.Equal((if pEv.Hit then "sfx_impact_hit" else "sfx_impact_miss"), pCuesVisible.[1])

        // Spotted but off-screen patrol shot: shooter gunshot suppressed, impact still resolves
        let pCuesOffScreen = resolve latestSnapshot pEv false
        Assert.Single(pCuesOffScreen) |> ignore
        Assert.Equal((if pEv.Hit then "sfx_impact_hit" else "sfx_impact_miss"), pCuesOffScreen.[0])

        // Unspotted patrol shot (even if on-screen): shooter gunshot suppressed
        let unspottedPatrol =
            latestSnapshot.Patrol
            |> Array.map (fun p -> { p with IsSpotted = false })
        let unspottedSnapshot =
            SimulationSnapshotDto(
                latestSnapshot.ElapsedSeconds,
                latestSnapshot.Soldiers,
                unspottedPatrol,
                latestSnapshot.IsPatrolRouted,
                latestSnapshot.Outcome,
                latestSnapshot.PatrolRetreatExit,
                latestSnapshot.HasBergenCache,
                latestSnapshot.BergenCachePosition,
                latestSnapshot.FirstAidKits,
                latestSnapshot.ExtractedSoldierIds,
                latestSnapshot.LostSoldierIds,
                latestSnapshot.Drone,
                latestSnapshot.Weather,
                latestSnapshot.EffectiveSightRange)
        let pCuesUnspotted = resolve unspottedSnapshot pEv true
        Assert.Single(pCuesUnspotted) |> ignore
        Assert.Equal((if pEv.Hit then "sfx_impact_hit" else "sfx_impact_miss"), pCuesUnspotted.[0])
    finally
        loadCtx.Unload()

[<Fact>]
let ``CombatAudioPresenter_routes_ActorDamaged_grunts_ActorDowned_screams_and_AllyRevived_without_lethal_double_stack`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // 1. AC-1: Assets/Audio/*.wav, .wav.import, PROVENANCE.md
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    let requiredWavs =
        [ "sfx_hit_grunt.wav"
          "sfx_downed_uk.wav"
          "sfx_downed_patrol.wav"
          "sfx_ally_revived.wav" ]

    for wavName in requiredWavs do
        let wavPath = Path.Combine(audioDir, wavName)
        assertValidPcm16NonSilentWav wavPath
        let importPath = wavPath + ".import"
        Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
        Assert.Contains(wavName, provenanceText)

    // 2. AC-2: CombatAudioPresenter.cs methods & compiled StayBehind.dll routing
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "CombatAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("ActorDamaged", presenterText)
    Assert.Contains("ActorDowned", presenterText)
    Assert.Contains("AllyRevived", presenterText)
    Assert.Contains("ResolveWoundAndRevivalCueKeys", presenterText)
    Assert.Contains("ResolveAllyRevivedSimPosition", presenterText)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindWoundsSfxTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let resolveWoundMethod = presenterType.GetMethod("ResolveWoundAndRevivalCueKeys", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveWoundMethod)
        let resolveRevivePosMethod = presenterType.GetMethod("ResolveAllyRevivedSimPosition", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveRevivePosMethod)

        let resolveWound (snapshot: SimulationSnapshotDto) (tickEvents: SimEventDto[]) (ev: SimEventDto) (isPatrolOnScreen: bool) =
            resolveWoundMethod.Invoke(null, [| box snapshot; box tickEvents; box ev; box isPatrolOnScreen |]) :?> string[]

        let resolveRevivePos (snapshot: SimulationSnapshotDto) (ev: SimEventDto) =
            resolveRevivePosMethod.Invoke(null, [| box snapshot; box ev |]) :?> Vec3

        // Run real Interop.Step to produce non-lethal ActorDamaged, lethal ActorDamaged + ActorDowned, and AllyRevived
        let cfg : SurvivalScenarioConfigDto =
            { BaseMoveSpeed = 4.0f
              ArrivalRadius = 0.25f
              MaxSightRange = 30.0f
              WeaponRange = 25.0f
              WeaponCooldownSeconds = 0.25f
              WeaponDamage = 35
              Seed = 7u
              PatrolRetreatExit = Vec3.create 0.0f 0.0f -40.0f
              StartCarryingBergens = false
              FirstAidKits = 2
              Soldiers =
                  [| { Id = "soldier-1"; Position = Vec3.create 5.0f 0.0f 5.0f }
                     { Id = "soldier-2"; Position = Vec3.create 6.0f 0.0f 5.0f } |]
              Patrol =
                  [| { Id = "patrol-1"; Position = Vec3.create 5.0f 0.0f -5.0f; Waypoints = [| Vec3.create 5.0f 0.0f -5.0f |] } |] }

        let mutable state = Interop.CreateSurvivalScenario(cfg)
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"; TargetId = "patrol-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "soldier-2"; TargetId = "patrol-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "patrol-1"; TargetId = "soldier-2"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f } |])

        let mutable nonLethalBatch : (SimulationSnapshotDto * SimEventDto[] * SimEventDto) option = None
        let mutable lethalBatch : (SimulationSnapshotDto * SimEventDto[] * SimEventDto * SimEventDto) option = None

        for _ in 1 .. 60 do
            let step = Interop.Step state 0.1f Array.empty sensors
            state <- step.State
            let damaged = step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ActorDamaged)
            let downed = step.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ActorDowned)

            for d in damaged do
                if d.RemainingHp > 0 && nonLethalBatch.IsNone then
                    nonLethalBatch <- Some (step.Snapshot, step.Events, d)
                elif d.RemainingHp = 0 && lethalBatch.IsNone then
                    match downed |> Array.tryFind (fun k -> k.ActorId = d.ActorId) with
                    | Some k -> lethalBatch <- Some (step.Snapshot, step.Events, d, k)
                    | None -> ()

        Assert.True(nonLethalBatch.IsSome, "Expected Interop.Step to produce a non-lethal ActorDamaged event")
        Assert.True(lethalBatch.IsSome, "Expected Interop.Step to produce a lethal ActorDamaged + ActorDowned pair")

        // Non-lethal ActorDamaged emits hit grunt (if patrol, gated by spotted + on-screen)
        let (nlSnap, nlEvents, nlDamaged) = nonLethalBatch.Value
        let nlCuesVisible = resolveWound nlSnap nlEvents nlDamaged true
        Assert.Single(nlCuesVisible) |> ignore
        Assert.Equal("sfx_hit_grunt", nlCuesVisible.[0])

        if nlDamaged.ActorId.StartsWith("patrol-", StringComparison.Ordinal) then
            Assert.Empty(resolveWound nlSnap nlEvents nlDamaged false)

        // Lethal ActorDamaged + ActorDowned in same tick: ActorDamaged suppressed, only ActorDowned scream plays
        let (lSnap, lEvents, lDamaged, lDowned) = lethalBatch.Value
        Assert.Empty(resolveWound lSnap lEvents lDamaged true)
        let downedCues = resolveWound lSnap lEvents lDowned true
        Assert.Single(downedCues) |> ignore
        let expectedScream =
            if lDowned.ActorId.StartsWith("soldier-", StringComparison.Ordinal) then "sfx_downed_uk"
            else "sfx_downed_patrol"
        Assert.Equal(expectedScream, downedCues.[0])

        // Synthetic UK & Patrol ActorDowned gating checks
        let ukDownedEv =
            { Kind = SimEventKind.ActorDowned
              ActorId = "soldier-1"
              TargetId = ""
              Position = Vec3.create 5.0f 0.0f 5.0f
              TargetPosition = Vec3.zero
              Hit = false
              Damage = 0
              RemainingHp = 0 }
        let ukDamagedLethalEv =
            { Kind = SimEventKind.ActorDamaged
              ActorId = "soldier-1"
              TargetId = ""
              Position = Vec3.create 5.0f 0.0f 5.0f
              TargetPosition = Vec3.zero
              Hit = true
              Damage = 100
              RemainingHp = 0 }
        let ukBatch = [| ukDamagedLethalEv; ukDownedEv |]
        Assert.Empty(resolveWound lSnap ukBatch ukDamagedLethalEv true)
        Assert.Equal<string[]>([| "sfx_downed_uk" |], resolveWound lSnap ukBatch ukDownedEv true)

        let patrolDownedEv =
            { Kind = SimEventKind.ActorDowned
              ActorId = "patrol-1"
              TargetId = ""
              Position = Vec3.create 5.0f 0.0f -5.0f
              TargetPosition = Vec3.zero
              Hit = false
              Damage = 0
              RemainingHp = 0 }
        Assert.Equal<string[]>([| "sfx_downed_patrol" |], resolveWound lSnap [| patrolDownedEv |] patrolDownedEv true)
        Assert.Empty(resolveWound lSnap [| patrolDownedEv |] patrolDownedEv false)

        let unspottedSnapshot =
            SimulationSnapshotDto(
                lSnap.ElapsedSeconds,
                lSnap.Soldiers,
                lSnap.Patrol |> Array.map (fun p -> { p with IsSpotted = false }),
                lSnap.IsPatrolRouted,
                lSnap.Outcome,
                lSnap.PatrolRetreatExit,
                lSnap.HasBergenCache,
                lSnap.BergenCachePosition,
                lSnap.FirstAidKits,
                lSnap.ExtractedSoldierIds,
                lSnap.LostSoldierIds,
                lSnap.Drone,
                lSnap.Weather,
                lSnap.EffectiveSightRange)
        Assert.Empty(resolveWound unspottedSnapshot [| patrolDownedEv |] patrolDownedEv true)

        // AllyRevived cue + target position resolution
        let revivedEv =
            { Kind = SimEventKind.AllyRevived
              ActorId = "soldier-1"
              TargetId = "soldier-2"
              Position = Vec3.zero
              TargetPosition = Vec3.zero
              Hit = false
              Damage = 0
              RemainingHp = 25 }
        Assert.Equal<string[]>([| "sfx_ally_revived" |], resolveWound lSnap [| revivedEv |] revivedEv true)
        let resolvedPos = resolveRevivePos lSnap revivedEv
        Assert.Equal(6.0f, resolvedPos.X, 2)
        Assert.Equal(5.0f, resolvedPos.Z, 2)
    finally
        loadCtx.Unload()

[<Fact>]
let ``CombatAudioPresenter_routes_3D_BergensCached_and_2D_PatrolRouted_SquadExtracted_SquadDefeated_stings`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    // 1. AC-1: Assets/Audio/*.wav, .wav.import, PROVENANCE.md
    let audioDir = Path.Combine(gameDir, "Assets", "Audio")
    let provenancePath = Path.Combine(audioDir, "PROVENANCE.md")
    Assert.True(File.Exists(provenancePath), $"Expected PROVENANCE.md at {provenancePath}")
    let provenanceText = File.ReadAllText(provenancePath)

    let requiredWavs =
        [ "sfx_bergen_cache.wav"
          "sting_patrol_routed.wav"
          "sting_mission_victory.wav"
          "sting_mission_defeat.wav" ]

    for wavName in requiredWavs do
        let wavPath = Path.Combine(audioDir, wavName)
        assertValidPcm16NonSilentWav wavPath
        let importPath = wavPath + ".import"
        Assert.True(File.Exists(importPath), $"Expected Godot import metadata at {importPath}")
        Assert.Contains(wavName, provenanceText)

    // 2. AC-2: CombatAudioPresenter.cs routing & 2D pool properties
    let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "CombatAudioPresenter.cs")
    let presenterText = File.ReadAllText(presenterPath)
    Assert.Contains("BergensCached", presenterText)
    Assert.Contains("PatrolRouted", presenterText)
    Assert.Contains("SquadExtracted", presenterText)
    Assert.Contains("SquadDefeated", presenterText)
    Assert.Contains("Active2DPlayerCount", presenterText)
    Assert.Contains("Play2DCue", presenterText)
    Assert.Contains("TryResolveActionOrStingCue", presenterText)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindCachingAndStingsTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let resolveMethod = presenterType.GetMethod("TryResolveActionOrStingCue", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveMethod)

        let resolveCue (ev: SimEventDto) =
            let args : obj[] = [| box ev; null; box false |]
            let ok = resolveMethod.Invoke(null, args) :?> bool
            let cueKey = args.[1] :?> string
            let is2DSting = args.[2] :?> bool
            ok, cueKey, is2DSting

        // Run real Interop.Step for BergensCached, PatrolRouted, and SquadExtracted
        let cfg : SurvivalScenarioConfigDto =
            { BaseMoveSpeed = 4.0f
              ArrivalRadius = 0.25f
              MaxSightRange = 30.0f
              WeaponRange = 25.0f
              WeaponCooldownSeconds = 0.2f
              WeaponDamage = 50
              Seed = 11u
              PatrolRetreatExit = Vec3.create 0.0f 0.0f -40.0f
              StartCarryingBergens = true
              FirstAidKits = 2
              Soldiers =
                  [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 5.0f }
                     { Id = "soldier-2"; Position = Vec3.create 0.5f 0.0f 5.0f } |]
              Patrol =
                  [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -5.0f; Waypoints = [| Vec3.create 0.0f 0.0f -5.0f |] }
                     { Id = "patrol-2"; Position = Vec3.create 1.0f 0.0f -5.0f; Waypoints = [| Vec3.create 1.0f 0.0f -5.0f |] } |] }

        let mutable state = Interop.CreateSurvivalScenario(cfg)
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"; TargetId = "patrol-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "soldier-2"; TargetId = "patrol-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "soldier-1"; TargetId = "patrol-2"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "soldier-2"; TargetId = "patrol-2"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f } |])

        let cacheStep = Interop.Step state 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] sensors
        state <- cacheStep.State
        let bergensCachedEv = cacheStep.Events |> Array.tryFind (fun e -> e.Kind = SimEventKind.BergensCached)
        Assert.True(bergensCachedEv.IsSome, "Expected Interop.Step to produce BergensCached")
        let (okCache, cacheCue, cacheIs2D) = resolveCue bergensCachedEv.Value
        Assert.True(okCache)
        Assert.Equal("sfx_bergen_cache", cacheCue)
        Assert.False(cacheIs2D)

        let mutable patrolRoutedEv : SimEventDto option = None
        for _ in 1 .. 40 do
            if patrolRoutedEv.IsNone then
                let step = Interop.Step state 0.1f Array.empty sensors
                state <- step.State
                patrolRoutedEv <- step.Events |> Array.tryFind (fun e -> e.Kind = SimEventKind.PatrolRouted)

        Assert.True(patrolRoutedEv.IsSome, "Expected Interop.Step to produce PatrolRouted")
        let (okRout, routCue, routIs2D) = resolveCue patrolRoutedEv.Value
        Assert.True(okRout)
        Assert.Equal("sting_patrol_routed", routCue)
        Assert.True(routIs2D)

        let extractStep = Interop.Step state 0.1f [| PlayerCommandDto.ExtractSquad() |] sensors
        let extractedEv = extractStep.Events |> Array.tryFind (fun e -> e.Kind = SimEventKind.SquadExtracted)
        Assert.True(extractedEv.IsSome, "Expected Interop.Step to produce SquadExtracted")
        let (okExtract, extractCue, extractIs2D) = resolveCue extractedEv.Value
        Assert.True(okExtract)
        Assert.Equal("sting_mission_victory", extractCue)
        Assert.True(extractIs2D)

        // Separate scenario to produce SquadDefeated
        let defeatCfg : SurvivalScenarioConfigDto =
            { cfg with
                StartCarryingBergens = false
                Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 5.0f } |]
                Patrol =
                    [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -5.0f; Waypoints = [| Vec3.create 0.0f 0.0f -5.0f |] }
                       { Id = "patrol-2"; Position = Vec3.create 1.0f 0.0f -5.0f; Waypoints = [| Vec3.create 1.0f 0.0f -5.0f |] } |] }
        let mutable defeatState = Interop.CreateSurvivalScenario(defeatCfg)
        let defeatSensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f }
                   { ObserverId = "patrol-2"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f } |])
        let mutable squadDefeatedEv : SimEventDto option = None
        for _ in 1 .. 60 do
            if squadDefeatedEv.IsNone then
                let step = Interop.Step defeatState 0.1f Array.empty defeatSensors
                defeatState <- step.State
                squadDefeatedEv <- step.Events |> Array.tryFind (fun e -> e.Kind = SimEventKind.SquadDefeated)

        Assert.True(squadDefeatedEv.IsSome, "Expected Interop.Step to produce SquadDefeated")
        let (okDefeat, defeatCue, defeatIs2D) = resolveCue squadDefeatedEv.Value
        Assert.True(okDefeat)
        Assert.Equal("sting_mission_defeat", defeatCue)
        Assert.True(defeatIs2D)
    finally
        loadCtx.Unload()
