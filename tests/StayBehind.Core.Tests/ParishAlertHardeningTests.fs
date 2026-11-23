module StayBehind.Core.Tests.ParishAlertHardeningTests

open System
open StayBehind.Core
open Xunit

let private mkTestMapDef (fixtures: Map<NodeId, TacticalFixture>) (lootAnchors: Map<NodeId, Vec3>) : RaidMapDefinition =
    let obCenter = Vec3.create 0.0f 0.0f 90.0f
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
    let spawns =
        [ { Id = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1"
            SpawnPosition = Vec3.create -30.0f 0.0f 0.0f
            Waypoints = [ Vec3.create -30.0f 0.0f 0.0f ] }
          { Id = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-2"
            SpawnPosition = Vec3.create -28.0f 0.0f 0.0f
            Waypoints = [ Vec3.create -28.0f 0.0f 0.0f ] }
          { Id = ActorId $"{ParishIds.RoadsideRelayPoiInstanceId}:patrol-1"
            SpawnPosition = Vec3.create 30.0f 0.0f 0.0f
            Waypoints = [ Vec3.create 30.0f 0.0f 0.0f ] }
          { Id = ActorId $"{ParishIds.RoadsideRelayPoiInstanceId}:patrol-2"
            SpawnPosition = Vec3.create 32.0f 0.0f 0.0f
            Waypoints = [ Vec3.create 32.0f 0.0f 0.0f ] }
          { Id = ActorId $"{ParishIds.RussianGarrisonPoiInstanceId}:patrol-1"
            SpawnPosition = Vec3.create 0.0f 0.0f -50.0f
            Waypoints = [ Vec3.create 0.0f 0.0f -50.0f ] } ]
    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = ParishGenerator.ParishBounds
      BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 1.5f 0.0f 90.0f }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.create -1.5f 0.0f 90.0f }
          { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create 0.0f 0.0f 88.5f } ]
      BivouacPatrolSpawns = spawns
      SweepPatrolSpawns = spawns
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ garrisonAnchor ]
      GarrisonQrfAnchor = Some garrisonAnchor
      RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
      LootAnchors = lootAnchors
      CommsRelayAnchor = None
      TacticalFixtures = fixtures }

let private livingIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

