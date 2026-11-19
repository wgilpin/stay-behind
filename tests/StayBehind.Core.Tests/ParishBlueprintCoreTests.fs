module ParishBlueprintCoreTests

open System
open System.IO
open Xunit
open StayBehind.Core

let private pointToSegmentDistanceXZ (p: Vec3) (a: Vec3) (b: Vec3) : float32 =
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
    clip -dx (a.X - box.MinX)
    && clip dx (box.MaxX - a.X)
    && clip -dz (a.Z - box.MinZ)
    && clip dz (box.MaxZ - a.Z)

let private aabbClearsRoadPolyline (box: MapBounds) (road: RoadPolyline) : bool =
    let halfWidth = road.WidthMeters * 0.5f
    let corners =
        [ Vec3.create box.MinX 0.0f box.MinZ
          Vec3.create box.MaxX 0.0f box.MinZ
          Vec3.create box.MaxX 0.0f box.MaxZ
          Vec3.create box.MinX 0.0f box.MaxZ
          Vec3.create ((box.MinX + box.MaxX) * 0.5f) 0.0f ((box.MinZ + box.MaxZ) * 0.5f) ]
    road.Points
    |> List.pairwise
    |> List.forall (fun (a, b) ->
        not (segmentIntersectsAabbXZ a b box)
        && (corners |> List.forall (fun c -> pointToSegmentDistanceXZ c a b >= halfWidth)))

let private polygonAreaXZ (pts: Vec3 list) : float32 =
    match pts with
    | [] | [ _ ] | [ _; _ ] -> 0.0f
    | _ ->
        let n = pts.Length
        let mutable sum = 0.0f
        for i in 0 .. n - 1 do
            let p1 = pts.[i]
            let p2 = pts.[(i + 1) % n]
            sum <- sum + (p1.X * p2.Z - p2.X * p1.Z)
        MathF.Abs(sum) * 0.5f

let private buildMinimalParishMapDef (op: OperationState) : RaidMapDefinition =
    let parish = op.Parish |> Option.get
    let obOrigin = parish.Blueprint.WoodlandOb.Origin
    let farmPoi =
        parish.Blueprint.Pois
        |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId)
    let relayPoi =
        parish.Blueprint.Pois
        |> List.find (fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId)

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
      BaseEntrance =
        { Center = obOrigin
          Radius = 4.5f
          IsWoodland = true }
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
      TacticalFixtures = Map.empty }

[<Fact>]
let ``CreateNewParishWithSeed_generates_180x240_non_overlapping_POIs_roads_BUA_shells_and_preserves_legacy_CreateNew`` () =
    let legacy = Operation.createNew ()
    Assert.Equal(7, legacy.MaxDays)
    Assert.True(legacy.Parish.IsNone)

    for seed in 1u .. 25u do
        let op = Operation.createNewParishWithSeed seed
        Assert.Equal(14, op.MaxDays)
        Assert.Equal(OperationOutcome.OperationActive, op.Outcome)
        Assert.True(op.Parish.IsSome, sprintf "Seed %u should initialize ParishSectorState" seed)

        let parish = op.Parish.Value
        let bp = parish.Blueprint
        Assert.Equal(-90.0f, bp.Bounds.MinX)
        Assert.Equal(90.0f, bp.Bounds.MaxX)
        Assert.Equal(-120.0f, bp.Bounds.MinZ)
        Assert.Equal(120.0f, bp.Bounds.MaxZ)

        Assert.Equal(ParishIds.WoodlandBaseChunkId, bp.WoodlandOb.ChunkId)
        Assert.Equal(ParishIds.RussianGarrisonPoiChunkId, bp.RussianGarrison.ChunkId)
        Assert.Contains(bp.Pois, fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId && p.ChunkId = ParishIds.FarmsteadPoiChunkId)
        Assert.Contains(bp.Pois, fun p -> p.InstanceId = ParishIds.RoadsideRelayPoiInstanceId && p.ChunkId = ParishIds.RoadsideRelayPoiChunkId)

        let obToGarrison = Vec3.distance (Vec3.flattenXZ bp.WoodlandOb.Origin) (Vec3.flattenXZ bp.RussianGarrison.Origin)
        Assert.True(obToGarrison >= 150.0f, sprintf "Seed %u OB-to-Garrison distance %.2f < 150m" seed obToGarrison)

        let allPois = [ bp.WoodlandOb; bp.RussianGarrison ] @ bp.Pois
        for poi in allPois do
            Assert.True(
                ParishGenerator.aabbInside bp.Bounds poi.FootprintAabb,
                sprintf "Seed %u POI %s footprint outside bounds" seed poi.InstanceId)

        for i in 0 .. allPois.Length - 1 do
            for j in i + 1 .. allPois.Length - 1 do
                Assert.False(
                    ParishGenerator.aabbOverlaps allPois.[i].FootprintAabb allPois.[j].FootprintAabb,
                    sprintf "Seed %u POIs %s and %s overlap" seed allPois.[i].InstanceId allPois.[j].InstanceId)

        Assert.NotEmpty(bp.Roads)
        for road in bp.Roads do
            Assert.True(road.Points.Length >= 2, sprintf "Seed %u road %s needs >= 2 points" seed road.Id)
            Assert.True(road.WidthMeters > 0.0f)

        Assert.True(bp.BuaPolygon.Length >= 4, sprintf "Seed %u BUA polygon needs >= 4 vertices" seed)
        Assert.True(polygonAreaXZ bp.BuaPolygon > 100.0f, sprintf "Seed %u BUA polygon area too small" seed)
        for v in bp.BuaPolygon do
            Assert.True(v.X >= bp.Bounds.MinX && v.X <= bp.Bounds.MaxX && v.Z >= bp.Bounds.MinZ && v.Z <= bp.Bounds.MaxZ)

        Assert.NotEmpty(bp.RoadsideShells)
        for shell in bp.RoadsideShells do
            Assert.True(
                ParishGenerator.aabbInside bp.Bounds shell.FootprintAabb,
                sprintf "Seed %u shell %s outside bounds" seed shell.Id)
            for poi in allPois do
                Assert.False(
                    ParishGenerator.aabbOverlaps shell.FootprintAabb poi.FootprintAabb,
                    sprintf "Seed %u shell %s overlaps POI %s" seed shell.Id poi.InstanceId)
            for road in bp.Roads do
                Assert.True(
                    aabbClearsRoadPolyline shell.FootprintAabb road,
                    sprintf "Seed %u shell %s encroaches on road %s" seed shell.Id road.Id)

