module StayBehind.Core.Tests.ParishHideoutAndHudBridgeTests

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

let private withStayBehindAssembly (action: Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")
    let ctx = StayBehindAssemblyContext(binDir)
    try
        let asm = ctx.LoadFromAssemblyPath(stayBehindDll)
        action asm
    finally
        ctx.Unload()

let private buildTenSentryParishMapDef (fixtures: Map<NodeId, TacticalFixture>) : RaidMapDefinition =
    let obCenter = Vec3.create 0.0f 0.0f 90.0f
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
    let sentries =
        [ 1 .. 10 ]
        |> List.map (fun i ->
            let x = float32 (i - 5) * 3.0f
            let pos = Vec3.create x 0.0f -50.0f
            { Id = ActorId $"russian_garrison_poi:patrol-{i}"
              SpawnPosition = pos
              Waypoints = [ pos ] })
    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = ParishGenerator.ParishBounds
      BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 1.5f 0.0f 90.0f }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create -1.5f 0.0f 90.0f }
          { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create 0.0f 0.0f 88.5f } ]
      BivouacPatrolSpawns = sentries
      SweepPatrolSpawns = sentries
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ garrisonAnchor ]
      GarrisonQrfAnchor = Some garrisonAnchor
      RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
      LootAnchors = Map.empty
      CommsRelayAnchor = None
      TacticalFixtures = fixtures }

let private allLivingSoldierIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