[<Fact>]
let ``Per_POI_incidents_escalate_SectorHardening_while_clean_and_scrubbed_sorties_leave_hardening_unchanged`` () =
    let mastId = NodeId $"{ParishIds.RoadsideRelayPoiInstanceId}:relay-mast-pe8"
    let mastFixture =
        { Id = mastId
          Kind = TacticalFixtureKind.ExteriorPe8Target
          Position = Vec3.create 31.0f 0.0f -4.0f
          Label = "Relay Mast"
          State = TacticalFixtureState.Intact }
    let mapDef = mkTestMapDef (Map.ofList [ mastId, mastFixture ]) Map.empty

    let op0 = Operation.createNewParishWithSeed 101u
    Assert.True(Map.isEmpty op0.Parish.Value.SectorHardening)

    // 1. Untouched scrub leaves SectorHardening unchanged
    let raidScrub = Operation.beginRaidWithMap op0 mapDef
    let opAfterScrub =
        Operation.resolveRaid
            op0
            { raidScrub with
                HasSortieActivity = false
                IsSortieScrubbed = true
                Outcome = Victory(livingIds raidScrub, []) }
    Assert.True(Map.isEmpty opAfterScrub.Parish.Value.SectorHardening)

    // 2. Clean zero-incident sortie leaves SectorHardening unchanged
    let raidClean = Operation.beginRaidWithMap opAfterScrub mapDef
    let opAfterClean =
        Operation.resolveRaid
            opAfterScrub
            { raidClean with
                HasSortieActivity = true
                Outcome = Victory(livingIds raidClean, []) }
    Assert.True(Map.isEmpty opAfterClean.Parish.Value.SectorHardening)

    // 3. Sortie 1: kill a non-QRF sentry at farmstead_poi AND arm/blast mast at roadside_relay_poi -> both harden 0 -> 1
    let raid1 = Operation.beginRaidWithMap opAfterClean mapDef
    let patrolAfterFarmKill =
        raid1.Patrol
        |> Map.change (ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1") (Option.map (fun m -> { m with Hp = 0 }))
    let fixturesWithBlast =
        raid1.TacticalFixtures
        |> Map.change mastId (Option.map (fun f -> { f with State = TacticalFixtureState.DelayArmed 20.0f }))
    let op1 =
        Operation.resolveRaid
            opAfterClean
            { raid1 with
                HasSortieActivity = true
                Patrol = patrolAfterFarmKill
                TacticalFixtures = fixturesWithBlast
                Outcome = Victory(livingIds raid1, []) }

    let farmH1 = op1.Parish.Value.SectorHardening.[ParishIds.FarmsteadPoiInstanceId]
    Assert.Equal(1, farmH1.HardeningLevel)
    Assert.True(farmH1.BuddyPairsEnabled)
    Assert.True(farmH1.FloodlightsActive)
    Assert.Equal(Some opAfterClean.Day, farmH1.LastIncidentNight)

    let relayH1 = op1.Parish.Value.SectorHardening.[ParishIds.RoadsideRelayPoiInstanceId]
    Assert.Equal(1, relayH1.HardeningLevel)
    Assert.True(relayH1.BuddyPairsEnabled)
    Assert.True(relayH1.FloodlightsActive)
    Assert.Equal(Some opAfterClean.Day, relayH1.LastIncidentNight)
    Assert.False(Map.containsKey ParishIds.RussianGarrisonPoiInstanceId op1.Parish.Value.SectorHardening)

    // 4. Clean zero-incident sortie on Day 2 does NOT re-count already-blasted mast or escalate hardening
    let opDay2 = { op1 with Day = 2 }
    let raidCleanDay2 = Operation.beginRaidWithMap opDay2 mapDef
    let opAfterCleanDay2 =
        Operation.resolveRaid
            opDay2
            { raidCleanDay2 with
                HasSortieActivity = true
                Outcome = Victory(livingIds raidCleanDay2, []) }
    Assert.Equal(1, opAfterCleanDay2.Parish.Value.SectorHardening.[ParishIds.FarmsteadPoiInstanceId].HardeningLevel)
    Assert.Equal(1, opAfterCleanDay2.Parish.Value.SectorHardening.[ParishIds.RoadsideRelayPoiInstanceId].HardeningLevel)

    // 5. Sortie 2 on Day 2: QRF triggers at farmstead_poi (without kills/blasts) -> farmstead_poi increments 1 -> 2, roadside_relay_poi stays 1
    let raidQrf = Operation.beginRaidWithMap opAfterCleanDay2 mapDef
    let op2 =
        Operation.resolveRaid
            opAfterCleanDay2
            { raidQrf with
                HasSortieActivity = true
                QrfWaveState = Countdown 15.0f
                QrfRemainingSeconds = Some 15.0f
                QrfDispatchOrigin = Some(Vec3.create -30.0f 0.0f 0.0f)
                Outcome = Victory(livingIds raidQrf, []) }
    let farmH2 = op2.Parish.Value.SectorHardening.[ParishIds.FarmsteadPoiInstanceId]
    Assert.Equal(2, farmH2.HardeningLevel)
    Assert.True(farmH2.BuddyPairsEnabled)
    Assert.True(farmH2.FloodlightsActive)
    Assert.Equal(Some 2, farmH2.LastIncidentNight)
    Assert.Equal(1, op2.Parish.Value.SectorHardening.[ParishIds.RoadsideRelayPoiInstanceId].HardeningLevel)

    // 6. Third incident at farmstead_poi stays capped at HardeningLevel = 2
    let opDay3 = { op2 with Day = 3 }
    let raid3 = Operation.beginRaidWithMap opDay3 mapDef
    let op3 =
        Operation.resolveRaid
            opDay3
            { raid3 with
                HasSortieActivity = true
                QrfWaveState = Countdown 15.0f
                QrfRemainingSeconds = Some 15.0f
                QrfDispatchOrigin = Some(Vec3.create -30.0f 0.0f 0.0f)
                Outcome = Victory(livingIds raid3, []) }
    Assert.Equal(2, op3.Parish.Value.SectorHardening.[ParishIds.FarmsteadPoiInstanceId].HardeningLevel)
    Assert.Equal(Some 3, op3.Parish.Value.SectorHardening.[ParishIds.FarmsteadPoiInstanceId].LastIncidentNight)

[<Fact>]
let ``Lockdown_burns_compromised_leads_preserving_solvability_and_sloppy_aborts_stop_free_reserve_drain`` () =
    let op0 = Operation.createNewParishWithSeed 202u
    let graph0 = op0.Parish.Value.SabotageGraph

    let cipherBookNode = graph0.Nodes.[SabotageNodeId "access-cipher-book"]
    let sentryKeysNode = graph0.Nodes.[SabotageNodeId "access-sentry-keys"]
    let feederBlueprintNode = graph0.Nodes.[SabotageNodeId "intel-feeder-blueprint"]
    let heavyIntelNode = graph0.Nodes.[SabotageNodeId "intel-heavy-ordnance"]
    let heavyCommsNode = graph0.Nodes.[SabotageNodeId "sys-heavy-comms"]

    let cipherPoi = cipherBookNode.PoiInstanceId.Value
    let keysPoi = sentryKeysNode.PoiInstanceId.Value
    let feederPoi = feederBlueprintNode.PoiInstanceId.Value
    let heavyIntelPoi = heavyIntelNode.PoiInstanceId.Value
    let heavyCommsPoi = heavyCommsNode.PoiInstanceId.Value

    let targetPois =
        [ cipherPoi; keysPoi; feederPoi; heavyIntelPoi; heavyCommsPoi ]
        |> List.distinct

    let spawns =
        targetPois
        |> List.mapi (fun idx poi ->
            let pos = Vec3.create (float32 (idx - 2) * 15.0f) 0.0f -20.0f
            { Id = ActorId $"{poi}:patrol-1"
              SpawnPosition = pos
              Waypoints = [ pos ] })

    let baseMap = mkTestMapDef Map.empty Map.empty
    let mapDef =
        { baseMap with
            BivouacPatrolSpawns = spawns
            SweepPatrolSpawns = spawns }

    // Pre-prepare access-sentry-keys so we verify already-Prepared burnable nodes do NOT burn
    let opWithPreparedKeys =
        let preppedNodes =
            graph0.Nodes
            |> Map.add sentryKeysNode.Id { sentryKeysNode with Status = SabotageNodeStatus.Prepared }
        { op0 with
            Parish = Some { op0.Parish.Value with SabotageGraph = { graph0 with Nodes = preppedNodes } } }

    // Trigger 2 incident sorties across targetPois (on Day 1 and Day 2) -> all reach HardeningLevel = 2
    let runKillAllSortie (opIn: OperationState) =
        let raid = Operation.beginRaidWithMap opIn mapDef
        let killedAll = raid.Patrol |> Map.map (fun _ m -> { m with Hp = 0 })
        Operation.resolveRaid
            opIn
            { raid with
                HasSortieActivity = true
                Patrol = killedAll
                Outcome = Victory(livingIds raid, []) }

    let op1 = runKillAllSortie opWithPreparedKeys
    let op2 = runKillAllSortie { op1 with Day = 2; Parish = Some { op1.Parish.Value with KilledPatrolIdsTonight = Set.empty; ClearedPoiIdsTonight = Set.empty } }
    let lockedGraph = op2.Parish.Value.SabotageGraph

    // AC-2: Unprepared burnable nodes at HardeningLevel >= 2 are Burned; already-Prepared nodes stay Prepared
    Assert.Equal(2, op2.Parish.Value.SectorHardening.[cipherPoi].HardeningLevel)
    Assert.Equal(SabotageNodeStatus.Burned, lockedGraph.Nodes.[cipherBookNode.Id].Status)
    Assert.Equal(SabotageNodeStatus.Burned, lockedGraph.Nodes.[feederBlueprintNode.Id].Status)
    Assert.Equal(SabotageNodeStatus.Prepared, lockedGraph.Nodes.[sentryKeysNode.Id].Status)

    // AC-2: Downstream burnable HeadworksVector with a burned AND prerequisite cannot open
    let openVecs = SabotageGraph.openVectorIds lockedGraph
    Assert.DoesNotContain(SabotageGraph.CovertVectorNodeId, openVecs)

    // Even if sys-feeder-power and sys-motor-fuel were prepared, burned upstream intel-feeder-blueprint blocks SystemicVectorNodeId
    let feederPowerId = SabotageNodeId "sys-feeder-power"
    let motorFuelId = SabotageNodeId "sys-motor-fuel"
    let graphWithFeederSubsystemsPrepared =
        { lockedGraph with
            Nodes =
                lockedGraph.Nodes
                |> Map.change feederPowerId (Option.map (fun n -> { n with Status = SabotageNodeStatus.Prepared }))
                |> Map.change motorFuelId (Option.map (fun n -> { n with Status = SabotageNodeStatus.Prepared })) }
    Assert.DoesNotContain(SabotageGraph.SystemicVectorNodeId, SabotageGraph.openVectorIds graphWithFeederSubsystemsPrepared)

    // AC-3: Non-burnable fallback nodes never burn at HardeningLevel = 2
    Assert.Equal(2, op2.Parish.Value.SectorHardening.[heavyIntelPoi].HardeningLevel)
    Assert.Equal(2, op2.Parish.Value.SectorHardening.[heavyCommsPoi].HardeningLevel)
    Assert.NotEqual(SabotageNodeStatus.Burned, lockedGraph.Nodes.[heavyIntelNode.Id].Status)
    Assert.NotEqual(SabotageNodeStatus.Burned, lockedGraph.Nodes.[heavyCommsNode.Id].Status)

    // AC-2: Graph solvability invariant always holds
    Assert.True(SabotageGraph.isGraphSolvable lockedGraph)

    // AC-4: Sloppy aborts (RetreatedMapEdge / ScatteredByQrf / Defeat) with alerted POI incidents
    // do not permanently drain GarrisonReserve, while clean living Victory extractions still apply normal fold rules.
    let abortOp0 = Operation.createNewParishWithSeed 777u
    Assert.Equal(28, abortOp0.Parish.Value.GarrisonReserve)
    let abortBaseMap = mkTestMapDef Map.empty Map.empty

    let runAlertedKillAbort (outcomeFactory: SimulationState -> MissionOutcome) =
        let r0 = Operation.beginRaidWithMap abortOp0 abortBaseMap
        let deadFarm =
            r0.Patrol
            |> Map.change (ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1") (Option.map (fun m -> { m with Hp = 0 }))
            |> Map.change (ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-2") (Option.map (fun m -> { m with Hp = 0 }))
        let abortedRaid =
            { r0 with
                HasSortieActivity = true
                Patrol = deadFarm
                QrfWaveState = Countdown 12.0f
                QrfRemainingSeconds = Some 12.0f
                QrfDispatchOrigin = Some(Vec3.create -30.0f 0.0f 0.0f)
                Outcome = outcomeFactory r0 }
        Operation.resolveRaid abortOp0 abortedRaid

    let opRetreat = runAlertedKillAbort (fun r -> RetreatedMapEdge(livingIds r, []))
    Assert.Equal(28, opRetreat.Parish.Value.GarrisonReserve)
    Assert.Equal(1, opRetreat.Parish.Value.SectorHardening.[ParishIds.FarmsteadPoiInstanceId].HardeningLevel)

    let opScatter = runAlertedKillAbort (fun r -> ScatteredByQrf(livingIds r, []))
    Assert.Equal(28, opScatter.Parish.Value.GarrisonReserve)

    let opDefeat = runAlertedKillAbort (fun _ -> Defeat)
    Assert.Equal(28, opDefeat.Parish.Value.GarrisonReserve)

    let opCleanVictory = runAlertedKillAbort (fun r -> Victory(livingIds r, []))
    Assert.Equal(26, opCleanVictory.Parish.Value.GarrisonReserve)


