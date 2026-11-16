module StayBehind.Core.Tests.OperationSiteManifestTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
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

let private withStayBehindAssembly (action: Assembly -> unit) : unit =
    let root = findRepoRoot ()
    let binDir = Path.Combine(root, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let dllPath = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = AssemblyLoadContext("StayBehindOperationSiteManifestTest", isCollectible = true)
    ctx.add_Resolving(fun loadCtx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.OrdinalIgnoreCase) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then loadCtx.LoadFromAssemblyPath(candidate) else null)
    try
        action (ctx.LoadFromAssemblyPath(dllPath))
    finally
        ctx.Unload()

[<Fact>]
let ``Operation_modules_stay_under_750_lines_and_SiteManifest_previews_catalog_intel_while_preserving_RaidSiteKind_and_CycleTargetSite_contracts`` () =
    let root = findRepoRoot ()
    let coreDir = Path.Combine(root, "src", "StayBehind.Core")
    for requiredFile in [ "SiteManifest.fs"; "OperationHideout.fs"; "OperationRaidFold.fs"; "Operation.fs" ] do
        let path = Path.Combine(coreDir, requiredFile)
        Assert.True(File.Exists(path), $"Expected decomposed module {requiredFile} at {path}")

    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let lines = File.ReadAllLines(fsFile)
        Assert.True(lines.Length < 750, $"Expected {Path.GetFileName(fsFile)} < 750 lines, found {lines.Length}")
        let content = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", content, StringComparison.OrdinalIgnoreCase)

    // AC-2: 3-site cycle ("farmstead" -> "roadside-relay" -> "spike_woodland_approach" -> "farmstead")
    let op0 = Operation.createNew ()
    Assert.Equal("farmstead", op0.TargetSiteId)
    let snap0 = Interop.ToOperationSnapshot op0
    Assert.Equal("farmstead", snap0.TargetSiteId)
    Assert.Equal("Farmstead", snap0.TargetSiteName)
    Assert.Equal(RaidSiteKind.Farmstead, snap0.TargetSiteKind)
    Assert.Equal("res://Data/MapRecipes/farmstead_route.json", snap0.TargetRecipePath)
    Assert.Equal(4, snap0.TargetSiteRemainingContainerCount)
    Assert.Equal(4, snap0.TargetSiteTotalContainerCount)

    let op1 = Interop.CycleTargetSite op0
    let snap1 = Interop.ToOperationSnapshot op1
    Assert.Equal("roadside-relay", snap1.TargetSiteId)
    Assert.Equal("Roadside Relay", snap1.TargetSiteName)
    Assert.Equal(RaidSiteKind.RoadsideRelay, snap1.TargetSiteKind)
    Assert.Equal("res://Data/MapRecipes/roadside_relay_route.json", snap1.TargetRecipePath)
    Assert.Equal(4, snap1.TargetSiteRemainingContainerCount)
    Assert.Equal(4, snap1.TargetSiteTotalContainerCount)

    let op2 = Interop.CycleTargetSite op1
    let snap2 = Interop.ToOperationSnapshot op2
    Assert.Equal("spike_woodland_approach", snap2.TargetSiteId)
    Assert.Equal("Woodland Approach", snap2.TargetSiteName)
    Assert.Equal("res://Data/MapRecipes/spike_woodland_approach.json", snap2.TargetRecipePath)
    Assert.Equal(1, snap2.TargetSiteRemainingContainerCount)
    Assert.Equal(1, snap2.TargetSiteTotalContainerCount)
    Assert.True(snap2.ExpectedPatrolCount >= 2)
    Assert.True(snap2.ExpectedQrfSeconds > 0)

    let op3 = Interop.CycleTargetSite op2
    let snap3 = Interop.ToOperationSnapshot op3
    Assert.Equal("farmstead", snap3.TargetSiteId)
    Assert.Equal("Farmstead", snap3.TargetSiteName)
    Assert.Equal(RaidSiteKind.Farmstead, snap3.TargetSiteKind)

    // RaidSiteKind selection contract continues to work unchanged
    let opViaKind = Interop.SelectTargetSite(op2, RaidSiteKind.RoadsideRelay)
    Assert.Equal("roadside-relay", opViaKind.TargetSiteId)
    let opBackKind = Interop.SelectTargetSite(opViaKind, RaidSiteKind.Farmstead)
    Assert.Equal("farmstead", opBackKind.TargetSiteId)

    // AC-5: OperationSessionCoordinator SelectTargetSiteById, TryQueueRaidScenePath, ResolveTargetRaidScenePath, TargetRecipePath
    withStayBehindAssembly (fun asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let coord = Activator.CreateInstance(coordType)

        let selectById = coordType.GetMethod("SelectTargetSiteById", BindingFlags.Public ||| BindingFlags.Instance)
        let tryQueueScene = coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
        let resolveScene = coordType.GetMethod("ResolveTargetRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
        let recipeProp = coordType.GetProperty("TargetRecipePath", BindingFlags.Public ||| BindingFlags.Instance)
        let siteIdProp = coordType.GetProperty("TargetSiteId", BindingFlags.Public ||| BindingFlags.Instance)
        let hasPendingProp = coordType.GetProperty("HasPendingRaid", BindingFlags.Public ||| BindingFlags.Instance)

        Assert.NotNull(selectById)
        Assert.NotNull(tryQueueScene)
        Assert.NotNull(resolveScene)
        Assert.NotNull(recipeProp)
        Assert.NotNull(siteIdProp)

        let snapWoodland = selectById.Invoke(coord, [| box "spike_woodland_approach" |]) :?> OperationSnapshotDto
        Assert.Equal("spike_woodland_approach", snapWoodland.TargetSiteId)
        Assert.Equal("Woodland Approach", snapWoodland.TargetSiteName)
        Assert.Equal("spike_woodland_approach", siteIdProp.GetValue(coord) :?> string)
        Assert.Equal("res://Data/MapRecipes/spike_woodland_approach.json", recipeProp.GetValue(coord) :?> string)
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", resolveScene.Invoke(coord, Array.empty) :?> string)

        let queuedScene = tryQueueScene.Invoke(coord, Array.empty) :?> string
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", queuedScene)
        Assert.True(hasPendingProp.GetValue(coord) :?> bool))

[<Fact>]
let ``BeginRaidWithMap_hydrates_persistent_squad_and_loot_anchors_and_ResolveRaid_folds_BaseExposure_compromise_forfeiture_and_100pct_bugout`` () =
    let baseOp = Operation.createNewWithSeed 42u
    let s1 = baseOp.Roster.[ActorId "soldier-1"]
    let s2 = baseOp.Roster.[ActorId "soldier-2"]
    let s3 = baseOp.Roster.[ActorId "soldier-3"]
    let pocketMeds = { Kind = SupplyKind.Meds; Quantity = 1 }
    let customRoster =
        baseOp.Roster
        |> Map.add (ActorId "soldier-1")
            { s1 with
                Hp = 82
                RevivedCap = 90
                EquippedCalibre = RifleCalibre.Ru545
                Readiness = { Food = 0.8f; Hydration = 0.7f; Warmth = 0.6f; Dryness = 0.5f }
                PocketItem = Some pocketMeds }
        |> Map.add (ActorId "soldier-2")
            { s2 with
                Hp = 65
                RevivedCap = 65 }
        |> Map.add (ActorId "soldier-3")
            { s3 with
                Hp = 0
                IsDead = true }

    let op =
        { baseOp with
            TargetSite = SiteManifest.fromSiteId SiteManifest.WoodlandApproachId
            ParishAlert = 45
            HideoutCompromise = 10
            Supplies =
                { baseOp.Supplies with
                    Ammo556 = 180
                    Ammo545 = 90
                    Rifles545 = 1
                    Meds = 3 }
            Roster = customRoster }

    let zone : BaseEntranceZone =
        { Center = Vec3.create 0.0f 0.0f 24.0f
          Radius = 4.5f
          IsWoodland = true }

    let anchorPos = Vec3.create 8.0f 0.0f -56.0f
    let mapDef : RaidMapDefinition =
        { SiteId = SiteManifest.WoodlandApproachId
          Bounds = MapBounds.create -30.0f 30.0f -90.0f 30.0f
          BaseEntrance = zone
          SquadSpawns =
            [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.create -3.0f 0.0f 22.0f }
              { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create -1.0f 0.0f 22.0f }
              { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create 1.0f 0.0f 22.0f }
              { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create 3.0f 0.0f 22.0f } ]
          BivouacPatrolSpawns =
            [ { Id = ActorId "patrol-1"; SpawnPosition = Vec3.create 5.0f 0.0f -70.0f; Waypoints = [ Vec3.create 5.0f 0.0f -70.0f ] }
              { Id = ActorId "patrol-2"; SpawnPosition = Vec3.create -10.0f 0.0f -72.0f; Waypoints = [ Vec3.create -10.0f 0.0f -72.0f ] } ]
          SweepPatrolSpawns =
            [ { Id = ActorId "patrol-1"; SpawnPosition = Vec3.create 5.0f 0.0f -62.0f; Waypoints = [ Vec3.create 5.0f 0.0f -50.0f ] }
              { Id = ActorId "patrol-2"; SpawnPosition = Vec3.create -10.0f 0.0f -64.0f; Waypoints = [ Vec3.create -10.0f 0.0f -52.0f ] } ]
          ReinforcementSpawns =
            [ { Id = ActorId "patrol-7"; SpawnPosition = Vec3.create 15.0f 0.0f -75.0f; Waypoints = [ Vec3.create 10.0f 0.0f -65.0f ] } ]
          CampfirePosition = Some(Vec3.create 2.0f 0.0f -72.0f)
          QrfEntryAnchors = [ Vec3.create 20.0f 0.0f -80.0f ]
          RetreatExits = [ Vec3.create 0.0f 0.0f -86.0f ]
          LootAnchors = Map.ofList [ NodeId "loot-approach-crate", anchorPos ]
          CommsRelayAnchor = None }

    let mapDefDto : RaidMapDefinitionDto =
        { SiteId = mapDef.SiteId
          Bounds = mapDef.Bounds
          BaseEntranceZone = zone
          SquadSpawns =
              (mapDef.SquadSpawns
               |> List.map (fun s -> { SoldierSpawnDto.Id = ActorId.value s.Id; Position = s.SpawnPosition })
               |> List.toArray)
          BivouacPatrolSpawns =
              (mapDef.BivouacPatrolSpawns
               |> List.map (fun p -> { PatrolAiSpawnDto.Id = ActorId.value p.Id; Position = p.SpawnPosition; Waypoints = List.toArray p.Waypoints })
               |> List.toArray)
          SweepPatrolSpawns =
              (mapDef.SweepPatrolSpawns
               |> List.map (fun p -> { PatrolAiSpawnDto.Id = ActorId.value p.Id; Position = p.SpawnPosition; Waypoints = List.toArray p.Waypoints })
               |> List.toArray)
          ReinforcementSpawns =
              (mapDef.ReinforcementSpawns
               |> List.map (fun p -> { PatrolAiSpawnDto.Id = ActorId.value p.Id; Position = p.SpawnPosition; Waypoints = List.toArray p.Waypoints })
               |> List.toArray)
          HasCampfire = true
          CampfirePosition = Vec3.create 2.0f 0.0f -72.0f
          QrfEntryAnchors = List.toArray mapDef.QrfEntryAnchors
          RetreatExits = List.toArray mapDef.RetreatExits
          LootAnchors = [| { LootAnchorDto.NodeId = "loot-approach-crate"; Position = anchorPos } |]
          HasCommsRelay = false
          CommsRelayAnchor = Vec3.zero }

    // AC-3: Operation.beginRaidWithMap hydrates living squad, BaseEntrance, alert-scaled patrols, and LootAnchors
    let raid = Operation.beginRaidWithMap op mapDef
    Assert.Equal(SiteManifest.WoodlandApproachId, raid.SiteId)
    Assert.Equal(Some zone, raid.BaseEntrance)
    Assert.Equal(mapDef.Bounds, raid.MapBounds)
    Assert.Equal(3, raid.Soldiers.Count)
    Assert.False(raid.Soldiers.ContainsKey(ActorId "soldier-3"))
    let rS1 = raid.Soldiers.[ActorId "soldier-1"]
    Assert.Equal(Vec3.create -3.0f 0.0f 22.0f, rS1.Position)
    Assert.Equal(82, rS1.Hp)
    Assert.Equal(90, rS1.RevivedCap)
    Assert.Equal(RifleCalibre.Ru545, rS1.EquippedCalibre)
    Assert.Equal(60, rS1.AmmoRounds)
    Assert.Equal(Some pocketMeds, rS1.PocketItem)
    Assert.Equal(0.8f, rS1.Readiness.Food, 3)

    let rS2 = raid.Soldiers.[ActorId "soldier-2"]
    Assert.Equal(65, rS2.Hp)
    Assert.Equal(65, rS2.RevivedCap)
    Assert.Equal(RifleCalibre.Nato556, rS2.EquippedCalibre)
    Assert.Equal(60, rS2.AmmoRounds)

    Assert.Equal(PatrolGoalKind.VillageSweep, raid.PatrolGoal)
    Assert.Equal(3, raid.Patrol.Count)
    Assert.True(raid.Patrol.ContainsKey(ActorId "patrol-7"))
    Assert.Equal(75, raid.Patrol.[ActorId "patrol-1"].Hp)
    Assert.Equal(105.0f, raid.QrfTriggerDurationSeconds, 3)

    let crate = raid.LootNodes.[NodeId "loot-approach-crate"]
    Assert.Equal(anchorPos, crate.Position)
    Assert.NotEmpty(crate.Contents)

    // Interop.BeginRaidWithMap & OperationSessionCoordinator.ConsumeOrBeginRaidForMap match
    let viaInterop = Interop.BeginRaidWithMap op mapDefDto
    Assert.Equal(3, viaInterop.Soldiers.Count)
    Assert.Equal(anchorPos, viaInterop.LootNodes.[NodeId "loot-approach-crate"].Position)

    withStayBehindAssembly (fun asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let coord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box op |])
        let tryQueueScene = coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance)
        let consumeOrBegin = coordType.GetMethod("ConsumeOrBeginRaidForMap", BindingFlags.Public ||| BindingFlags.Instance)
        let hasPendingProp = coordType.GetProperty("HasPendingRaid", BindingFlags.Public ||| BindingFlags.Instance)
        Assert.NotNull(consumeOrBegin)

        // Without queued raid, ConsumeOrBeginRaidForMap returns null (standalone fallback)
        Assert.Null(consumeOrBegin.Invoke(coord, [| box mapDefDto |]))

        // Queueing via TryQueueRaidScenePath then consuming hydrates campaign raid and clears pending flag
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", tryQueueScene.Invoke(coord, Array.empty) :?> string)
        Assert.True(hasPendingProp.GetValue(coord) :?> bool)
        let consumed = consumeOrBegin.Invoke(coord, [| box mapDefDto |]) :?> SimulationState
        Assert.NotNull(consumed)
        Assert.False(hasPendingProp.GetValue(coord) :?> bool)
        Assert.Equal(3, consumed.Soldiers.Count)
        Assert.Equal(82, consumed.Soldiers.[ActorId "soldier-1"].Hp)
        Assert.Equal(anchorPos, consumed.LootNodes.[NodeId "loot-approach-crate"].Position)
        Assert.Null(consumeOrBegin.Invoke(coord, [| box mapDefDto |])))

    // AC-4: Deplete crate, carry bergen + pocket loot, leave unrecovered field BergenCache, extract with enemy LOS -> BaseExposure folds
    let carriedRations = { Kind = SupplyKind.Rations; Quantity = 2 }
    let forfeitedDemo = { Kind = SupplyKind.DemoParts; Quantity = 1 }
    let depletedCrate = { crate with Contents = [] }
    let readyToExtract =
        { raid with
            BergenCache = CachedAt(Vec3.create 0.0f 0.0f -10.0f)
            CachedBergenLoot = [ forfeitedDemo ]
            LootNodes = Map.add (NodeId "loot-approach-crate") depletedCrate raid.LootNodes
            Soldiers =
                raid.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with Position = zone.Center; CarryingBergen = true; CarriedBergenLoot = [ carriedRations ] }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with Position = zone.Center; CarryingBergen = false }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Position = zone.Center; CarryingBergen = false }))
            Patrol =
                Map.ofList
                    [ ActorId "patrol-1",
                      { raid.Patrol.[ActorId "patrol-1"] with
                            Position = Vec3.create 0.0f 0.0f 4.0f // 20m from zone.Center (15 < 20 <= 30 -> +12)
                            Waypoints = []
                            MoveTarget = None } ] }

    let extractSensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.zero }
               { ActorId = "soldier-2"; Steer = Vec3.zero }
               { ActorId = "soldier-4"; Steer = Vec3.zero } |],
            [| { ObserverId = "patrol-1"; TargetId = "soldier-1"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 20.0f } |])
    let extractStep = Interop.Step readyToExtract 0.25f [| PlayerCommandDto.ExtractSquad() |] extractSensors
    Assert.Equal(MissionOutcomeKind.Victory, extractStep.Snapshot.Outcome)
    Assert.True(extractStep.State.BaseExposure.IsSome)
    // +35 (LOS) + 12 (20m proximity) = +47
    Assert.Equal(47, extractStep.State.BaseExposure.Value.CompromiseDelta)

    let opAfter = Operation.resolveRaid op extractStep.State
    Assert.Equal(10 + 47, opAfter.HideoutCompromise)
    Assert.Equal(45 + 10, opAfter.ParishAlert)
    Assert.False(opAfter.WasForcedBugOut)
    // Carried bergen rations + pocket meds carried over; unrecovered field CachedBergenLoot DemoParts forfeited
    Assert.Equal(op.Supplies.Rations + 2, opAfter.Supplies.Rations)
    Assert.Equal(op.Supplies.DemolitionParts, opAfter.Supplies.DemolitionParts)
    Assert.Equal(op.Supplies.Meds, opAfter.Supplies.Meds)

    // Depleted woodland container persists across subsequent raids & snapshot preview
    let snapAfter = Interop.ToOperationSnapshot opAfter
    Assert.Equal(0, snapAfter.TargetSiteRemainingContainerCount)
    Assert.Equal(1, snapAfter.TargetSiteTotalContainerCount)
    let nextRaid = Operation.beginRaidWithMap opAfter mapDef
    Assert.Empty(nextRaid.LootNodes.[NodeId "loot-approach-crate"].Contents)

    // Reaching HideoutCompromise >= 100 triggers resolveForcedBugOutIfNeeded
    let highCompOp = { op with HideoutCompromise = 65 }
    let opBugOut = Operation.resolveRaid highCompOp extractStep.State
    Assert.True(opBugOut.WasForcedBugOut)
    Assert.Equal(15, opBugOut.HideoutCompromise)