[<Fact>]
let ``Interop_projects_ParishStatusSnapshotDto_and_RemainingGarrisonReserve_preserving_legacy_overloads_under_600_lines`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    for fileName in
        [ "InteropParishDtos.fs"
          "InteropOperationDtos.fs"
          "InteropOperation.fs"
          "OperationRaidFold.fs"
          "InteropSimulationSnapshotDto.fs"
          "InteropSnapshotMapping.fs" ] do
        let fullPath = Path.Combine(coreDir, fileName)
        let lines = File.ReadAllLines(fullPath)
        Assert.True(lines.Length < 600, $"Expected {fileName} < 600 lines, found {lines.Length}")
        let text = File.ReadAllText(fullPath)
        Assert.DoesNotContain("Godot", text, StringComparison.OrdinalIgnoreCase)

    let presDir = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation")
    for csFile in
        [ "HideoutScreenController.cs"
          "HideoutScreenController.Bindings.cs"
          "HideoutScreenController.Formatting.cs"
          "HideoutScreenController.Parish.cs"
          "TacticalHud.Formatting.cs"
          "TacticalHud.Panels.cs" ] do
        let fullPath = Path.Combine(presDir, csFile)
        Assert.True(File.Exists(fullPath), $"Expected {csFile} at {fullPath}")
        let lines = File.ReadAllLines(fullPath)
        Assert.True(lines.Length < 600, $"Expected {csFile} < 600 lines, found {lines.Length}")
        if csFile.StartsWith("HideoutScreenController", StringComparison.Ordinal) then
            let text = File.ReadAllText(fullPath)
            Assert.DoesNotContain("ChangeSceneToFile", text)
            Assert.DoesNotContain("FarmsteadScenePath", text)
            Assert.DoesNotContain("RoadsideRelayScenePath", text)
            Assert.DoesNotContain("res://Scenes/", text)

    // 1. Legacy non-parish operation projects default ParishStatus and 120s QRF
    let legacyOp = Operation.createNew ()
    let legacySnap = Interop.ToOperationSnapshot legacyOp
    Assert.False(legacySnap.IsParishOperation)
    Assert.Equal(120, legacySnap.ExpectedQrfSeconds)
    Assert.Equal(0, legacySnap.ParishStatus.GarrisonReserve)
    Assert.False(legacySnap.ParishStatus.IsRelaySabotaged)
    Assert.False(legacySnap.ParishStatus.IsFuelSabotaged)
    Assert.False(legacySnap.ParishStatus.IsGarrisonHqSabotaged)
    Assert.False(legacySnap.ParishStatus.IsObDestroyed)
    Assert.False(legacySnap.ParishStatus.DidSquadEscapeObDestruction)
    Assert.Equal(0, legacySnap.ParishStatus.DiscoveredOccupationCount)

    // 2. Parish operation projects ParishStatusSnapshotDto and 25s -> 60s ExpectedQrfSeconds on Comms sabotage
    let parishOp0 = Operation.createNewParishWithSeed 501u
    let parishSnap0 = Interop.ToOperationSnapshot parishOp0
    Assert.True(parishSnap0.IsParishOperation)
    Assert.Equal(25, parishSnap0.ExpectedQrfSeconds)
    Assert.Equal(28, parishSnap0.ParishStatus.GarrisonReserve)
    Assert.False(parishSnap0.ParishStatus.IsRelaySabotaged)
    Assert.False(parishSnap0.ParishStatus.IsFuelSabotaged)
    Assert.False(parishSnap0.ParishStatus.IsGarrisonHqSabotaged)
    Assert.False(parishSnap0.ParishStatus.IsObDestroyed)
    Assert.False(parishSnap0.ParishStatus.DidSquadEscapeObDestruction)

    let parishCommsCut =
        { parishOp0 with
            Parish =
                Some
                    { parishOp0.Parish.Value with
                        IsRelaySabotaged = true
                        IsFuelSabotaged = true
                        DiscoveredOccupationIds = Set.ofList [ "occ-1"; "occ-2"; "occ-3" ] } }
    let commsCutSnap = Interop.ToOperationSnapshot parishCommsCut
    Assert.Equal(60, commsCutSnap.ExpectedQrfSeconds)
    Assert.True(commsCutSnap.ParishStatus.IsRelaySabotaged)
    Assert.True(commsCutSnap.ParishStatus.IsFuelSabotaged)
    Assert.False(commsCutSnap.ParishStatus.IsGarrisonHqSabotaged)
    Assert.Equal(3, commsCutSnap.ParishStatus.DiscoveredOccupationCount)

    // 3. DidSquadEscapeObDestruction distinguishes overnight wipe vs. post-raid hot extraction
    let overnightObOp =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with CookHotMeal = true; RadioMode = RadioMode.RadioTransmit }
            { parishOp0 with HideoutCompromise = 85 }
    let overnightObSnap = Interop.ToOperationSnapshot overnightObOp
    Assert.Equal(OperationOutcomeKind.Defeat, overnightObSnap.Outcome)
    Assert.True(overnightObSnap.ParishStatus.IsObDestroyed)
    Assert.False(overnightObSnap.ParishStatus.DidSquadEscapeObDestruction)

    let mapDef = buildTenSentryParishMapDef Map.empty
    let preRaidObOp = { parishOp0 with HideoutCompromise = 70 }
    let raidOb = Operation.beginRaidWithMap preRaidObOp mapDef
    let raidObSnap = Interop.ToSnapshot raidOb
    Assert.Equal(18, raidObSnap.RemainingGarrisonReserve)
    Assert.Equal(ParishIds.ParishSectorSiteId, raidObSnap.SiteId)

    let hotRaid =
        { raidOb with
            HasSortieActivity = true
            BaseExposure = Some { AnySquadmateInEnemyLos = true; NearestEnemyDistance = 12.0f; CompromiseDelta = 35 }
            Outcome = Victory(allLivingSoldierIds raidOb, []) }
    let escapedObOp = Operation.resolveRaid preRaidObOp hotRaid
    let escapedObSnap = Interop.ToOperationSnapshot escapedObOp
    Assert.Equal(OperationOutcomeKind.Defeat, escapedObSnap.Outcome)
    Assert.True(escapedObSnap.ParishStatus.IsObDestroyed)
    Assert.True(escapedObSnap.ParishStatus.DidSquadEscapeObDestruction)

    // 4. Legacy SimulationSnapshotDto & OperationSnapshotDto constructor arities remain intact alongside new trailing overloads
    let legacyOp7 =
        OperationSnapshotDto(1, 7, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active, Array.empty)
    Assert.False(legacyOp7.IsParishOperation)
    Assert.Equal(0, legacyOp7.ParishStatus.GarrisonReserve)

    let customStatus : ParishStatusSnapshotDto =
        { GarrisonReserve = 12
          IsRelaySabotaged = true
          IsFuelSabotaged = false
          IsGarrisonHqSabotaged = true
          IsObDestroyed = false
          DidSquadEscapeObDestruction = false
          DiscoveredOccupationCount = 4 }
    let fullOp =
        OperationSnapshotDto(
            3, 7, 2, WeatherCondition.Fog, "Parish Sector", OperationOutcomeKind.Active, Array.empty,
            Logistics.defaultStartingSupplyStock, 0, 10, 25, 8, 60, 1.0f, true, true,
            PatrolGoalKind.Bivouac, 60, 16, 4, false, RaidSiteKind.Farmstead, Array.empty,
            ParishIds.ParishSectorSiteId, "", 4, Loadout.emptyArmouryStock, true,
            Array.empty, Array.empty, Array.empty, customStatus)
    Assert.Equal(12, fullOp.ParishStatus.GarrisonReserve)
    Assert.True(fullOp.ParishStatus.IsRelaySabotaged)
    Assert.True(fullOp.ParishStatus.IsGarrisonHqSabotaged)
    Assert.Equal(4, fullOp.ParishStatus.DiscoveredOccupationCount)

    let legacySimSnap = SimulationSnapshotDto(0.0f, Array.empty)
    Assert.Equal(Int32.MaxValue, legacySimSnap.RemainingGarrisonReserve)
    Assert.Equal("", legacySimSnap.SiteId)

    let parishSimSnap =
        SimulationSnapshotDto(
            10.0f, Array.empty, Array.empty, true, MissionOutcomeKind.InProgress, Vec3.zero,
            false, Vec3.zero, 2, Array.empty, Array.empty, DroneSnapshotDto.Empty,
            WeatherCondition.Clear, 25.0f, SquadRoe.WeaponsTight, PatrolGoalKind.Bivouac,
            false, Vec3.zero, PatrolFallbackState.NotTriggered, true, Array.empty, Array.empty,
            true, false, Array.empty, true, false, 0.0f, false, false, false,
            ParishGenerator.ParishBounds, true, { Center = Vec3.zero; Radius = 4.5f; IsWoodland = true },
            false, false, BaseExposureSummary.Empty, QrfPhaseKind.Dormant, 0, false,
            Array.empty, false, 0.0f, Array.empty, Array.empty, Array.empty,
            false, false, false, SortieExtractionTier.MissionComplete, Array.empty,
            0, ParishIds.ParishSectorSiteId)
    Assert.Equal(0, parishSimSnap.RemainingGarrisonReserve)
    Assert.Equal(ParishIds.ParishSectorSiteId, parishSimSnap.SiteId)

[<Fact>]
let ``Interop_HideoutViewModel_and_TacticalHud_surface_GarrisonReserve_sabotage_tags_lethal_OB_warning_and_outcome_banners`` () =
    withStayBehindAssembly (fun asm ->
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", true)

        let buildDayPlanVm = controllerType.GetMethod("BuildDayPlanViewModel", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(buildDayPlanVm)

        let getProp (propName: string) (vm: obj) =
            let p = vmType.GetProperty(propName, BindingFlags.Public ||| BindingFlags.Instance)
            Assert.NotNull(p)
            p.GetValue(vm)

        // 1. Parish Day 1 without radio patrol intel -> band label + intact sabotage tags, CanRelocate = false, never DEMO PARTS
        let parishOp0 = Operation.createNewParishWithSeed 601u
        let unconfirmedOp = { parishOp0 with HasRadioPatrolIntel = false }
        let unconfirmedSnap = Interop.ToOperationSnapshot unconfirmedOp
        let unconfirmedVm = buildDayPlanVm.Invoke(null, [| box unconfirmedSnap; box HideoutDayPlan.Empty |])
        let unconfirmedDemoText = getProp "DemolitionStatusText" unconfirmedVm :?> string
        Assert.DoesNotContain("DEMO PARTS", unconfirmedDemoText)
        Assert.DoesNotContain("28 TROOPS", unconfirmedDemoText)
        Assert.Contains("GARRISON:", unconfirmedDemoText)
        Assert.Contains("[COMMS: INTACT | FUEL: INTACT | HQ: INTACT]", unconfirmedDemoText)
        Assert.False(getProp "CanRelocate" unconfirmedVm :?> bool)

        // 2. Parish with HasRadioPatrolIntel = true + Comms/Fuel sabotaged -> GARRISON: 14 TROOPS, CUT/BURNED/INTACT, QRF ~60s
        let intelOp =
            { parishOp0 with
                HasRadioPatrolIntel = true
                Parish =
                    Some
                        { parishOp0.Parish.Value with
                            GarrisonReserve = 14
                            IsRelaySabotaged = true
                            IsFuelSabotaged = true
                            IsGarrisonHqSabotaged = false } }
        let intelSnap = Interop.ToOperationSnapshot intelOp
        Assert.Equal(60, intelSnap.ExpectedQrfSeconds)
        let intelVm = buildDayPlanVm.Invoke(null, [| box intelSnap; box HideoutDayPlan.Empty |])
        let intelDemoText = getProp "DemolitionStatusText" intelVm :?> string
        Assert.DoesNotContain("DEMO PARTS", intelDemoText)
        Assert.Contains("GARRISON: 14 TROOPS", intelDemoText)
        Assert.Contains("[COMMS: CUT | FUEL: BURNED | HQ: INTACT]", intelDemoText)
        Assert.Contains("60s", getProp "QrfForecastText" intelVm :?> string)
        Assert.False(getProp "CanRelocate" intelVm :?> bool)

        // 3. Planned overnight tasks pushing ProjectedCompromise >= 100 -> OB DESTROYED — ALL KIA! (legacy still shows - BUG-OUT!)
        let highCompromiseParishOp =
            { intelOp with
                HideoutCompromise = 85
                Supplies = { intelOp.Supplies with Fuel = 4; Rations = 4 } }
        let highCompromiseParishSnap = Interop.ToOperationSnapshot highCompromiseParishOp
        let lethalPlan = { HideoutDayPlan.Empty with CookHotMeal = true; RadioMode = RadioMode.RadioTransmit }
        let lethalVm = buildDayPlanVm.Invoke(null, [| box highCompromiseParishSnap; box lethalPlan |])
        let parishSigText = getProp "SignaturePreviewText" lethalVm :?> string
        Assert.Contains("OB DESTROYED — ALL KIA!", parishSigText)
        Assert.DoesNotContain("BUG-OUT!", parishSigText)
        Assert.True(getProp "WillTriggerBugOut" lethalVm :?> bool)

        let legacyHighOp =
            let baseLegacy = Operation.createNew ()
            { baseLegacy with
                HideoutCompromise = 85
                Supplies = { baseLegacy.Supplies with Fuel = 4; Rations = 4 } }
        let legacyHighSnap = Interop.ToOperationSnapshot legacyHighOp
        let legacyVm = buildDayPlanVm.Invoke(null, [| box legacyHighSnap; box lethalPlan |])
        let legacySigText = getProp "SignaturePreviewText" legacyVm :?> string
        Assert.Contains(" - BUG-OUT!", legacySigText)
        Assert.DoesNotContain("OB DESTROYED", legacySigText)
        Assert.True(getProp "CanRelocate" legacyVm :?> bool)
        Assert.Contains("DEMO PARTS", getProp "DemolitionStatusText" legacyVm :?> string)

        // 4. Terminal parish outcome banners
        let victoryOp =
            { intelOp with
                Outcome = OperationOutcome.OperationVictory
                Parish = Some { intelOp.Parish.Value with IsGarrisonHqSabotaged = true } }
        let victoryVm = buildDayPlanVm.Invoke(null, [| box (Interop.ToOperationSnapshot victoryOp); box HideoutDayPlan.Empty |])
        Assert.True(getProp "IsVictoryBannerVisible" victoryVm :?> bool)
        Assert.Equal("SECTOR SECURED — BUNKER HEADWORKS DESTROYED", getProp "VictoryBannerText" victoryVm :?> string)

        let overnightObOp = Operation.stepHideoutDay lethalPlan highCompromiseParishOp
        let overnightObVm = buildDayPlanVm.Invoke(null, [| box (Interop.ToOperationSnapshot overnightObOp); box HideoutDayPlan.Empty |])
        Assert.True(getProp "IsDefeatBannerVisible" overnightObVm :?> bool)
        Assert.False(getProp "IsBugOutBannerVisible" overnightObVm :?> bool)
        Assert.Equal("OB DESTROYED — ALL HANDS LOST", getProp "DefeatBannerText" overnightObVm :?> string)

        let mapDef = buildTenSentryParishMapDef Map.empty
        let preRaidObOp = { intelOp with HideoutCompromise = 70 }
        let raidOb = Operation.beginRaidWithMap preRaidObOp mapDef
        let hotRaid =
            { raidOb with
                HasSortieActivity = true
                BaseExposure = Some { AnySquadmateInEnemyLos = true; NearestEnemyDistance = 12.0f; CompromiseDelta = 35 }
                Outcome = Victory(allLivingSoldierIds raidOb, []) }
        let escapedObOp = Operation.resolveRaid preRaidObOp hotRaid
        let escapedObVm = buildDayPlanVm.Invoke(null, [| box (Interop.ToOperationSnapshot escapedObOp); box HideoutDayPlan.Empty |])
        Assert.True(getProp "IsDefeatBannerVisible" escapedObVm :?> bool)
        Assert.False(getProp "IsBugOutBannerVisible" escapedObVm :?> bool)
        Assert.Equal("SECTOR LOST — OB DESTROYED (SQUAD ESCAPED)", getProp "DefeatBannerText" escapedObVm :?> string)

        // 5. TacticalHud formats Headworks sealed/vulnerable/destroyed states while leaving legacy raids untouched
        let formatParishObj = hudType.GetMethod("FormatParishObjectiveText", BindingFlags.Public ||| BindingFlags.Static)
        let formatExtraction = hudType.GetMethod("FormatSquadExtractionStatusText", BindingFlags.Public ||| BindingFlags.Static)
        let formatRelay = hudType.GetMethod("FormatRelayObjectiveText", BindingFlags.Public ||| BindingFlags.Static)
        let formatHeadworks = hudType.GetMethod("FormatHeadworksObjectiveText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatParishObj)
        Assert.NotNull(formatExtraction)
        Assert.NotNull(formatRelay)
        Assert.NotNull(formatHeadworks)

        let zeroOp = { intelOp with Parish = Some { intelOp.Parish.Value with GarrisonReserve = 0 } }
        let zeroRaid = Operation.beginRaidWithMap zeroOp mapDef
        let clearedRaidSnap = Interop.ToSnapshot zeroRaid
        Assert.Equal(0, clearedRaidSnap.RemainingGarrisonReserve)
        Assert.Equal(0, clearedRaidSnap.Patrol.Length)
        Assert.Equal(ParishIds.ParishSectorSiteId, clearedRaidSnap.SiteId)

        let sealedPrompt = "HEADWORKS SEALED — OPEN A VECTOR"
        Assert.Equal(sealedPrompt, formatHeadworks.Invoke(null, [| box clearedRaidSnap |]) :?> string)
        Assert.Equal(sealedPrompt, formatParishObj.Invoke(null, [| box clearedRaidSnap |]) :?> string)
        Assert.Equal(sealedPrompt, formatRelay.Invoke(null, [| box clearedRaidSnap |]) :?> string)

        let vulnOp =
            let heavyCommsId = parishOp0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-comms"].WorldNodeId.Value
            let heavyFuelId = parishOp0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-fuel"].WorldNodeId.Value
            let unlockedGraph = SabotageGraph.applyRaidOutcome Set.empty (Set.ofList [ heavyCommsId; heavyFuelId ]) false parishOp0.Parish.Value.SabotageGraph
            { intelOp with Parish = Some { intelOp.Parish.Value with SabotageGraph = unlockedGraph } }
        let vulnRaidSnap = Interop.ToSnapshot (Operation.beginRaidWithMap vulnOp mapDef)
        Assert.True(vulnRaidSnap.IsHeadworksVulnerable)
        Assert.Equal("HEADWORKS VULNERABLE — PLANT CHARGE", formatHeadworks.Invoke(null, [| box vulnRaidSnap |]) :?> string)

        let hqId = NodeId "russian_garrison_poi:garrison-hq-dump"
        let destroyedHqMap =
            buildTenSentryParishMapDef
                (Map.ofList
                    [ hqId,
                      { Id = hqId
                        Kind = TacticalFixtureKind.ExteriorPe8Target
                        Position = Vec3.create 4.0f 0.0f -62.0f
                        Label = "Bunker Headworks"
                        State = TacticalFixtureState.DestroyedBlast } ])
        let destroyedRaidSnap = Interop.ToSnapshot (Operation.beginRaidWithMap vulnOp destroyedHqMap)
        let destroyedPrompt = "HEADWORKS DESTROYED — EXTRACT!"
        Assert.Equal(destroyedPrompt, formatHeadworks.Invoke(null, [| box destroyedRaidSnap |]) :?> string)
        Assert.Equal(destroyedPrompt, formatExtraction.Invoke(null, [| box destroyedRaidSnap |]) :?> string)
        Assert.Equal(destroyedPrompt, formatRelay.Invoke(null, [| box destroyedRaidSnap |]) :?> string)

        let legacyClearedSnap =
            SimulationSnapshotDto(
                10.0f, Array.empty, Array.empty, true, MissionOutcomeKind.InProgress, Vec3.zero,
                false, Vec3.zero, 2, Array.empty, Array.empty, DroneSnapshotDto.Empty,
                WeatherCondition.Clear, 25.0f, SquadRoe.WeaponsTight, PatrolGoalKind.Bivouac,
                false, Vec3.zero, PatrolFallbackState.NotTriggered, true, Array.empty, Array.empty,
                true, false, Array.empty, true, false, 0.0f, false, false, false,
                MapBounds.create -30.0f 30.0f -30.0f 30.0f, true,
                { Center = Vec3.zero; Radius = 4.5f; IsWoodland = true },
                false, false, BaseExposureSummary.Empty, QrfPhaseKind.Dormant, 0, false,
                Array.empty, false, 0.0f, Array.empty, Array.empty, Array.empty,
                false, false, false, SortieExtractionTier.MissionComplete, Array.empty,
                0, SiteManifest.FarmsteadId)
        Assert.NotEqual<string>(destroyedPrompt, formatExtraction.Invoke(null, [| box legacyClearedSnap |]) :?> string)
        Assert.Equal("", formatHeadworks.Invoke(null, [| box legacyClearedSnap |]) :?> string))
