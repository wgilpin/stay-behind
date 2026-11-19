module StayBehind.Core.Tests.ParishPersistenceAndStashesTests

open System
open System.IO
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

let private buildParishTestMapDef (op: OperationState) (fixtures: TacticalFixture list) : RaidMapDefinition =
    let parish = op.Parish |> Option.get
    let obOrigin = parish.Blueprint.WoodlandOb.Origin
    let farmPoi = parish.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
    let relayPoi = parish.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId)

    let lootAnchors =
        parish.PersistentContainers
        |> Map.map (fun nodeId node ->
            match ParishIds.trySplitNamespacedNodeId nodeId with
            | Some(instId, _) when instId = ParishIds.FarmsteadPoiInstanceId ->
                Vec3.add farmPoi.Origin (Vec3.create 2.0f 0.0f 0.0f)
            | Some(instId, _) when instId = ParishIds.RoadsideRelayPoiInstanceId ->
                Vec3.add relayPoi.Origin (Vec3.create 2.0f 0.0f 0.0f)
            | _ -> node.Position)

    let spawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = Vec3.add obOrigin (Vec3.create -1.0f 0.0f 0.0f) }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.add obOrigin (Vec3.create 1.0f 0.0f 0.0f) }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.add obOrigin (Vec3.create 0.0f 0.0f -1.0f) }
          { Id = ActorId "soldier-4"; SpawnPosition = Vec3.add obOrigin (Vec3.create 0.0f 0.0f 1.0f) } ]

    { SiteId = "parish_sector"
      Bounds = parish.Blueprint.Bounds
      BaseEntrance = { Center = obOrigin; Radius = 4.5f; IsWoodland = true }
      SquadSpawns = spawns
      BivouacPatrolSpawns = []
      SweepPatrolSpawns = []
      ReinforcementSpawns = []
      CampfirePosition = None
      QrfEntryAnchors = [ parish.Blueprint.RussianGarrison.Origin ]
      GarrisonQrfAnchor = None
      RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
      LootAnchors = lootAnchors
      CommsRelayAnchor = Some(Vec3.add relayPoi.Origin (Vec3.create 4.0f 0.0f 0.0f))
      TacticalFixtures = fixtures |> List.map (fun f -> f.Id, f) |> Map.ofList }

