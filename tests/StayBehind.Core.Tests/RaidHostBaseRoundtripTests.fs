module StayBehind.Core.Tests.RaidHostBaseRoundtripTests

open System
open System.Collections.Generic
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private withStayBehindAssembly (action: string -> Assembly -> unit) : unit =
    let root = findRepoRoot ()
    let binDir = Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let dllPath = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = AssemblyLoadContext("StayBehindRaidHostRoundtripTest", isCollectible = true)
    ctx.add_Resolving(fun loadCtx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then loadCtx.LoadFromAssemblyPath(candidate) else null)
    try
        action root (ctx.LoadFromAssemblyPath(dllPath))
    finally
        ctx.Unload()

let private buildWoodlandApproachMapDefinition (asm: Assembly) (recipePath: string) : RaidMapDefinitionDto =
    let loaderType = asm.GetType("StayBehind.World.MapRecipeLoader", throwOnError = true)
    let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
    let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
    let socketType = asm.GetType("StayBehind.World.ChunkSocketDescriptor", throwOnError = true)
    let entranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
    let soldierType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
    let patrolType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
    let lootType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)

    let loadMethod = loaderType.GetMethod("LoadFromFile", BindingFlags.Public ||| BindingFlags.Static)
    let recipe = loadMethod.Invoke(null, [| box recipePath |])

    let mkArr (elemType: Type) (items: obj list) =
        let arr = Array.CreateInstance(elemType, items.Length)
        items |> List.iteri (fun i x -> arr.SetValue(x, i))
        box arr

    let bounds60 = MapBounds.create -30.0f 30.0f -30.0f 30.0f
    let woodlandDesc =
        Activator.CreateInstance(
            chunkType,
            [| box "woodland_base"
               box bounds60
               mkArr socketType [ Activator.CreateInstance(socketType, [| box "North"; box (Vec3.create 0.0f 0.0f -30.0f); box (Vec3.create 0.0f 0.0f -1.0f); box "flat_60m" |]) ]
               Activator.CreateInstance(entranceType, [| box (Vec3.create 0.0f 0.0f 24.0f); box 4.5f; box true |])
               mkArr soldierType
                   [ Activator.CreateInstance(soldierType, [| box "soldier-1"; box (Vec3.create -4.5f 0.0f 20.0f) |])
                     Activator.CreateInstance(soldierType, [| box "soldier-2"; box (Vec3.create -1.5f 0.0f 20.0f) |])
                     Activator.CreateInstance(soldierType, [| box "soldier-3"; box (Vec3.create 1.5f 0.0f 20.0f) |])
                     Activator.CreateInstance(soldierType, [| box "soldier-4"; box (Vec3.create 4.5f 0.0f 20.0f) |]) ]
               null; null; null; null; null; null; null; null
               box "res://Scenes/Chunks/WoodlandBaseChunk.tscn" |])

    let approachDesc =
        Activator.CreateInstance(
            chunkType,
            [| box "rural_approach"
               box bounds60
               mkArr socketType [ Activator.CreateInstance(socketType, [| box "South"; box (Vec3.create 0.0f 0.0f 30.0f); box (Vec3.create 0.0f 0.0f 1.0f); box "flat_60m" |]) ]
               null; null
               mkArr patrolType
                   [ Activator.CreateInstance(patrolType, [| box "patrol-1"; box (Vec3.create 5.0f 0.0f -10.0f); box ([| Vec3.create 5.0f 0.0f -10.0f; Vec3.create 10.0f 0.0f -15.0f |] :> IReadOnlyList<Vec3>) |])
                     Activator.CreateInstance(patrolType, [| box "patrol-2"; box (Vec3.create -10.0f 0.0f -12.0f); box ([| Vec3.create -10.0f 0.0f -12.0f; Vec3.create -4.0f 0.0f -18.0f |] :> IReadOnlyList<Vec3>) |]) ]
               null; null
               box (Nullable<Vec3>(Vec3.create 2.0f 0.0f -12.0f))
               box [| Vec3.create 20.0f 0.0f -20.0f |]
               box [| Vec3.create 0.0f 0.0f -26.0f |]
               mkArr lootType [ Activator.CreateInstance(lootType, [| box "loot-approach-crate"; box (Vec3.create 8.0f 0.0f 4.0f) |]) ]
               null
               box "res://Scenes/Chunks/RuralApproachChunk.tscn" |])

    let planMethod = assemblerType.GetMethod("BuildDefinitionFromDescriptors", BindingFlags.Public ||| BindingFlags.Static)
    planMethod.Invoke(null, [| recipe; mkArr chunkType [ woodlandDesc; approachDesc ] |]) :?> RaidMapDefinitionDto

