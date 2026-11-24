module StayBehind.Core.Tests.ParishDormantPrepTests

open System
open StayBehind.Core
open Xunit

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)

let private v (x: float32) (z: float32) = Vec3.create x 0.0f z

let private livingIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

let private mkParishMapDef
    (op: OperationState)
    (fixtures: TacticalFixture list)
    (spawns: PatrolSpawnConfig list)
    : RaidMapDefinition =
    let parish = op.Parish |> Option.get
    let obCenter = parish.Blueprint.WoodlandOb.Origin
    let lootAnchors =
        parish.PersistentContainers
        |> Map.map (fun _ n -> n.Position)
    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = parish.Blueprint.Bounds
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
      QrfEntryAnchors = [ parish.Blueprint.RussianGarrison.Origin ]
      GarrisonQrfAnchor = Some parish.Blueprint.RussianGarrison.Origin
      RetreatExits = [ v 88.0f 0.0f ]
      LootAnchors = lootAnchors
      CommsRelayAnchor = None
      TacticalFixtures = fixtures |> List.map (fun f -> f.Id, f) |> Map.ofList }

[<Fact>]
let ``Dormant_pe8_and_thermite_stage_silently_respect_headworks_gate_and_detonate_on_later_sortie`` () =
    let op0 = Operation.createNewParishWithSeed 101u
    let parish0 = op0.Parish.Value
    let farmPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
    let relayPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId)
    let garrisonPoi = parish0.Blueprint.RussianGarrison

    let farmVehicleId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "farm-vehicle")
    let relayRackId = ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId Sabotage.RelayRackThermiteFixtureId)
    let headworksId = ParishIds.namespaceNodeId garrisonPoi.InstanceId (NodeId "garrison-hq-dump")

    let farmVehiclePos = farmPoi.Origin
    let relayRackPos = relayPoi.Origin
    let headworksPos = garrisonPoi.Origin

    let fixtures =
        [ Sabotage.createInitialFixture farmVehicleId TacticalFixtureKind.ExteriorPe8Target farmVehiclePos "Farm Vehicle"
          Sabotage.createInitialFixture relayRackId TacticalFixtureKind.InteriorThermiteTarget relayRackPos "Relay Rack"
          Sabotage.createInitialFixture headworksId TacticalFixtureKind.ExteriorPe8Target headworksPos "Bunker Headworks" ]

    let mapDef = mkParishMapDef op0 fixtures []
    let raid1 = Operation.beginRaidWithMap op0 mapDef

    // Equip soldier-3 with 1 PE8 + 1 Thermite and position within PlantRangeMeters of each fixture in turn.
    let withSoldier3At pos pe8 thermite (state: SimulationState) : SimulationState =
        { state with
            Soldiers =
                state.Soldiers
                |> Map.change (ActorId "soldier-3") (Option.map (fun (s: SoldierState) ->
                    { s with
                        Position = pos
                        Loadout = { s.Loadout with DelayPe8Charges = pe8; ThermiteCharges = thermite } })) }

    // 1. Locked Headworks blocks dormant_pe8 staging and keeps fixture Intact without consuming charge
    let atLockedHw = withSoldier3At headworksPos 1 1 raid1
    let hwBlocked =
        Interop.Step
            atLockedHw
            0.1f
            [| PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_pe8", headworksPos) |]
            emptySensors
    Assert.Equal(TacticalFixtureState.Intact, hwBlocked.State.TacticalFixtures.[headworksId].State)
    Assert.Equal(1, hwBlocked.State.Soldiers.[ActorId "soldier-3"].Loadout.DelayPe8Charges)
    Assert.Contains(hwBlocked.Events, fun e -> e.Kind = SimEventKind.HeadworksGateBlocked && e.TargetId = NodeId.value headworksId)

    // 2. Stage dormant_pe8 on farm-vehicle and dormant_thermite on relay-rack-thermite
    let atFarm = withSoldier3At farmVehiclePos 1 1 hwBlocked.State
    let stagedPe8 =
        Interop.Step
            atFarm
            0.1f
            [| PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_pe8", farmVehiclePos) |]
            emptySensors
    Assert.Equal(TacticalFixtureState.DormantPe8, stagedPe8.State.TacticalFixtures.[farmVehicleId].State)
    Assert.Equal(0, stagedPe8.State.Soldiers.[ActorId "soldier-3"].Loadout.DelayPe8Charges)
    Assert.Contains(stagedPe8.Events, fun e -> e.Kind = SimEventKind.DormantChargeStaged && e.TargetId = NodeId.value farmVehicleId)
    Assert.DoesNotContain(stagedPe8.Events, fun e -> e.Kind = SimEventKind.Pe8Armed || e.Kind = SimEventKind.QrfTriggered)

    let atRelay =
        { stagedPe8.State with
            Soldiers =
                stagedPe8.State.Soldiers
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Position = relayRackPos })) }
    let stagedThermite =
        Interop.Step
            atRelay
            0.1f
            [| PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_thermite", relayRackPos) |]
            emptySensors
    Assert.Equal(TacticalFixtureState.DormantThermite, stagedThermite.State.TacticalFixtures.[relayRackId].State)
    Assert.Equal(0, stagedThermite.State.Soldiers.[ActorId "soldier-3"].Loadout.ThermiteCharges)
    Assert.Contains(stagedThermite.Events, fun e -> e.Kind = SimEventKind.DormantChargeStaged && e.TargetId = NodeId.value relayRackId)
    Assert.DoesNotContain(stagedThermite.Events, fun e -> e.Kind = SimEventKind.ThermiteStarted || e.Kind = SimEventKind.QrfTriggered)

    // 3. Advancing simulation time leaves dormant charges inert (no fuse tick, no blast, no QRF)
    let afterWait = Interop.Step stagedThermite.State 15.0f Array.empty emptySensors
    Assert.Equal(TacticalFixtureState.DormantPe8, afterWait.State.TacticalFixtures.[farmVehicleId].State)
    Assert.Equal(TacticalFixtureState.DormantThermite, afterWait.State.TacticalFixtures.[relayRackId].State)
    Assert.True(afterWait.State.QrfRemainingSeconds.IsNone)

    // 4. Subsequent sortie hydrates dormant charges; soldier with 0 charges issues detonate_dormant -> DelayArmed & BurningThermite
    let raid2Base =
        { afterWait.State with
            Soldiers =
                afterWait.State.Soldiers
                |> Map.map (fun _ s -> { s with Loadout = { s.Loadout with DelayPe8Charges = 0; ThermiteCharges = 0 } }) }
    let detonated =
        Interop.Step
            raid2Base
            0.0f
            [| PlayerCommandDto.UseKitItem("soldier-1", "detonate_dormant") |]
            emptySensors
    Assert.Equal(TacticalFixtureState.DelayArmed Sabotage.Pe8DelaySeconds, detonated.State.TacticalFixtures.[farmVehicleId].State)
    Assert.Equal(TacticalFixtureState.BurningThermite Sabotage.ThermiteBurnSeconds, detonated.State.TacticalFixtures.[relayRackId].State)
    Assert.Equal(0, detonated.State.Soldiers.[ActorId "soldier-1"].Loadout.DelayPe8Charges)
    Assert.Equal(0, detonated.State.Soldiers.[ActorId "soldier-1"].Loadout.ThermiteCharges)
    Assert.Contains(detonated.Events, fun e -> e.Kind = SimEventKind.Pe8Armed && e.TargetId = NodeId.value farmVehicleId)
    Assert.Contains(detonated.Events, fun e -> e.Kind = SimEventKind.ThermiteStarted && e.TargetId = NodeId.value relayRackId)

    // 5. Headworks fixture: staged when gate opens, blocked from detonate_dormant while gate locked, detonates when gate open
    let unlockedHwRaid =
        { raid1 with
            ParishModifiers = { raid1.ParishModifiers with IsHeadworksVulnerable = true } }
        |> withSoldier3At headworksPos 1 0
    let hwStaged =
        Interop.Step
            unlockedHwRaid
            0.1f
            [| PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_pe8", headworksPos) |]
            emptySensors
    Assert.Equal(TacticalFixtureState.DormantPe8, hwStaged.State.TacticalFixtures.[headworksId].State)

    let lockedOnNextSortie =
        { hwStaged.State with
            ParishModifiers = { hwStaged.State.ParishModifiers with IsHeadworksVulnerable = false } }
    let hwDetonateBlocked =
        Interop.Step
            lockedOnNextSortie
            0.0f
            [| PlayerCommandDto.UseKitItem("soldier-1", "detonate_dormant") |]
            emptySensors
    Assert.Equal(TacticalFixtureState.DormantPe8, hwDetonateBlocked.State.TacticalFixtures.[headworksId].State)
    Assert.Contains(hwDetonateBlocked.Events, fun e -> e.Kind = SimEventKind.HeadworksGateBlocked && e.TargetId = NodeId.value headworksId)

    let openOnNextSortie =
        { hwDetonateBlocked.State with
            ParishModifiers = { hwDetonateBlocked.State.ParishModifiers with IsHeadworksVulnerable = true } }
    let hwDetonated =
        Interop.Step
            openOnNextSortie
            0.0f
            [| PlayerCommandDto.UseKitItemAt("soldier-2", "detonate_dormant", headworksPos) |]
            emptySensors
    Assert.Equal(TacticalFixtureState.DelayArmed Sabotage.Pe8DelaySeconds, hwDetonated.State.TacticalFixtures.[headworksId].State)
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

[<Fact>]
let ``Clean_sortie_preserves_quiet_breaches_forward_caches_and_dormant_charges_overnight`` () =
    let op0 = Operation.createNewParishWithSeed 202u
    let parish0 = op0.Parish.Value
    let farmPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
    let obCenter = parish0.Blueprint.WoodlandOb.Origin

    let wireId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "breach-wire")
    let doorId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "breach-barn-door")
    let farmVehicleId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "farm-vehicle")

    let wirePos = Vec3.add farmPoi.Origin (v -4.0f 2.0f)
    let doorPos = Vec3.add farmPoi.Origin (v 4.0f -2.0f)
    let vehiclePos = farmPoi.Origin
    let poiStashPos = Vec3.add farmPoi.Origin (v 2.0f 3.0f)
    let stashedLoot = [ { Kind = SupplyKind.Ammo556; Quantity = 12 } ]

    let fixtures =
        [ Sabotage.createInitialFixture wireId TacticalFixtureKind.WireFenceBreach wirePos "Wire"
          Sabotage.createInitialFixture doorId TacticalFixtureKind.LockedDoorBreach doorPos "Door"
          Sabotage.createInitialFixture farmVehicleId TacticalFixtureKind.ExteriorPe8Target vehiclePos "Farm Vehicle" ]

    let mapDef = mkParishMapDef op0 fixtures []
    let raid0 = Operation.beginRaidWithMap op0 mapDef

    // Soldier-1 opens wire breach quietly, caches a forward stash inside farmstead_poi bounds, soldier-3 stages dormant_pe8
    let stagedRaid =
        { raid0 with
            Soldiers =
                raid0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun (s: SoldierState) ->
                    { s with Position = poiStashPos; CarryingBergen = true; CarriedBergenLoot = stashedLoot }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun (s: SoldierState) ->
                    { s with Position = vehiclePos; Loadout = { s.Loadout with DelayPe8Charges = 1 } }))
            TacticalFixtures =
                raid0.TacticalFixtures
                |> Map.add wireId { raid0.TacticalFixtures.[wireId] with State = TacticalFixtureState.Open } }

    let afterStage =
        Interop.Step
            stagedRaid
            0.1f
            [| PlayerCommandDto.CacheBergens("soldier-1")
               PlayerCommandDto.UseKitItemAt("soldier-3", "dormant_pe8", vehiclePos) |]
            emptySensors

    let atExtract =
        { afterStage.State with
            Soldiers =
                afterStage.State.Soldiers
                |> Map.map (fun _ (s: SoldierState) -> { s with Position = obCenter }) }
    let extracted = Interop.Step atExtract 0.25f [| PlayerCommandDto.ExtractSquad() |] emptySensors
    Assert.Equal(MissionOutcomeKind.Victory, extracted.Snapshot.Outcome)

    let op1 = Operation.resolveRaid op0 extracted.State
    let parish1 = op1.Parish.Value
    Assert.True(parish1.SabotageGraph.DormantPrepByPoi.ContainsKey(farmPoi.InstanceId))
    let entries = parish1.SabotageGraph.DormantPrepByPoi.[farmPoi.InstanceId]
    Assert.Contains(entries, fun e -> e.WorldNodeId = wireId && e.PoiInstanceId = farmPoi.InstanceId && e.PreparedNight = 1)
    Assert.Contains(entries, fun e -> e.WorldNodeId = farmVehicleId && e.PoiInstanceId = farmPoi.InstanceId && e.PreparedNight = 1)
    let stashId = NodeId "field-stash-d1-1"
    Assert.Contains(entries, fun e -> e.WorldNodeId = stashId && e.PoiInstanceId = farmPoi.InstanceId && e.PreparedNight = 1)
    Assert.Equal(3, entries.Length)

    // Advance overnight -> Night 2
    let opNight2 = Operation.stepHideoutColdRest op1
    Assert.Equal(OperationOutcome.OperationActive, opNight2.Outcome)
    Assert.Equal(2, opNight2.Day)
    Assert.True(opNight2.Parish.Value.SabotageGraph.DormantPrepByPoi.ContainsKey(farmPoi.InstanceId))
    Assert.Equal(3, opNight2.Parish.Value.SabotageGraph.DormantPrepByPoi.[farmPoi.InstanceId].Length)

    // Next sortie hydrates breach Open, forward stash in LootNodes, and dormant charge as DormantPe8
    let raid2 = Operation.beginRaidWithMap opNight2 mapDef
    Assert.Equal(TacticalFixtureState.Open, raid2.TacticalFixtures.[wireId].State)
    Assert.Equal(TacticalFixtureState.Locked, raid2.TacticalFixtures.[doorId].State)
    Assert.Equal(TacticalFixtureState.DormantPe8, raid2.TacticalFixtures.[farmVehicleId].State)
    Assert.True(raid2.LootNodes.ContainsKey(stashId))
    Assert.Equal<SupplyBundle list>(stashedLoot, raid2.LootNodes.[stashId].Contents)