[<Fact>]
let ``ParishGenerator_is_seed_deterministic_and_freezes_blueprint_across_multi_day_raid_folds`` () =
    let bp1 = ParishGenerator.generate 17u
    let bp2 = ParishGenerator.generate 17u
    Assert.Equal(bp1, bp2)

    let legacy = Operation.createNew ()
    Assert.True(legacy.Parish.IsNone)
    Assert.Equal(7, legacy.MaxDays)

    let op1 = Operation.createNewParishWithSeed 17u
    let initialBp = op1.Parish.Value.Blueprint
    Assert.Equal(bp1, initialBp)

    let mapDef = buildMinimalParishMapDef op1
    let raid0 = Operation.beginRaidWithMap op1 mapDef
    let raidCompleted =
        { raid0 with
            HasSortieActivity = true
            Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ], []) }

    let op2 = Operation.resolveRaid op1 raidCompleted
    Assert.Equal(1, op2.Day)
    Assert.True(op2.Parish.IsSome)
    Assert.Equal(initialBp, op2.Parish.Value.Blueprint)

    let op3 = Operation.stepHideoutColdRest op2
    Assert.Equal(2, op3.Day)
    Assert.True(op3.Parish.IsSome)
    Assert.Equal(initialBp, op3.Parish.Value.Blueprint)

[<Fact>]
let ``Multi_POI_parish_raid_fold_namespaces_containers_persists_both_POIs_and_keeps_14_day_operation_active_on_relay_rig`` () =
    let op0 = Operation.createNewParishWithSeed 9u
    let parish0 = op0.Parish.Value

    let farmContainerIds =
        parish0.PersistentContainers
        |> Map.toList
        |> List.choose (fun (id, node) ->
            if (NodeId.value id).StartsWith(ParishIds.FarmsteadPoiInstanceId + ":", StringComparison.Ordinal)
               && not (List.isEmpty node.Contents) then
                Some id
            else
                None)
    let relayContainerIds =
        parish0.PersistentContainers
        |> Map.toList
        |> List.choose (fun (id, node) ->
            if (NodeId.value id).StartsWith(ParishIds.RoadsideRelayPoiInstanceId + ":", StringComparison.Ordinal)
               && not (List.isEmpty node.Contents) then
                Some id
            else
                None)

    Assert.NotEmpty(farmContainerIds)
    Assert.NotEmpty(relayContainerIds)

    let targetFarmContainer = farmContainerIds.Head
    let untouchedRelayContainer = relayContainerIds.Head
    let untouchedRelayInitialContents = parish0.PersistentContainers.[untouchedRelayContainer].Contents

    let mapDef = buildMinimalParishMapDef op0
    let raid0 = Operation.beginRaidWithMap op0 mapDef
    Assert.True(Map.containsKey targetFarmContainer raid0.LootNodes)
    Assert.True(Map.containsKey untouchedRelayContainer raid0.LootNodes)
    Assert.True(Map.containsKey Logistics.CommsRelayNodeId raid0.LootNodes)

    let emptiedFarmNode = { raid0.LootNodes.[targetFarmContainer] with Contents = [] }
    let raidExtracted =
        { raid0 with
            HasSortieActivity = true
            IsRelayRigged = true
            LootNodes = Map.add targetFarmContainer emptiedFarmNode raid0.LootNodes
            Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ], []) }

    let op1 = Operation.resolveRaid op0 raidExtracted
    Assert.Equal(OperationOutcome.OperationActive, op1.Outcome)
    Assert.Equal(1, op1.Day)
    Assert.Equal(14, op1.MaxDays)
    Assert.True(op1.Parish.IsSome)

    let parish1 = op1.Parish.Value
    Assert.True(parish1.IsRelaySabotaged)
    Assert.Empty(parish1.PersistentContainers.[targetFarmContainer].Contents)
    Assert.Equal<SupplyBundle list>(
        untouchedRelayInitialContents,
        parish1.PersistentContainers.[untouchedRelayContainer].Contents)