[<Fact>]
let ``RaidHost_tscn_wires_BaseEntrancePresenter_LootInteractablePresenter_zero_BoxMesh_and_OperationSession_recipe_boot`` () =
    withStayBehindAssembly (fun root asm ->
        let gameDir = Path.Combine(root, "src", "StayBehind")
        let presenterPath = Path.Combine(gameDir, "Scripts", "Presentation", "BaseEntrancePresenter.cs")
        let raidHostPath = Path.Combine(gameDir, "Scenes", "Maps", "RaidHost.tscn")
        let assemblerPath = Path.Combine(gameDir, "Scripts", "World", "RaidSceneAssembler.cs")
        let simHostPath = Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs")
        let recipePath = Path.Combine(gameDir, "Data", "MapRecipes", "spike_woodland_approach.json")

        // AC-1: BaseEntrancePresenter.cs < 250 lines, zero BoxMesh, wired alongside LootInteractablePresenter outside NavigationRegion3D
        Assert.True(File.Exists(presenterPath), $"Expected BaseEntrancePresenter.cs at {presenterPath}")
        let presenterLines = File.ReadAllLines(presenterPath)
        Assert.True(presenterLines.Length < 250, $"BaseEntrancePresenter.cs must be < 250 lines, found {presenterLines.Length}")

        let presenterText = File.ReadAllText(presenterPath)
        let raidHostText = File.ReadAllText(raidHostPath)
        let assemblerText = File.ReadAllText(assemblerPath)
        Assert.DoesNotContain("BoxMesh", presenterText)
        Assert.DoesNotContain("BoxMesh", raidHostText)
        Assert.DoesNotContain("BoxMesh", assemblerText)
        Assert.Contains("WOODLAND BASE [E / RMB]", presenterText)
        Assert.Contains("base_entrance", presenterText)
        Assert.Contains("BaseEntrancePresenter.cs", raidHostText)

        for nodeName in [ "BaseEntrancePresenter"; "LootInteractablePresenter" ] do
            let rx = Regex($"""\[node name="{nodeName}"[^\]]*parent="\."\]""")
            Assert.True(rx.Match(raidHostText).Success, $"Expected {nodeName} directly under RaidHost root outside NavigationRegion3D")

        // Verify BaseEntrancePresenter contract via reflection
        let basePresenterType = asm.GetType("StayBehind.Presentation.BaseEntrancePresenter", throwOnError = true)
        let layerConst = basePresenterType.GetField("InteractablesCollisionLayer", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(layerConst)
        Assert.Equal(32u, layerConst.GetValue(null) :?> uint32)

        let shouldDisplay = basePresenterType.GetMethod("ShouldDisplayEntrance", BindingFlags.Public ||| BindingFlags.Static)
        let formatLabel = basePresenterType.GetMethod("FormatEntranceLabelText", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(shouldDisplay)
        Assert.NotNull(formatLabel)

        let mapDef = buildWoodlandApproachMapDefinition asm recipePath

        // AC-2: RaidSceneAssembler.ResolveEffectiveRecipePath overrides RecipePath when OperationSession has queued raid
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let assemblerType = asm.GetType("StayBehind.World.RaidSceneAssembler", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)

        let resolveRecipe = assemblerType.GetMethod("ResolveEffectiveRecipePath", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveRecipe)

        let coord = Activator.CreateInstance(coordType)
        let selectById = coordType.GetMethod("SelectTargetSiteById", BindingFlags.Public ||| BindingFlags.Instance)
        let tryQueueScene = coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
        let hasPendingProp = coordType.GetProperty("HasPendingRaid", BindingFlags.Public ||| BindingFlags.Instance)

        // Without pending raid, ResolveEffectiveRecipePath preserves configured path
        Assert.Equal(
            "res://Data/MapRecipes/custom_default.json",
            resolveRecipe.Invoke(null, [| coord; box "res://Data/MapRecipes/custom_default.json" |]) :?> string)
        Assert.Equal(
            "res://Data/MapRecipes/custom_default.json",
            resolveRecipe.Invoke(null, [| null; box "res://Data/MapRecipes/custom_default.json" |]) :?> string)

        selectById.Invoke(coord, [| box SiteManifest.WoodlandApproachId |]) |> ignore
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coord, Array.empty) :?> string)
        Assert.True(hasPendingProp.GetValue(coord) :?> bool)
        Assert.Equal(
            "res://Data/MapRecipes/spike_woodland_approach.json",
            resolveRecipe.Invoke(null, [| coord; box "res://Data/MapRecipes/custom_default.json" |]) :?> string)

        // SimulationHost.ResolveBootScenarioFromMapDefinition consumes queued raid via ConsumeOrBeginRaidForMap
        let resolveFromDef = hostType.GetMethod("ResolveBootScenarioFromMapDefinition", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveFromDef)
        let campaignBoot = resolveFromDef.Invoke(null, [| coord; box RaidSiteKind.Farmstead; box mapDef |])
        let campaignState = campaignBoot.GetType().GetProperty("State").GetValue(campaignBoot) :?> SimulationState
        let isCampaign = campaignBoot.GetType().GetProperty("IsCampaignRaid").GetValue(campaignBoot) :?> bool

        Assert.True(isCampaign)
        Assert.False(hasPendingProp.GetValue(coord) :?> bool)
        Assert.Equal(SiteManifest.WoodlandApproachId, campaignState.SiteId)
        Assert.True(campaignState.LootNodes.ContainsKey(NodeId "loot-approach-crate"))
        Assert.True(campaignState.EnableQrfTimer)
        Assert.True(campaignState.QrfTriggerDurationSeconds > 0.0f)

        let campaignSnap = Interop.ToSnapshot campaignState
        Assert.True(campaignSnap.IsQrfEnabled)
        Assert.True(campaignSnap.HasBaseEntrance)
        Assert.True(shouldDisplay.Invoke(null, [| box campaignSnap |]) :?> bool)
        Assert.Equal("WOODLAND BASE [E / RMB]", formatLabel.Invoke(null, [| box campaignSnap |]) :?> string)

        let legacySnap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        Assert.False(legacySnap.HasBaseEntrance)
        Assert.False(shouldDisplay.Invoke(null, [| box legacySnap |]) :?> bool)

        // Ensure SimulationHost.cs remains < 750 lines
        Assert.True(File.ReadAllLines(simHostPath).Length < 750))

