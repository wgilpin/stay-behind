module StayBehind.Core.Tests.ParishCampaignVerificationTests

open System
open StayBehind.Core
open Xunit

let private seeds = [| 101u; 202u; 303u; 404u; 505u |]
let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)
let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

let private livingIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

let private findPoi (blueprint: ParishBlueprint) (poiId: string) : PlacedPoiSpec =
    (blueprint.RussianGarrison :: blueprint.Pois)
    |> List.find (fun p -> p.InstanceId = poiId)

let private buildCampaignMapDef
    (op: OperationState)
    (extraFixtures: TacticalFixture list)
    (spawns: PatrolSpawnConfig list)
    : RaidMapDefinition =
    let parish = op.Parish.Value
    let bp = parish.Blueprint
    let obCenter = bp.WoodlandOb.Origin
    let farmPoi = findPoi bp ParishIds.FarmsteadPoiInstanceId
    let relayPoi = findPoi bp ParishIds.RoadsideRelayPoiInstanceId
    let garrisonPoi = bp.RussianGarrison

    let baseFixtures =
        [ Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "breach-farm-wire"))
              TacticalFixtureKind.WireFenceBreach
              (Vec3.add farmPoi.Origin (v -6.0f 0.0f))
              "Farm Wire"
          Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "farm-vehicle"))
              TacticalFixtureKind.ExteriorPe8Target
              (Vec3.add farmPoi.Origin (v 4.0f 2.0f))
              "Farm Vehicle"
          Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId "breach-relay-wire"))
              TacticalFixtureKind.WireFenceBreach
              (Vec3.add relayPoi.Origin (v -6.0f 0.0f))
              "Relay Wire"
          Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId Sabotage.RelayMastPe8FixtureId))
              TacticalFixtureKind.ExteriorPe8Target
              (Vec3.add relayPoi.Origin (v 4.0f -2.0f))
              "Relay Mast"
          Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId Sabotage.RelayRackThermiteFixtureId))
              TacticalFixtureKind.InteriorThermiteTarget
              (Vec3.add relayPoi.Origin (v 0.0f 3.0f))
              "Relay Rack"
          Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId "relay-generator"))
              TacticalFixtureKind.InteriorThermiteTarget
              (Vec3.add relayPoi.Origin (v 3.0f 3.0f))
              "Relay Generator"
          Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId garrisonPoi.InstanceId (NodeId "garrison-fuel-depot"))
              TacticalFixtureKind.InteriorThermiteTarget
              (Vec3.add garrisonPoi.Origin (v -8.0f -2.0f))
              "Garrison Fuel Depot"
          Sabotage.createInitialFixture
              (ParishIds.namespaceNodeId garrisonPoi.InstanceId (NodeId "garrison-hq-dump"))
              TacticalFixtureKind.ExteriorPe8Target
              (Vec3.add garrisonPoi.Origin (v 8.0f -2.0f))
              "Bunker Headworks" ]

    let fixtureMap =
        (baseFixtures @ extraFixtures)
        |> List.map (fun f -> f.Id, f)
        |> Map.ofList

    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = bp.Bounds
      BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.add obCenter (v 1.5f 0.0f) }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.add obCenter (v -1.5f 0.0f) }
          { Id = ActorId "soldier-4"; SpawnPosition = Vec3.add obCenter (v 0.0f -1.5f) } ]
      BivouacPatrolSpawns = spawns
      SweepPatrolSpawns = spawns
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ garrisonPoi.Origin ]
      GarrisonQrfAnchor = Some garrisonPoi.Origin
      RetreatExits = [ v 88.0f 0.0f ]
      LootAnchors = parish.PersistentContainers |> Map.map (fun _ n -> n.Position)
      CommsRelayAnchor = None
      TacticalFixtures = fixtureMap }

