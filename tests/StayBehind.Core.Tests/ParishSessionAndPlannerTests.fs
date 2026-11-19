module StayBehind.Core.Tests.ParishSessionAndPlannerTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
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

    let loadCtx = AssemblyLoadContext("StayBehindParishSessionPlannerTest", isCollectible = true)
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
let ``OperationSession_and_SimulationHost_partials_stay_under_600_lines_and_route_14_day_parish_vs_legacy_7_day_operations`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let coreBridgeDir = Path.Combine(gameDir, "Scripts", "CoreBridge")
    let presentationDir = Path.Combine(gameDir, "Scripts", "Presentation")

    let sessionPath = Path.Combine(coreBridgeDir, "OperationSession.cs")
    let sessionLoadoutsPath = Path.Combine(coreBridgeDir, "OperationSession.Loadouts.cs")
    let hostPath = Path.Combine(coreBridgeDir, "SimulationHost.cs")
    let hostQueriesPath = Path.Combine(coreBridgeDir, "SimulationHost.Queries.cs")

    Assert.True(File.Exists(sessionLoadoutsPath), $"Expected partial file at {sessionLoadoutsPath}")
    Assert.True(File.Exists(hostQueriesPath), $"Expected partial file at {hostQueriesPath}")

    Assert.True(File.ReadAllLines(sessionPath).Length <= 450, $"OperationSession.cs must be <= 450 lines, found {File.ReadAllLines(sessionPath).Length}")
    Assert.True(File.ReadAllLines(hostPath).Length <= 450, $"SimulationHost.cs must be <= 450 lines, found {File.ReadAllLines(hostPath).Length}")
    for file in [ sessionPath; sessionLoadoutsPath; hostPath; hostQueriesPath ] do
        let count = File.ReadAllLines(file).Length
        Assert.True(count < 600, $"Expected {Path.GetFileName(file)} < 600 lines, got {count}")
        Assert.DoesNotContain("BoxMesh", File.ReadAllText(file))

    let sessionText = File.ReadAllText(sessionPath)
    for token in [ "OperationOutcomeKind.Active"; "ChangeSceneToFile"; "FarmsteadScenePath"; "RoadsideRelayScenePath"; "HideoutScenePath"; "ReturnToHideout" ] do
        Assert.Contains(token, sessionText)

    let hostText = File.ReadAllText(hostPath)
    for token in [ "EnqueueCommand"; "StepEventsDispatched"; "TryOpenBreachObstacle"; "StartHatchExtraction"; "CompleteCampaignRaid" ] do
        Assert.Contains(token, hostText)

    for hideoutFile in [ "HideoutScreenController.cs"; "HideoutScreenController.Formatting.cs" ] do
        let text = File.ReadAllText(Path.Combine(presentationDir, hideoutFile))
        Assert.DoesNotContain("ChangeSceneToFile", text)
        Assert.DoesNotContain("FarmsteadScenePath", text)
        Assert.DoesNotContain("RoadsideRelayScenePath", text)
        Assert.DoesNotContain("res://Scenes/", text)

    withStayBehindAssembly (fun _ asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        // 1. Parameterless coordinator preserves legacy 7-day Farmstead campaign
        let legacyCoord = Activator.CreateInstance(coordType)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", publicInstance)
        let isParishProp = coordType.GetProperty("IsParishOperation", publicInstance)
        let startNewMethod = coordType.GetMethod("StartNewOperation", publicInstance)
        let startNewParishMethod = coordType.GetMethod("StartNewParishOperation", publicInstance)
        let createParishMethod = coordType.GetMethod("CreateParish", publicStatic)
        let resolveTargetSceneMethod = coordType.GetMethod("ResolveTargetRaidScenePath", publicInstance)

        Assert.NotNull(isParishProp)
        Assert.NotNull(startNewParishMethod)
        Assert.NotNull(createParishMethod)

        let legacySnap = currentSnapProp.GetValue(legacyCoord) :?> OperationSnapshotDto
        Assert.Equal(1, legacySnap.Day)
        Assert.Equal(7, legacySnap.MaxDays)
        Assert.Equal("farmstead", legacySnap.TargetSiteId)
        Assert.False(legacySnap.IsParishOperation)
        Assert.False(isParishProp.GetValue(legacyCoord) :?> bool)

        let legacyResetSnap = startNewMethod.Invoke(legacyCoord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(1, legacyResetSnap.Day)
        Assert.Equal(7, legacyResetSnap.MaxDays)
        Assert.False(legacyResetSnap.IsParishOperation)

        // 2. CreateParish() and StartNewParishOperation() configure 14-day Parish Sector
        let parishCoord = createParishMethod.Invoke(null, Array.empty)
        let parishSnap = currentSnapProp.GetValue(parishCoord) :?> OperationSnapshotDto
        Assert.Equal(1, parishSnap.Day)
        Assert.Equal(14, parishSnap.MaxDays)
        Assert.True(parishSnap.IsParishOperation)
        Assert.True(isParishProp.GetValue(parishCoord) :?> bool)
        Assert.Equal("res://Scenes/Maps/RaidHost.tscn", resolveTargetSceneMethod.Invoke(parishCoord, Array.empty) :?> string)

        // StartNewOperation() on a parish coordinator resets to a 14-day parish
        let parishReset = startNewMethod.Invoke(parishCoord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(1, parishReset.Day)
        Assert.Equal(14, parishReset.MaxDays)
        Assert.True(parishReset.IsParishOperation)

        // Switching a legacy coordinator via StartNewParishOperation() switches it to 14-day parish
        let switchedSnap = startNewParishMethod.Invoke(legacyCoord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(1, switchedSnap.Day)
        Assert.Equal(14, switchedSnap.MaxDays)
        Assert.True(switchedSnap.IsParishOperation)
        Assert.True(isParishProp.GetValue(legacyCoord) :?> bool)
        let switchedReset = startNewMethod.Invoke(legacyCoord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(14, switchedReset.MaxDays)
        Assert.True(switchedReset.IsParishOperation)

        // Live OperationSession autoload initializes to 14-day parish
        let sessionInitField = sessionType.GetField("_coordinator", BindingFlags.NonPublic ||| BindingFlags.Instance)
        Assert.NotNull(sessionInitField)
        Assert.NotNull(sessionType.GetMethod("StartNewParishOperation", publicInstance))
        Assert.NotNull(sessionType.GetMethod("ConsumeOrBeginParishRaid", publicInstance))
        Assert.NotNull(coordType.GetMethod("ConsumeOrBeginParishRaid", publicInstance))
        Assert.Contains("CreateParish()", sessionText)

        // 3. HideoutScreenController.BuildViewModel formats DAY 1 / 14 & parish sector text, disabling site cycler
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", publicStatic)
        let dayHeaderProp = vmType.GetProperty("DayHeaderText", publicInstance)
        let targetSiteProp = vmType.GetProperty("TargetSiteText", publicInstance)
        let canCycleProp = vmType.GetProperty("CanCycleTargetSite", publicInstance)
        let isParishVmProp = vmType.GetProperty("IsParishOperation", publicInstance)

        Assert.NotNull(canCycleProp)
        Assert.NotNull(isParishVmProp)

        let legacyVm = buildVmMethod.Invoke(null, [| box legacySnap |])
        Assert.Equal("DAY 1 / 7", dayHeaderProp.GetValue(legacyVm) :?> string)
        Assert.Contains("Farmstead", targetSiteProp.GetValue(legacyVm) :?> string)
        Assert.True(canCycleProp.GetValue(legacyVm) :?> bool)
        Assert.False(isParishVmProp.GetValue(legacyVm) :?> bool)

        let parishVm = buildVmMethod.Invoke(null, [| box parishSnap |])
        Assert.Equal("DAY 1 / 14", dayHeaderProp.GetValue(parishVm) :?> string)
        let parishTargetText = targetSiteProp.GetValue(parishVm) :?> string
        Assert.Contains("PARISH", parishTargetText, StringComparison.OrdinalIgnoreCase)
        Assert.DoesNotContain("Farmstead", parishTargetText, StringComparison.OrdinalIgnoreCase)
        Assert.False(canCycleProp.GetValue(parishVm) :?> bool)
        Assert.True(isParishVmProp.GetValue(parishVm) :?> bool))

[<Fact>]
let ``ParishLayoutPlanner_namespaces_multi_POI_anchors_and_patrol_IDs_without_collision`` () =
    let parishOp = Interop.CreateNewParishOperationWithSeed 19u
    let mutable bp = Unchecked.defaultof<ParishBlueprintDto>
    Assert.True(Interop.TryGetParishBlueprint(parishOp, &bp))

    withStayBehindAssembly (fun _ asm ->
        let plannerType = asm.GetType("StayBehind.World.ParishLayoutPlanner", throwOnError = true)
        let raidPlannerType = asm.GetType("StayBehind.World.RaidLayoutPlanner", throwOnError = true)
        let chunkType = asm.GetType("StayBehind.World.ChunkDescriptor", throwOnError = true)
        let baseEntranceType = asm.GetType("StayBehind.World.ChunkBaseEntranceDescriptor", throwOnError = true)
        let soldierSpawnType = asm.GetType("StayBehind.World.ChunkSoldierSpawnDescriptor", throwOnError = true)
        let patrolSpawnType = asm.GetType("StayBehind.World.ChunkPatrolSpawnDescriptor", throwOnError = true)
        let lootAnchorType = asm.GetType("StayBehind.World.ChunkLootAnchorDescriptor", throwOnError = true)
        let fixtureType = asm.GetType("StayBehind.World.ChunkTacticalFixtureDescriptor", throwOnError = true)

        let mkArr (elemType: Type) (items: obj list) =
            let arr = Array.CreateInstance(elemType, items.Length)
            items |> List.iteri (fun i x -> arr.SetValue(x, i))
            arr

        let mkTypedList (elemType: Type) (items: obj list) =
            let listType = typedefof<System.Collections.Generic.List<_>>.MakeGenericType([| elemType |])
            let listObj = Activator.CreateInstance(listType)
            let addM = listType.GetMethod("Add")
            for item in items do
                addM.Invoke(listObj, [| item |]) |> ignore
            listObj

        let localBounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f
        let emptySockets = mkArr (asm.GetType("StayBehind.World.ChunkSocketDescriptor", true)) []
        let emptySoldiers = mkArr soldierSpawnType []
        let emptyPatrols = mkArr patrolSpawnType []
        let emptyVecs = mkArr typeof<Vec3> []
        let emptyLoot = mkArr lootAnchorType []
        let emptyFixtures = mkArr fixtureType []

        let woodlandDesc =
            Activator.CreateInstance(
                chunkType,
                [| box "woodland_base"
                   box localBounds
                   box emptySockets
                   Activator.CreateInstance(baseEntranceType, [| box (Vec3.create 0.0f 0.0f 2.0f); box 4.5f; box true |])
                   box (mkArr soldierSpawnType [
                       Activator.CreateInstance(soldierSpawnType, [| box "soldier-1"; box (Vec3.create -1.0f 0.0f 0.0f) |])
                       Activator.CreateInstance(soldierSpawnType, [| box "soldier-2"; box (Vec3.create 1.0f 0.0f 0.0f) |])
                       Activator.CreateInstance(soldierSpawnType, [| box "soldier-3"; box (Vec3.create 0.0f 0.0f -1.0f) |])
                       Activator.CreateInstance(soldierSpawnType, [| box "soldier-4"; box (Vec3.create 0.0f 0.0f 1.0f) |])
                   ])
                   box emptyPatrols
                   box emptyPatrols
                   box emptyPatrols
                   box (Nullable<Vec3>())
                   box emptyVecs
                   box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f 28.0f) ])
                   box emptyLoot
                   box (Nullable<Vec3>())
                   box "res://Scenes/Chunks/WoodlandBaseChunk.tscn"
                   box emptyFixtures |])

        let mkPatrol (id: string) (pos: Vec3) (wps: Vec3 list) =
            let wpList = mkTypedList typeof<Vec3> (wps |> List.map box)
            Activator.CreateInstance(patrolSpawnType, [| box id; box pos; wpList |])

        let farmDesc =
            Activator.CreateInstance(
                chunkType,
                [| box "farmstead_poi"
                   box localBounds
                   box emptySockets
                   null
                   box emptySoldiers
                   box (mkArr patrolSpawnType [
                       mkPatrol "patrol-1" (Vec3.create 2.0f 0.0f -19.0f) []
                       mkPatrol "patrol-2" (Vec3.create -2.0f 0.0f -19.0f) []
                       mkPatrol "patrol-3" (Vec3.create 0.0f 0.0f -16.0f) []
                       mkPatrol "patrol-4" (Vec3.create 10.0f 0.0f -10.0f) [ Vec3.create 10.0f 0.0f -2.0f ]
                   ])
                   box (mkArr patrolSpawnType [
                       mkPatrol "sweep-1" (Vec3.create -12.0f 0.0f 8.0f) [ Vec3.create 8.0f 0.0f 8.0f ]
                       mkPatrol "sweep-2" (Vec3.create 12.0f 0.0f -8.0f) [ Vec3.create -8.0f 0.0f -8.0f ]
                   ])
                   box (mkArr patrolSpawnType [ mkPatrol "patrol-7" (Vec3.create 0.0f 0.0f -26.0f) [] ])
                   box (Nullable<Vec3>(Vec3.create 0.0f 0.0f -19.0f))
                   box (mkArr typeof<Vec3> [ box (Vec3.create -18.0f 0.0f -24.0f) ])
                   box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f -28.0f) ])
                   box (mkArr lootAnchorType [
                       Activator.CreateInstance(lootAnchorType, [| box "loot-barn"; box (Vec3.create -5.0f 0.0f -4.0f) |])
                       Activator.CreateInstance(lootAnchorType, [| box "loot-shed"; box (Vec3.create 6.0f 0.0f 3.0f) |])
                   ])
                   box (Nullable<Vec3>())
                   box "res://Scenes/Chunks/FarmsteadPoiChunk.tscn"
                   box (mkArr fixtureType [
                       Activator.CreateInstance(fixtureType, [| box "breach-wire"; box TacticalFixtureKind.WireFenceBreach; box (Vec3.create -6.0f 0.0f 12.0f); box "Fence" |])
                       Activator.CreateInstance(fixtureType, [| box "breach-barn-door"; box TacticalFixtureKind.LockedDoorBreach; box (Vec3.create -2.0f 0.0f -5.0f); box "Barn Door" |])
                   ]) |])

        let relayDesc =
            Activator.CreateInstance(
                chunkType,
                [| box "roadside_relay_poi"
                   box localBounds
                   box emptySockets
                   null
                   box emptySoldiers
                   box (mkArr patrolSpawnType [
                       mkPatrol "patrol-1" (Vec3.create 3.0f 0.0f -5.5f) []
                       mkPatrol "patrol-2" (Vec3.create 0.0f 0.0f -5.5f) []
                       mkPatrol "patrol-3" (Vec3.create 1.5f 0.0f -3.0f) []
                       mkPatrol "patrol-4" (Vec3.create -10.0f 0.0f 5.0f) [ Vec3.create -10.0f 0.0f -5.0f ]
                   ])
                   box (mkArr patrolSpawnType [
                       mkPatrol "sweep-1" (Vec3.create -8.0f 0.0f 10.0f) [ Vec3.create 8.0f 0.0f 10.0f ]
                       mkPatrol "sweep-2" (Vec3.create 8.0f 0.0f -10.0f) [ Vec3.create -8.0f 0.0f -10.0f ]
                   ])
                   box (mkArr patrolSpawnType [ mkPatrol "patrol-7" (Vec3.create 0.0f 0.0f -26.0f) [] ])
                   box (Nullable<Vec3>(Vec3.create 1.5f 0.0f -5.5f))
                   box (mkArr typeof<Vec3> [ box (Vec3.create 18.0f 0.0f -24.0f) ])
                   box (mkArr typeof<Vec3> [ box (Vec3.create 0.0f 0.0f -28.0f) ])
                   box (mkArr lootAnchorType [
                       Activator.CreateInstance(lootAnchorType, [| box "loot-barn"; box (Vec3.create 4.0f 0.0f 2.0f) |])
                       Activator.CreateInstance(lootAnchorType, [| box "loot-relay-cabinet"; box (Vec3.create -3.0f 0.0f 1.0f) |])
                   ])
                   box (Nullable<Vec3>(Vec3.create -3.0f 0.0f 4.0f))
                   box "res://Scenes/Chunks/RoadsideRelayPoiChunk.tscn"
                   box (mkArr fixtureType [
                       Activator.CreateInstance(fixtureType, [| box "breach-wire"; box TacticalFixtureKind.WireFenceBreach; box (Vec3.create 7.0f 0.0f 9.0f); box "Relay Fence" |])
                       Activator.CreateInstance(fixtureType, [| box "breach-relay-door"; box TacticalFixtureKind.LockedDoorBreach; box (Vec3.create 1.0f 0.0f 3.0f); box "Relay Door" |])
                   ]) |])

        let planMethod = plannerType.GetMethod("Plan", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(planMethod)
        let descriptors = mkArr chunkType [ woodlandDesc; farmDesc; relayDesc ]
        let mapDef = planMethod.Invoke(null, [| box bp; box descriptors |]) :?> RaidMapDefinitionDto

        Assert.Equal(-90.0f, mapDef.Bounds.MinX)
        Assert.Equal(90.0f, mapDef.Bounds.MaxX)
        Assert.Equal(-120.0f, mapDef.Bounds.MinZ)
        Assert.Equal(120.0f, mapDef.Bounds.MaxZ)

        let transformPoint = raidPlannerType.GetMethod("TransformPoint", BindingFlags.Public ||| BindingFlags.Static)
        let expectedBaseCenter =
            transformPoint.Invoke(null, [| box bp.WoodlandOb.Origin; box bp.WoodlandOb.RotationDegrees; box (Vec3.create 0.0f 0.0f 2.0f) |]) :?> Vec3
        Assert.True(mapDef.BaseEntranceZone.IsWoodland)
        Assert.Equal(expectedBaseCenter.X, mapDef.BaseEntranceZone.Center.X, 3)
        Assert.Equal(expectedBaseCenter.Z, mapDef.BaseEntranceZone.Center.Z, 3)

        let relayPoi = bp.Pois |> Array.find (fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId)
        let expectedRelayAnchor =
            transformPoint.Invoke(null, [| box relayPoi.Origin; box relayPoi.RotationDegrees; box (Vec3.create -3.0f 0.0f 4.0f) |]) :?> Vec3
        Assert.True(mapDef.HasCommsRelay)
        Assert.Equal(expectedRelayAnchor.X, mapDef.CommsRelayAnchor.X, 3)
        Assert.Equal(expectedRelayAnchor.Z, mapDef.CommsRelayAnchor.Z, 3)

        let lootIds = mapDef.LootAnchors |> Array.map (fun l -> l.NodeId)
        Assert.Equal(4, lootIds.Length)
        Assert.Equal(lootIds.Length, lootIds |> Array.distinct |> Array.length)
        Assert.Contains("farmstead_poi:loot-barn", lootIds)
        Assert.Contains("roadside_relay_poi:loot-barn", lootIds)
        Assert.Contains("farmstead_poi:loot-shed", lootIds)
        Assert.Contains("roadside_relay_poi:loot-relay-cabinet", lootIds)

        let fixtureIds = mapDef.TacticalFixtures |> Array.map (fun (f: TacticalFixtureAnchorDto) -> f.NodeId)
        Assert.Equal(4, fixtureIds.Length)
        Assert.Equal(fixtureIds.Length, fixtureIds |> Array.distinct |> Array.length)
        Assert.Contains("farmstead_poi:breach-wire", fixtureIds)
        Assert.Contains("roadside_relay_poi:breach-wire", fixtureIds)
        Assert.Contains("farmstead_poi:breach-barn-door", fixtureIds)
        Assert.Contains("roadside_relay_poi:breach-relay-door", fixtureIds)

        let bivouacIds = mapDef.BivouacPatrolSpawns |> Array.map (fun p -> p.Id)
        let sweepIds = mapDef.SweepPatrolSpawns |> Array.map (fun p -> p.Id)
        let reinfIds = mapDef.ReinforcementSpawns |> Array.map (fun p -> p.Id)
        let allPatrolIds = Array.concat [ bivouacIds; sweepIds; reinfIds ]
        Assert.Equal(14, allPatrolIds.Length)
        Assert.Equal(allPatrolIds.Length, allPatrolIds |> Array.distinct |> Array.length)
        for prefix in [ "farmstead_poi"; "roadside_relay_poi" ] do
            for suffix in [ "patrol-1"; "patrol-2"; "patrol-3"; "patrol-4"; "sweep-1"; "sweep-2"; "patrol-7" ] do
                Assert.Contains($"{prefix}:{suffix}", allPatrolIds)

        // Campfire-warmer semantics preserved for patrol-1..3 around active campfire
        let simState = Interop.CreateScenarioFromMapDefinition mapDef
        Assert.True(simState.CampfirePosition.IsSome)
        for idx in 1 .. 3 do
            let warmer = simState.Patrol.[ActorId $"farmstead_poi:patrol-{idx}"]
            Assert.True(warmer.IsCampfireWarmer, $"Expected farmstead_poi:patrol-{idx} to be IsCampfireWarmer")
        Assert.False(simState.Patrol.[ActorId "farmstead_poi:patrol-4"].IsCampfireWarmer))

let private aabbOverlaps (a: MapBounds) (b: MapBounds) : bool =
    a.MinX < b.MaxX && a.MaxX > b.MinX && a.MinZ < b.MaxZ && a.MaxZ > b.MinZ

let private aabbInside (outer: MapBounds) (inner: MapBounds) : bool =
    inner.MinX >= outer.MinX && inner.MaxX <= outer.MaxX && inner.MinZ >= outer.MinZ && inner.MaxZ <= outer.MaxZ

let private pointToSegmentDistXZ (p: Vec3) (a: Vec3) (b: Vec3) : float32 =
    let abx = b.X - a.X
    let abz = b.Z - a.Z
    let lenSq = abx * abx + abz * abz
    if lenSq <= 1e-6f then
        let dx = p.X - a.X
        let dz = p.Z - a.Z
        MathF.Sqrt(dx * dx + dz * dz)
    else
        let t = Math.Clamp(((p.X - a.X) * abx + (p.Z - a.Z) * abz) / lenSq, 0.0f, 1.0f)
        let cx = a.X + abx * t
        let cz = a.Z + abz * t
        let dx = p.X - cx
        let dz = p.Z - cz
        MathF.Sqrt(dx * dx + dz * dz)

let private segmentIntersectsAabbXZ (a: Vec3) (b: Vec3) (box: MapBounds) : bool =
    let mutable tMin = 0.0f
    let mutable tMax = 1.0f
    let dx = b.X - a.X
    let dz = b.Z - a.Z
    let clip (p: float32) (q: float32) =
        if MathF.Abs(p) <= 1e-6f then
            q >= 0.0f
        else
            let r = q / p
            if p < 0.0f then
                if r > tMax then false
                else
                    if r > tMin then tMin <- r
                    true
            else
                if r < tMin then false
                else
                    if r < tMax then tMax <- r
                    true
    clip -dx (a.X - box.MinX) && clip dx (box.MaxX - a.X) && clip -dz (a.Z - box.MinZ) && clip dz (box.MaxZ - a.Z)

let private aabbClearsRoad (box: MapBounds) (road: RoadPolylineDto) : bool =
    let halfW = road.WidthMeters * 0.5f
    let corners =
        [ Vec3.create box.MinX 0.0f box.MinZ
          Vec3.create box.MaxX 0.0f box.MinZ
          Vec3.create box.MaxX 0.0f box.MaxZ
          Vec3.create box.MinX 0.0f box.MaxZ
          Vec3.create ((box.MinX + box.MaxX) * 0.5f) 0.0f ((box.MinZ + box.MaxZ) * 0.5f) ]
    [ for i in 0 .. road.Points.Length - 2 -> road.Points.[i], road.Points.[i + 1] ]
    |> List.forall (fun (a, b) ->
        not (segmentIntersectsAabbXZ a b box)
        && (corners |> List.forall (fun c -> pointToSegmentDistXZ c a b >= halfW)))

[<Fact>]
let ``ParishGeometryBuilder_emits_road_shell_and_hedge_specs_with_zero_BoxMesh`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let csFilesToScan =
        [ Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.cs")
          Path.Combine(gameDir, "Scripts", "CoreBridge", "OperationSession.Loadouts.cs")
          Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.cs")
          Path.Combine(gameDir, "Scripts", "CoreBridge", "SimulationHost.Queries.cs")
          Path.Combine(gameDir, "Scripts", "Presentation", "HideoutScreenViewModel.cs")
          Path.Combine(gameDir, "Scripts", "Presentation", "HideoutScreenController.Formatting.cs")
          Path.Combine(gameDir, "Scripts", "Presentation", "HideoutScreenController.Bindings.cs")
          Path.Combine(gameDir, "Scripts", "World", "ParishLayoutPlanner.cs")
          Path.Combine(gameDir, "Scripts", "World", "ParishGeometryBuilder.cs") ]

    withStayBehindAssembly (fun _ asm ->
        let builderType = asm.GetType("StayBehind.World.ParishGeometryBuilder", throwOnError = true)
        let buildMethod = builderType.GetMethod("BuildGeometryPlan", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(buildMethod)

        let allowedKinds = Set.ofList [ "Quad"; "Prism"; "ArrayExtrusion"; "Cylinder" ]

        for seed in 1u .. 10u do
            let op = Interop.CreateNewParishOperationWithSeed seed
            let mutable bp = Unchecked.defaultof<ParishBlueprintDto>
            Assert.True(Interop.TryGetParishBlueprint(op, &bp))

            let plan = buildMethod.Invoke(null, [| box bp |])
            let planType = plan.GetType()
            let groundSpec = planType.GetProperty("GroundSpec").GetValue(plan)
            let roadSegs = planType.GetProperty("RoadSegments").GetValue(plan) :?> System.Collections.IEnumerable |> Seq.cast<obj> |> Seq.toList
            let houseBodies = planType.GetProperty("HouseBodies").GetValue(plan) :?> System.Collections.IEnumerable |> Seq.cast<obj> |> Seq.toList
            let houseRoofs = planType.GetProperty("HouseRoofs").GetValue(plan) :?> System.Collections.IEnumerable |> Seq.cast<obj> |> Seq.toList
            let hedges = planType.GetProperty("Hedges").GetValue(plan) :?> System.Collections.IEnumerable |> Seq.cast<obj> |> Seq.toList
            let allPrims = planType.GetProperty("AllPrimitives").GetValue(plan) :?> System.Collections.IEnumerable |> Seq.cast<obj> |> Seq.toList

            Assert.NotNull(groundSpec)
            Assert.NotEmpty(roadSegs)
            Assert.NotEmpty(houseBodies)
            Assert.Equal(houseBodies.Length, houseRoofs.Length)
            Assert.NotEmpty(allPrims)

            let specKind (spec: obj) = spec.GetType().GetProperty("GeometryKind").GetValue(spec).ToString()
            let specAabb (spec: obj) = spec.GetType().GetProperty("FootprintAabb").GetValue(spec) :?> MapBounds

            Assert.Equal("Quad", specKind groundSpec)
            for road in roadSegs do
                let k = specKind road
                Assert.True(k = "Quad" || k = "ArrayExtrusion", $"Road segment must use Quad or ArrayExtrusion, got {k}")
            for body in houseBodies do
                Assert.Equal("ArrayExtrusion", specKind body)
            for roof in houseRoofs do
                Assert.Equal("Prism", specKind roof)
            for hedge in hedges do
                let k = specKind hedge
                Assert.True(k = "ArrayExtrusion" || k = "Prism", $"Hedge must use ArrayExtrusion or Prism, got {k}")
            for prim in allPrims do
                Assert.True(allowedKinds.Contains(specKind prim), $"Unexpected geometry kind {specKind prim}")

            let poiBoxes =
                [| bp.WoodlandOb.FootprintAabb; bp.RussianGarrison.FootprintAabb |]
                |> Array.append (bp.Pois |> Array.map (fun p -> p.FootprintAabb))

            for obstacle in houseBodies @ houseRoofs @ hedges do
                let box = specAabb obstacle
                Assert.True(aabbInside bp.Bounds box, $"Seed {seed} obstacle outside parish bounds")
                for poiBox in poiBoxes do
                    Assert.False(aabbOverlaps box poiBox, $"Seed {seed} obstacle overlaps POI footprint")
                for road in bp.Roads do
                    Assert.True(aabbClearsRoad box road, $"Seed {seed} obstacle encroaches on road {road.Id}")

        for path in csFilesToScan do
            Assert.True(File.Exists(path), $"Expected C# file at {path}")
            let text = File.ReadAllText(path)
            Assert.DoesNotContain("BoxMesh", text))


