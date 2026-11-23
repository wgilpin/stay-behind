module StayBehind.Core.Tests.HeadworksGateAndVictoryTests

open System
open StayBehind.Core
open Xunit

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

let private buildParishTestMapDef
    (lootAnchors: Map<NodeId, Vec3>)
    (fixtures: Map<NodeId, TacticalFixture>)
    : RaidMapDefinition =
    let obCenter = Vec3.create 0.0f 0.0f 90.0f
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
    let sentries =
        [ 1 .. 4 ]
        |> List.map (fun i ->
            let pos = Vec3.create (float32 i * 3.0f) 0.0f -50.0f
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
      LootAnchors = lootAnchors
      CommsRelayAnchor = None
      TacticalFixtures = fixtures }

let private stageSoldierAt (pos: Vec3) (pe8Charges: int) (thermiteCharges: int) (state: SimulationState) : SimulationState =
    let soldiers =
        state.Soldiers
        |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
            { s with
                Position = pos
                Loadout =
                    { s.Loadout with
                        DelayPe8Charges = pe8Charges
                        ThermiteCharges = thermiteCharges } }))
    { state with Soldiers = soldiers }

let private allLivingSoldierIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

[<Fact>]
let ``Night_1_Headworks_gate_rejects_pe8_and_thermite_without_consuming_charges_and_emits_HeadworksGateBlocked`` () =
    let op0 = Operation.createNewParishWithSeed 101u
    let hqId = NodeId "russian_garrison_poi:garrison-hq-dump"
    let hqPos = Vec3.create 4.0f 0.0f -62.0f
    let coreId = NodeId "russian_garrison_poi:headworks-core"
    let corePos = Vec3.create 12.0f 0.0f -62.0f

    let fixtures =
        Map.ofList
            [ hqId,
              { Id = hqId
                Kind = TacticalFixtureKind.ExteriorPe8Target
                Position = hqPos
                Label = "Bunker Headworks"
                State = TacticalFixtureState.Intact }
              coreId,
              { Id = coreId
                Kind = TacticalFixtureKind.InteriorThermiteTarget
                Position = corePos
                Label = "Headworks Core"
                State = TacticalFixtureState.Intact } ]

    let raid0 =
        Operation.beginRaidWithMap op0 (buildParishTestMapDef Map.empty fixtures)
        |> stageSoldierAt (Vec3.add hqPos (Vec3.create 0.0f 0.0f 1.2f)) 2 2

    Assert.False(raid0.ParishModifiers.IsHeadworksVulnerable)

    let pe8Step =
        Interop.Step
            raid0
            0.05f
            [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", hqPos) |]
            emptySensors

    let soldierAfterPe8 = pe8Step.State.Soldiers.[ActorId "soldier-1"]
    Assert.Equal(2, soldierAfterPe8.Loadout.DelayPe8Charges)
    Assert.Equal(TacticalFixtureState.Intact, pe8Step.State.TacticalFixtures.[hqId].State)
    Assert.Contains(
        pe8Step.Events,
        fun e ->
            e.Kind = SimEventKind.HeadworksGateBlocked
            && e.ActorId = "soldier-1"
            && e.TargetId = NodeId.value hqId)

    let movedForThermite = stageSoldierAt (Vec3.add corePos (Vec3.create 0.0f 0.0f 1.2f)) 2 2 pe8Step.State
    let thermiteStep =
        Interop.Step
            movedForThermite
            0.05f
            [| PlayerCommandDto.UseKitItemAt("soldier-1", "thermite", corePos) |]
            emptySensors

    let soldierAfterThermite = thermiteStep.State.Soldiers.[ActorId "soldier-1"]
    Assert.Equal(2, soldierAfterThermite.Loadout.ThermiteCharges)
    Assert.Equal(TacticalFixtureState.Intact, thermiteStep.State.TacticalFixtures.[coreId].State)
    Assert.Contains(
        thermiteStep.Events,
        fun e ->
            e.Kind = SimEventKind.HeadworksGateBlocked
            && e.ActorId = "soldier-1"
            && e.TargetId = NodeId.value coreId)

    // AC-4: Standalone (Parish = None) raids impose no gate
    let legacyOp = Operation.selectTargetSite RoadsideRelay (Operation.createNewWithSeed 101u)
    Assert.True(legacyOp.Parish.IsNone)
    let mastId = NodeId Sabotage.RelayMastPe8FixtureId
    let mastPos = Vec3.create 6.0f 0.0f -12.0f
    let legacyMapDef =
        { SiteId = "roadside-relay"
          Bounds = MapBounds.create -30.0f 30.0f -30.0f 30.0f
          BaseEntrance = { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 4.0f; IsWoodland = true }
          SquadSpawns = [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.add mastPos (Vec3.create 0.0f 0.0f 1.2f) } ]
          BivouacPatrolSpawns = []
          SweepPatrolSpawns = []
          ReinforcementSpawns = []
          CampfirePosition = None
          QrfEntryAnchors = []
          GarrisonQrfAnchor = None
          RetreatExits = [ Vec3.create 0.0f 0.0f -26.0f ]
          LootAnchors = Map.empty
          CommsRelayAnchor = None
          TacticalFixtures =
            Map.ofList
                [ mastId,
                  { Id = mastId
                    Kind = TacticalFixtureKind.ExteriorPe8Target
                    Position = mastPos
                    Label = "Relay Mast"
                    State = TacticalFixtureState.Intact } ] }
    let legacyRaid =
        Operation.beginRaidWithMap legacyOp legacyMapDef
        |> stageSoldierAt (Vec3.add mastPos (Vec3.create 0.0f 0.0f 1.2f)) 1 0
    let legacyStep =
        Interop.Step
            legacyRaid
            0.05f
            [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", mastPos) |]
            emptySensors
    Assert.Equal(0, legacyStep.State.Soldiers.[ActorId "soldier-1"].Loadout.DelayPe8Charges)
    Assert.Empty(legacyStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.HeadworksGateBlocked))
    Assert.Contains(legacyStep.Events, fun e -> e.Kind = SimEventKind.Pe8Armed)

