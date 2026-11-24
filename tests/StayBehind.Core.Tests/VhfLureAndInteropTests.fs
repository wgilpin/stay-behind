module StayBehind.Core.Tests.VhfLureAndInteropTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private mkTestMapDef (spawns: PatrolSpawnConfig list) (fixtures: Map<NodeId, TacticalFixture>) : RaidMapDefinition =
    let obCenter = Vec3.create 0.0f 0.0f 90.0f
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = ParishGenerator.ParishBounds
      BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 1.5f 0.0f 90.0f } ]
      BivouacPatrolSpawns = spawns
      SweepPatrolSpawns = spawns
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ garrisonAnchor ]
      GarrisonQrfAnchor = Some garrisonAnchor
      RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
      LootAnchors = Map.empty
      CommsRelayAnchor = None
      TacticalFixtures = fixtures }

let private livingSoldierIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

[<Fact>]
let ``Radio_cipher_leverage_unlocks_VHF_lure_and_SetVhfLureArmed_enforces_availability_and_consumption`` () =
    // Legacy non-parish operation treats SetVhfLureArmed as safe no-op
    let legacyOp = Interop.CreateNewOperation()
    let legacyAfterSet = Interop.SetVhfLureArmed legacyOp true
    Assert.True(legacyAfterSet.Parish.IsNone)
    Assert.False((Interop.GetSabotageGraphSnapshot legacyAfterSet).VhfLureAvailable)
    Assert.False((Interop.GetSabotageGraphSnapshot legacyAfterSet).VhfLureArmedForNextSortie)
    Assert.False((Interop.GetSabotageGraphSnapshot legacyAfterSet).VhfLureConsumed)

    // AC-1: Fresh parish operation on Night 1 has all VHF lure flags false and ignores arming
    let op0 = Interop.CreateNewParishOperationWithSeed 101u
    let snap0 = Interop.GetSabotageGraphSnapshot op0
    Assert.False(snap0.VhfLureAvailable)
    Assert.False(snap0.VhfLureArmedForNextSortie)
    Assert.False(snap0.VhfLureConsumed)

    let opBlockedArm = Interop.SetVhfLureArmed op0 true
    let snapBlocked = Interop.GetSabotageGraphSnapshot opBlockedArm
    Assert.False(snapBlocked.VhfLureArmedForNextSortie)
    Assert.False(snapBlocked.VhfLureAvailable)
    Assert.False(snapBlocked.VhfLureConsumed)

    // AC-2: Every radio/cipher leverage vector unlocks VhfLureAvailable on raid fold
    let unlockViaNode (nodeIdStr: string) =
        let baseOp = Interop.CreateNewParishOperationWithSeed 101u
        let node = baseOp.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId nodeIdStr]
        let worldId = node.WorldNodeId.Value
        let mapDef =
            if node.Kind = SabotageNodeKind.SystemicCoupling then
                let fixture =
                    { Id = worldId
                      Kind = TacticalFixtureKind.InteriorThermiteTarget
                      Position = Vec3.create 20.0f 0.0f 0.0f
                      Label = node.Title
                      State = TacticalFixtureState.Intact }
                mkTestMapDef [] (Map.ofList [ worldId, fixture ])
            else
                { mkTestMapDef [] Map.empty with
                    LootAnchors = Map.ofList [ worldId, Vec3.create 10.0f 0.0f 0.0f ] }
        let raid = Operation.beginRaidWithMap baseOp mapDef
        let finishedRaid =
            if node.Kind = SabotageNodeKind.SystemicCoupling then
                { raid with
                    HasSortieActivity = true
                    TacticalFixtures =
                        Map.change worldId (Option.map (fun f -> { f with State = TacticalFixtureState.DestroyedSilent })) raid.TacticalFixtures
                    Outcome = Victory(livingSoldierIds raid, []) }
            else
                { raid with
                    HasSortieActivity = true
                    LootNodes =
                        Map.change worldId (Option.map (fun n -> { n with Contents = [] })) raid.LootNodes
                    Outcome = Victory(livingSoldierIds raid, []) }
        Interop.ResolveRaid baseOp finishedRaid

    for triggerNode in [ "intel-cipher-clue"; "access-cipher-book"; "sys-feeder-power" ] do
        let unlockedOp = unlockViaNode triggerNode
        let unlockedSnap = Interop.GetSabotageGraphSnapshot unlockedOp
        Assert.True(unlockedSnap.VhfLureAvailable, $"Expected {triggerNode} to unlock VhfLureAvailable")
        Assert.False(unlockedSnap.VhfLureArmedForNextSortie)
        Assert.False(unlockedSnap.VhfLureConsumed)

        let armedOp = Interop.SetVhfLureArmed unlockedOp true
        Assert.True((Interop.GetSabotageGraphSnapshot armedOp).VhfLureArmedForNextSortie)
        let disarmedOp = Interop.SetVhfLureArmed armedOp false
        Assert.False((Interop.GetSabotageGraphSnapshot disarmedOp).VhfLureArmedForNextSortie)

    // AC-2: Sabotaging roadside relay (relay-rack-thermite or relay-mast-pe8) also unlocks VhfLureAvailable
    let relayRackId = ParishIds.namespaceNodeId ParishIds.RoadsideRelayPoiInstanceId (NodeId Sabotage.RelayRackThermiteFixtureId)
    let relayMapDef =
        mkTestMapDef
            []
            (Map.ofList
                [ relayRackId,
                  { Id = relayRackId
                    Kind = TacticalFixtureKind.InteriorThermiteTarget
                    Position = Vec3.create 25.0f 0.0f 0.0f
                    Label = "Relay Rack"
                    State = TacticalFixtureState.Intact } ])
    let relayRaid = Operation.beginRaidWithMap op0 relayMapDef
    let opAfterRelay =
        Interop.ResolveRaid
            op0
            { relayRaid with
                HasSortieActivity = true
                TacticalFixtures =
                    Map.change relayRackId (Option.map (fun f -> { f with State = TacticalFixtureState.BurningThermite 0.0f })) relayRaid.TacticalFixtures
                Outcome = Victory(livingSoldierIds relayRaid, []) }
    let relaySnap = Interop.GetSabotageGraphSnapshot opAfterRelay
    Assert.True(relaySnap.VhfLureAvailable)
    Assert.False(relaySnap.VhfLureConsumed)

    // AC-4: Post-consumption lock ignores subsequent SetVhfLureArmed(true) calls
    let armedForSortie = Interop.SetVhfLureArmed opAfterRelay true
    Assert.True((Interop.GetSabotageGraphSnapshot armedForSortie).VhfLureArmedForNextSortie)
    let raidWithLure = Operation.beginRaidWithMap armedForSortie relayMapDef
    Assert.True(raidWithLure.ParishModifiers.VhfLureActiveTonight)
    let opConsumed =
        Interop.ResolveRaid
            armedForSortie
            { raidWithLure with
                HasSortieActivity = true
                Outcome = Victory(livingSoldierIds raidWithLure, []) }
    let consumedSnap = Interop.GetSabotageGraphSnapshot opConsumed
    Assert.True(consumedSnap.VhfLureConsumed)
    Assert.False(consumedSnap.VhfLureArmedForNextSortie)
    Assert.False(consumedSnap.VhfLureAvailable)

    let rearmAttempt = Interop.SetVhfLureArmed opConsumed true
    let rearmSnap = Interop.GetSabotageGraphSnapshot rearmAttempt
    Assert.False(rearmSnap.VhfLureArmedForNextSortie)
    Assert.False(rearmSnap.VhfLureAvailable)
    Assert.True(rearmSnap.VhfLureConsumed)