[<Fact>]
let ``ParishFold_persists_open_breaches_and_destroyed_or_offmap_PE8_fixtures_across_days_under_line_cap`` () =
    let repoRoot = findRepoRoot ()
    let foldPath = Path.Combine(repoRoot, "src", "StayBehind.Core", "OperationRaidFold.fs")
    let parishFoldPath = Path.Combine(repoRoot, "src", "StayBehind.Core", "ParishFold.fs")
    Assert.True(File.Exists(parishFoldPath), $"Expected extracted ParishFold.fs at {parishFoldPath} (ISS-16)")
    let foldLines = File.ReadAllLines(foldPath).Length
    let parishFoldLines = File.ReadAllLines(parishFoldPath).Length
    Assert.True(foldLines < 500, $"OperationRaidFold.fs must be < 500 lines (found {foldLines})")
    Assert.True(parishFoldLines < 500, $"ParishFold.fs must be < 500 lines (found {parishFoldLines})")

    let op0 = Operation.createNewParishWithSeed 12u
    let wireId = NodeId "farmstead_poi:breach-wire"
    let doorId = NodeId "farmstead_poi:breach-barn-door"
    let rackId = NodeId "roadside_relay_poi:relay-rack-thermite"
    let mastId = NodeId "roadside_relay_poi:relay-mast-pe8"

    let fixtures =
        [ Sabotage.createInitialFixture wireId TacticalFixtureKind.WireFenceBreach (Vec3.create -50.0f 0.0f 5.0f) "Fence"
          Sabotage.createInitialFixture doorId TacticalFixtureKind.LockedDoorBreach (Vec3.create -48.0f 0.0f -5.0f) "Barn Door"
          Sabotage.createInitialFixture rackId TacticalFixtureKind.InteriorThermiteTarget (Vec3.create 52.0f 0.0f 2.0f) "Relay Rack"
          Sabotage.createInitialFixture mastId TacticalFixtureKind.ExteriorPe8Target (Vec3.create 56.0f 0.0f -4.0f) "Relay Mast" ]

    let mapDef = buildParishTestMapDef op0 fixtures
    let raid1 = Operation.beginRaidWithMap op0 mapDef

    let updatedFixtures =
        raid1.TacticalFixtures
        |> Map.add wireId { raid1.TacticalFixtures.[wireId] with State = TacticalFixtureState.Open }
        |> Map.add rackId { raid1.TacticalFixtures.[rackId] with State = TacticalFixtureState.DestroyedSilent }
        |> Map.add mastId { raid1.TacticalFixtures.[mastId] with State = TacticalFixtureState.DelayArmed 25.0f }

    let survivors = raid1.Soldiers |> Map.keys |> Seq.toList
    let raid1Done =
        { raid1 with
            HasSortieActivity = true
            TacticalFixtures = updatedFixtures
            Outcome = Victory(survivors, []) }

    let op1 = Operation.resolveRaid op0 raid1Done
    Assert.Equal(OperationOutcome.OperationActive, op1.Outcome)
    Assert.Equal(2, op1.Day)
    Assert.Equal(op0.ParishAlert + Sabotage.PostBlastAlertBonus, op1.ParishAlert)

    let parish1 = op1.Parish.Value
    Assert.Equal(TacticalFixtureState.Open, parish1.FixtureStates.[wireId])
    Assert.Equal(TacticalFixtureState.DestroyedSilent, parish1.FixtureStates.[rackId])
    Assert.Equal(TacticalFixtureState.DestroyedBlast, parish1.FixtureStates.[mastId])
    Assert.False(parish1.FixtureStates.ContainsKey(doorId))

    let raid2 = Operation.beginRaidWithMap op1 mapDef
    Assert.Equal(TacticalFixtureState.Open, raid2.TacticalFixtures.[wireId].State)
    Assert.Equal(TacticalFixtureState.Locked, raid2.TacticalFixtures.[doorId].State)
    Assert.Equal(TacticalFixtureState.DestroyedSilent, raid2.TacticalFixtures.[rackId].State)
    Assert.Equal(TacticalFixtureState.DestroyedBlast, raid2.TacticalFixtures.[mastId].State)

    let snap2 = Interop.ToSnapshot raid2
    let dtoById id = snap2.TacticalFixtures |> Array.find (fun f -> f.Id = NodeId.value id)
    Assert.True((dtoById wireId).IsOpen)
    Assert.False((dtoById wireId).IsDestroyed)
    Assert.True((dtoById doorId).IsLocked)
    Assert.False((dtoById doorId).IsOpen)
    Assert.True((dtoById rackId).IsDestroyed)
    Assert.True((dtoById mastId).IsDestroyed)