[<Fact>]
let ``Alerted_poi_sweeps_only_its_own_dormant_prep_while_unalerted_pois_woodland_caches_and_scrubs_survive`` () =
    let op0 = Operation.createNewParishWithSeed 303u
    let parish0 = op0.Parish.Value
    let farmPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
    let relayPoi = parish0.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId)
    let obCenter = parish0.Blueprint.WoodlandOb.Origin

    let farmWireId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "breach-wire")
    let farmVehicleId = ParishIds.namespaceNodeId farmPoi.InstanceId (NodeId "farm-vehicle")
    let relayWireId = ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId "breach-relay-wire")
    let relayRackId = ParishIds.namespaceNodeId relayPoi.InstanceId (NodeId Sabotage.RelayRackThermiteFixtureId)

    let farmStashPos = farmPoi.Origin
    let relayStashPos = relayPoi.Origin
    let woodlandStashPos =
        // Outside all POI FootprintAabbs and outside WoodlandOb BaseEntrance radius (4.5m).
        v 0.0f 70.0f
    Assert.True(ParishDormantPrep.resolvePoiForPosition parish0.Blueprint woodlandStashPos |> Option.isNone)

    let fixtures =
        [ Sabotage.createInitialFixture farmWireId TacticalFixtureKind.WireFenceBreach (Vec3.add farmPoi.Origin (v -3.0f 0.0f)) "Farm Wire"
          Sabotage.createInitialFixture farmVehicleId TacticalFixtureKind.ExteriorPe8Target farmPoi.Origin "Farm Vehicle"
          Sabotage.createInitialFixture relayWireId TacticalFixtureKind.WireFenceBreach (Vec3.add relayPoi.Origin (v -3.0f 0.0f)) "Relay Wire"
          Sabotage.createInitialFixture relayRackId TacticalFixtureKind.InteriorThermiteTarget relayPoi.Origin "Relay Rack" ]

    let spawns =
        [ { Id = ActorId $"{farmPoi.InstanceId}:patrol-1"
            SpawnPosition = Vec3.add farmPoi.Origin (v 5.0f 0.0f)
            Waypoints = [ Vec3.add farmPoi.Origin (v 5.0f 0.0f) ] }
          { Id = ActorId $"{relayPoi.InstanceId}:patrol-1"
            SpawnPosition = Vec3.add relayPoi.Origin (v 5.0f 0.0f)
            Waypoints = [ Vec3.add relayPoi.Origin (v 5.0f 0.0f) ] } ]

    let mapDef = mkParishMapDef op0 fixtures spawns

    let stageCacheAndExtract (opIn: OperationState) (stashPos: Vec3) (loot: SupplyBundle list) (extraFixtureUpdates: Map<NodeId, TacticalFixtureState> option) =
        let raid = Operation.beginRaidWithMap opIn mapDef
        let prepared =
            { raid with
                Soldiers =
                    raid.Soldiers
                    |> Map.change (ActorId "soldier-1") (Option.map (fun (s: SoldierState) ->
                        { s with Position = stashPos; CarryingBergen = true; CarriedBergenLoot = loot }))
                TacticalFixtures =
                    match extraFixtureUpdates with
                    | Some overrides ->
                        raid.TacticalFixtures
                        |> Map.map (fun id f ->
                            match Map.tryFind id overrides with
                            | Some st -> { f with State = st }
                            | None -> f)
                    | None -> raid.TacticalFixtures }
        let cached = Interop.Step prepared 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] emptySensors
        let extractedState =
            { cached.State with
                Soldiers = cached.State.Soldiers |> Map.map (fun _ (s: SoldierState) -> { s with Position = obCenter }) }
        let extracted = Interop.Step extractedState 0.25f [| PlayerCommandDto.ExtractSquad() |] emptySensors
        Operation.resolveRaid opIn extracted.State

    let farmLoot = [ { Kind = SupplyKind.Rations; Quantity = 2 } ]
    let relayLoot = [ { Kind = SupplyKind.Fuel; Quantity = 2 } ]
    let woodlandLoot = [ { Kind = SupplyKind.Meds; Quantity = 1 } ]

    let opWithFarm =
        stageCacheAndExtract
            op0
            farmStashPos
            farmLoot
            (Some(Map.ofList [ farmWireId, TacticalFixtureState.Open; farmVehicleId, TacticalFixtureState.DormantPe8 ]))
    let opWithRelay =
        stageCacheAndExtract
            opWithFarm
            relayStashPos
            relayLoot
            (Some(Map.ofList [ relayWireId, TacticalFixtureState.Open; relayRackId, TacticalFixtureState.DormantThermite ]))
    let opPrepped = stageCacheAndExtract opWithRelay woodlandStashPos woodlandLoot None

    let preppedParish = opPrepped.Parish.Value
    Assert.Equal(3, preppedParish.FieldStashes.Count)
    Assert.True(preppedParish.SabotageGraph.DormantPrepByPoi.ContainsKey(farmPoi.InstanceId))
    Assert.True(preppedParish.SabotageGraph.DormantPrepByPoi.ContainsKey(relayPoi.InstanceId))

    let farmStashId =
        preppedParish.FieldStashes |> Map.findKey (fun _ n -> Vec3.distance n.Position farmStashPos < 0.1f)
    let relayStashId =
        preppedParish.FieldStashes |> Map.findKey (fun _ n -> Vec3.distance n.Position relayStashPos < 0.1f)
    let woodlandStashId =
        preppedParish.FieldStashes |> Map.findKey (fun _ n -> Vec3.distance n.Position woodlandStashPos < 0.1f)

    // AC-5: Untouched scrub on a sortie with surviving dormant prep leaves DormantPrepByPoi, FixtureStates, and FieldStashes unchanged.
    let raidBeforeScrub = Operation.beginRaidWithMap opPrepped mapDef
    Assert.True(SortieResolution.isUntouchedSortie raidBeforeScrub)
    Assert.True(SortieResolution.canScrubSortie raidBeforeScrub)
    let scrubbed =
        Interop.Step
            raidBeforeScrub
            0.1f
            [| PlayerCommandDto.UseKitItem("soldier-1", SortieResolution.ScrubSortieKitKey) |]
            emptySensors
    Assert.Equal(MissionOutcomeKind.Victory, scrubbed.Snapshot.Outcome)
    Assert.True(scrubbed.State.IsSortieScrubbed)
    let opAfterScrub = Operation.resolveRaid opPrepped scrubbed.State
    Assert.Equal<Map<string, DormantPrepEntry list>>(preppedParish.SabotageGraph.DormantPrepByPoi, opAfterScrub.Parish.Value.SabotageGraph.DormantPrepByPoi)
    Assert.Equal<Map<NodeId, TacticalFixtureState>>(preppedParish.FixtureStates, opAfterScrub.Parish.Value.FixtureStates)
    Assert.Equal<Map<NodeId, LootNode>>(preppedParish.FieldStashes, opAfterScrub.Parish.Value.FieldStashes)

    // AC-4: Incident/alert at POI-A (farmstead_poi) sweeps only POI-A while POI-B (roadside_relay_poi) and woodland cache survive.
    let raidAlert = Operation.beginRaidWithMap opAfterScrub mapDef
    let alertedAtFarmOnly =
        { raidAlert with
            HasSortieActivity = true
            Patrol =
                raidAlert.Patrol
                |> Map.change (ActorId $"{farmPoi.InstanceId}:patrol-1") (Option.map (fun m -> { m with Hp = 0 }))
            QrfWaveState = Countdown 15.0f
            QrfRemainingSeconds = Some 15.0f
            QrfDispatchOrigin = Some farmPoi.Origin
            Outcome = Victory(livingIds raidAlert, []) }
    let opAfterSweep = Operation.resolveRaid opAfterScrub alertedAtFarmOnly
    let sweptParish = opAfterSweep.Parish.Value

    // POI-A swept
    Assert.False(sweptParish.SabotageGraph.DormantPrepByPoi.ContainsKey(farmPoi.InstanceId))
    Assert.Equal(TacticalFixtureState.Locked, sweptParish.FixtureStates.[farmWireId])
    Assert.Equal(TacticalFixtureState.Intact, sweptParish.FixtureStates.[farmVehicleId])
    Assert.False(sweptParish.FieldStashes.ContainsKey(farmStashId))

    // POI-B and woodland cache survive
    Assert.True(sweptParish.SabotageGraph.DormantPrepByPoi.ContainsKey(relayPoi.InstanceId))
    Assert.Equal(3, sweptParish.SabotageGraph.DormantPrepByPoi.[relayPoi.InstanceId].Length)
    Assert.Equal(TacticalFixtureState.Open, sweptParish.FixtureStates.[relayWireId])
    Assert.Equal(TacticalFixtureState.DormantThermite, sweptParish.FixtureStates.[relayRackId])
    Assert.True(sweptParish.FieldStashes.ContainsKey(relayStashId))
    Assert.True(sweptParish.FieldStashes.ContainsKey(woodlandStashId))

    // Next sortie hydrates swept POI-A as Locked/Intact/no-stash and POI-B + woodland intact
    let raidAfterSweep = Operation.beginRaidWithMap opAfterSweep mapDef
    Assert.Equal(TacticalFixtureState.Locked, raidAfterSweep.TacticalFixtures.[farmWireId].State)
    Assert.Equal(TacticalFixtureState.Intact, raidAfterSweep.TacticalFixtures.[farmVehicleId].State)
    Assert.False(raidAfterSweep.LootNodes.ContainsKey(farmStashId))
    Assert.Equal(TacticalFixtureState.Open, raidAfterSweep.TacticalFixtures.[relayWireId].State)
    Assert.Equal(TacticalFixtureState.DormantThermite, raidAfterSweep.TacticalFixtures.[relayRackId].State)
    Assert.True(raidAfterSweep.LootNodes.ContainsKey(relayStashId))
    Assert.True(raidAfterSweep.LootNodes.ContainsKey(woodlandStashId))

