module StayBehind.Core.Tests.ThreatAudioAndQrfHudTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindThreatAudioAndQrfHudTest", isCollectible = true)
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

let private makeWaveRaidState () : SimulationState =
    let baseOp = Operation.createNewWithSeed 9101u
    let mapDef : RaidMapDefinition =
        { SiteId = "farmstead"
          Bounds = MapBounds.create -30.0f 30.0f -90.0f 30.0f
          BaseEntrance =
            { Center = Vec3.create 0.0f 0.0f 24.0f
              Radius = 4.5f
              IsWoodland = true }
          SquadSpawns =
            [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -2.0f 0.0f 12.0f }
              { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 0.0f 0.0f 12.0f } ]
          BivouacPatrolSpawns =
            [ { Id = ActorId "patrol-1"; SpawnPosition = Vec3.create 0.0f 0.0f -60.0f; Waypoints = [ Vec3.create 0.0f 0.0f -60.0f ] } ]
          SweepPatrolSpawns = []
          ReinforcementSpawns = []
          CampfirePosition = Some(Vec3.create 0.0f 0.0f -60.0f)
          QrfEntryAnchors = [ Vec3.create -14.0f 0.0f -72.0f; Vec3.create 14.0f 0.0f -20.0f ]
          GarrisonQrfAnchor = None
          RetreatExits = [ Vec3.create 0.0f 0.0f -85.0f ]
          LootAnchors = Map.empty
          CommsRelayAnchor = None
          TacticalFixtures = Map.empty }
    let raid = Operation.beginRaidWithMap baseOp mapDef
    { raid with
        QrfWaveState = Countdown 0.1f
        QrfRemainingSeconds = Some 0.1f }