[<Fact>]
let ``Collecting_bound_POI_leverage_and_sabotaging_bound_fixtures_opens_HeadworksVector_for_next_sortie`` () =
    // Part A: Collecting both PhysicalAccess containers via OrderInteract opens vec-covert-cipher
    let op0 = Operation.createNewParishWithSeed 101u
    let graph0 = op0.Parish.Value.SabotageGraph
    let cipherNode = graph0.Nodes.[SabotageNodeId "access-cipher-book"]
    let keysNode = graph0.Nodes.[SabotageNodeId "access-sentry-keys"]
    let cipherWorldId = cipherNode.WorldNodeId.Value
    let keysWorldId = keysNode.WorldNodeId.Value

    let posA = Vec3.create 20.0f 0.0f 10.0f
    let posB = Vec3.create 24.0f 0.0f 10.0f
    let mapDefA = buildParishTestMapDef (Map.ofList [ cipherWorldId, posA; keysWorldId, posB ]) Map.empty

    let raid1Start =
        Operation.beginRaidWithMap op0 mapDefA
        |> stageSoldierAt posA 0 0

    Assert.Equal(Some(SabotageNodeId "access-cipher-book"), Map.tryFind cipherWorldId raid1Start.ParishModifiers.ActiveLeveragePickups)
    Assert.Equal(Some(SabotageNodeId "access-sentry-keys"), Map.tryFind keysWorldId raid1Start.ParishModifiers.ActiveLeveragePickups)

    let mutable cur = raid1Start
    cur <- (Interop.Step cur 0.05f [| PlayerCommandDto.Interact("soldier-1", NodeId.value cipherWorldId) |] emptySensors).State
    for _ in 1 .. 40 do
        cur <- (Interop.Step cur 0.1f Array.empty emptySensors).State
    Assert.Empty(cur.LootNodes.[cipherWorldId].Contents)

    cur <- stageSoldierAt posB 0 0 cur
    cur <- (Interop.Step cur 0.05f [| PlayerCommandDto.Interact("soldier-1", NodeId.value keysWorldId) |] emptySensors).State
    for _ in 1 .. 40 do
        cur <- (Interop.Step cur 0.1f Array.empty emptySensors).State
    Assert.Empty(cur.LootNodes.[keysWorldId].Contents)

    let extractedA = { cur with HasSortieActivity = true; Outcome = Victory(allLivingSoldierIds cur, []) }
    let op1 = Operation.resolveRaid op0 extractedA
    let graph1 = op1.Parish.Value.SabotageGraph

    Assert.Equal(SabotageNodeStatus.Prepared, graph1.Nodes.[SabotageNodeId "access-cipher-book"].Status)
    Assert.Equal(SabotageNodeStatus.Prepared, graph1.Nodes.[SabotageNodeId "access-sentry-keys"].Status)
    Assert.Equal(SabotageNodeStatus.Prepared, graph1.Nodes.[SabotageGraph.CovertVectorNodeId].Status)
    Assert.True(SabotageGraph.isHeadworksVulnerable graph1)

    let raid2 = Operation.beginRaidWithMap op1 mapDefA
    Assert.True(raid2.ParishModifiers.IsHeadworksVulnerable)
    Assert.Contains(SabotageGraph.CovertVectorNodeId, raid2.ParishModifiers.OpenVectorIds)

    // Part B: Sabotaging bound systemic fixtures opens vec-heavy-breach
    let opSys0 = Operation.createNewParishWithSeed 202u
    let sysGraph0 = opSys0.Parish.Value.SabotageGraph
    let commsWorldId = sysGraph0.Nodes.[SabotageNodeId "sys-heavy-comms"].WorldNodeId.Value
    let fuelWorldId = sysGraph0.Nodes.[SabotageNodeId "sys-heavy-fuel"].WorldNodeId.Value
    let commsPos = Vec3.create -10.0f 0.0f -20.0f
    let fuelPos = Vec3.create -14.0f 0.0f -20.0f

    let sysFixtures =
        Map.ofList
            [ commsWorldId,
              { Id = commsWorldId
                Kind = TacticalFixtureKind.ExteriorPe8Target
                Position = commsPos
                Label = "Relay Mast"
                State = TacticalFixtureState.Intact }
              fuelWorldId,
              { Id = fuelWorldId
                Kind = TacticalFixtureKind.InteriorThermiteTarget
                Position = fuelPos
                Label = "Fuel Depot"
                State = TacticalFixtureState.Intact } ]

    let sysMapDef = buildParishTestMapDef Map.empty sysFixtures
    let mutable sysRaid =
        Operation.beginRaidWithMap opSys0 sysMapDef
        |> stageSoldierAt (Vec3.add commsPos (Vec3.create 0.0f 0.0f 1.2f)) 1 1

    sysRaid <- (Interop.Step sysRaid 0.05f [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", commsPos) |] emptySensors).State
    sysRaid <- stageSoldierAt (Vec3.add fuelPos (Vec3.create 0.0f 0.0f 1.2f)) 0 1 sysRaid
    sysRaid <- (Interop.Step sysRaid 0.05f [| PlayerCommandDto.UseKitItemAt("soldier-1", "thermite", fuelPos) |] emptySensors).State

    let sysExtracted = { sysRaid with HasSortieActivity = true; Outcome = Victory(allLivingSoldierIds sysRaid, []) }
    let opSys1 = Operation.resolveRaid opSys0 sysExtracted
    let sysGraph1 = opSys1.Parish.Value.SabotageGraph

    Assert.Equal(SabotageNodeStatus.Prepared, sysGraph1.Nodes.[SabotageNodeId "sys-heavy-comms"].Status)
    Assert.Equal(SabotageNodeStatus.Prepared, sysGraph1.Nodes.[SabotageNodeId "sys-heavy-fuel"].Status)
    Assert.Equal(SabotageNodeStatus.Prepared, sysGraph1.Nodes.[SabotageGraph.HeavyVectorNodeId].Status)
    Assert.True(SabotageGraph.isHeadworksVulnerable sysGraph1)

[<Fact>]
let ``Vulnerable_Headworks_destruction_and_living_extraction_wins_parish_while_zero_reserve_alone_does_not`` () =
    let baseOp = Operation.createNewParishWithSeed 303u
    let hqId = NodeId "russian_garrison_poi:garrison-hq-dump"
    let hqPos = Vec3.create 4.0f 0.0f -62.0f
    let hqFixtureMap =
        Map.ofList
            [ hqId,
              { Id = hqId
                Kind = TacticalFixtureKind.ExteriorPe8Target
                Position = hqPos
                Label = "Bunker Headworks"
                State = TacticalFixtureState.Intact } ]
    let mapDef = buildParishTestMapDef Map.empty hqFixtureMap

    // 1. Zero GarrisonReserve with intact Headworks stays OperationActive (within 7 nights)
    let opZero = { baseOp with Parish = Some { baseOp.Parish.Value with GarrisonReserve = 4 } }
    let raidZero = Operation.beginRaidWithMap opZero mapDef
    let allPatrolKilled = raidZero.Patrol |> Map.map (fun _ m -> { m with Hp = 0 })
    let opAfterZero =
        Operation.resolveRaid
            opZero
            { raidZero with
                HasSortieActivity = true
                Patrol = allPatrolKilled
                Outcome = Victory(allLivingSoldierIds raidZero, []) }
    Assert.Equal(0, opAfterZero.Parish.Value.GarrisonReserve)
    Assert.Equal(OperationOutcome.OperationActive, opAfterZero.Outcome)

    // 2. Open HeavyVector -> IsHeadworksVulnerable = true -> destroy Headworks in-raid & extract -> OperationVictory
    let heavyCommsId = baseOp.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-comms"].WorldNodeId.Value
    let heavyFuelId = baseOp.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-fuel"].WorldNodeId.Value
    let unlockedGraph =
        SabotageGraph.applyRaidOutcome Set.empty (Set.ofList [ heavyCommsId; heavyFuelId ]) false baseOp.Parish.Value.SabotageGraph
    Assert.True(SabotageGraph.isHeadworksVulnerable unlockedGraph)

    let opUnlocked = { baseOp with Parish = Some { baseOp.Parish.Value with SabotageGraph = unlockedGraph } }
    let mutable raidBlast =
        Operation.beginRaidWithMap opUnlocked mapDef
        |> stageSoldierAt (Vec3.add hqPos (Vec3.create 0.0f 0.0f 1.2f)) 1 0

    Assert.True(raidBlast.ParishModifiers.IsHeadworksVulnerable)
    raidBlast <- (Interop.Step raidBlast 0.05f [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", hqPos) |] emptySensors).State
    for _ in 1 .. 610 do
        raidBlast <- (Interop.Step raidBlast 0.1f Array.empty emptySensors).State
    Assert.Equal(TacticalFixtureState.DestroyedBlast, raidBlast.TacticalFixtures.[hqId].State)

    let opWonBlast =
        Operation.resolveRaid
            opUnlocked
            { raidBlast with
                HasSortieActivity = true
                Outcome = Victory(allLivingSoldierIds raidBlast, []) }
    Assert.Equal(OperationOutcome.OperationVictory, opWonBlast.Outcome)
    Assert.True(SabotageGraph.isCrownJewelPrepared opWonBlast.Parish.Value.SabotageGraph)

    // 3. Off-map DelayArmed PE8 on vulnerable Headworks + living extraction -> OperationVictory
    let mutable raidOffMap =
        Operation.beginRaidWithMap opUnlocked mapDef
        |> stageSoldierAt (Vec3.add hqPos (Vec3.create 0.0f 0.0f 1.2f)) 1 0
    raidOffMap <- (Interop.Step raidOffMap 0.05f [| PlayerCommandDto.UseKitItemAt("soldier-1", "pe8", hqPos) |] emptySensors).State
    match raidOffMap.TacticalFixtures.[hqId].State with
    | TacticalFixtureState.DelayArmed _ -> ()
    | other -> Assert.Fail($"Expected DelayArmed on Headworks, got {other}")

    let opWonOffMap =
        Operation.resolveRaid
            opUnlocked
            { raidOffMap with
                HasSortieActivity = true
                Outcome = Victory(allLivingSoldierIds raidOffMap, []) }
    Assert.Equal(OperationOutcome.OperationVictory, opWonOffMap.Outcome)

    // 4. Full squad wipe -> OperationDefeat even when Headworks was blasted
    let opDefeated =
        Operation.resolveRaid
            opUnlocked
            { raidBlast with
                HasSortieActivity = true
                Soldiers = raidBlast.Soldiers |> Map.map (fun _ s -> { s with Hp = 0 })
                Outcome = Defeat }
    Assert.Equal(OperationOutcome.OperationDefeat, opDefeated.Outcome)
