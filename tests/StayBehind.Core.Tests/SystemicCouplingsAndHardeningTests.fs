module StayBehind.Core.Tests.SystemicCouplingsAndHardeningTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private mkParishMapDef (fixtures: Map<NodeId, TacticalFixture>) (spawns: PatrolSpawnConfig list) : RaidMapDefinition =
    let obCenter = Vec3.create 0.0f 0.0f 90.0f
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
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
      LootAnchors = Map.empty
      CommsRelayAnchor = None
      TacticalFixtures = fixtures }

let private livingIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

[<Fact>]
let ``Systemic_sabotage_activates_couplings_and_Interop_GetSabotageGraphSnapshot_exposes_hardening_and_couplings`` () =
    // AC-4: Legacy Parish = None returns empty arrays & preserves 12-arg constructor overload
    let legacyOp = Interop.CreateNewOperation()
    let legacyGraph = Interop.GetSabotageGraphSnapshot legacyOp
    Assert.False(legacyGraph.IsParishOperation)
    Assert.Empty(legacyGraph.ActiveCouplings)
    Assert.Empty(legacyGraph.ActiveFloodlightPois)
    Assert.Empty(legacyGraph.SectorHardening)

    let legacy12 =
        SabotageGraphSnapshotDto(
            false, 1u, 7, 0, false, false,
            Array.empty, Array.empty, Array.empty,
            false, false, false)
    Assert.Empty(legacy12.ActiveCouplings)
    Assert.Empty(legacy12.ActiveFloodlightPois)
    Assert.Empty(legacy12.SectorHardening)

    // AC-3 & AC-4: Hardened farmstead_poi before FeederPowerCut shows powered floodlight & hardening in snapshot
    let op0 = Operation.createNewParishWithSeed 101u
    let farmSentryId = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1"
    let baseSpawns =
        [ { Id = farmSentryId
            SpawnPosition = Vec3.create -30.0f 0.0f 0.0f
            Waypoints = [ Vec3.create -30.0f 0.0f 0.0f ] } ]
    let feederWorldId = op0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-feeder-power"].WorldNodeId.Value
    let fuelWorldId = op0.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-motor-fuel"].WorldNodeId.Value
    let fixtures =
        Map.ofList
            [ feederWorldId,
              { Id = feederWorldId
                Kind = TacticalFixtureKind.InteriorThermiteTarget
                Position = Vec3.create 30.0f 0.0f 0.0f
                Label = "Feeder Switchgear"
                State = TacticalFixtureState.Intact }
              fuelWorldId,
              { Id = fuelWorldId
                Kind = TacticalFixtureKind.ExteriorPe8Target
                Position = Vec3.create -25.0f 0.0f 5.0f
                Label = "Aux Fuel"
                State = TacticalFixtureState.Intact } ]
    let mapDef = mkParishMapDef fixtures baseSpawns

    let raidIncident = Operation.beginRaidWithMap op0 mapDef
    let opHardened =
        Operation.resolveRaid
            op0
            { raidIncident with
                HasSortieActivity = true
                Patrol = Map.change farmSentryId (Option.map (fun m -> { m with Hp = 0 })) raidIncident.Patrol
                Outcome = Victory(livingIds raidIncident, []) }

    let snapHardened = Interop.GetSabotageGraphSnapshot opHardened
    Assert.Empty(snapHardened.ActiveCouplings)
    Assert.Contains(ParishIds.FarmsteadPoiInstanceId, snapHardened.ActiveFloodlightPois)
    let farmHardeningDto =
        snapHardened.SectorHardening
        |> Array.find (fun s -> s.PoiInstanceId = ParishIds.FarmsteadPoiInstanceId)
    Assert.Equal(1, farmHardeningDto.HardeningLevel)
    Assert.True(farmHardeningDto.FloodlightsActive)
    Assert.True(farmHardeningDto.BuddyPairsEnabled)
    Assert.True(farmHardeningDto.HasLastIncidentNight)
    Assert.Equal(op0.Day, farmHardeningDto.LastIncidentNight)

    // AC-3: Sabotaging sys-feeder-power and sys-motor-fuel derives FeederPowerCut, FuelLineDisrupted, DieselLouvresOpen
    // and darkens ActiveFloodlightPois in GetSabotageGraphSnapshot
    let opDay2 = { opHardened with Day = 2 }
    let raidSabotage = Operation.beginRaidWithMap opDay2 mapDef
    let wreckedFixtures =
        raidSabotage.TacticalFixtures
        |> Map.change feederWorldId (Option.map (fun f -> { f with State = TacticalFixtureState.DestroyedSilent }))
        |> Map.change fuelWorldId (Option.map (fun f -> { f with State = TacticalFixtureState.DestroyedBlast }))
    let opCoupled =
        Operation.resolveRaid
            opDay2
            { raidSabotage with
                HasSortieActivity = true
                TacticalFixtures = wreckedFixtures
                Outcome = Victory(livingIds raidSabotage, []) }

    let couplings = opCoupled.Parish.Value.SabotageGraph.ActiveCouplings
    Assert.Contains(SystemicCouplingKind.FeederPowerCut, couplings)
    Assert.Contains(SystemicCouplingKind.FuelLineDisrupted, couplings)
    Assert.Contains(SystemicCouplingKind.DieselLouvresOpen, couplings)

    let snapCoupled = Interop.GetSabotageGraphSnapshot opCoupled
    Assert.Contains(SystemicCouplingKindDto.FeederPowerCut, snapCoupled.ActiveCouplings)
    Assert.Contains(SystemicCouplingKindDto.FuelLineDisrupted, snapCoupled.ActiveCouplings)
    Assert.Contains(SystemicCouplingKindDto.DieselLouvresOpen, snapCoupled.ActiveCouplings)
    Assert.Empty(snapCoupled.ActiveFloodlightPois)

