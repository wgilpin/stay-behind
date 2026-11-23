module StayBehind.Core.Tests.SabotageGraphInteropAndHudTests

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

type private StayBehindAssemblyContext(assemblyDir: string) =
    inherit AssemblyLoadContext(isCollectible = true)

    override _.Load(assemblyName: AssemblyName) : Assembly =
        if String.Equals(assemblyName.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(assemblyDir, $"{assemblyName.Name}.dll")
            if File.Exists(candidate) && assemblyName.Name.StartsWith("Godot", StringComparison.OrdinalIgnoreCase) then
                base.LoadFromAssemblyPath(candidate)
            else
                null

let private withStayBehindAssembly (action: string -> Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let ctx = StayBehindAssemblyContext(binDir)
    try
        let asm = ctx.LoadFromAssemblyPath(stayBehindDll)
        action repoRoot asm
    finally
        ctx.Unload()

let private buildParishMapDef (fixtures: Map<NodeId, TacticalFixture>) : RaidMapDefinition =
    let obCenter = Vec3.create 0.0f 0.0f 90.0f
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = ParishGenerator.ParishBounds
      BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 1.5f 0.0f 90.0f } ]
      BivouacPatrolSpawns = []
      SweepPatrolSpawns = []
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ garrisonAnchor ]
      GarrisonQrfAnchor = Some garrisonAnchor
      RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
      LootAnchors = Map.empty
      CommsRelayAnchor = None
      TacticalFixtures = fixtures }

let private makeSimSnap (siteId: string) (isVulnerable: bool) (fixtures: TacticalFixtureSnapshotDto[]) : SimulationSnapshotDto =
    SimulationSnapshotDto(
        10.0f, Array.empty, Array.empty, false, MissionOutcomeKind.InProgress, Vec3.zero,
        false, Vec3.zero, 2, Array.empty, Array.empty, DroneSnapshotDto.Empty,
        WeatherCondition.Clear, 25.0f, SquadRoe.WeaponsTight, PatrolGoalKind.Bivouac,
        false, Vec3.zero, PatrolFallbackState.NotTriggered, true, Array.empty, Array.empty,
        true, false, Array.empty, true, false, 0.0f, false, false, false,
        ParishGenerator.ParishBounds, true, { Center = Vec3.zero; Radius = 4.5f; IsWoodland = true },
        false, false, BaseExposureSummary.Empty, QrfPhaseKind.Dormant, 0, false,
        Array.empty, false, 0.0f, fixtures, Array.empty, Array.empty,
        false, false, false, SortieExtractionTier.MissionComplete, Array.empty,
        10, siteId, 0.0f, 0.0f, "22:00", isVulnerable)