[<Fact>]
let ``Core_files_remain_engine_free_and_reflection_methods_stay_unambiguous`` () =
    let root = findRepoRoot ()
    let coreDir = Path.Combine(root, "src", "StayBehind.Core")
    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let lines = File.ReadAllLines(fsFile)
        Assert.True(lines.Length < 750, $"Expected {Path.GetFileName(fsFile)} < 750 lines, found {lines.Length}")
        let content = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", content, StringComparison.OrdinalIgnoreCase)

    let coreAsm = typeof<OperationState>.Assembly
    for refAsm in coreAsm.GetReferencedAssemblies() do
        Assert.DoesNotContain("Godot", refAsm.Name, StringComparison.OrdinalIgnoreCase)

    withStayBehindAssembly (fun asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)

        for methodName in
            [ "SelectTargetSite"
              "SelectTargetSiteById"
              "CycleTargetSite"
              "ResolveTargetRaidScenePath"
              "ConsumePendingRaid"
              "ConsumeOrBeginRaidForMap" ] do
            Assert.NotNull(coordType.GetMethod(methodName, BindingFlags.Public ||| BindingFlags.Instance))
            Assert.NotNull(sessionType.GetMethod(methodName, BindingFlags.Public ||| BindingFlags.Instance))

        Assert.NotNull(coordType.GetMethod("TryQueueRaidScenePath", BindingFlags.Public ||| BindingFlags.Instance))

        for staticName in
            [ "ResolveRaidScenePath"
              "ResolveRaidScenePathForSiteId"
              "ResolveRaidScenePathForSnapshot" ] do
            Assert.NotNull(coordType.GetMethod(staticName, BindingFlags.Public ||| BindingFlags.Static))
            Assert.NotNull(sessionType.GetMethod(staticName, BindingFlags.Public ||| BindingFlags.Static))

        for ctrlMethod in [ "BuildViewModel"; "BuildDayPlanViewModel"; "SelectTargetSite"; "CycleTargetSite" ] do
            Assert.NotNull(controllerType.GetMethod(ctrlMethod, BindingFlags.Public ||| BindingFlags.Instance ||| BindingFlags.Static))

        let snapWoodland =
            Interop.ToOperationSnapshot(Operation.selectTargetSiteById SiteManifest.WoodlandApproachId (Operation.createNew ()))
        let buildVm = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
        let vm = buildVm.Invoke(null, [| box snapWoodland |])
        let vmType = vm.GetType()
        Assert.Equal("spike_woodland_approach", vmType.GetProperty("TargetSiteId").GetValue(vm) :?> string)
        Assert.Equal("res://Data/MapRecipes/spike_woodland_approach.json", vmType.GetProperty("TargetRecipePath").GetValue(vm) :?> string)
        Assert.Equal("TARGET SITE: Woodland Approach", vmType.GetProperty("TargetSiteText").GetValue(vm) :?> string)
        Assert.Contains("1/1 CONTAINERS", vmType.GetProperty("SiteLootIntelText").GetValue(vm) :?> string))