[<Fact>]
let ``Hardened_POIs_deploy_buddy_pairs_within_huddle_radius_while_preserving_Day_1_and_max_enemy_caps`` () =
    let op0 = Operation.createNewParishWithSeed 101u
    let mkSpawn (poi: string) (idx: int) (x: float32) (z: float32) : PatrolSpawnConfig =
        let pos = Vec3.create x 0.0f z
        { Id = ActorId $"{poi}:patrol-{idx}"
          SpawnPosition = pos
          Waypoints = [ pos ] }

    let farmSpawns =
        [ 1 .. 4 ] |> List.map (fun i -> mkSpawn ParishIds.FarmsteadPoiInstanceId i (-40.0f + float32 i * 4.0f) 0.0f)
    let relaySpawns =
        [ 1 .. 4 ] |> List.map (fun i -> mkSpawn ParishIds.RoadsideRelayPoiInstanceId i (40.0f + float32 i * 4.0f) 0.0f)
    let garrisonSpawns =
        [ 1 .. 4 ] |> List.map (fun i -> mkSpawn ParishIds.RussianGarrisonPoiInstanceId i (-8.0f + float32 i * 4.0f) -60.0f)
    let all12Spawns = farmSpawns @ relaySpawns @ garrisonSpawns

    // 1. Day-1 unhardened parish sortie stays <= 12 sentries with no -buddy spawns
    let day1Deployed, day1Remaining = ParishGarrison.deploySentriesForSortie op0.Parish all12Spawns
    Assert.Equal(12, day1Deployed.Length)
    Assert.True(day1Deployed.Length <= 12)
    Assert.Equal(28 - 12, day1Remaining)
    Assert.DoesNotContain(day1Deployed, fun s -> (ActorId.value s.Id).EndsWith("-buddy", StringComparison.Ordinal))

    // 2. Same-night Day 1 re-deployment keeps base sentries only (<= 12);
    // advancing to Day 2 (NightsElapsed = 1 > LastIncidentNight) adds 4 <poi>:<localId>-buddy sentries within <= 3.0m XZ
    let farmHardened : SectorHardeningState =
        { HardeningLevel = 1
          FloodlightsActive = true
          BuddyPairsEnabled = true
          LastIncidentNight = Some 1 }
    let parishSameNightDay1 =
        { op0.Parish.Value with
            SectorHardening = Map.ofList [ ParishIds.FarmsteadPoiInstanceId, farmHardened ] }
    let sameNightDeployed, _ = ParishGarrison.deploySentriesForSortie (Some parishSameNightDay1) all12Spawns
    Assert.Equal(12, sameNightDeployed.Length)
    Assert.DoesNotContain(sameNightDeployed, fun s -> (ActorId.value s.Id).EndsWith("-buddy", StringComparison.Ordinal))

    let graphDay2 = { op0.Parish.Value.SabotageGraph with NightsElapsed = 1 }
    let parishFarmHardened =
        { parishSameNightDay1 with
            SabotageGraph = graphDay2 }
    let deployedFarmHardened, remFarmHardened =
        ParishGarrison.deploySentriesForSortie (Some parishFarmHardened) all12Spawns
    Assert.Equal(16, deployedFarmHardened.Length)
    Assert.Equal(28 - 16, remFarmHardened)

    let buddies =
        deployedFarmHardened
        |> List.filter (fun s -> (ActorId.value s.Id).EndsWith("-buddy", StringComparison.Ordinal))
    Assert.Equal(4, buddies.Length)
    for b in buddies do
        let bStr = ActorId.value b.Id
        Assert.Equal(Some ParishIds.FarmsteadPoiInstanceId, ParishIds.tryInstancePrefix bStr)
        let partnerId = ActorId(bStr.Substring(0, bStr.Length - "-buddy".Length))
        let partner = deployedFarmHardened |> List.find (fun s -> s.Id = partnerId)
        let xzDist = Vec3.distance (Vec3.flattenXZ b.SpawnPosition) (Vec3.flattenXZ partner.SpawnPosition)
        Assert.True(xzDist > 0.25f && xzDist <= 3.0f, $"Expected buddy {bStr} within <= 3.0m XZ, got {xzDist}")
        let baseSlot = bStr.Substring(bStr.LastIndexOf(':') + 1)
        Assert.DoesNotContain(baseSlot, [ "patrol-1"; "patrol-2"; "patrol-3" ])

    // 3. Cap invariant: total deployed sentries never exceed min available ParishMaxLivingActiveEnemies (20)
    let allHardened =
        Map.ofList
            [ ParishIds.FarmsteadPoiInstanceId, farmHardened
              ParishIds.RoadsideRelayPoiInstanceId, farmHardened
              ParishIds.RussianGarrisonPoiInstanceId, farmHardened ]
    let parishAllHardened28 = { op0.Parish.Value with SabotageGraph = graphDay2; SectorHardening = allHardened; GarrisonReserve = 28 }
    let cappedAt20, rem20 = ParishGarrison.deploySentriesForSortie (Some parishAllHardened28) all12Spawns
    Assert.Equal(ParishIds.ParishMaxLivingActiveEnemies, cappedAt20.Length)
    Assert.Equal(28 - 20, rem20)

    let parishAllHardened14 = { op0.Parish.Value with SabotageGraph = graphDay2; SectorHardening = allHardened; GarrisonReserve = 14 }
    let cappedAt14, rem14 = ParishGarrison.deploySentriesForSortie (Some parishAllHardened14) all12Spawns
    Assert.Equal(14, cappedAt14.Length)
    Assert.Equal(0, rem14)

    let parishLowReserve5 = { op0.Parish.Value with SabotageGraph = graphDay2; SectorHardening = allHardened; GarrisonReserve = 5 }
    let cappedAt5, rem5 = ParishGarrison.deploySentriesForSortie (Some parishLowReserve5) all12Spawns
    Assert.Equal(5, cappedAt5.Length)
    Assert.Equal(0, rem5)

    // 4. Hydrated sortie places buddy inside Slice 2E's 5.5m close-huddle witness radius
    let opFarmHardened = { op0 with Parish = Some parishFarmHardened }
    let soldier1 =
        { opFarmHardened.Roster.[ActorId "soldier-1"] with
            Loadout = { opFarmHardened.Roster.[ActorId "soldier-1"].Loadout with PrimaryWeapon = PrimaryWeaponKind.Suppressed22Lr } }
    let opArmed = { opFarmHardened with Roster = Map.add soldier1.Id soldier1 opFarmHardened.Roster }
    let singlePairDef =
        mkParishMapDef
            Map.empty
            [ mkSpawn ParishIds.FarmsteadPoiInstanceId 1 -30.0f 0.0f
              mkSpawn ParishIds.FarmsteadPoiInstanceId 4 -24.0f 0.0f
              mkSpawn ParishIds.RoadsideRelayPoiInstanceId 1 30.0f 0.0f ]
    let raidHydrated = Operation.beginRaidWithMap opArmed singlePairDef
    let partnerId = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1"
    let buddyId = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1-buddy"
    Assert.True(Map.containsKey partnerId raidHydrated.Patrol)
    Assert.True(Map.containsKey buddyId raidHydrated.Patrol)

    let partnerPos = raidHydrated.Patrol.[partnerId].Position
    let shooterPos = Vec3.add partnerPos (Vec3.create 0.0f 0.0f 12.0f)
    let positionedRaid =
        { raidHydrated with
            Soldiers =
                raidHydrated.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Position = shooterPos
                        Ammo22LrRounds = 20
                        WeaponCooldown = 0.0f
                        IsSprinting = false }))
            Patrol =
                raidHydrated.Patrol
                |> Map.change partnerId (Option.map (fun m -> { m with IsSpotted = true; Hp = 10 }))
                |> Map.change buddyId (Option.map (fun m -> { m with Facing = Vec3.create 0.0f 0.0f -1.0f })) }
    let sensors : SensorSnapshot =
        { NavSteer = Map.empty
          Sightlines =
            Map.ofList
                [ (ActorId "soldier-1", partnerId), { HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 12.0f } ]
          AdjacentCover = Map.empty
          NearbyCover = Map.empty }
    let afterShot, _ =
        Simulation.step
            positionedRaid
            { DeltaSeconds = 0.1f
              Commands = [ OrderAttackTarget(ActorId "soldier-1", partnerId) ]
              Sensors = sensors }
    Assert.True(afterShot.Patrol.[partnerId].Hp <= 0, "Expected partner sentry to be killed by shot")
    Assert.Equal(1.0f, afterShot.Patrol.[buddyId].Awareness, 3)
    Assert.Equal(Engaging, afterShot.Patrol.[buddyId].Posture)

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

