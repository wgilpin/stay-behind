module StayBehind.Core.Tests.OpenExtractionTests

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

let private withStayBehindAssembly (contextName: string) (action: Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext(contextName, isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        action asm
    finally
        loadCtx.Unload()

[<Fact>]
let ``Campaign_raid_allows_OrderExtract_and_OrderExtractSquad_once_bergens_cached_while_patrol_unrouted`` () =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            AllowOpenExtraction = true
            StartCarryingBergens = true
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -2.0f 0.0f 16.0f }
                   { Id = "soldier-2"; Position = Vec3.create 0.0f 0.0f 16.0f }
                   { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 16.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -18.0f; Waypoints = Array.empty } |] }

    let initialState = Interop.CreateSlice1Scenario cfg
    let initialSnap = Interop.ToSnapshot initialState
    Assert.False(initialSnap.CanExtract)
    Assert.False(initialSnap.HasBergenCache)
    Assert.False(initialSnap.IsPatrolRouted)

    // AC-3: With AllowOpenExtraction = true and BergenCache = Uncached, OrderExtract and OrderExtractSquad are rejected.
    let uncachedExtractStep =
        Interop.Step
            initialState
            0.25f
            [| PlayerCommandDto.Extract("soldier-1")
               PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto(Array.empty))

    Assert.False(uncachedExtractStep.Snapshot.CanExtract)
    for soldier in uncachedExtractStep.Snapshot.Soldiers do
        Assert.Equal(OrderKind.Hold, soldier.OrderKind)
        Assert.False(soldier.IsSprinting)

    // Prepare soldier-1 kneeling with stamina, soldier-3 downed (0 HP).
    let preCacheState =
        { uncachedExtractStep.State with
            Soldiers =
                uncachedExtractStep.State.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Stance = SoldierStance.Kneeling }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 })) }

    // Cache bergens while patrol remains unrouted (IsPatrolRouted = false) -> CanExtract flips true.
    let cachedStep =
        Interop.Step
            preCacheState
            0.25f
            [| PlayerCommandDto.CacheBergens("soldier-1") |]
            (SensorSnapshotDto(Array.empty))

    let cachedWithExhaustedSoldier2 =
        { cachedStep.State with
            Soldiers =
                cachedStep.State.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Stance = SoldierStance.Kneeling; Stamina = 0.0f })) }

    Assert.True(cachedStep.Snapshot.HasBergenCache)
    Assert.False(cachedStep.Snapshot.IsPatrolRouted)
    Assert.True(cachedStep.Snapshot.CanExtract)

    // AC-1: Single-soldier OrderExtract transitions living soldier-1 to Extract, Standing, IsSprinting = true.
    let singleExtractPreview =
        Interop.PreviewCommands cachedWithExhaustedSoldier2 [| PlayerCommandDto.Extract("soldier-1") |]
    Assert.True(singleExtractPreview.CanExtract)
    let s1Single = singleExtractPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Extract, s1Single.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Single.Stance)
    Assert.True(s1Single.IsSprinting)

    // AC-1: OrderExtractSquad transitions all living soldiers to Extract + Standing, clamping sprint by stamina.
    let squadExtractPreview =
        Interop.PreviewCommands cachedWithExhaustedSoldier2 [| PlayerCommandDto.ExtractSquad() |]
    Assert.True(squadExtractPreview.CanExtract)

    let s1Squad = squadExtractPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Squad = squadExtractPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3Squad = squadExtractPreview.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")

    Assert.Equal(OrderKind.Extract, s1Squad.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Squad.Stance)
    Assert.True(s1Squad.IsSprinting)

    Assert.Equal(OrderKind.Extract, s2Squad.OrderKind)
    Assert.Equal(SoldierStance.Standing, s2Squad.Stance)
    Assert.False(s2Squad.IsSprinting)

    Assert.Equal(OrderKind.Hold, s3Squad.OrderKind)
    Assert.False(s3Squad.IsSprinting)

