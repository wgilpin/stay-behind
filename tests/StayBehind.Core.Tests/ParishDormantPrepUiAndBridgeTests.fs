module StayBehind.Core.Tests.ParishDormantPrepUiAndBridgeTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)
let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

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

let private prop<'T> (name: string) (target: obj) : 'T =
    let p = target.GetType().GetProperty(name, BindingFlags.Public ||| BindingFlags.Instance)
    Assert.NotNull(p)
    p.GetValue(target) :?> 'T

let private mkParishMapDef
    (op: OperationState)
    (fixtures: TacticalFixture list)
    (spawns: PatrolSpawnConfig list)
    : RaidMapDefinition =
    let parish = op.Parish |> Option.get
    let obCenter = parish.Blueprint.WoodlandOb.Origin
    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = parish.Blueprint.Bounds
      BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.add obCenter (v 1.5f 0.0f) }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.add obCenter (v -1.5f 0.0f) } ]
      BivouacPatrolSpawns = spawns
      SweepPatrolSpawns = spawns
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ parish.Blueprint.RussianGarrison.Origin ]
      GarrisonQrfAnchor = Some parish.Blueprint.RussianGarrison.Origin
      RetreatExits = [ v 88.0f 0.0f ]
      LootAnchors = parish.PersistentContainers |> Map.map (fun _ n -> n.Position)
      CommsRelayAnchor = None
      TacticalFixtures = fixtures |> List.map (fun f -> f.Id, f) |> Map.ofList }