let private withStayBehindAssembly (action: Assembly -> unit) =
    let binDir = Path.Combine(findRepoRoot (), "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let dllPath = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = StayBehindAssemblyContext(binDir)
    try
        action (ctx.LoadFromAssemblyPath(dllPath))
    finally
        ctx.Unload()

[<Fact>]
let ``Powered_floodlights_boost_AiVision_and_sensor_envelope_until_FeederPowerCut_darkens_them`` () =
    let op0 = Operation.createNewParishWithSeed 101u
    let farmBox = op0.Parish.Value.Blueprint.Pois |> List.find (fun p -> p.InstanceId = ParishIds.FarmsteadPoiInstanceId) |> fun p -> p.FootprintAabb
    let farmCenter = Vec3.create ((farmBox.MinX + farmBox.MaxX) * 0.5f) 0.0f ((farmBox.MinZ + farmBox.MaxZ) * 0.5f)
    let outsidePos = Vec3.create (farmBox.MaxX + 20.0f) 0.0f farmCenter.Z

    let farmHardened : SectorHardeningState =
        { HardeningLevel = 1
          FloodlightsActive = true
          BuddyPairsEnabled = true
          LastIncidentNight = Some 1 }
    let opHardened =
        { op0 with
            Parish = Some { op0.Parish.Value with SectorHardening = Map.ofList [ ParishIds.FarmsteadPoiInstanceId, farmHardened ] } }

    let mapDef =
        mkParishMapDef
            Map.empty
            [ { Id = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1"
                SpawnPosition = Vec3.sub farmCenter (Vec3.create 0.0f 0.0f 32.0f)
                Waypoints = [ Vec3.sub farmCenter (Vec3.create 0.0f 0.0f 32.0f) ] }
              { Id = ActorId $"{ParishIds.RoadsideRelayPoiInstanceId}:patrol-1"
                SpawnPosition = Vec3.create 40.0f 0.0f 0.0f
                Waypoints = [ Vec3.create 40.0f 0.0f 0.0f ] } ]

    let raidPowered = Operation.beginRaidWithMap opHardened mapDef
    Assert.Contains(ParishIds.FarmsteadPoiInstanceId, raidPowered.ParishModifiers.ActiveFloodlightPois)
    Assert.Contains(farmBox, raidPowered.ParishModifiers.ActiveFloodlightZones)

    let snapPowered = Interop.ToSnapshot raidPowered
    Assert.True(snapPowered.HasActiveFloodlights)
    Assert.Equal(1.35f, snapPowered.MaxFloodlightSightMultiplier, 3)

    // Legacy SimulationSnapshotDto ctor preserves HasActiveFloodlights = false and MaxFloodlightSightMultiplier = 1.0f
    let legacySnap = SimulationSnapshotDto(0.0f, Array.empty)
    Assert.False(legacySnap.HasActiveFloodlights)
    Assert.Equal(1.0f, legacySnap.MaxFloodlightSightMultiplier, 3)

    // AiVision multipliers inside vs outside powered floodlight zone
    let baseSight = Simulation.DefaultMaxSightRange // 28.0f
    let baseSoldier =
        { raidPowered.Soldiers.[ActorId "soldier-1"] with
            Position = farmCenter
            CarryingBergen = false
            Stance = SoldierStance.Standing }
    let soldierOutside = { baseSoldier with Position = outsidePos }
    let zones = raidPowered.ParishModifiers.ActiveFloodlightZones

    let boostedSoldierRange = AiVision.effectiveSoldierDetectionRangeInZones zones WeatherCondition.Clear baseSight baseSoldier
    let outsideSoldierRange = AiVision.effectiveSoldierDetectionRangeInZones zones WeatherCondition.Clear baseSight soldierOutside
    Assert.Equal(baseSight * 1.35f, boostedSoldierRange, 3)
    Assert.Equal(baseSight, outsideSoldierRange, 3)

    let boostedCorpseRange = AiVision.effectiveCorpseDetectionRangeInZones zones baseSight farmCenter
    let outsideCorpseRange = AiVision.effectiveCorpseDetectionRangeInZones zones baseSight outsidePos
    Assert.Equal(baseSight * AiVision.CorpseDetectionRangeMultiplier * 1.35f, boostedCorpseRange, 3)
    Assert.Equal(baseSight * AiVision.CorpseDetectionRangeMultiplier, outsideCorpseRange, 3)

    // Ai.selectNearestConeVisibleSoldierTargetInZones sees soldier at 32.0m (> 28m, <= 37.8m) inside zone, not outside
    let observer =
        { raidPowered.Patrol.[ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1"] with
            Position = Vec3.sub farmCenter (Vec3.create 0.0f 0.0f 32.0f)
            Facing = Vec3.create 0.0f 0.0f 1.0f }
    let soldiersInZone = Map.ofList [ baseSoldier.Id, baseSoldier ]
    let sightlines =
        Map.ofList
            [ (observer.Id, baseSoldier.Id), { HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 32.0f } ]
    let targetHit = Ai.selectNearestConeVisibleSoldierTargetInZones zones observer baseSight WeatherCondition.Clear sightlines soldiersInZone
    Assert.True(targetHit.IsSome, "Expected powered floodlight zone to extend cone detection to 32.0m")
    let targetMissNoZones = Ai.selectNearestConeVisibleSoldierTargetInZones [] observer baseSight WeatherCondition.Clear sightlines soldiersInZone
    Assert.True(targetMissNoZones.IsNone, "Expected baseline detection without floodlights to miss at 32.0m")

    // Simulation.step awareness grows at 32.0m inside powered floodlight zone
    let stepPowered, _ =
        Simulation.step
            { raidPowered with
                Soldiers = soldiersInZone
                Patrol = Map.ofList [ observer.Id, observer ] }
            { DeltaSeconds = 0.2f
              Commands = []
              Sensors =
                { NavSteer = Map.empty
                  Sightlines = sightlines
                  AdjacentCover = Map.empty
                  NearbyCover = Map.empty } }
    Assert.True(stepPowered.Patrol.[observer.Id].Awareness > 0.0f, "Expected Simulation.step awareness gain at 32.0m under powered floodlight")

    // SpatialSensorService.Sightlines expands pair & corpse envelopes by 1.35x when HasActiveFloodlights is true
    withStayBehindAssembly (fun asm ->
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", true)
        let flags = BindingFlags.Public ||| BindingFlags.Static
        let pairEnvMethod = sensorType.GetMethod("ComputePairSightlineEnvelope", flags)
        let corpsePairsMethod = sensorType.GetMethod("SelectUndiscoveredCorpseSightlinePairs", flags)
        Assert.NotNull(pairEnvMethod)
        Assert.NotNull(corpsePairsMethod)

        let soldierDto =
            { snapPowered.Soldiers.[0] with
                Position = farmCenter
                CarryingBergen = false
                Stance = SoldierStance.Standing
                PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 }

        let boostedEnv = pairEnvMethod.Invoke(null, [| box snapPowered; box soldierDto |]) :?> float32
        Assert.Equal(baseSight * 1.35f, boostedEnv, 2)

        let corpseNode : LootNode =
            { Id = NodeId "corpse-1"
              Kind = LootNodeKind.Corpse
              Position = farmCenter
              Label = "Corpse"
              Contents = []
              SearchDurationSeconds = 1.0f
              IsCorpseDiscovered = false
              CheckInRemainingSeconds = None }
        let sentryId = ActorId $"{ParishIds.FarmsteadPoiInstanceId}:patrol-1"
        let sentryFacingSouth =
            { raidPowered.Patrol.[sentryId] with
                Position = Vec3.sub farmCenter (Vec3.create 0.0f 0.0f 8.5f)
                Facing = Vec3.create 0.0f 0.0f 1.0f }
        let poweredCorpseSnap =
            { raidPowered with
                Patrol = Map.ofList [ sentryId, sentryFacingSouth ]
                LootNodes = Map.ofList [ corpseNode.Id, corpseNode ] }
            |> Interop.ToSnapshot
        let poweredPairs = corpsePairsMethod.Invoke(null, [| box poweredCorpseSnap |]) :?> Array
        Assert.Equal(1, poweredPairs.Length)

        // When FeederPowerCut is active, HasActiveFloodlights = false and 8.5m (> 7.0m baseline corpse range) returns 0 pairs
        let feederNodeId = opHardened.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-feeder-power"].WorldNodeId.Value
        let darkGraph =
            SabotageGraph.applyRaidOutcome Set.empty (Set.singleton feederNodeId) false opHardened.Parish.Value.SabotageGraph
        let opDark = { opHardened with Parish = Some { opHardened.Parish.Value with SabotageGraph = darkGraph } }
        let raidDark = Operation.beginRaidWithMap opDark mapDef
        Assert.Contains(SystemicCouplingKind.FeederPowerCut, opDark.Parish.Value.SabotageGraph.ActiveCouplings)
        Assert.Empty(raidDark.ParishModifiers.ActiveFloodlightPois)
        Assert.Empty(raidDark.ParishModifiers.ActiveFloodlightZones)

        let snapDark = Interop.ToSnapshot raidDark
        Assert.False(snapDark.HasActiveFloodlights)
        Assert.Equal(1.0f, snapDark.MaxFloodlightSightMultiplier, 3)

        let darkEnv = pairEnvMethod.Invoke(null, [| box snapDark; box soldierDto |]) :?> float32
        Assert.Equal(baseSight, darkEnv, 2)

        let darkCorpseSnap =
            { raidDark with
                Patrol = Map.ofList [ sentryId, sentryFacingSouth ]
                LootNodes = Map.ofList [ corpseNode.Id, corpseNode ] }
            |> Interop.ToSnapshot
        let darkPairs = corpsePairsMethod.Invoke(null, [| box darkCorpseSnap |]) :?> Array
        Assert.Empty(darkPairs))


