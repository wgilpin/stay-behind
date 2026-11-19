module StayBehind.Core.Tests.RadioAudioAndCoverSensorTests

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

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    let loadCtx = AssemblyLoadContext("StayBehindRadioAudioCoverSensorTest", isCollectible = true)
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
let ``SpatialSensorService_probes_cover_for_SeekingRadioCover_and_CombatAudioPresenter_routes_sfx_radio_call_3D`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let sensorDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors")
        let sensorMainText = File.ReadAllText(Path.Combine(sensorDir, "SpatialSensorService.cs"))
        Assert.Contains("ShouldProbeNearbyCoverForPatrol", sensorMainText)

        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static

        // AC-1: ShouldProbeNearbyCoverForPatrol and TryGetPatrolThreatPosition (single non-overloaded public static methods)
        let shouldProbeMethod = sensorType.GetMethod("ShouldProbeNearbyCoverForPatrol", publicStatic)
        let tryGetThreatMethod = sensorType.GetMethod("TryGetPatrolThreatPosition", publicStatic)
        Assert.NotNull(shouldProbeMethod)
        Assert.NotNull(tryGetThreatMethod)

        let waypointState = Interop.CreateSlice1Scenario(Interop.CreateSlice1ConfigForGoal(PatrolGoalKind.WaypointPatrol))
        let waypointSnap = Interop.ToSnapshot waypointState
        let basePatrol = waypointSnap.Patrol.[0]
        let corpsePos = Vec3.create 14.0f 0.0f -6.0f

        let seekingPatrol =
            { basePatrol with
                Hp = 60
                Posture = PatrolPostureKind.Investigating
                Awareness = 0.6f
                HasKnownThreat = true
                KnownThreatPosition = corpsePos
                IsSeekingRadioCover = true }

        let nonSeekingWaypointPatrol =
            { basePatrol with
                Hp = 60
                Posture = PatrolPostureKind.Engaging
                Awareness = 1.0f
                HasKnownThreat = true
                KnownThreatPosition = corpsePos
                IsSeekingRadioCover = false }

        let deadSeekingPatrol = { seekingPatrol with Hp = 0 }

        let isEligibleWaypointSeeking =
            shouldProbeMethod.Invoke(null, [| box PatrolGoalKind.WaypointPatrol; box seekingPatrol |]) :?> bool
        let isEligibleBivouacSeeking =
            shouldProbeMethod.Invoke(null, [| box PatrolGoalKind.Bivouac; box seekingPatrol |]) :?> bool
        let isEligibleWaypointNonSeeking =
            shouldProbeMethod.Invoke(null, [| box PatrolGoalKind.WaypointPatrol; box nonSeekingWaypointPatrol |]) :?> bool
        let isEligibleDeadSeeking =
            shouldProbeMethod.Invoke(null, [| box PatrolGoalKind.WaypointPatrol; box deadSeekingPatrol |]) :?> bool

        Assert.True(isEligibleWaypointSeeking, "Expected SeekingRadioCover sentry in WaypointPatrol to be eligible for NearbyCover probing")
        Assert.True(isEligibleBivouacSeeking, "Expected SeekingRadioCover sentry in Bivouac to be eligible for NearbyCover probing")
        Assert.False(isEligibleWaypointNonSeeking, "Expected non-seeking patrol in WaypointPatrol to remain ineligible")
        Assert.False(isEligibleDeadSeeking, "Expected dead sentry not to be eligible for NearbyCover probing")

        let threatArgs : obj[] = [| box waypointSnap; box Array.empty<SightlineEntryDto>; box seekingPatrol; box Vec3.zero |]
        let resolvedThreat = tryGetThreatMethod.Invoke(null, threatArgs) :?> bool
        Assert.True(resolvedThreat, "Expected TryGetPatrolThreatPosition to resolve KnownThreatPosition when no soldiers are visible")
        Assert.Equal(corpsePos, threatArgs.[3] :?> Vec3)

        // AC-2: CombatAudioPresenter.CovertProceduralCueKeys contains "sfx_radio_call" & synthesises non-empty non-silent PCM16
        let audioType = asm.GetType("StayBehind.Presentation.CombatAudioPresenter", throwOnError = true)
        let cueKeysField =
            audioType.GetField("CovertProceduralCueKeys", BindingFlags.Public ||| BindingFlags.NonPublic ||| BindingFlags.Static)
        Assert.NotNull(cueKeysField)
        let cueKeys = cueKeysField.GetValue(null) :?> string[]
        Assert.Contains("sfx_radio_call", cueKeys)

        let buildPcm = audioType.GetMethod("BuildCovertProceduralPcm16Data", publicStatic)
        Assert.NotNull(buildPcm)
        let pcm = buildPcm.Invoke(null, [| box "sfx_radio_call" |]) :?> byte[]
        Assert.True(pcm.Length > 0 && pcm.Length % 2 = 0, $"Expected even non-empty PCM16 buffer, got {pcm.Length} bytes")
        Assert.True(pcm |> Array.exists (fun b -> b <> 0uy), "Expected non-silent PCM16 buffer for sfx_radio_call")

        // AC-3: TryResolveActionOrStingCue maps RadioCallStarted (= 29) -> ("sfx_radio_call", is2DSting = false)
        Assert.Equal(29, int SimEventKind.RadioCallStarted)
        let resolveAction = audioType.GetMethod("TryResolveActionOrStingCue", publicStatic)
        Assert.NotNull(resolveAction)
        let radioEv : SimEventDto =
            { Kind = SimEventKind.RadioCallStarted
              ActorId = "patrol-2"
              TargetId = ""
              Position = Vec3.create 8.0f 0.0f -4.0f
              TargetPosition = Vec3.create 8.0f 0.0f -4.0f
              Hit = true
              Damage = 0
              RemainingHp = 0
              AcousticTier = AcousticTier.LoudUnsuppressed }
        let resolveArgs : obj[] = [| box radioEv; null; box true |]
        let ok = resolveAction.Invoke(null, resolveArgs) :?> bool
        Assert.True(ok, "Expected TryResolveActionOrStingCue to return true for SimEventKind.RadioCallStarted")
        Assert.Equal("sfx_radio_call", resolveArgs.[1] :?> string)
        Assert.False(resolveArgs.[2] :?> bool)

        let combatAudioPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "CombatAudioPresenter.cs")
        let combatAudioText = File.ReadAllText(combatAudioPath)
        let onStepMatch =
            Regex.Match(
                combatAudioText,
                @"OnStepEventsDispatched[\s\S]*?case SimEventKind\.RadioCallStarted:[\s\S]*?HandleActionOrStingEvent\(ev\);")
        Assert.True(onStepMatch.Success, "Expected CombatAudioPresenter.OnStepEventsDispatched to route SimEventKind.RadioCallStarted to HandleActionOrStingEvent(ev)"))

[<Fact>]
let ``Phase02_core_sensor_and_audio_files_respect_line_caps_partial_counts_and_zero_Godot_refs`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let sensorsDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors")
    let presentationDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")

    // 1. SimEventKind.CheckInMissed preserved & PlayerCommandKind = 16 cases
    Assert.Contains("CheckInMissed", Enum.GetNames(typeof<SimEventKind>))
    Assert.Equal(20, int SimEventKind.CheckInMissed)
    Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length)

    // 2. Partial file counts preserved
    Assert.Equal(2, Directory.GetFiles(presentationDir, "ThreatAudioPresenter*.cs").Length)
    Assert.Equal(3, Directory.GetFiles(presentationDir, "AmbienceAndUiAudioPresenter*.cs").Length)

    // 3. Line caps on Phase 02 core, sensor, and audio files
    let assertLineCap (dir: string) (fileName: string) (exclusiveCap: int) =
        let path = Path.Combine(dir, fileName)
        Assert.True(File.Exists(path), $"Expected file at {path}")
        let count = File.ReadAllLines(path).Length
        Assert.True(count < exclusiveCap, $"{fileName} has {count} lines (must be < {exclusiveCap})")

    assertLineCap coreDir "SimulationRadioAlarm.fs" 400
    assertLineCap coreDir "SimulationPatrolAlert.fs" 400
    assertLineCap coreDir "SimulationCorpseAlert.fs" 400
    assertLineCap coreDir "QrfWave.fs" 450
    assertLineCap coreDir "QrfPursuer.fs" 450
    assertLineCap coreDir "Simulation.fs" 600
    assertLineCap presentationDir "CombatAudioPresenter.cs" 600

    let sensorPartials = Directory.GetFiles(sensorsDir, "SpatialSensorService*.cs")
    Assert.NotEmpty(sensorPartials)
    for sensorFile in sensorPartials do
        let count = File.ReadAllLines(sensorFile).Length
        Assert.True(count < 600, $"{Path.GetFileName(sensorFile)} has {count} lines (must be < 600)")

    // 4. Zero GodotSharp / open Godot references in StayBehind.Core
    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let source = File.ReadAllText(fsFile)
        Assert.DoesNotContain("GodotSharp", source, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("open Godot", source, StringComparison.OrdinalIgnoreCase)

    let coreRefs =
        typeof<SimulationState>.Assembly.GetReferencedAssemblies()
        |> Array.choose (fun a -> Option.ofObj a.Name)
    Assert.DoesNotContain(coreRefs, fun name -> name.Contains("Godot", StringComparison.OrdinalIgnoreCase))

    // 5. Zero BoxMesh in modified sensor and audio presenters
    for csFile in
        [ Path.Combine(presentationDir, "CombatAudioPresenter.cs")
          Path.Combine(presentationDir, "CombatAudioPresenter.CovertCues.cs")
          Path.Combine(sensorsDir, "SpatialSensorService.cs")
          Path.Combine(sensorsDir, "SpatialSensorService.Cover.cs") ] do
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(csFile), StringComparison.Ordinal)