[<Fact>]
let ``FightingOrder_extraction_converts_cached_bergens_into_persistent_FieldStashes_and_rearms_empty_bergens`` () =
    let op0 = Operation.createNewParishWithSeed 7u
    let mapDef = buildParishTestMapDef op0 []
    let raid1 = Operation.beginRaidWithMap op0 mapDef

    let stashPos = Vec3.create 12.0f 0.0f 18.0f
    let stashedLoot =
        [ { Kind = SupplyKind.Rations; Quantity = 3 }
          { Kind = SupplyKind.Fuel; Quantity = 2 } ]

    // Place soldier-1 at stashPos carrying loot in their bergen, cache bergens there, then extract at BaseEntranceZone.
    let atField =
        { raid1 with
            Soldiers =
                raid1.Soldiers
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-1" then
                        { s with Position = stashPos; CarryingBergen = true; CarriedBergenLoot = stashedLoot }
                    else
                        { s with Position = mapDef.BaseEntrance.Center }) }

    let blindSensors = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)
    let afterCache = Interop.Step atField 0.1f [| PlayerCommandDto.CacheBergens("soldier-1") |] blindSensors
    Assert.Equal(BergenCacheState.CachedAt stashPos, afterCache.State.BergenCache)
    Assert.Equal<SupplyBundle list>(stashedLoot, afterCache.State.CachedBergenLoot)

    let atExtract =
        { afterCache.State with
            Soldiers =
                afterCache.State.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = mapDef.BaseEntrance.Center })) }
    let afterExtract = Interop.Step atExtract 0.25f [| PlayerCommandDto.ExtractSquad() |] blindSensors
    Assert.Equal(MissionOutcomeKind.Victory, afterExtract.Snapshot.Outcome)

    let op1 = Operation.resolveRaid op0 afterExtract.State
    Assert.Equal(2, op1.Day)
    Assert.Equal(op0.Supplies.Rations, op1.Supplies.Rations)
    Assert.Equal(op0.Supplies.Fuel, op1.Supplies.Fuel)

    let parish1 = op1.Parish.Value
    let stashId = NodeId "field-stash-d1-1"
    Assert.True(parish1.FieldStashes.ContainsKey(stashId))
    let stash1 = parish1.FieldStashes.[stashId]
    Assert.Equal(LootNodeKind.Container, stash1.Kind)
    Assert.Equal(stashPos, stash1.Position)
    Assert.Equal<SupplyBundle list>(stashedLoot, stash1.Contents)

    // Day 2 injects field-stash-d1-1 directly at stashPos and re-arms squadmates with empty bergens.
    let raid2 = Operation.beginRaidWithMap op1 mapDef
    Assert.True(raid2.LootNodes.ContainsKey(stashId))
    Assert.Equal(stashPos, raid2.LootNodes.[stashId].Position)
    Assert.Equal<SupplyBundle list>(stashedLoot, raid2.LootNodes.[stashId].Contents)
    for (_, s) in raid2.Soldiers |> Map.toSeq do
        Assert.True(s.CarryingBergen)
        Assert.Empty(s.CarriedBergenLoot)

    // Looting field-stash-d1-1 empty and extracting removes it from FieldStashes and adds loot to Hideout Supplies.
    let atStash2 =
        { raid2 with
            Soldiers =
                raid2.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = stashPos })) }
    let mutable cur2 = (Interop.Step atStash2 0.1f [| PlayerCommandDto.Interact("soldier-1", "field-stash-d1-1") |] blindSensors).State
    for _ in 1 .. 20 do
        if not (List.isEmpty cur2.LootNodes.[stashId].Contents) then
            cur2 <- (Interop.Step cur2 0.25f Array.empty blindSensors).State
    Assert.Empty(cur2.LootNodes.[stashId].Contents)

    let atExtract2 =
        { cur2 with
            Soldiers = cur2.Soldiers |> Map.map (fun _ s -> { s with Position = mapDef.BaseEntrance.Center }) }
    let afterExtract2 = Interop.Step atExtract2 0.25f [| PlayerCommandDto.ExtractSquad() |] blindSensors
    let op2 = Operation.resolveRaid op1 afterExtract2.State
    Assert.False(op2.Parish.Value.FieldStashes.ContainsKey(stashId))
    Assert.Equal(op0.Supplies.Rations + 3, op2.Supplies.Rations)
    Assert.Equal(op0.Supplies.Fuel + 2, op2.Supplies.Fuel)

    // Legacy non-parish operation preserves Fighting-Order forfeiture.
    let legacyOp = Operation.createNewWithSeed 7u
    let legacyRaid =
        { (Operation.beginRaidWithMap legacyOp mapDef) with
            HasSortieActivity = true
            BergenCache = CachedAt stashPos
            CachedBergenLoot = stashedLoot
            Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ], []) }
    let legacyAfter = Operation.resolveRaid legacyOp legacyRaid
    Assert.True(legacyAfter.Parish.IsNone)
    Assert.Equal(legacyOp.Supplies.Rations, legacyAfter.Supplies.Rations)
    Assert.Equal(legacyOp.Supplies.Fuel, legacyAfter.Supplies.Fuel)