[<Fact>]
let ``Interop_projects_ParishBlueprintDto_and_OperationSnapshotDto_keeping_legacy_ctor_overloads_and_Godot_free_core`` () =
    let legacyOp = Interop.CreateNewOperation ()
    let legacySnap = Interop.ToOperationSnapshot legacyOp
    Assert.False(legacySnap.IsParishOperation)
    let mutable legacyBp = Unchecked.defaultof<ParishBlueprintDto>
    let legacyHasBp = Interop.TryGetParishBlueprint(legacyOp, &legacyBp)
    Assert.False(legacyHasBp)

    let parishOp = Interop.CreateNewParishOperationWithSeed 11u
    let parishSnap = Interop.ToOperationSnapshot parishOp
    Assert.True(parishSnap.IsParishOperation)
    Assert.Equal(14, parishSnap.MaxDays)

    let mutable bpDto = Unchecked.defaultof<ParishBlueprintDto>
    let hasBp = Interop.TryGetParishBlueprint(parishOp, &bpDto)
    Assert.True(hasBp)
    Assert.Equal(11u, bpDto.Seed)
    Assert.Equal(-90.0f, bpDto.Bounds.MinX)
    Assert.Equal(90.0f, bpDto.Bounds.MaxX)
    Assert.Equal(-120.0f, bpDto.Bounds.MinZ)
    Assert.Equal(120.0f, bpDto.Bounds.MaxZ)
    Assert.NotEmpty(bpDto.Roads)
    Assert.True(bpDto.BuaPolygon.Length >= 4)
    Assert.NotEmpty(bpDto.Pois)
    Assert.NotEmpty(bpDto.RoadsideShells)

    // Older 27-argument and 26-argument OperationSnapshotDto constructor overloads remain callable and default IsParishOperation = false.
    let legacy27 =
        OperationSnapshotDto(
            1, 7, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active,
            Array.empty, Logistics.emptySupplyStock, 0, 0, 0, 6, 120, 1.0f, true, true,
            PatrolGoalKind.Bivouac, 60, 8, 4, false, RaidSiteKind.Farmstead, Array.empty,
            "farmstead", "res://Data/MapRecipes/farmstead_route.json", 4, Loadout.emptyArmouryStock)
    Assert.False(legacy27.IsParishOperation)

    let legacy26 =
        OperationSnapshotDto(
            1, 7, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active,
            Array.empty, Logistics.emptySupplyStock, 0, 0, 0, 6, 120, 1.0f, true, true,
            PatrolGoalKind.Bivouac, 60, 8, 4, false, RaidSiteKind.Farmstead, Array.empty,
            "farmstead", "res://Data/MapRecipes/farmstead_route.json", 4)
    Assert.False(legacy26.IsParishOperation)

    // Verify StayBehind.Core remains 100% Godot-free in both assembly references and raw .fs source files.
    let coreAsm = typeof<ParishBlueprintDto>.Assembly
    let refs = coreAsm.GetReferencedAssemblies() |> Array.map (fun a -> a.Name)
    Assert.DoesNotContain(refs, fun n -> not (isNull n) && n.Contains("Godot", StringComparison.OrdinalIgnoreCase))

    let repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."))
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    for fsFile in Directory.GetFiles(coreDir, "*.fs") do
        let text = File.ReadAllText(fsFile)
        Assert.False(
            text.Contains("open Godot", StringComparison.OrdinalIgnoreCase),
            sprintf "%s must not reference Godot" (Path.GetFileName fsFile))
        Assert.False(
            text.Contains("GodotSharp", StringComparison.OrdinalIgnoreCase),
            sprintf "%s must not reference GodotSharp" (Path.GetFileName fsFile))