[<Fact>]
let ``Armed_VHF_lure_thins_Headworks_guards_delays_QRF_and_consumes_only_on_non_scrubbed_sortie`` () =
    let mkSpawn (poi: string) (idx: int) (x: float32) (z: float32) : PatrolSpawnConfig =
        let pos = Vec3.create x 0.0f z
        { Id = ActorId $"{poi}:patrol-{idx}"
          SpawnPosition = pos
          Waypoints = [ pos ] }

    let farmSpawns = [ 1 .. 3 ] |> List.map (fun i -> mkSpawn ParishIds.FarmsteadPoiInstanceId i (-30.0f + float32 i * 3.0f) 0.0f)
    let garrison4 = [ 1 .. 4 ] |> List.map (fun i -> mkSpawn ParishIds.RussianGarrisonPoiInstanceId i (-6.0f + float32 i * 3.0f) -60.0f)
    let allSpawns = farmSpawns @ garrison4

    let baseOp = Operation.createNewParishWithSeed 202u
    let cipherId = baseOp.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "intel-cipher-clue"].WorldNodeId.Value
    let mapDef =
        { mkTestMapDef allSpawns Map.empty with
            LootAnchors = Map.ofList [ cipherId, Vec3.create 10.0f 0.0f 0.0f ] }

    // Unlock lure via intel-cipher-clue
    let raid1 = Operation.beginRaidWithMap baseOp mapDef
    let opUnlocked =
        Operation.resolveRaid
            baseOp
            { raid1 with
                HasSortieActivity = true
                LootNodes = Map.change cipherId (Option.map (fun n -> { n with Contents = [] })) raid1.LootNodes
                Outcome = Victory(livingSoldierIds raid1, []) }

    let opUnarmed = opUnlocked
    let opArmed = Interop.SetVhfLureArmed opUnlocked true

    // AC-3: expectedQrfSeconds adds +25s when armed
    Assert.Equal(25, Operation.expectedQrfSeconds opUnarmed)
    Assert.Equal(50, Operation.expectedQrfSeconds opArmed)

    // AC-3: beginRaidWithMap projects VhfLureActiveTonight, thins Headworks patrol spawns by 2, and adds +25.0f QRF delay
    let unarmedRaid = Operation.beginRaidWithMap opUnarmed mapDef
    let armedRaid = Operation.beginRaidWithMap opArmed mapDef
    Assert.False(unarmedRaid.ParishModifiers.VhfLureActiveTonight)
    Assert.True(armedRaid.ParishModifiers.VhfLureActiveTonight)

    let countGarrison (raid: SimulationState) =
        raid.Patrol
        |> Map.keys
        |> Seq.filter (fun id -> ParishIds.tryInstancePrefix (ActorId.value id) = Some ParishIds.RussianGarrisonPoiInstanceId)
        |> Seq.length

    let countFarm (raid: SimulationState) =
        raid.Patrol
        |> Map.keys
        |> Seq.filter (fun id -> ParishIds.tryInstancePrefix (ActorId.value id) = Some ParishIds.FarmsteadPoiInstanceId)
        |> Seq.length

    Assert.Equal(4, countGarrison unarmedRaid)
    Assert.Equal(2, countGarrison armedRaid)
    Assert.Equal(3, countFarm unarmedRaid)
    Assert.Equal(3, countFarm armedRaid)
    Assert.Equal(ParishIds.ParishBaseQrfSeconds, ParishGarrison.qrfMusterBaseSeconds unarmedRaid)
    Assert.Equal(ParishIds.ParishBaseQrfSeconds + 25.0f, ParishGarrison.qrfMusterBaseSeconds armedRaid)

    // AC-3 boundary: deploySentriesForSortie preserves at least 1 guard when only 1 or 2 Headworks guards exist
    let twoGarrisonOnly = [ 1 .. 2 ] |> List.map (fun i -> mkSpawn ParishIds.RussianGarrisonPoiInstanceId i 0.0f (-60.0f + float32 i * 3.0f))
    let oneGarrisonOnly = [ mkSpawn ParishIds.RussianGarrisonPoiInstanceId 1 0.0f -60.0f ]
    let dep2, _ = ParishGarrison.deploySentriesForSortie opArmed.Parish twoGarrisonOnly
    let dep1, _ = ParishGarrison.deploySentriesForSortie opArmed.Parish oneGarrisonOnly
    Assert.Single(dep2) |> ignore
    Assert.Single(dep1) |> ignore

    // AC-5: Untouched scrub at BaseEntranceZone preserves lure available and armed
    let scrubCommand = PlayerCommandDto.UseKitItem("soldier-1", SortieResolution.ScrubSortieKitKey)
    let scrubbedStep = Interop.Step armedRaid 0.1f [| scrubCommand |] (SensorSnapshotDto(Array.empty))
    Assert.True(scrubbedStep.State.IsSortieScrubbed)
    Assert.True(SortieResolution.isUntouchedSortie scrubbedStep.State)
    let opAfterScrub =
        Operation.resolveRaid
            opArmed
            { scrubbedStep.State with
                Outcome = Victory(livingSoldierIds scrubbedStep.State, []) }
    let scrubSnap = Interop.GetSabotageGraphSnapshot opAfterScrub
    Assert.True(scrubSnap.VhfLureAvailable)
    Assert.True(scrubSnap.VhfLureArmedForNextSortie)
    Assert.False(scrubSnap.VhfLureConsumed)
    Assert.Equal(50, Operation.expectedQrfSeconds opAfterScrub)

    // AC-4: Every non-scrubbed outcome consumes the lure and clears availability & armed state
    let verifyConsumedOnOutcome (outcomeLabel: string) (makeOutcomeRaid: SimulationState -> SimulationState) =
        let freshArmedRaid = Operation.beginRaidWithMap opAfterScrub mapDef
        Assert.True(freshArmedRaid.ParishModifiers.VhfLureActiveTonight)
        let resolved =
            ParishFold.foldParishAfterRaid
                opAfterScrub
                (makeOutcomeRaid freshArmedRaid)
                opAfterScrub.Parish.Value
        let g = resolved.SabotageGraph
        Assert.True(g.VhfLureConsumed, $"{outcomeLabel} must mark VhfLureConsumed = true")
        Assert.False(g.VhfLureArmedForNextSortie, $"{outcomeLabel} must clear VhfLureArmedForNextSortie")
        Assert.False(g.VhfLureAvailable, $"{outcomeLabel} must clear VhfLureAvailable")

    verifyConsumedOnOutcome "Extracted" (fun r ->
        { r with HasSortieActivity = true; IsRelayRigged = true; Outcome = Victory(livingSoldierIds r, []) })
    verifyConsumedOnOutcome "ExtractedEarly/Withdrawn" (fun r ->
        { r with HasSortieActivity = true; Outcome = Victory(livingSoldierIds r, []) })
    verifyConsumedOnOutcome "Withdrawn(RetreatedMapEdge)" (fun r ->
        { r with HasSortieActivity = true; Outcome = RetreatedMapEdge(livingSoldierIds r, []) })
    verifyConsumedOnOutcome "Withdrawn(ScatteredByQrf)" (fun r ->
        { r with HasSortieActivity = true; Outcome = ScatteredByQrf(livingSoldierIds r, []) })
    verifyConsumedOnOutcome "SquadWiped" (fun r ->
        { r with HasSortieActivity = true; Outcome = Victory([], livingSoldierIds r) })
    verifyConsumedOnOutcome "Defeat" (fun r ->
        { r with HasSortieActivity = true; Outcome = Defeat })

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