let private defaultSectorSpawns (bp: ParishBlueprint) : PatrolSpawnConfig list =
    let farmPoi = findPoi bp ParishIds.FarmsteadPoiInstanceId
    let relayPoi = findPoi bp ParishIds.RoadsideRelayPoiInstanceId
    let garrisonPoi = bp.RussianGarrison
    let mkSpawn (poi: PlacedPoiSpec) idx dx dz =
        let pos = Vec3.add poi.Origin (v dx dz)
        { Id = ActorId $"{poi.InstanceId}:patrol-{idx}"
          SpawnPosition = pos
          Waypoints = [ pos ] }
    [ mkSpawn farmPoi 1 -5.0f 5.0f
      mkSpawn farmPoi 2 5.0f 5.0f
      mkSpawn farmPoi 3 0.0f -6.0f
      mkSpawn relayPoi 1 -5.0f 5.0f
      mkSpawn relayPoi 2 5.0f 5.0f
      mkSpawn relayPoi 3 0.0f -6.0f
      mkSpawn garrisonPoi 1 -6.0f -8.0f
      mkSpawn garrisonPoi 2 0.0f -8.0f
      mkSpawn garrisonPoi 3 6.0f -8.0f
      mkSpawn garrisonPoi 4 0.0f 8.0f ]

let private moveSoldierAndLoadout
    (actorId: string)
    (pos: Vec3)
    (pe8: int)
    (thermite: int)
    (state: SimulationState)
    : SimulationState =
    { state with
        Soldiers =
            state.Soldiers
            |> Map.change (ActorId actorId) (Option.map (fun s ->
                { s with
                    Position = pos
                    Loadout =
                        { s.Loadout with
                            DelayPe8Charges = pe8
                            ThermiteCharges = thermite } })) }

let private collectLootNode (actorId: string) (worldId: NodeId) (state: SimulationState) : SimulationState =
    let targetPos = state.LootNodes.[worldId].Position
    let mutable cur =
        { state with
            Soldiers =
                state.Soldiers
                |> Map.change (ActorId actorId) (Option.map (fun s -> { s with Position = targetPos })) }
    cur <- (Interop.Step cur 0.05f [| PlayerCommandDto.Interact(actorId, NodeId.value worldId) |] emptySensors).State
    for _ in 1 .. 40 do
        if not (List.isEmpty cur.LootNodes.[worldId].Contents) then
            cur <- (Interop.Step cur 0.1f Array.empty emptySensors).State
    Assert.Empty(cur.LootNodes.[worldId].Contents)
    cur

let private sabotageFixture
    (actorId: string)
    (fixtureId: NodeId)
    (waitUntilWrecked: bool)
    (state: SimulationState)
    : SimulationState =
    let fixture = state.TacticalFixtures.[fixtureId]
    let isThermite = fixture.Kind = TacticalFixtureKind.InteriorThermiteTarget
    let kitKey = if isThermite then "thermite" else "pe8"
    let staged =
        moveSoldierAndLoadout actorId (Vec3.add fixture.Position (v 0.0f 1.0f)) (if isThermite then 0 else 1) (if isThermite then 1 else 0) state
    let mutable cur =
        (Interop.Step staged 0.05f [| PlayerCommandDto.UseKitItemAt(actorId, kitKey, fixture.Position) |] emptySensors).State
    if waitUntilWrecked then
        for _ in 1 .. 75 do
            let fState = cur.TacticalFixtures.[fixtureId].State
            if fState <> TacticalFixtureState.DestroyedBlast && fState <> TacticalFixtureState.DestroyedSilent then
                cur <- (Interop.Step cur 1.0f Array.empty emptySensors).State
        let finalState = cur.TacticalFixtures.[fixtureId].State
        Assert.True(
            finalState = TacticalFixtureState.DestroyedBlast || finalState = TacticalFixtureState.DestroyedSilent,
            $"Expected fixture {NodeId.value fixtureId} wrecked, actual {finalState}")
    cur

let private extractSquadAtOb (obCenter: Vec3) (state: SimulationState) : SimulationState =
    let atOb =
        { state with
            Soldiers =
                state.Soldiers
                |> Map.map (fun _ s -> if s.Hp > 0 then { s with Position = obCenter } else s) }
    let stepped = Interop.Step atOb 0.25f [| PlayerCommandDto.ExtractSquad() |] emptySensors
    Assert.Equal(MissionOutcomeKind.Victory, stepped.Snapshot.Outcome)
    stepped.State