[<Fact>]
let ``Sabotage_graph_snapshot_and_corkboard_layout_surface_dormant_prep_badges_and_notes`` () =
    // Verify 15-arg and 12-arg SabotageGraphSnapshotDto compat overloads compile and default DormantPrepEntries to empty
    let compat12 =
        SabotageGraphSnapshotDto(true, 1u, 7, 0, false, false, Array.empty, Array.empty, Array.empty, false, false, false)
    let compat15 =
        SabotageGraphSnapshotDto(true, 1u, 7, 0, false, false, Array.empty, Array.empty, Array.empty, false, false, false, Array.empty, Array.empty, Array.empty)
    Assert.Empty(compat12.DormantPrepEntries)
    Assert.Empty(compat15.DormantPrepEntries)

    let op0 = Operation.createNewParishWithSeed 404u
    let parish0 = op0.Parish.Value
    let farmPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
    let obCenter = parish0.Blueprint.WoodlandOb.Origin

    let wireId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "breach-wire")
    let farmVehicleId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "farm-vehicle")
    let wirePos = Vec3.add farmPoi.Origin (v -4.0f 2.0f)
    let vehiclePos = farmPoi.Origin
    let stashPos = Vec3.add farmPoi.Origin (v 2.0f 3.0f)

    let fixtures =
        [ Sabotage.createInitialFixture wireId TacticalFixtureKind.WireFenceBreach wirePos "Farm Wire"
          Sabotage.createInitialFixture farmVehicleId TacticalFixtureKind.ExteriorPe8Target vehiclePos "Farm Vehicle" ]
    let mapDef = mkParishMapDef op0 fixtures []
    let raid1 = Operation.beginRaidWithMap op0 mapDef
    let staged =
        { raid1 with
            Soldiers =
                raid1.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with Position = stashPos; CarryingBergen = true; CarriedBergenLoot = [ { Kind = SupplyKind.Ammo556; Quantity = 6 } ] }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with Position = vehiclePos; Loadout = { s.Loadout with DelayPe8Charges = 1 } }))
            TacticalFixtures =
                raid1.TacticalFixtures
                |> Map.add wireId { raid1.TacticalFixtures.[wireId] with State = TacticalFixtureState.Open } }

    let stepped =
        Interop.Step
            staged
            0.1f
            [| PlayerCommandDto.CacheBergens("soldier-1")
               PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_pe8", vehiclePos) |]
            emptySensors
    let atExtract =
        { stepped.State with
            Soldiers = stepped.State.Soldiers |> Map.map (fun _ s -> { s with Position = obCenter }) }
    let extracted = Interop.Step atExtract 0.25f [| PlayerCommandDto.ExtractSquad() |] emptySensors
    let op1 = Operation.resolveRaid op0 extracted.State

    let snap = Interop.GetSabotageGraphSnapshot op1
    Assert.Equal(3, snap.DormantPrepEntries.Length)
    Assert.Contains(snap.DormantPrepEntries, fun e ->
        e.WorldNodeId = NodeId.value wireId && e.PoiInstanceId = farmPoi.InstanceId && e.PreparedNight = 1 && e.PrepKind = DormantPrepKindDto.QuietBreach)
    Assert.Contains(snap.DormantPrepEntries, fun e ->
        e.WorldNodeId = NodeId.value farmVehicleId && e.PoiInstanceId = farmPoi.InstanceId && e.PreparedNight = 1 && e.PrepKind = DormantPrepKindDto.StagedCharge)
    Assert.Contains(snap.DormantPrepEntries, fun e ->
        e.PoiInstanceId = farmPoi.InstanceId && e.PreparedNight = 1 && e.PrepKind = DormantPrepKindDto.ForwardCache)

    // Slice 2: CorkboardLayoutModel surfaces PREP badge and GetIntelNote summary for farmstead_poi, then clears on alert sweep
    withStayBehindAssembly (fun repoRoot asm ->
        let modelType = asm.GetType("StayBehind.Presentation.CorkboardLayoutModel", true)
        let controlType = asm.GetType("StayBehind.Presentation.ObCorkboardControl", true)
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let computeLayout = modelType.GetMethod("ComputeLayout", flags)
        let getIntelNote = modelType.GetMethod("GetIntelNote", flags)
        Assert.NotNull(computeLayout)
        Assert.NotNull(getIntelNote)

        let layout = computeLayout.Invoke(null, [| box snap; box 960.0f; box 420.0f |])
        let cards = (prop<System.Collections.IEnumerable> "Cards" layout) |> Seq.cast<obj> |> Seq.toArray
        let farmCards = cards |> Array.filter (fun c -> prop<string> "PoiInstanceId" c = farmPoi.InstanceId)
        Assert.NotEmpty(farmCards)
        for card in farmCards do
            Assert.Equal(3, prop<int> "DormantPrepCount" card)
            Assert.Equal("PREP 3", prop<string> "DormantPrepBadge" card)
            let summary = prop<string> "DormantPrepSummary" card
            Assert.Contains("breach", summary, StringComparison.OrdinalIgnoreCase)
            Assert.Contains("cache", summary, StringComparison.OrdinalIgnoreCase)
            Assert.Contains("charge", summary, StringComparison.OrdinalIgnoreCase)

        let farmCardId = prop<string> "NodeId" farmCards.[0]
        let note = getIntelNote.Invoke(null, [| layout; null; box farmCardId |]) :?> string
        Assert.Contains("PREP 3", note)
        Assert.Contains("breach", note, StringComparison.OrdinalIgnoreCase)

        let garrisonCard = cards |> Array.find (fun c -> prop<string> "NodeId" c = "crown-headworks")
        Assert.Equal(0, prop<int> "DormantPrepCount" garrisonCard)
        Assert.Equal("", prop<string> "DormantPrepBadge" garrisonCard)

        // Alert at farmstead_poi sweeps its dormant prep and clears badge + intel note
        let farmSpawn : PatrolSpawnConfig =
            { Id = ActorId $"{farmPoi.InstanceId}:patrol-1"
              SpawnPosition = Vec3.add farmPoi.Origin (v 5.0f 0.0f)
              Waypoints = [ Vec3.add farmPoi.Origin (v 5.0f 0.0f) ] }
        let sweepMapDef = mkParishMapDef op1 fixtures [ farmSpawn ]
        let raid2 = Operation.beginRaidWithMap op1 sweepMapDef
        let living = raid2.Soldiers |> Map.toList |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)
        let alertedRaid =
            { raid2 with
                HasSortieActivity = true
                Patrol = Map.change farmSpawn.Id (Option.map (fun m -> { m with Hp = 0 })) raid2.Patrol
                QrfWaveState = Countdown 15.0f
                QrfRemainingSeconds = Some 15.0f
                QrfDispatchOrigin = Some farmPoi.Origin
                Outcome = Victory(living, []) }
        let opSwept = Operation.resolveRaid op1 alertedRaid
        let snapSwept = Interop.GetSabotageGraphSnapshot opSwept
        Assert.DoesNotContain(snapSwept.DormantPrepEntries, fun e -> e.PoiInstanceId = farmPoi.InstanceId)

        let layoutSwept = computeLayout.Invoke(null, [| box snapSwept; box 960.0f; box 420.0f |])
        let sweptCards = (prop<System.Collections.IEnumerable> "Cards" layoutSwept) |> Seq.cast<obj> |> Seq.toArray
        let sweptFarmCards = sweptCards |> Array.filter (fun c -> prop<string> "PoiInstanceId" c = farmPoi.InstanceId)
        for card in sweptFarmCards do
            Assert.Equal(0, prop<int> "DormantPrepCount" card)
            Assert.Equal("", prop<string> "DormantPrepBadge" card)
            Assert.Equal("", prop<string> "DormantPrepSummary" card)

        let sweptNote = getIntelNote.Invoke(null, [| layoutSwept; null; box farmCardId |]) :?> string
        Assert.DoesNotContain("PREP", sweptNote)

        Assert.NotNull(controlType.GetMethod("GetIntelNote", BindingFlags.Public ||| BindingFlags.Instance))
        let modelLines = File.ReadAllLines(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "CorkboardLayoutModel.cs"))
        let controlLines = File.ReadAllLines(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ObCorkboardControl.cs"))
        Assert.True(modelLines.Length < 400, $"Expected CorkboardLayoutModel.cs < 400 lines, actual {modelLines.Length}")
        Assert.True(controlLines.Length < 400, $"Expected ObCorkboardControl.cs < 400 lines, actual {controlLines.Length}"))