[<Fact>]
let ``Campaign_raid_completes_extraction_victory_with_zero_patrol_casualties_and_records_downed_losses`` () =
    let baseCfg = Interop.DefaultSlice1Config()
    let cachePos = Vec3.create 0.0f 0.0f 12.0f
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            AllowOpenExtraction = true
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.5f 0.0f 12.0f }
                   { Id = "soldier-2"; Position = Vec3.create 0.0f 0.0f 9.0f }
                   { Id = "soldier-3"; Position = Vec3.create 0.0f 0.0f 3.0f }
                   { Id = "soldier-4"; Position = Vec3.create 10.0f 0.0f -4.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -20.0f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 4.0f 0.0f -20.0f; Waypoints = Array.empty } |] }

    let seeded = Interop.CreateSlice1Scenario cfg
    let state =
        { seeded with
            BergenCache = CachedAt cachePos
            Soldiers =
                seeded.Soldiers
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0 })) }

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.zero }
               { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-3"; Steer = Vec3.create 0.0f 0.0f 1.0f } |])

    // Without an active Extract order, soldiers holding inside radius do not trigger Victory.
    let idleTick = Interop.Step state 0.5f Array.empty sensors
    Assert.Equal(MissionOutcomeKind.InProgress, idleTick.Snapshot.Outcome)
    Assert.True(idleTick.Snapshot.CanExtract)

    // Tick 1 (dt = 1.0s): soldier-2 enters radius, soldier-3 advances from Z=3 to Z=9 (3.0m > 1.75m). Still InProgress.
    let tick1 = Interop.Step idleTick.State 1.0f [| PlayerCommandDto.ExtractSquad() |] sensors
    Assert.Equal(MissionOutcomeKind.InProgress, tick1.Snapshot.Outcome)
    Assert.True(tick1.Snapshot.CanExtract)
    Assert.Empty(tick1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadExtracted))

    // Tick 2 (dt = 1.0s): soldier-3 enters DefaultExtractionRadius -> Victory with zero patrol casualties.
    let tick2 = Interop.Step tick1.State 1.0f Array.empty sensors

    let expectedExtracted = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ]
    let expectedLost = [ ActorId "soldier-4" ]

    Assert.Equal(Victory(expectedExtracted, expectedLost), tick2.State.Outcome)
    Assert.Equal(MissionOutcomeKind.Victory, tick2.Snapshot.Outcome)
    Assert.False(tick2.Snapshot.IsPatrolRouted)
    Assert.False(tick2.Snapshot.CanExtract)
    Assert.Equal<string[]>([| "soldier-1"; "soldier-2"; "soldier-3" |], tick2.Snapshot.ExtractedSoldierIds)
    Assert.Equal<string[]>([| "soldier-4" |], tick2.Snapshot.LostSoldierIds)

    let extractedEvents =
        tick2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadExtracted)
    Assert.Single(extractedEvents) |> ignore

    for p in tick2.Snapshot.Patrol do
        Assert.Equal(60, p.Hp)