[<Fact>]
let ``ThreatAudioPresenter_partial_files_stay_under_750_lines_and_emit_QrfWaveSpawned_3D_cues_while_preserving_OffScreenThreatAudio_contracts`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let presentationDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")
        let expectedFiles =
            [ Path.Combine(presentationDir, "ThreatAudioPresenter.cs")
              Path.Combine(presentationDir, "ThreatAudioPresenter.FootstepsAndGunfire.cs") ]

        for file in expectedFiles do
            Assert.True(File.Exists(file), $"Expected ThreatAudioPresenter partial file at {file}")

        let discovered = Directory.GetFiles(presentationDir, "ThreatAudioPresenter*.cs")
        Assert.Equal(2, discovered.Length)
        for file in discovered do
            let lines = File.ReadAllLines(file)
            Assert.True(lines.Length < 750, $"Expected {Path.GetFileName(file)} < 750 lines, got {lines.Length}")
            let text = File.ReadAllText(file)
            Assert.DoesNotContain(".Visible =", text)
            Assert.DoesNotContain("BoxMesh", text)

        let presenterType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter", throwOnError = true)
        let cueType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter+QrfWaveArrivalCue", throwOnError = true)
        let trackerType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter+PatrolFootstepTrackerState", throwOnError = true)
        let footstepCueType = asm.GetType("StayBehind.Presentation.ThreatAudioPresenter+PatrolFootstepCue", throwOnError = true)

        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        // Ensure zero ambiguous reflection overloads on all existing + new static methods
        for methodName in
            [ "ShouldPlayCampfireCrackle"
              "ResolveCampfirePosition"
              "ResolveFootstepIntervalSeconds"
              "ResolvePatrolMemberFootstepIntervalSeconds"
              "ComputeInitialFootstepPhase"
              "EvaluatePatrolFootsteps"
              "ResolveDistantPatrolShotCueKeys"
              "ResolveThreatShooterWorldPosition"
              "ResolveQrfWaveArrivalCue" ] do
            Assert.NotNull(presenterType.GetMethod(methodName, publicStatic))

        Assert.NotNull(presenterType.GetProperty("ActiveQrfArrival3DPlayerCount", publicInstance))
        Assert.NotNull(presenterType.GetProperty("QrfArrivalPlayers", publicInstance))

        // AC-2: ResolveQrfWaveArrivalCue from a real SimEventKind.QrfWaveSpawned step event
        let stepRes = Interop.Step (makeWaveRaidState ()) 0.25f Array.empty (SensorSnapshotDto(Array.empty))
        let spawnedEv =
            stepRes.Events
            |> Array.find (fun e -> e.Kind = SimEventKind.QrfWaveSpawned)

        let resolveArrivalMethod = presenterType.GetMethod("ResolveQrfWaveArrivalCue", publicStatic)
        let arrivalCue = resolveArrivalMethod.Invoke(null, [| box spawnedEv; box 0.65f |])
        let shouldPlay = cueType.GetProperty("ShouldPlay").GetValue(arrivalCue) :?> bool
        let waveIdx = cueType.GetProperty("WaveIndex").GetValue(arrivalCue) :?> int
        let spawnedCount = cueType.GetProperty("SpawnedCount").GetValue(arrivalCue) :?> int
        let cueKey = cueType.GetProperty("CueKey").GetValue(arrivalCue) :?> string
        let cuePos = cueType.GetProperty("Position").GetValue(arrivalCue) :?> Vec3

        Assert.True(shouldPlay, "Expected QrfWaveSpawned to resolve a spatial 3D arrival cue")
        Assert.Equal(1, waveIdx)
        Assert.InRange(spawnedCount, 3, 4)
        Assert.False(String.IsNullOrWhiteSpace(cueKey))
        Assert.Equal(spawnedEv.Position.X, cuePos.X, 4)
        Assert.True(cuePos.Y > 0.65f, "Expected arrival cue raised above terrain groundY")
        Assert.Equal(spawnedEv.Position.Z, cuePos.Z, 4)

        let nonQrfEv = { spawnedEv with Kind = SimEventKind.QrfTriggered }
        let ignoredCue = resolveArrivalMethod.Invoke(null, [| box nonQrfEv; box 0.0f |])
        Assert.False(cueType.GetProperty("ShouldPlay").GetValue(ignoredCue) :?> bool)

        // AC-2: Closing QRF pursuer uses sprint footstep cadence while non-QRF Engaging patrol keeps walk cadence
        let sprintInterval =
            presenterType.GetField("FootstepSprintIntervalSeconds", publicStatic).GetValue(null) :?> float32
        let walkInterval =
            presenterType.GetField("FootstepWalkIntervalSeconds", publicStatic).GetValue(null) :?> float32

        let qrfPursuer =
            stepRes.Snapshot.Patrol
            |> Array.find (fun p -> p.IsQrfMember)
        let resolveMemberIntervalMethod = presenterType.GetMethod("ResolvePatrolMemberFootstepIntervalSeconds", publicStatic)
        let qrfInterval = resolveMemberIntervalMethod.Invoke(null, [| box qrfPursuer |]) :?> float32
        Assert.Equal(sprintInterval, qrfInterval, 4)

        let regularEngaging = { qrfPursuer with IsQrfMember = false; Posture = PatrolPostureKind.Engaging }
        let regularInterval = resolveMemberIntervalMethod.Invoke(null, [| box regularEngaging |]) :?> float32
        Assert.Equal(walkInterval, regularInterval, 4)

        // EvaluatePatrolFootsteps emits IsSprintCadence = true for moving QRF pursuer
        let tracker = Activator.CreateInstance(trackerType)
        let evaluateMethod = presenterType.GetMethod("EvaluatePatrolFootsteps", publicStatic)
        let offScreen = Func<Vec3, bool>(fun _ -> false)
        evaluateMethod.Invoke(null, [| tracker; box stepRes.Snapshot; box offScreen |]) |> ignore

        let sensorsWithNav (state: SimulationState) =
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
            SensorSnapshotDto(steers, Array.empty)

        let noCmds : System.Collections.Generic.IReadOnlyList<PlayerCommandDto> = Array.empty
        let mutable sawQrfSprintStep = false
        let mutable simState = stepRes.State
        for _ in 1 .. 15 do
            let nextStep = Interop.Step simState 0.1f noCmds (sensorsWithNav simState)
            simState <- nextStep.State
            let rawCues = evaluateMethod.Invoke(null, [| tracker; box nextStep.Snapshot; box offScreen |]) :?> System.Collections.IEnumerable
            for item in rawCues do
                let actorId = footstepCueType.GetProperty("ActorId").GetValue(item) :?> string
                let isSprint = footstepCueType.GetProperty("IsSprintCadence").GetValue(item) :?> bool
                if actorId.StartsWith("patrol-qrf-", StringComparison.Ordinal) then
                    Assert.True(isSprint, "Expected closing QRF pursuer footsteps to use sprint cadence")
                    sawQrfSprintStep <- true

        Assert.True(sawQrfSprintStep, "Expected closing QRF pursuer to emit sprint-cadence footsteps")

        // Source-level verification of SyncQrfWaveArrivalFromEvents + ThreatCues + PauseChanged + _playedThreatCueHistory
        let footstepsText = File.ReadAllText(Path.Combine(presentationDir, "ThreatAudioPresenter.FootstepsAndGunfire.cs"))
        Assert.Contains("SimEventKind.QrfWaveSpawned", footstepsText)
        Assert.Contains("_playedThreatCueHistory", footstepsText)
        Assert.Contains("ThreatCuesBusName", footstepsText)
        Assert.Contains("StreamPaused", footstepsText)
    )

[<Fact>]
let ``SimulationHost_and_TacticalHud_surface_QrfWaveSpawned_signal_and_WaveActive_break_contact_banner`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let coreBridgeDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "CoreBridge")
        let presentationDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")

        let hostPath = Path.Combine(coreBridgeDir, "SimulationHost.cs")
        let hudFiles = Directory.GetFiles(presentationDir, "TacticalHud*.cs")
        Assert.NotEmpty(hudFiles)

        for file in Array.append [| hostPath |] hudFiles do
            let lines = File.ReadAllLines(file)
            Assert.True(lines.Length < 750, $"Expected {Path.GetFileName(file)} < 750 lines, got {lines.Length}")
            let text = File.ReadAllText(file)
            Assert.DoesNotContain("BoxMesh", text)

        let hostText = File.ReadAllText(hostPath)
        Assert.Contains("QrfWaveSpawnedEventHandler", hostText)
        Assert.Contains("SimEventKind.QrfWaveSpawned", hostText)
        Assert.Contains("SignalName.QrfWaveSpawned", hostText)

        let hudMainText = File.ReadAllText(Path.Combine(presentationDir, "TacticalHud.cs"))
        Assert.Contains("QrfWaveSpawned", hudMainText)
        Assert.Contains("OnQrfWaveSpawned", hudMainText)

        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let qrfWaveEvent = hostType.GetEvent("QrfWaveSpawned", BindingFlags.Public ||| BindingFlags.Instance)
        Assert.NotNull(qrfWaveEvent)

        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static

        let formatQrf = hudType.GetMethod("FormatQrfStatusText", publicStatic)
        let shouldShowBanner = hudType.GetMethod("ShouldShowQrfCountdownBanner", publicStatic)
        let formatBannerHeader = hudType.GetMethod("FormatQrfCountdownHeaderText", publicStatic)
        let formatBannerClock = hudType.GetMethod("FormatQrfCountdownClockText", publicStatic)
        let isCritical = hudType.GetMethod("IsQrfCountdownCritical", publicStatic)
        let computeProgress = hudType.GetMethod("ComputeQrfCountdownProgressPercent", publicStatic)
        Assert.NotNull(formatQrf)
        Assert.NotNull(shouldShowBanner)
        Assert.NotNull(formatBannerHeader)
        Assert.NotNull(formatBannerClock)
        Assert.NotNull(isCritical)
        Assert.NotNull(computeProgress)

        let baseRaid = makeWaveRaidState ()

        // Initial Countdown (> 30s and <= 30s) preserved
        let countdown120Snap =
            Interop.ToSnapshot
                { baseRaid with
                    QrfWaveState = Countdown 120.0f
                    QrfRemainingSeconds = Some 120.0f }
        Assert.Equal("QRF: 02:00", formatQrf.Invoke(null, [| box countdown120Snap |]) :?> string)
        Assert.True(shouldShowBanner.Invoke(null, [| box countdown120Snap |]) :?> bool)
        Assert.Equal("QRF INBOUND — EXTRACT NOW", formatBannerHeader.Invoke(null, [| box countdown120Snap |]) :?> string)

        let countdown15Snap =
            Interop.ToSnapshot
                { baseRaid with
                    QrfWaveState = Countdown 15.0f
                    QrfRemainingSeconds = Some 15.0f }
        Assert.Equal("QRF: 00:15", formatQrf.Invoke(null, [| box countdown15Snap |]) :?> string)
        Assert.True(shouldShowBanner.Invoke(null, [| box countdown15Snap |]) :?> bool)
        Assert.Equal("QRF IMMINENT — EXTRACT NOW!", formatBannerHeader.Invoke(null, [| box countdown15Snap |]) :?> string)

        // WaveActive wave 1 & wave 2 with 42s remaining
        let wave1Snap =
            Interop.ToSnapshot
                { baseRaid with
                    QrfWaveState = WaveActive(1, 42.0f)
                    QrfRemainingSeconds = Some 42.0f
                    QrfWaveCount = 1 }
        Assert.True(wave1Snap.IsQrfWaveActive)
        Assert.Equal(1, wave1Snap.QrfWaveCount)
        Assert.Equal("QRF: WAVE 1 [NEXT 00:42]", formatQrf.Invoke(null, [| box wave1Snap |]) :?> string)
        Assert.True(shouldShowBanner.Invoke(null, [| box wave1Snap |]) :?> bool)
        Assert.Equal("QRF WAVE 1 DEPLOYED — BREAK CONTACT TO WOODS!", formatBannerHeader.Invoke(null, [| box wave1Snap |]) :?> string)

        let wave2Snap =
            Interop.ToSnapshot
                { baseRaid with
                    QrfWaveState = WaveActive(2, 42.0f)
                    QrfRemainingSeconds = Some 42.0f
                    QrfWaveCount = 2 }
        Assert.Equal("QRF: WAVE 2 [NEXT 00:42]", formatQrf.Invoke(null, [| box wave2Snap |]) :?> string)
        Assert.True(shouldShowBanner.Invoke(null, [| box wave2Snap |]) :?> bool)
        Assert.Equal("QRF WAVE 2 DEPLOYED — BREAK CONTACT TO WOODS!", formatBannerHeader.Invoke(null, [| box wave2Snap |]) :?> string)

        // Banner hides once raid ends even if QrfWaveCount > 0
        let victorySnap =
            Interop.ToSnapshot
                { baseRaid with
                    Outcome = Victory([ ActorId "soldier-1" ], [])
                    QrfWaveState = WaveActive(1, 42.0f)
                    QrfRemainingSeconds = Some 42.0f
                    QrfWaveCount = 1 }
        Assert.False(shouldShowBanner.Invoke(null, [| box victorySnap |]) :?> bool)
        Assert.Equal("", formatBannerHeader.Invoke(null, [| box victorySnap |]) :?> string)
    )