let private runStealthAndPrepVictoryForSeed (seed: uint32) =
    let op0 = Operation.createNewParishWithSeed seed
    let parish0 = op0.Parish.Value
    let bp = parish0.Blueprint
    let obCenter = bp.WoodlandOb.Origin
    let farmPoi = findPoi bp ParishIds.FarmsteadPoiInstanceId
    let relayPoi = findPoi bp ParishIds.RoadsideRelayPoiInstanceId
    let garrisonPoi = bp.RussianGarrison

    let spawns = defaultSectorSpawns bp
    let mapDef = buildCampaignMapDef op0 [] spawns

    let headworksId = ParishIds.namespaceNodeId garrisonPoi.InstanceId (NodeId "garrison-hq-dump")
    let headworksPos = mapDef.TacticalFixtures.[headworksId].Position
    let farmWireId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "breach-farm-wire")
    let farmWirePos = mapDef.TacticalFixtures.[farmWireId].Position

    let graph0 = parish0.SabotageGraph
    let cipherClueWorldId = graph0.Nodes.[SabotageNodeId "intel-cipher-clue"].WorldNodeId.Value
    let feederBlueWorldId = graph0.Nodes.[SabotageNodeId "intel-feeder-blueprint"].WorldNodeId.Value
    let cipherBookWorldId = graph0.Nodes.[SabotageNodeId "access-cipher-book"].WorldNodeId.Value
    let sentryKeysWorldId = graph0.Nodes.[SabotageNodeId "access-sentry-keys"].WorldNodeId.Value
    let feederWorldId = graph0.Nodes.[SabotageNodeId "sys-feeder-power"].WorldNodeId.Value
    let feederPos = mapDef.TacticalFixtures.[feederWorldId].Position
    let motorFuelWorldId = graph0.Nodes.[SabotageNodeId "sys-motor-fuel"].WorldNodeId.Value

    // Night 1: Headworks gate blocks PE8 without consuming charge; collect stealth intel/access and stage dormant prep at farmstead_poi
    let raid1Start = Operation.beginRaidWithMap op0 mapDef
    Assert.False(raid1Start.ParishModifiers.IsHeadworksVulnerable)

    let blockedStep =
        Interop.Step
            (moveSoldierAndLoadout "soldier-3" (Vec3.add headworksPos (v 0.0f 1.0f)) 1 1 raid1Start)
            0.05f
            [| PlayerCommandDto.UseKitItemAt("soldier-3", "pe8", headworksPos) |]
            emptySensors
    Assert.Equal(TacticalFixtureState.Intact, blockedStep.State.TacticalFixtures.[headworksId].State)
    Assert.Equal(1, blockedStep.State.Soldiers.[ActorId "soldier-3"].Loadout.DelayPe8Charges)
    Assert.Contains(blockedStep.Events, fun e -> e.Kind = SimEventKind.HeadworksGateBlocked)

    let mutable cur1 =
        blockedStep.State
        |> collectLootNode "soldier-1" cipherClueWorldId
        |> collectLootNode "soldier-1" feederBlueWorldId
        |> collectLootNode "soldier-2" cipherBookWorldId
        |> collectLootNode "soldier-2" sentryKeysWorldId

    // Stage quiet breach + forward Bergen cache at farmstead_poi, and dormant thermite at roadside_relay_poi
    cur1 <-
        { cur1 with
            Soldiers =
                cur1.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with Position = farmWirePos })) }
    cur1 <- (Interop.Step cur1 0.05f [| PlayerCommandDto.Interact("soldier-1", NodeId.value farmWireId) |] emptySensors).State
    for _ in 1 .. 35 do
        if cur1.TacticalFixtures.[farmWireId].State <> TacticalFixtureState.Open then
            cur1 <- (Interop.Step cur1 0.1f Array.empty emptySensors).State
    Assert.Equal(TacticalFixtureState.Open, cur1.TacticalFixtures.[farmWireId].State)

    cur1 <-
        { cur1 with
            Soldiers =
                cur1.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Position = farmPoi.Origin
                        CarryingBergen = true
                        CarriedBergenLoot = [ { Kind = SupplyKind.Ammo556; Quantity = 6 } ] })) }
    cur1 <- (Interop.Step cur1 0.05f [| PlayerCommandDto.CacheBergens("soldier-2") |] emptySensors).State

    cur1 <- moveSoldierAndLoadout "soldier-3" (Vec3.add feederPos (v 0.0f 1.0f)) 0 1 cur1
    cur1 <- (Interop.Step cur1 0.05f [| PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_thermite", feederPos) |] emptySensors).State
    Assert.Equal(TacticalFixtureState.DormantThermite, cur1.TacticalFixtures.[feederWorldId].State)

    let extracted1 = extractSquadAtOb obCenter cur1
    let op1 = Operation.resolveRaid op0 extracted1
    Assert.Equal(OperationOutcome.OperationActive, op1.Outcome)

    // Advance cleanly overnight -> Night 2; dormant prep survives and VHF lure is unlocked
    let opNight2 = Operation.stepHideoutColdRest op1
    Assert.Equal(2, opNight2.Day)
    Assert.Equal(OperationOutcome.OperationActive, opNight2.Outcome)
    let p2 = opNight2.Parish.Value
    Assert.True(p2.SabotageGraph.DormantPrepByPoi.ContainsKey(farmPoi.InstanceId))
    Assert.True(p2.SabotageGraph.DormantPrepByPoi.ContainsKey(relayPoi.InstanceId))
    Assert.True(p2.SabotageGraph.VhfLureAvailable)

    // Night 2: Hydrate dormant prep, trigger systemic feeder power + fuel couplings
    let raid2Start = Operation.beginRaidWithMap opNight2 mapDef
    Assert.Equal(TacticalFixtureState.Open, raid2Start.TacticalFixtures.[farmWireId].State)
    Assert.Equal(TacticalFixtureState.DormantThermite, raid2Start.TacticalFixtures.[feederWorldId].State)
    Assert.True(raid2Start.ParishModifiers.IsHeadworksVulnerable)
    Assert.Contains(SabotageGraph.CovertVectorNodeId, raid2Start.ParishModifiers.OpenVectorIds)

    let mutable cur2 =
        let mutable s = (Interop.Step raid2Start 0.05f [| PlayerCommandDto.UseKitItem("soldier-1", "detonate_dormant") |] emptySensors).State
        for _ in 1 .. 25 do
            if s.TacticalFixtures.[feederWorldId].State <> TacticalFixtureState.DestroyedSilent then
                s <- (Interop.Step s 0.5f Array.empty emptySensors).State
        Assert.Equal(TacticalFixtureState.DestroyedSilent, s.TacticalFixtures.[feederWorldId].State)
        s

    cur2 <- sabotageFixture "soldier-4" motorFuelWorldId true cur2
    let extracted2 = extractSquadAtOb obCenter cur2
    let op2 = Operation.resolveRaid opNight2 extracted2
    let graph2 = op2.Parish.Value.SabotageGraph
    Assert.Contains(SystemicCouplingKind.FeederPowerCut, graph2.ActiveCouplings)
    Assert.Contains(SystemicCouplingKind.FuelLineDisrupted, graph2.ActiveCouplings)
    Assert.Contains(SystemicCouplingKind.DieselLouvresOpen, graph2.ActiveCouplings)
    Assert.Equal(SabotageNodeStatus.Prepared, graph2.Nodes.[SabotageGraph.CovertVectorNodeId].Status)
    Assert.Equal(SabotageNodeStatus.Prepared, graph2.Nodes.[SabotageGraph.SystemicVectorNodeId].Status)

    // Advance to Night 3 and arm VHF QRF Lure for climax raid
    let opNight3 = Operation.stepHideoutColdRest op2
    let baseQrf = Operation.expectedQrfSeconds opNight3
    let opArmed = Interop.SetVhfLureArmed opNight3 true
    Assert.True(opArmed.Parish.Value.SabotageGraph.VhfLureArmedForNextSortie)
    Assert.Equal(baseQrf + int ParishGarrison.VhfLureQrfDelaySeconds, Operation.expectedQrfSeconds opArmed)

    let raid3Start = Operation.beginRaidWithMap opArmed mapDef
    Assert.True(raid3Start.ParishModifiers.VhfLureActiveTonight)
    Assert.True(raid3Start.ParishModifiers.IsHeadworksVulnerable)

    let countGarrison (r: SimulationState) =
        r.Patrol
        |> Map.keys
        |> Seq.filter (fun id -> ParishIds.tryInstancePrefix (ActorId.value id) = Some ParishIds.RussianGarrisonPoiInstanceId)
        |> Seq.length

    Assert.Equal(2, countGarrison raid3Start)
    Assert.True(ParishGarrison.qrfMusterBaseSeconds raid3Start >= ParishIds.ParishBaseQrfSeconds + ParishGarrison.VhfLureQrfDelaySeconds)

    let cur3 = sabotageFixture "soldier-3" headworksId true raid3Start
    let extracted3 = extractSquadAtOb obCenter cur3
    let opVictory = Operation.resolveRaid opArmed extracted3
    Assert.Equal(OperationOutcome.OperationVictory, opVictory.Outcome)
    Assert.True(opVictory.Day <= 7, $"Seed {seed} exceeded 7 nights: Day={opVictory.Day}")
    Assert.True(SabotageGraph.isCrownJewelPrepared opVictory.Parish.Value.SabotageGraph)

let private runHardeningAndBurnPivotVictoryForSeed (seed: uint32) =
    let op0 = Operation.createNewParishWithSeed seed
    let parish0 = op0.Parish.Value
    let bp = parish0.Blueprint
    let obCenter = bp.WoodlandOb.Origin
    let graph0 = parish0.SabotageGraph

    let stealthPoiId = graph0.Nodes.[SabotageNodeId "access-cipher-book"].PoiInstanceId.Value
    let stealthPoi = findPoi bp stealthPoiId
    let stealthWireId = ParishIds.namespaceNodeId stealthPoiId (NodeId "breach-stealth-wire")
    let stealthWireFixture =
        Sabotage.createInitialFixture
            stealthWireId
            TacticalFixtureKind.WireFenceBreach
            (Vec3.add stealthPoi.Origin (v -4.0f 0.0f))
            "Stealth POI Wire"

    let stealthSentryId = ActorId $"{stealthPoiId}:patrol-1"
    let baseSpawns =
        { Id = stealthSentryId
          SpawnPosition = Vec3.add stealthPoi.Origin (v 6.0f 0.0f)
          Waypoints = [ Vec3.add stealthPoi.Origin (v 6.0f 0.0f) ] }
        :: (defaultSectorSpawns bp |> List.filter (fun s -> s.Id <> stealthSentryId) |> List.truncate 8)

    let mapDef = buildCampaignMapDef op0 [ stealthWireFixture ] baseSpawns
    let heavyCommsWorldId = graph0.Nodes.[SabotageNodeId "sys-heavy-comms"].WorldNodeId.Value
    let heavyFuelWorldId = graph0.Nodes.[SabotageNodeId "sys-heavy-fuel"].WorldNodeId.Value
    let headworksId = ParishIds.namespaceNodeId bp.RussianGarrison.InstanceId (NodeId "garrison-hq-dump")

    // Night 1: Stage dormant breach at stealthPoiId AND suffer an alert there -> dormant swept, hardening -> Level 1
    let raid1 = Operation.beginRaidWithMap op0 mapDef
    let alerted1 =
        { raid1 with
            HasSortieActivity = true
            TacticalFixtures =
                Map.add stealthWireId { raid1.TacticalFixtures.[stealthWireId] with State = TacticalFixtureState.Open } raid1.TacticalFixtures
            Patrol = Map.change stealthSentryId (Option.map (fun m -> { m with Hp = 0 })) raid1.Patrol
            QrfWaveState = Countdown 15.0f
            QrfRemainingSeconds = Some 15.0f
            QrfDispatchOrigin = Some stealthPoi.Origin
            Outcome = Victory(livingIds raid1, []) }
    let op1 = Operation.resolveRaid op0 alerted1
    let p1 = op1.Parish.Value
    Assert.False(p1.SabotageGraph.DormantPrepByPoi.ContainsKey(stealthPoiId))
    Assert.Equal(TacticalFixtureState.Locked, p1.FixtureStates.[stealthWireId])
    Assert.Equal(1, p1.SectorHardening.[stealthPoiId].HardeningLevel)
    Assert.True(p1.SectorHardening.[stealthPoiId].FloodlightsActive)
    Assert.True(p1.SectorHardening.[stealthPoiId].BuddyPairsEnabled)

    // Night 2: Level 1 floodlights + buddy pairs active; second alert raises hardening -> Level 2 and burns stealth lead
    let opNight2 = Operation.stepHideoutColdRest op1
    let raid2 = Operation.beginRaidWithMap opNight2 mapDef
    Assert.Contains(stealthPoiId, raid2.ParishModifiers.ActiveFloodlightPois)
    Assert.Contains(stealthPoiId, raid2.ParishModifiers.HardenedBuddyPois)
    Assert.True(raid2.Patrol.ContainsKey(ActorId $"{stealthPoiId}:patrol-1-buddy"))

    let alerted2 =
        { raid2 with
            HasSortieActivity = true
            Patrol = Map.change stealthSentryId (Option.map (fun m -> { m with Hp = 0 })) raid2.Patrol
            QrfWaveState = Countdown 15.0f
            QrfRemainingSeconds = Some 15.0f
            QrfDispatchOrigin = Some stealthPoi.Origin
            Outcome = Victory(livingIds raid2, []) }
    let op2 = Operation.resolveRaid opNight2 alerted2
    let p2 = op2.Parish.Value
    Assert.Equal(2, p2.SectorHardening.[stealthPoiId].HardeningLevel)
    Assert.Equal(SabotageNodeStatus.Burned, p2.SabotageGraph.Nodes.[SabotageNodeId "access-cipher-book"].Status)
    Assert.True(SabotageGraph.isGraphSolvable p2.SabotageGraph, $"Seed {seed} must remain solvable after Level 2 burn")

    // Night 3: Pivot to non-burnable fallback vector (vec-heavy-breach)
    let opNight3 = Operation.stepHideoutColdRest op2
    let raid3Start = Operation.beginRaidWithMap opNight3 mapDef
    let cur3 =
        raid3Start
        |> sabotageFixture "soldier-3" heavyCommsWorldId true
        |> sabotageFixture "soldier-4" heavyFuelWorldId true
    let extracted3 = extractSquadAtOb obCenter cur3
    let op3 = Operation.resolveRaid opNight3 extracted3
    let graph3 = op3.Parish.Value.SabotageGraph
    Assert.Equal(SabotageNodeStatus.Prepared, graph3.Nodes.[SabotageGraph.HeavyVectorNodeId].Status)
    Assert.True(SabotageGraph.isHeadworksVulnerable graph3)

    // Night 4: Destroy Bunker Headworks via non-burnable HeavyVectorNodeId -> OperationVictory
    let opNight4 = Operation.stepHideoutColdRest op3
    let raid4Start = Operation.beginRaidWithMap opNight4 mapDef
    Assert.True(raid4Start.ParishModifiers.IsHeadworksVulnerable)
    Assert.Contains(SabotageGraph.HeavyVectorNodeId, raid4Start.ParishModifiers.OpenVectorIds)

    let cur4 = sabotageFixture "soldier-3" headworksId true raid4Start
    let extracted4 = extractSquadAtOb obCenter cur4
    let opVictory = Operation.resolveRaid opNight4 extracted4
    Assert.Equal(OperationOutcome.OperationVictory, opVictory.Outcome)
    Assert.True(opVictory.Day <= 7, $"Seed {seed} pivot victory exceeded 7 nights: Day={opVictory.Day}")

let private runClockExpiryDefeatForSeed (seed: uint32) =
    let mutable op = Operation.createNewParishWithSeed seed
    Assert.Equal(7, op.MaxDays)
    for night in 1 .. 6 do
        op <- Operation.stepHideoutColdRest op
        Assert.Equal(OperationOutcome.OperationActive, op.Outcome)
        Assert.Equal(night + 1, op.Day)
        Assert.Equal(night, op.Parish.Value.SabotageGraph.NightsElapsed)

    op <- Operation.stepHideoutColdRest op
    Assert.Equal(7, op.Parish.Value.SabotageGraph.NightsElapsed)
    Assert.Equal(OperationOutcome.OperationDefeat, op.Outcome)

[<Fact>]
let ``Multi_seed_seven_night_campaigns_prove_stealth_victory_hardening_pivot_victory_and_clock_defeat`` () =
    for seed in seeds do
        runStealthAndPrepVictoryForSeed seed
        runHardeningAndBurnPivotVictoryForSeed seed
        runClockExpiryDefeatForSeed seed