[<Fact>]
let ``OperationSession_WoodlandApproach_roundtrip_carries_over_loot_forfeiture_and_exposure_compromise_to_next_hideout_day`` () =
    withStayBehindAssembly (fun root asm ->
        let gameDir = Path.Combine(root, "src", "StayBehind")
        let recipePath = Path.Combine(gameDir, "Data", "MapRecipes", "spike_woodland_approach.json")
        let mapDef = buildWoodlandApproachMapDefinition asm recipePath

        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)

        let cycleSite = coordType.GetMethod("CycleTargetSite", BindingFlags.Public ||| BindingFlags.Instance)
        let tryQueueScene = coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", BindingFlags.Public ||| BindingFlags.Instance)
        let resolveFromDef = hostType.GetMethod("ResolveBootScenarioFromMapDefinition", BindingFlags.Public ||| BindingFlags.Static)
        let tryComplete = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let shouldShowReturn = hudType.GetMethod("ShouldShowReturnToHideoutButtonForOperation", BindingFlags.Public ||| BindingFlags.Static)

        let stepUntil (maxSteps: int) (dt: float32) (sensorsFn: SimulationState -> SensorSnapshotDto) (predicate: SimulationState -> bool) (initial: SimulationState) : SimulationState =
            let mutable cur = initial
            let mutable steps = 0
            while steps < maxSteps && not (predicate cur) do
                let res = Interop.Step cur dt Array.empty (sensorsFn cur)
                cur <- res.State
                steps <- steps + 1
            cur

        // Case A: Loot "loot-approach-crate", cache bergens forward, extract in Fighting Order under enemy LOS/proximity -> forfeits CachedBergenLoot, advances Day 1 -> 2, adds HideoutCompromise
        let coordFightingOrder = Activator.CreateInstance(coordType)
        let initialOpSnap = currentSnapProp.GetValue(coordFightingOrder) :?> OperationSnapshotDto
        Assert.Equal(1, initialOpSnap.Day)
        Assert.Equal(0, initialOpSnap.HideoutCompromise)

        // Cycle Farmstead -> Roadside Relay -> Woodland Approach
        cycleSite.Invoke(coordFightingOrder, Array.empty) |> ignore
        let woodlandOpSnap = cycleSite.Invoke(coordFightingOrder, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(SiteManifest.WoodlandApproachId, woodlandOpSnap.TargetSiteId)
        Assert.Equal(1, woodlandOpSnap.TargetSiteRemainingContainerCount)
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coordFightingOrder, Array.empty) :?> string)

        let bootA = resolveFromDef.Invoke(null, [| coordFightingOrder; box RaidSiteKind.Farmstead; box mapDef |])
        let raidA0 = bootA.GetType().GetProperty("State").GetValue(bootA) :?> SimulationState
        let isCampaignA = bootA.GetType().GetProperty("IsCampaignRaid").GetValue(bootA) :?> bool
        Assert.True(isCampaignA)

        let cratePos = raidA0.LootNodes.[NodeId "loot-approach-crate"].Position
        let crateContents = raidA0.LootNodes.[NodeId "loot-approach-crate"].Contents
        Assert.NotEmpty(crateContents)
        let expectedCrateRations = crateContents |> List.sumBy (fun b -> if b.Kind = SupplyKind.Rations then b.Quantity else 0)
        let expectedCrateFuel = crateContents |> List.sumBy (fun b -> if b.Kind = SupplyKind.Fuel then b.Quantity else 0)

        // Position soldier-1 at crate wearing bergen to loot all contents, then cache bergens forward
        let atCrateA =
            { raidA0 with
                Soldiers =
                    raidA0.Soldiers
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = cratePos })) }
        let blindSensors (_: SimulationState) = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)
        let lootStartA = Interop.Step atCrateA 0.1f [| PlayerCommandDto.Interact("soldier-1", "loot-approach-crate") |] (blindSensors atCrateA)
        let lootedA =
            stepUntil 40 0.25f blindSensors (fun st -> List.isEmpty st.LootNodes.[NodeId "loot-approach-crate"].Contents) lootStartA.State
        Assert.Empty(lootedA.LootNodes.[NodeId "loot-approach-crate"].Contents)
        Assert.NotEmpty(lootedA.Soldiers.[ActorId "soldier-1"].CarriedBergenLoot)

        // Cache bergens forward at cratePos -> bulk loot moves into CachedBergenLoot
        let cachedA = (Interop.Step lootedA 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] (blindSensors lootedA)).State
        Assert.Equal(BergenCacheState.CachedAt cratePos, cachedA.BergenCache)
        Assert.NotEmpty(cachedA.CachedBergenLoot)

        // Move living squad into BaseEntranceZone leaving bergens cached; place patrol-1 20m away with LOS
        let zoneCenter = mapDef.BaseEntranceZone.Center
        let readyExtractA =
            { cachedA with
                Soldiers =
                    cachedA.Soldiers
                    |> Map.map (fun _ s -> { s with Position = zoneCenter })
                Patrol =
                    Map.ofList
                        [ ActorId "patrol-1",
                          { cachedA.Patrol.[ActorId "patrol-1"] with
                                Position = Vec3.create 0.0f 0.0f 4.0f
                                Waypoints = []
                                MoveTarget = None } ] }
        let exposedSensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 20.0f } |],
                Array.empty)
        let extractedA = Interop.Step readyExtractA 0.25f [| PlayerCommandDto.ExtractSquad() |] exposedSensors
        Assert.Equal(MissionOutcomeKind.Victory, extractedA.Snapshot.Outcome)
        Assert.True(extractedA.Snapshot.HasBaseExposure)
        Assert.Equal(47, extractedA.Snapshot.BaseExposure.CompromiseDelta)
        Assert.True(shouldShowReturn.Invoke(null, [| box true; box true; box MissionOutcomeKind.Victory |]) :?> bool)
        Assert.True(tryComplete.Invoke(null, [| coordFightingOrder; extractedA.State; box isCampaignA |]) :?> bool)

        let afterOpSnapA = currentSnapProp.GetValue(coordFightingOrder) :?> OperationSnapshotDto
        Assert.Equal(2, afterOpSnapA.Day)
        Assert.Equal(47, afterOpSnapA.HideoutCompromise)
        Assert.Equal(0, afterOpSnapA.TargetSiteRemainingContainerCount)
        Assert.Equal(1, afterOpSnapA.TargetSiteTotalContainerCount)
        // Unrecovered CachedBergenLoot (Rations & Fuel) forfeited when extracting in Fighting Order
        Assert.Equal(initialOpSnap.Supplies.Rations, afterOpSnapA.Supplies.Rations)
        Assert.Equal(initialOpSnap.Supplies.Fuel, afterOpSnapA.Supplies.Fuel)

        // Case B: Cache bergens forward, loot crate, retrieve bergens, and extract clean (no enemy LOS, enemy > 60m away) -> carries over all loot with 0 compromise
        let coordRecovered = Activator.CreateInstance(coordType)
        let selectById = coordType.GetMethod("SelectTargetSiteById", BindingFlags.Public ||| BindingFlags.Instance)
        selectById.Invoke(coordRecovered, [| box SiteManifest.WoodlandApproachId |]) |> ignore
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coordRecovered, Array.empty) :?> string)
        let initialSnapB = currentSnapProp.GetValue(coordRecovered) :?> OperationSnapshotDto

        let bootB = resolveFromDef.Invoke(null, [| coordRecovered; box RaidSiteKind.Farmstead; box mapDef |])
        let raidB0 = bootB.GetType().GetProperty("State").GetValue(bootB) :?> SimulationState
        let isCampaignB = bootB.GetType().GetProperty("IsCampaignRaid").GetValue(bootB) :?> bool

        let atCrateB =
            { raidB0 with
                Soldiers =
                    raidB0.Soldiers
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = cratePos })) }
        let lootStartB = Interop.Step atCrateB 0.1f [| PlayerCommandDto.Interact("soldier-1", "loot-approach-crate") |] (blindSensors atCrateB)
        let lootedB = stepUntil 40 0.25f blindSensors (fun st -> List.isEmpty st.LootNodes.[NodeId "loot-approach-crate"].Contents) lootStartB.State
        let cachedB = (Interop.Step lootedB 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] (blindSensors lootedB)).State
        let retrievedB = (Interop.Step cachedB 0.1f [| PlayerCommandDto.RetrieveBergens("soldier-1") |] (blindSensors cachedB)).State
        Assert.Equal(BergenCacheState.Uncached, retrievedB.BergenCache)
        Assert.True(retrievedB.Soldiers.[ActorId "soldier-1"].CarryingBergen)

        let readyExtractB =
            { retrievedB with
                Soldiers = retrievedB.Soldiers |> Map.map (fun _ s -> { s with Position = zoneCenter })
                Patrol =
                    retrievedB.Patrol
                    |> Map.map (fun _ m -> { m with Position = Vec3.create 0.0f 0.0f -70.0f; Waypoints = []; MoveTarget = None }) }
        let extractedB = Interop.Step readyExtractB 0.25f [| PlayerCommandDto.ExtractSquad() |] (blindSensors readyExtractB)
        Assert.Equal(MissionOutcomeKind.Victory, extractedB.Snapshot.Outcome)
        Assert.Equal(0, extractedB.Snapshot.BaseExposure.CompromiseDelta)
        Assert.True(tryComplete.Invoke(null, [| coordRecovered; extractedB.State; box isCampaignB |]) :?> bool)

        let afterOpSnapB = currentSnapProp.GetValue(coordRecovered) :?> OperationSnapshotDto
        Assert.Equal(2, afterOpSnapB.Day)
        Assert.Equal(0, afterOpSnapB.HideoutCompromise)
        Assert.Equal(initialSnapB.Supplies.Rations + expectedCrateRations, afterOpSnapB.Supplies.Rations)
        Assert.Equal(initialSnapB.Supplies.Fuel + expectedCrateFuel, afterOpSnapB.Supplies.Fuel))