[<Fact>]
let ``ParishGenerator_places_two_to_three_non_overlapping_20x20_scavenge_cottages_with_seeded_containers`` () =
    let mutable sawTwo = false
    let mutable sawThree = false

    for seed in 1u .. 25u do
        let op = Operation.createNewParishWithSeed seed
        let parish = op.Parish.Value
        let bp = parish.Blueprint

        Assert.Contains(bp.Pois, fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
        Assert.Contains(bp.Pois, fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId)

        let cottages =
            bp.Pois
            |> List.filter (fun p -> p.ChunkId = ParishIds.ScavengeCottagePoiChunkId)

        Assert.InRange(cottages.Length, 2, 3)
        if cottages.Length = 2 then sawTwo <- true
        if cottages.Length = 3 then sawThree <- true

        let nonCottagePois =
            [ bp.WoodlandOb; bp.RussianGarrison ]
            @ (bp.Pois |> List.filter (fun p -> p.ChunkId <> ParishIds.ScavengeCottagePoiChunkId))

        for idx, cottage in cottages |> List.indexed do
            let expectedId = sprintf "scavenge_cottage_%02d" (idx + 1)
            Assert.Equal(expectedId, cottage.InstanceId)
            Assert.Equal(20.0f, cottage.FootprintAabb.MaxX - cottage.FootprintAabb.MinX, 3)
            Assert.Equal(20.0f, cottage.FootprintAabb.MaxZ - cottage.FootprintAabb.MinZ, 3)
            Assert.True(ParishGenerator.aabbInside bp.Bounds cottage.FootprintAabb)

            for other in nonCottagePois do
                Assert.False(ParishGenerator.aabbOverlaps cottage.FootprintAabb other.FootprintAabb)
            for j, otherCottage in cottages |> List.indexed do
                if j <> idx then
                    Assert.False(ParishGenerator.aabbOverlaps cottage.FootprintAabb otherCottage.FootprintAabb)
            for shell in bp.RoadsideShells do
                Assert.False(ParishGenerator.aabbOverlaps cottage.FootprintAabb shell.FootprintAabb)
            for road in bp.Roads do
                Assert.True(ParishGenerator.aabbClearsRoad cottage.FootprintAabb road 0.5f)

            let cottageLoot =
                parish.PersistentContainers
                |> Map.toList
                |> List.choose (fun (nodeId, node) ->
                    let raw = NodeId.value nodeId
                    if raw.StartsWith(expectedId + ":loot-", StringComparison.Ordinal) then
                        Some node
                    else
                        None)
            Assert.NotEmpty(cottageLoot)
            for node in cottageLoot do
                Assert.Equal(LootNodeKind.Container, node.Kind)
                Assert.NotEmpty(node.Contents)

    Assert.True(sawTwo && sawThree, "Expected deterministic seed sweep 1u..25u to cover both 2 and 3 scavenge cottages")

[<Fact>]
let ``DiscoveredOccupationIds_and_parish_persistence_DTOs_roundtrip_across_days_preserving_overloads`` () =
    let legacyOp = Interop.CreateNewOperation ()
    let mutable legacyParishDto = Unchecked.defaultof<ParishStateDto>
    Assert.False(Interop.TryGetParishState(legacyOp, &legacyParishDto))

    let op0 = Interop.CreateNewParishOperationWithSeed 14u
    let wireId = NodeId "farmstead_poi:breach-wire"
    let rackId = NodeId "roadside_relay_poi:relay-rack-thermite"
    let fixtures =
        [ Sabotage.createInitialFixture wireId TacticalFixtureKind.WireFenceBreach (Vec3.create -50.0f 0.0f 5.0f) "Fence"
          Sabotage.createInitialFixture rackId TacticalFixtureKind.InteriorThermiteTarget (Vec3.create 52.0f 0.0f 2.0f) "Relay Rack" ]
    let mapDef = buildParishTestMapDef op0 fixtures
    let raid1 = Operation.beginRaidWithMap op0 mapDef

    let raid1Spotted = Interop.RecordDiscoveredOccupationIds raid1 [| "occ-garrison-tent"; "occ-relay-crate"; "  " |]
    let raid1Snap = Interop.ToSnapshot raid1Spotted
    Assert.Equal<string[]>([| "occ-garrison-tent"; "occ-relay-crate" |], raid1Snap.DiscoveredOccupationIds |> Array.sort)

    let raid1Done =
        { raid1Spotted with
            HasSortieActivity = true
            TacticalFixtures =
                raid1Spotted.TacticalFixtures
                |> Map.add wireId { raid1Spotted.TacticalFixtures.[wireId] with State = TacticalFixtureState.Open }
                |> Map.add rackId { raid1Spotted.TacticalFixtures.[rackId] with State = TacticalFixtureState.DestroyedSilent }
            Outcome = Victory(raid1Spotted.Soldiers |> Map.keys |> Seq.toList, []) }

    let op1 = Operation.resolveRaid op0 raid1Done
    Assert.Equal<string list>([ "occ-garrison-tent"; "occ-relay-crate" ], op1.Parish.Value.DiscoveredOccupationIds |> Set.toList)

    let raid2 = Operation.beginRaidWithMap op1 mapDef
    let raid2Spotted = Interop.RecordDiscoveredOccupationIds raid2 [| "occ-relay-crate"; "occ-fuel-drum" |]
    let raid2Snap = Interop.ToSnapshot raid2Spotted
    Assert.Equal<string[]>([| "farmstead_poi:breach-wire" |], raid2Snap.OpenBreachIds)
    Assert.Equal<string[]>([| "roadside_relay_poi:relay-rack-thermite" |], raid2Snap.DestroyedFixtureIds)
    Assert.Equal<string[]>([| "occ-fuel-drum"; "occ-garrison-tent"; "occ-relay-crate" |], raid2Snap.DiscoveredOccupationIds |> Array.sort)

    let op1Snap = Interop.ToOperationSnapshot op1
    Assert.Equal<string[]>([| "farmstead_poi:breach-wire" |], op1Snap.OpenBreachIds)
    Assert.Equal<string[]>([| "roadside_relay_poi:relay-rack-thermite" |], op1Snap.DestroyedFixtureIds)
    Assert.Equal<string[]>([| "occ-garrison-tent"; "occ-relay-crate" |], op1Snap.DiscoveredOccupationIds |> Array.sort)

    let mutable parishDto1 = Unchecked.defaultof<ParishStateDto>
    Assert.True(Interop.TryGetParishState(op1, &parishDto1))
    Assert.Equal<string[]>([| "farmstead_poi:breach-wire" |], parishDto1.OpenBreachIds)
    Assert.Equal<string[]>([| "roadside_relay_poi:relay-rack-thermite" |], parishDto1.DestroyedFixtureIds)
    Assert.Equal<string[]>([| "occ-garrison-tent"; "occ-relay-crate" |], parishDto1.DiscoveredOccupationIds |> Array.sort)

    let raid2Done =
        { raid2Spotted with
            HasSortieActivity = true
            Outcome = Victory(raid2Spotted.Soldiers |> Map.keys |> Seq.toList, []) }
    let op2 = Operation.resolveRaid op1 raid2Done
    Assert.Equal<string list>(
        [ "occ-fuel-drum"; "occ-garrison-tent"; "occ-relay-crate" ],
        op2.Parish.Value.DiscoveredOccupationIds |> Set.toList)

    // Preserve older OperationSnapshotDto (28-arg) and SimulationSnapshotDto (50-arg) constructor overloads.
    let legacyOpSnap28 =
        OperationSnapshotDto(
            1, 14, 2, WeatherCondition.Clear, "Parish", OperationOutcomeKind.Active,
            Array.empty, Logistics.emptySupplyStock, 0, 0, 0, 6, 120, 1.0f, true, true,
            PatrolGoalKind.Bivouac, 60, 8, 4, false, RaidSiteKind.Farmstead, Array.empty,
            "parish_sector", "", 4, Loadout.emptyArmouryStock, true)
    Assert.Empty(legacyOpSnap28.OpenBreachIds)
    Assert.Empty(legacyOpSnap28.DestroyedFixtureIds)
    Assert.Empty(legacyOpSnap28.DiscoveredOccupationIds)

    let legacySimSnap50 =
        SimulationSnapshotDto(
            0.0f, Array.empty, Array.empty, false, MissionOutcomeKind.InProgress, Vec3.zero,
            false, Vec3.zero, 2, Array.empty, Array.empty, DroneSnapshotDto.Empty,
            WeatherCondition.Clear, 28.0f, SquadRoe.WeaponsTight, PatrolGoalKind.Bivouac,
            false, Vec3.zero, PatrolFallbackState.NotTriggered, true, Array.empty, Array.empty,
            true, true, Array.empty, true, false, 0.0f, false, false, false,
            ParishGenerator.ParishBounds, false, { Center = Vec3.zero; Radius = 3.0f; IsWoodland = false },
            false, false, BaseExposureSummary.Empty, QrfPhaseKind.Dormant, 0, false,
            Array.empty, false, 0.0f, Array.empty, Array.empty, Array.empty,
            false, false, false, SortieExtractionTier.MissionComplete)
    Assert.Empty(legacySimSnap50.OpenBreachIds)
    Assert.Empty(legacySimSnap50.DestroyedFixtureIds)
    Assert.Empty(legacySimSnap50.DiscoveredOccupationIds)