[<Fact>]
let ``Interop_GetSabotageGraphSnapshot_SimulationHost_and_TacticalHud_surface_gate_and_Headworks_status`` () =
    // AC-1: Legacy Parish = None returns safe empty snapshot
    let legacyOp = Interop.CreateNewOperation()
    let legacyGraph = Interop.GetSabotageGraphSnapshot legacyOp
    Assert.False(legacyGraph.IsParishOperation)
    Assert.Empty(legacyGraph.Nodes)
    Assert.Empty(legacyGraph.Edges)
    Assert.Empty(legacyGraph.OpenVectorIds)
    Assert.Equal(0, legacyGraph.NightsRemaining)
    Assert.False(legacyGraph.IsHeadworksVulnerable)
    Assert.False(legacyGraph.IsHeadworksDestroyed)

    // AC-1: Parish Operation returns full graph, 7-night clock, and vector/Headworks status
    let op0 = Interop.CreateNewParishOperationWithSeed 101u
    let snap0 = Interop.GetSabotageGraphSnapshot op0
    Assert.True(snap0.IsParishOperation)
    Assert.Equal(101u, snap0.Seed)
    Assert.Equal(7, snap0.OperationalClockTotalNights)
    Assert.Equal(0, snap0.NightsElapsed)
    Assert.Equal(7, snap0.NightsRemaining)
    Assert.False(snap0.IsHeadworksVulnerable)
    Assert.False(snap0.IsHeadworksDestroyed)
    Assert.Empty(snap0.OpenVectorIds)
    Assert.Equal(op0.Parish.Value.SabotageGraph.Nodes.Count, snap0.Nodes.Length)
    Assert.Equal(op0.Parish.Value.SabotageGraph.Edges.Length, snap0.Edges.Length)
    Assert.Contains(snap0.Nodes, fun n -> n.Id = "crown-headworks" && n.Kind = SabotageNodeKindDto.CrownJewel && n.Tier = 3 && not n.IsBurnable)
    Assert.Contains(snap0.Edges, fun e -> e.FromId = "vec-heavy-breach" && e.ToId = "crown-headworks" && e.GateKind = SabotageGateKindDto.OrGate)

    // Advancing 2 nights decrements NightsRemaining = max 0 (7 - NightsElapsed)
    let opNight3 =
        op0
        |> Interop.StepHideoutDay HideoutDayPlan.Empty
        |> Interop.StepHideoutDay HideoutDayPlan.Empty
    let snapNight3 = Interop.GetSabotageGraphSnapshot opNight3
    Assert.Equal(2, snapNight3.NightsElapsed)
    Assert.Equal(5, snapNight3.NightsRemaining)

    // Opening heavy vector flips IsHeadworksVulnerable; destroying Headworks flips IsHeadworksDestroyed
    let commsWorldId = op0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-comms"].WorldNodeId.Value
    let fuelWorldId = op0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-fuel"].WorldNodeId.Value
    let unlockedGraph =
        SabotageGraph.applyRaidOutcome Set.empty (Set.ofList [ commsWorldId; fuelWorldId ]) false op0.Parish.Value.SabotageGraph
    let opUnlocked = { op0 with Parish = Some { op0.Parish.Value with SabotageGraph = unlockedGraph } }
    let snapUnlocked = Interop.GetSabotageGraphSnapshot opUnlocked
    Assert.True(snapUnlocked.IsHeadworksVulnerable)
    Assert.False(snapUnlocked.IsHeadworksDestroyed)
    Assert.Contains("vec-heavy-breach", snapUnlocked.OpenVectorIds)

    let destroyedGraph = SabotageGraph.applyRaidOutcome Set.empty Set.empty true unlockedGraph
    let opDestroyed = { op0 with Parish = Some { op0.Parish.Value with SabotageGraph = destroyedGraph } }
    let snapDestroyed = Interop.GetSabotageGraphSnapshot opDestroyed
    Assert.True(snapDestroyed.IsHeadworksVulnerable)
    Assert.True(snapDestroyed.IsHeadworksDestroyed)

    // AC-2: SimulationSnapshotDto.IsHeadworksVulnerable reflects state.ParishModifiers.IsHeadworksVulnerable & preserves legacy ctors
    let legacyCtor2 = SimulationSnapshotDto(0.0f, Array.empty)
    Assert.False(legacyCtor2.IsHeadworksVulnerable)

    let hqId = NodeId "russian_garrison_poi:garrison-hq-dump"
    let hqFixture =
        { Id = hqId
          Kind = TacticalFixtureKind.ExteriorPe8Target
          Position = Vec3.create 4.0f 0.0f -62.0f
          Label = "Bunker Headworks"
          State = TacticalFixtureState.Intact }
    let mapDef = buildParishMapDef (Map.ofList [ hqId, hqFixture ])
    let lockedRaid = Operation.beginRaidWithMap op0 mapDef
    let unlockedRaid = Operation.beginRaidWithMap opUnlocked mapDef
    Assert.False((Interop.ToSnapshot lockedRaid).IsHeadworksVulnerable)
    Assert.True((Interop.ToSnapshot unlockedRaid).IsHeadworksVulnerable)

    // AC-2 & AC-3: TacticalHud, HideoutScreenController, and SimulationHost bridge via StayBehindAssemblyContext
    withStayBehindAssembly (fun repoRoot asm ->
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", true)
        let hideoutType = asm.GetType("StayBehind.Presentation.HideoutScreenController", true)
        let simHostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", true)
        let flags = BindingFlags.Public ||| BindingFlags.Static

        let fmtHeadworks = hudType.GetMethod("FormatHeadworksObjectiveText", flags)
        let fmtGateBlocked = hudType.GetMethod("FormatHeadworksGateBlockedText", flags)
        Assert.NotNull(fmtHeadworks)
        Assert.NotNull(fmtGateBlocked)

        let intactDto : TacticalFixtureSnapshotDto =
            { Id = "russian_garrison_poi:garrison-hq-dump"
              Kind = TacticalFixtureKind.ExteriorPe8Target
              Position = Vec3.zero
              Label = "Bunker Headworks"
              State = TacticalFixtureStateKind.Intact
              RequiredTool = EntryToolKind.None
              IsLocked = false
              IsOpen = false
              TimerRemainingSeconds = 0.0f }
        let armedDto = { intactDto with State = TacticalFixtureStateKind.DelayArmed; TimerRemainingSeconds = 29.2f }
        let burningDto = { intactDto with State = TacticalFixtureStateKind.BurningThermite; TimerRemainingSeconds = 5.0f }
        let destroyedDto = { intactDto with State = TacticalFixtureStateKind.DestroyedBlast }

        // Legacy raid stays empty
        Assert.Equal("", fmtHeadworks.Invoke(null, [| box (makeSimSnap SiteManifest.FarmsteadId false [| intactDto |]) |]) :?> string)
        // Parish sealed -> vulnerable -> armed -> burning -> destroyed
        Assert.Equal("HEADWORKS SEALED — OPEN A VECTOR", fmtHeadworks.Invoke(null, [| box (makeSimSnap ParishIds.ParishSectorSiteId false [| intactDto |]) |]) :?> string)
        Assert.Equal("HEADWORKS VULNERABLE — PLANT CHARGE", fmtHeadworks.Invoke(null, [| box (makeSimSnap ParishIds.ParishSectorSiteId true [| intactDto |]) |]) :?> string)
        Assert.Equal("HEADWORKS: PE8 ARMED 30s — EXTRACT!", fmtHeadworks.Invoke(null, [| box (makeSimSnap ParishIds.ParishSectorSiteId true [| armedDto |]) |]) :?> string)
        Assert.Equal("HEADWORKS: THERMITE BURNING — EXTRACT!", fmtHeadworks.Invoke(null, [| box (makeSimSnap ParishIds.ParishSectorSiteId true [| burningDto |]) |]) :?> string)
        Assert.Equal("HEADWORKS DESTROYED — EXTRACT!", fmtHeadworks.Invoke(null, [| box (makeSimSnap ParishIds.ParishSectorSiteId true [| destroyedDto |]) |]) :?> string)

        let blockedMsg = fmtGateBlocked.Invoke(null, [| box "russian_garrison_poi:garrison-hq-dump" |]) :?> string
        Assert.Contains("HEADWORKS SEALED", blockedMsg)

        // HideoutScreenController.IsParishSabotageComplete / FormatParishVictoryBannerText / FormatParishStatusText
        let isComplete = hideoutType.GetMethod("IsParishSabotageComplete", flags)
        let fmtVictory = hideoutType.GetMethod("FormatParishVictoryBannerText", flags)
        let fmtStatus = hideoutType.GetMethod("FormatParishStatusText", flags)
        Assert.NotNull(isComplete)
        Assert.NotNull(fmtVictory)
        Assert.NotNull(fmtStatus)

        let zeroReserveNotWon = { op0 with Parish = Some { op0.Parish.Value with GarrisonReserve = 0 } }
        Assert.False(isComplete.Invoke(null, [| box (Interop.ToOperationSnapshot zeroReserveNotWon) |]) :?> bool)
        let wonOp = { opDestroyed with Outcome = OperationOutcome.OperationVictory }
        let wonSnap = Interop.ToOperationSnapshot wonOp
        Assert.True(isComplete.Invoke(null, [| box wonSnap |]) :?> bool)
        Assert.Equal("SECTOR SECURED — BUNKER HEADWORKS DESTROYED", fmtVictory.Invoke(null, [| box wonSnap |]) :?> string)
        Assert.Equal("OPERATION COMPLETE — RELAY DESTROYED", fmtVictory.Invoke(null, [| box (Interop.ToOperationSnapshot legacyOp) |]) :?> string)
        Assert.Contains("NIGHTS LEFT: 5", fmtStatus.Invoke(null, [| box (Interop.ToOperationSnapshot opNight3) |]) :?> string)

        // SimulationHost & TacticalHud gate-blocked contract + invariants
        Assert.NotNull(simHostType.GetEvent("HeadworksGateBlocked", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(simHostType.GetProperty("IsHeadworksVulnerable", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("IsHeadworksGateBlockedNoticeVisible", BindingFlags.Public ||| BindingFlags.Instance))
        Assert.NotNull(hudType.GetProperty("HeadworksGateBlockedText", BindingFlags.Public ||| BindingFlags.Instance))

        let simHostText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "CoreBridge", "SimulationHost.cs"))
        Assert.Contains("CurrentRoe", simHostText)
        Assert.Contains("CanExtract", simHostText)
        Assert.Contains("SimEventKind.HeadworksGateBlocked", simHostText)
        Assert.Equal(16, Enum.GetValues(typeof<PlayerCommandKind>).Length))