[<Fact>]
let ``OperationSessionCoordinator_exposes_SetVhfLureArmed_and_VHF_test_dictionary_keys`` () =
    withStayBehindAssembly (fun repoRoot asm ->
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", true)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", true)
        let flags = BindingFlags.Public ||| BindingFlags.Instance

        let createParish = coordType.GetMethod("CreateParishWithSeed", BindingFlags.Public ||| BindingFlags.Static)
        let getGraph = coordType.GetMethod("GetSabotageGraphSnapshot", flags)
        let setLure = coordType.GetMethod("SetVhfLureArmed", flags, null, [| typeof<bool> |], null)
        let currentOpProp = coordType.GetProperty("CurrentOperation", flags)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot", flags)
        let queueRaid = coordType.GetMethod("QueueRaid", flags)
        let resolveRaid = coordType.GetMethod("ResolveRaid", flags)

        Assert.NotNull(createParish)
        Assert.NotNull(getGraph)
        Assert.NotNull(setLure)

        let coord = createParish.Invoke(null, [| box 101u |])
        let snap0 = getGraph.Invoke(coord, Array.empty) :?> SabotageGraphSnapshotDto
        Assert.False(snap0.VhfLureAvailable)
        Assert.False(snap0.VhfLureArmedForNextSortie)
        Assert.False(snap0.VhfLureConsumed)

        // Armed toggle ignored before unlock
        setLure.Invoke(coord, [| box true |]) |> ignore
        let snapBlocked = getGraph.Invoke(coord, Array.empty) :?> SabotageGraphSnapshotDto
        Assert.False(snapBlocked.VhfLureArmedForNextSortie)

        // Fold a raid that collects intel-cipher-clue to unlock the lure
        let op0 = currentOpProp.GetValue(coord) :?> OperationState
        let cipherWorldId = op0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "intel-cipher-clue"].WorldNodeId.Value
        let mapDef =
            { mkTestMapDef [] Map.empty with
                LootAnchors = Map.ofList [ cipherWorldId, Vec3.create 10.0f 0.0f 0.0f ] }
        let unlockRaid = Operation.beginRaidWithMap op0 mapDef
        let finishedUnlockRaid =
            { unlockRaid with
                HasSortieActivity = true
                LootNodes = Map.change cipherWorldId (Option.map (fun n -> { n with Contents = [] })) unlockRaid.LootNodes
                Outcome = Victory(livingSoldierIds unlockRaid, []) }
        resolveRaid.Invoke(coord, [| box finishedUnlockRaid |]) |> ignore

        let snapUnlocked = getGraph.Invoke(coord, Array.empty) :?> SabotageGraphSnapshotDto
        Assert.True(snapUnlocked.VhfLureAvailable)
        Assert.False(snapUnlocked.VhfLureArmedForNextSortie)

        // Arm and disarm via OperationSessionCoordinator.SetVhfLureArmed
        setLure.Invoke(coord, [| box true |]) |> ignore
        let snapArmed = getGraph.Invoke(coord, Array.empty) :?> SabotageGraphSnapshotDto
        Assert.True(snapArmed.VhfLureArmedForNextSortie)
        Assert.Equal(50, (currentSnapProp.GetValue(coord) :?> OperationSnapshotDto).ExpectedQrfSeconds)

        setLure.Invoke(coord, [| box false |]) |> ignore
        let snapDisarmed = getGraph.Invoke(coord, Array.empty) :?> SabotageGraphSnapshotDto
        Assert.False(snapDisarmed.VhfLureArmedForNextSortie)
        Assert.Equal(25, (currentSnapProp.GetValue(coord) :?> OperationSnapshotDto).ExpectedQrfSeconds)

        // Re-arm, launch, and resolve non-scrubbed sortie -> consumed
        setLure.Invoke(coord, [| box true |]) |> ignore
        Assert.NotNull(queueRaid.Invoke(coord, Array.empty))
        let opArmed = currentOpProp.GetValue(coord) :?> OperationState
        let armedRaid = Operation.beginRaidWithMap opArmed mapDef
        Assert.True(armedRaid.ParishModifiers.VhfLureActiveTonight)
        resolveRaid.Invoke(coord, [| box { armedRaid with HasSortieActivity = true; Outcome = Victory(livingSoldierIds armedRaid, []) } |]) |> ignore

        let snapConsumed = getGraph.Invoke(coord, Array.empty) :?> SabotageGraphSnapshotDto
        Assert.True(snapConsumed.VhfLureConsumed)
        Assert.False(snapConsumed.VhfLureArmedForNextSortie)
        Assert.False(snapConsumed.VhfLureAvailable)

        setLure.Invoke(coord, [| box true |]) |> ignore
        Assert.False((getGraph.Invoke(coord, Array.empty) :?> SabotageGraphSnapshotDto).VhfLureArmedForNextSortie)

        // Verify OperationSession surface and GetSabotageGraphStateForTest dictionary keys
        let sessionGetGraph = sessionType.GetMethod("GetSabotageGraphSnapshot", flags)
        let sessionSetLure = sessionType.GetMethod("SetVhfLureArmed", flags, null, [| typeof<bool> |], null)
        let sessionSetLureTest = sessionType.GetMethod("SetVhfLureArmedForTest", flags, null, [| typeof<bool> |], null)
        let sessionGraphDict = sessionType.GetMethod("GetSabotageGraphStateForTest", flags)
        Assert.NotNull(sessionGetGraph)
        Assert.NotNull(sessionSetLure)
        Assert.NotNull(sessionSetLureTest)
        Assert.NotNull(sessionGraphDict)

        let parishCsPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "CoreBridge", "OperationSession.Parish.cs")
        let parishCsText = File.ReadAllText(parishCsPath)
        Assert.Contains("vhf_lure_available", parishCsText)
        Assert.Contains("vhf_lure_armed", parishCsText)
        Assert.Contains("vhf_lure_consumed", parishCsText)

        let opSessionCsPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "CoreBridge", "OperationSession.cs")
        Assert.True(File.ReadAllLines(opSessionCsPath).Length < 400))