[<Fact>]
let ``CommandController_and_TacticalHud_honor_CanExtract_while_Slice1_preserves_rout_gate`` () =
    // AC-4: Default Survival and Slice1 scenarios default AllowOpenExtraction = false and preserve the rout gate.
    let survival0 = Interop.CreateSurvivalScenario(Interop.DefaultSurvivalConfig())
    let slice1Cfg = Interop.DefaultSlice1Config()
    let slice10 = Interop.CreateSlice1Scenario slice1Cfg
    Assert.False(survival0.AllowOpenExtraction)
    Assert.False(slice10.AllowOpenExtraction)
    Assert.False(slice1Cfg.AllowOpenExtraction)

    for label, seeded in [ "Survival", survival0; "Slice1", slice10 ] do
        let cachedUnrouted =
            Interop.Step
                seeded
                0.25f
                [| PlayerCommandDto.CacheBergens("soldier-1") |]
                (SensorSnapshotDto(Array.empty))

        Assert.True(cachedUnrouted.Snapshot.HasBergenCache, $"{label} should cache bergens")
        Assert.False(cachedUnrouted.Snapshot.IsPatrolRouted, $"{label} patrol starts unrouted")
        Assert.False(cachedUnrouted.Snapshot.CanExtract, $"{label} CanExtract must remain false while unrouted")

        let rejected =
            Interop.Step
                cachedUnrouted.State
                0.25f
                [| PlayerCommandDto.Extract("soldier-1")
                   PlayerCommandDto.ExtractSquad() |]
                (SensorSnapshotDto(Array.empty))

        Assert.False(rejected.Snapshot.CanExtract)
        Assert.Equal(MissionOutcomeKind.InProgress, rejected.Snapshot.Outcome)
        for s in rejected.Snapshot.Soldiers do
            Assert.Equal(OrderKind.Hold, s.OrderKind)

        let routedState = { rejected.State with IsPatrolRouted = true }
        let routedSnap = Interop.ToSnapshot routedState
        Assert.True(routedSnap.CanExtract, $"{label} CanExtract must become true once patrol is routed")

        let accepted =
            Interop.Step
                routedState
                0.25f
                [| PlayerCommandDto.ExtractSquad() |]
                (SensorSnapshotDto(Array.empty))
        for s in accepted.Snapshot.Soldiers do
            if s.Hp > 0 then
                Assert.Equal(OrderKind.Extract, s.OrderKind)

    // AC-5: SimulationHost, CommandController, and TacticalHud honor CanExtract and display BERGEN: CACHED [EXTRACT READY].
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let hostText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs"))
    let cmdText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Input", "CommandController.cs"))
    let hudText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "TacticalHud.cs"))

    Assert.Contains("CanExtract", hostText)

    let extractSquadMatch = Regex.Match(cmdText, @"public bool HandleExtractSquad\(\)[\s\S]*?\n    \}")
    Assert.True(extractSquadMatch.Success, "Expected HandleExtractSquad in CommandController.cs")
    Assert.Contains("_simulationHost.CanExtract", extractSquadMatch.Value)
    Assert.DoesNotContain("IsPatrolRouted", extractSquadMatch.Value)

    let bergenCacheClickMatch = Regex.Match(cmdText, @"HasMeta\(""bergen_cache""\)[\s\S]*?return false;")
    Assert.True(bergenCacheClickMatch.Success, "Expected bergen_cache right-click handler in CommandController.cs")
    Assert.Contains("_simulationHost.CanExtract", bergenCacheClickMatch.Value)
    Assert.DoesNotContain("IsPatrolRouted", bergenCacheClickMatch.Value)

    Assert.Contains("snapshot.CanExtract", hudText)
    Assert.Contains("BERGEN: CACHED [EXTRACT READY]", hudText)

    withStayBehindAssembly "StayBehindOpenExtractionTest" (fun asm ->
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        let canExtractProp = hostType.GetProperty("CanExtract", BindingFlags.Public ||| BindingFlags.Instance)
        Assert.NotNull(canExtractProp)
        Assert.Equal(typeof<bool>, canExtractProp.PropertyType)

        let formatBergenStatus = hudType.GetMethod("FormatBergenStatusText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatBergenStatus)

        Assert.Equal("BERGEN: CARRIED", formatBergenStatus.Invoke(null, [| box false; box false |]) :?> string)
        Assert.Equal("BERGEN: CACHED", formatBergenStatus.Invoke(null, [| box true; box false |]) :?> string)
        Assert.Equal("BERGEN: CACHED [EXTRACT READY]", formatBergenStatus.Invoke(null, [| box true; box true |]) :?> string))

[<Fact>]
let ``ISS_10_ActorPresenter_PresentBergenStash_uses_CanExtract_for_3D_extract_prompt`` () =
    let repoRoot = findRepoRoot ()
    let actorPresenterPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")
    let actorPresenterText = File.ReadAllText(actorPresenterPath)

    let presentMatch = Regex.Match(actorPresenterText, @"private void PresentBergenStash\(SimulationSnapshotDto snapshot\)[\s\S]*?\n    \}")
    Assert.True(presentMatch.Success, "Expected PresentBergenStash in ActorPresenter.cs")
    Assert.Contains("FormatBergenStashText(snapshot)", presentMatch.Value)
    Assert.DoesNotContain("IsPatrolRouted", presentMatch.Value)

    let formatMatch = Regex.Match(actorPresenterText, @"public static string FormatBergenStashText\(SimulationSnapshotDto snapshot\)[\s\S]*?\n    \}")
    Assert.True(formatMatch.Success, "Expected FormatBergenStashText in ActorPresenter.cs")
    Assert.Contains("snapshot.CanExtract", formatMatch.Value)
    Assert.DoesNotContain("IsPatrolRouted", formatMatch.Value)
    Assert.DoesNotContain("IsPatrolRouted", actorPresenterText)

    let baseCfg = Interop.DefaultSlice1Config()
    let openCachedState =
        { Interop.CreateSlice1Scenario { baseCfg with AllowOpenExtraction = true; StartCarryingBergens = false } with
            BergenCache = CachedAt(Vec3.create 0.0f 0.0f 12.0f) }
    let openCachedSnap = Interop.ToSnapshot openCachedState
    Assert.False(openCachedSnap.IsPatrolRouted)
    Assert.True(openCachedSnap.CanExtract)

    let lockedCachedState =
        { Interop.CreateSlice1Scenario { baseCfg with AllowOpenExtraction = false; StartCarryingBergens = false } with
            BergenCache = CachedAt(Vec3.create 0.0f 0.0f 12.0f) }
    let lockedCachedSnap = Interop.ToSnapshot lockedCachedState
    Assert.False(lockedCachedSnap.IsPatrolRouted)
    Assert.False(lockedCachedSnap.CanExtract)

    let routedCachedSnap = Interop.ToSnapshot { lockedCachedState with IsPatrolRouted = true }
    Assert.True(routedCachedSnap.IsPatrolRouted)
    Assert.True(routedCachedSnap.CanExtract)

    let victorySnap =
        Interop.ToSnapshot
            { openCachedState with
                Outcome = Victory([ ActorId "soldier-1" ], []) }

    withStayBehindAssembly "StayBehindIss10StashPromptTest" (fun asm ->
        let actorType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let formatStash = actorType.GetMethod("FormatBergenStashText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatStash)

        Assert.Equal("EXTRACT [E / RMB]", formatStash.Invoke(null, [| box openCachedSnap |]) :?> string)
        Assert.Equal("BERGENS [CACHED]", formatStash.Invoke(null, [| box lockedCachedSnap |]) :?> string)
        Assert.Equal("EXTRACT [E / RMB]", formatStash.Invoke(null, [| box routedCachedSnap |]) :?> string)
        Assert.Equal("BERGENS [EXTRACTED]", formatStash.Invoke(null, [| box victorySnap |]) :?> string))