[<Fact>]
let ``Standalone_RaidHost_Farmstead_and_RoadsideRelay_fallbacks_remain_green`` () =
    withStayBehindAssembly (fun root asm ->
        let gameDir = Path.Combine(root, "src", "StayBehind")
        let recipePath = Path.Combine(gameDir, "Data", "MapRecipes", "spike_woodland_approach.json")
        let mapDef = buildWoodlandApproachMapDefinition asm recipePath

        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let resolveFromDef = hostType.GetMethod("ResolveBootScenarioFromMapDefinition", BindingFlags.Public ||| BindingFlags.Static)
        let resolveForSite = hostType.GetMethod("ResolveBootScenarioForSite", BindingFlags.Public ||| BindingFlags.Static)

        // Standalone RaidHost boot (no queued OperationSession raid) preserves CreateScenarioFromMapDefinition fallback
        let standaloneRaidHost = resolveFromDef.Invoke(null, [| null; box RaidSiteKind.Farmstead; box mapDef |])
        let standaloneState = standaloneRaidHost.GetType().GetProperty("State").GetValue(standaloneRaidHost) :?> SimulationState
        let standaloneIsCampaign = standaloneRaidHost.GetType().GetProperty("IsCampaignRaid").GetValue(standaloneRaidHost) :?> bool
        Assert.False(standaloneIsCampaign)
        Assert.Equal("spike_woodland_approach", standaloneState.SiteId)
        Assert.True(standaloneState.BaseEntrance.IsSome)
        Assert.False(standaloneState.AllowOpenExtraction)
        Assert.False(standaloneState.EnableQrfTimer)

        // Standalone Farmstead and RoadsideRelay fallbacks remain non-campaign and BaseEntrance = None
        for site in [ RaidSiteKind.Farmstead; RaidSiteKind.RoadsideRelay ] do
            let boot = resolveForSite.Invoke(null, [| null; box site |])
            let st = boot.GetType().GetProperty("State").GetValue(boot) :?> SimulationState
            let isCamp = boot.GetType().GetProperty("IsCampaignRaid").GetValue(boot) :?> bool
            Assert.False(isCamp)
            Assert.True(st.BaseEntrance.IsNone)

        // AC-4: Zero BoxMesh and < 750-line limits across scenes and Phase 02 files
        for relPath in
            [ Path.Combine("Scenes", "Maps", "FarmsteadSlice1.tscn")
              Path.Combine("Scenes", "Maps", "RoadsideRelay.tscn")
              Path.Combine("Scenes", "Ui", "HideoutScreen.tscn")
              Path.Combine("Scenes", "Maps", "RaidHost.tscn")
              Path.Combine("Scenes", "Chunks", "WoodlandBaseChunk.tscn")
              Path.Combine("Scenes", "Chunks", "RuralApproachChunk.tscn") ] do
            let fullPath = Path.Combine(gameDir, relPath)
            Assert.True(File.Exists(fullPath), $"Expected scene at {fullPath}")
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(fullPath))

        for relCs in
            [ Path.Combine("Scripts", "Presentation", "BaseEntrancePresenter.cs")
              Path.Combine("Scripts", "World", "RaidSceneAssembler.cs")
              Path.Combine("Scripts", "CoreBridge", "SimulationHost.cs")
              Path.Combine("Scripts", "CoreBridge", "OperationSession.cs") ] do
            let fullPath = Path.Combine(gameDir, relCs)
            let lineCount = File.ReadAllLines(fullPath).Length
            Assert.True(lineCount < 750, $"Expected {relCs} < 750 lines, found {lineCount}")
            Assert.DoesNotContain("BoxMesh", File.ReadAllText(fullPath)))