[<Fact>]
let ``Parish_scene_assembler_preserves_clean_breaches_and_relocks_swept_breaches`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", true)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", true)
        let parishAsmType = asm.GetType("StayBehind.World.ParishSceneAssembler", true)
        let publicStatic = BindingFlags.Public ||| BindingFlags.Static
        let publicInstance = BindingFlags.Public ||| BindingFlags.Instance

        let resolveOpenBreaches = parishAsmType.GetMethod("ResolvePersistedOpenBreachIds", publicStatic)
        Assert.NotNull(resolveOpenBreaches)
        Assert.NotNull(coordType.GetProperty("DormantPrepEntries", publicInstance))
        Assert.NotNull(sessionType.GetMethod("GetDormantPrepEntriesForTest", publicInstance))

        let coord = coordType.GetMethod("CreateParishWithSeed", publicStatic).Invoke(null, [| box 101u |])
        let currentOpProp = coordType.GetProperty("CurrentOperation", publicInstance)
        let resolveRaidMethod = coordType.GetMethod("ResolveRaid", publicInstance)

        let op0 = currentOpProp.GetValue(coord) :?> OperationState
        let parish0 = op0.Parish.Value
        let farmPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
        let relayPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId)
        let obCenter = parish0.Blueprint.WoodlandOb.Origin

        let wireId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "breach-wire")
        let farmVehicleId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "farm-vehicle")
        let relayRackId = ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId Sabotage.RelayRackThermiteFixtureId)
        let wirePos = Vec3.add farmPoi.Origin (v -4.0f 2.0f)
        let vehiclePos = farmPoi.Origin
        let relayRackPos = relayPoi.Origin
        let farmSpawn : PatrolSpawnConfig =
            { Id = ActorId $"{farmPoi.InstanceId}:patrol-1"
              SpawnPosition = Vec3.add farmPoi.Origin (v 5.0f 0.0f)
              Waypoints = [ Vec3.add farmPoi.Origin (v 5.0f 0.0f) ] }

        let fixtures =
            [ Sabotage.createInitialFixture wireId TacticalFixtureKind.WireFenceBreach wirePos "Farm Wire"
              Sabotage.createInitialFixture farmVehicleId TacticalFixtureKind.ExteriorPe8Target vehiclePos "Farm Vehicle"
              Sabotage.createInitialFixture relayRackId TacticalFixtureKind.InteriorThermiteTarget relayRackPos "Relay Rack" ]
        let mapDef = mkParishMapDef op0 fixtures [ farmSpawn ]

        // Night 1 clean sortie: open wire breach, stage dormant_pe8 on farm vehicle, stage dormant_thermite on relay rack
        let raid1 = Operation.beginRaidWithMap op0 mapDef
        let atFarm =
            { raid1 with
                Soldiers =
                    raid1.Soldiers
                    |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                        { s with Position = vehiclePos; Loadout = { s.Loadout with DelayPe8Charges = 1; ThermiteCharges = 1 } }))
                TacticalFixtures =
                    raid1.TacticalFixtures
                    |> Map.add wireId { raid1.TacticalFixtures.[wireId] with State = TacticalFixtureState.Open } }
        let stagedPe8 =
            Interop.Step atFarm 0.1f [| PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_pe8", vehiclePos) |] emptySensors
        let atRelay =
            { stagedPe8.State with
                Soldiers =
                    stagedPe8.State.Soldiers
                    |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Position = relayRackPos })) }
        let stagedBoth =
            Interop.Step atRelay 0.1f [| PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_thermite", relayRackPos) |] emptySensors
        let atExtract =
            { stagedBoth.State with
                Soldiers = stagedBoth.State.Soldiers |> Map.map (fun _ s -> { s with Position = obCenter }) }
        let extracted = Interop.Step atExtract 0.25f [| PlayerCommandDto.ExtractSquad() |] emptySensors
        resolveRaidMethod.Invoke(coord, [| box extracted.State |]) |> ignore

        // AC-3 & AC-4: Clean sortie projects ActiveDormantPrepIds, includes breach in ParishSceneAssembler pass, and hydrates non-detonating dormant charges
        let opClean = currentOpProp.GetValue(coord) :?> OperationState
        let projectedClean =
            SabotageGraphRuntime.projectRuntimeModifiers (Some opClean.Parish.Value.Blueprint) opClean.Parish.Value.SabotageGraph opClean.Parish.Value.SectorHardening
        Assert.Contains(wireId, projectedClean.ActiveDormantPrepIds)
        Assert.Contains(farmVehicleId, projectedClean.ActiveDormantPrepIds)
        Assert.Contains(relayRackId, projectedClean.ActiveDormantPrepIds)

        let cleanOpenBreaches = resolveOpenBreaches.Invoke(null, [| coord |]) :?> string[]
        Assert.Contains(NodeId.value wireId, cleanOpenBreaches)
        let coordEntries = coordType.GetProperty("DormantPrepEntries", publicInstance).GetValue(coord) :?> DormantPrepEntryDto[]
        Assert.Equal(3, coordEntries.Length)

        let raid2 = Operation.beginRaidWithMap opClean mapDef
        Assert.Contains(farmVehicleId, raid2.ParishModifiers.ActiveDormantPrepIds)
        Assert.Contains(relayRackId, raid2.ParishModifiers.ActiveDormantPrepIds)
        Assert.Equal(TacticalFixtureState.Open, raid2.TacticalFixtures.[wireId].State)
        Assert.Equal(TacticalFixtureState.DormantPe8, raid2.TacticalFixtures.[farmVehicleId].State)
        Assert.Equal(TacticalFixtureState.DormantThermite, raid2.TacticalFixtures.[relayRackId].State)

        let afterIdleWait = Interop.Step raid2 10.0f Array.empty emptySensors
        Assert.Equal(TacticalFixtureState.DormantPe8, afterIdleWait.State.TacticalFixtures.[farmVehicleId].State)
        Assert.Equal(TacticalFixtureState.DormantThermite, afterIdleWait.State.TacticalFixtures.[relayRackId].State)
        Assert.DoesNotContain(afterIdleWait.Events, fun e ->
            e.Kind = SimEventKind.Pe8Armed
            || e.Kind = SimEventKind.ThermiteStarted
            || e.Kind = SimEventKind.FixtureDestroyed
            || e.Kind = SimEventKind.QrfTriggered)

        // Night 2 alert at farmstead_poi sweeps farmstead breach + charge, excluding breach from ParishSceneAssembler open pass
        let living = raid2.Soldiers |> Map.toList |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)
        let alertedAtFarm =
            { raid2 with
                HasSortieActivity = true
                Patrol = Map.change farmSpawn.Id (Option.map (fun m -> { m with Hp = 0 })) raid2.Patrol
                QrfWaveState = Countdown 15.0f
                QrfRemainingSeconds = Some 15.0f
                QrfDispatchOrigin = Some farmPoi.Origin
                Outcome = Victory(living, []) }
        resolveRaidMethod.Invoke(coord, [| box alertedAtFarm |]) |> ignore

        let sweptOpenBreaches = resolveOpenBreaches.Invoke(null, [| coord |]) :?> string[]
        Assert.DoesNotContain(NodeId.value wireId, sweptOpenBreaches)

        let opSwept = currentOpProp.GetValue(coord) :?> OperationState
        let raid3 = Operation.beginRaidWithMap opSwept mapDef
        Assert.DoesNotContain(wireId, raid3.ParishModifiers.ActiveDormantPrepIds)
        Assert.DoesNotContain(farmVehicleId, raid3.ParishModifiers.ActiveDormantPrepIds)
        Assert.Contains(relayRackId, raid3.ParishModifiers.ActiveDormantPrepIds)
        Assert.Equal(TacticalFixtureState.Locked, raid3.TacticalFixtures.[wireId].State)
        Assert.Equal(TacticalFixtureState.Intact, raid3.TacticalFixtures.[farmVehicleId].State)
        Assert.Equal(TacticalFixtureState.DormantThermite, raid3.TacticalFixtures.[relayRackId].State)

        for relPath in
            [ Path.Combine("src", "StayBehind", "Scripts", "World", "ParishSceneAssembler.cs")
              Path.Combine("src", "StayBehind", "Scripts", "World", "ParishSceneAssembler.Mutations.cs")
              Path.Combine("src", "StayBehind", "Scripts", "CoreBridge", "OperationSession.Parish.cs")
              Path.Combine("src", "StayBehind", "Scripts", "Presentation", "CorkboardDormantPrepHelper.cs") ] do
            let fullPath = Path.Combine(repoRoot, relPath)
            Assert.True(File.Exists(fullPath), $"Expected {fullPath}")
            let text = File.ReadAllText(fullPath)
            Assert.DoesNotContain("BoxMesh", text, StringComparison.OrdinalIgnoreCase)
            let lineCount = File.ReadAllLines(fullPath).Length
            Assert.True(lineCount < 400, $"Expected {relPath} < 400 lines, actual {lineCount}"))
