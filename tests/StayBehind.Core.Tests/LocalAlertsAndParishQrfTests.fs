module StayBehind.Core.Tests.LocalAlertsAndParishQrfTests

open System
open System.IO
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

[<Fact>]
let ``QrfWave_and_ParishGenerator_splits_stay_under_450_lines_and_preserve_legacy_QrfWave_contracts`` () =
    let coreDir = Path.Combine(findRepoRoot (), "src", "StayBehind.Core")
    let expectedSplitFiles =
        [ "QrfWave.fs"
          "QrfPursuer.fs"
          "ParishGenerator.fs"
          "ParishCottages.fs" ]

    for fileName in expectedSplitFiles do
        let fullPath = Path.Combine(coreDir, fileName)
        Assert.True(File.Exists(fullPath), $"Expected {fileName} at {fullPath}")
        let lineCount = File.ReadAllLines(fullPath).Length
        Assert.True(lineCount < 450, $"Expected {fileName} < 450 lines, found {lineCount}")

    // ParishGenerator.seedPersistentContainers seeds >= 2 russian_garrison_poi:loot-* containers
    for seed in [ 1u; 7u; 17u ] do
        let bp = ParishGenerator.generate seed
        let containers = ParishGenerator.seedPersistentContainers seed bp
        let garrisonLoot =
            containers
            |> Map.toList
            |> List.choose (fun (id, node) ->
                let raw = NodeId.value id
                if raw.StartsWith(ParishIds.RussianGarrisonPoiInstanceId + ":loot-", StringComparison.Ordinal) then
                    Some node
                else
                    None)
        Assert.True(garrisonLoot.Length >= 2, $"Seed {seed}: expected >= 2 russian_garrison_poi:loot-* containers, got {garrisonLoot.Length}")
        for node in garrisonLoot do
            Assert.Equal(LootNodeKind.Container, node.Kind)
            Assert.NotEmpty(node.Contents)

    // Legacy non-parish raid keeps 120s base countdown (at alert 0), 3..4-man waves, <= 14 cap, and Wave-2 anchor rotation
    let anchor1 = Vec3.create -12.0f 0.0f -76.0f
    let anchor2 = Vec3.create 14.0f 0.0f -20.0f
    let legacyOp0 = Operation.createNewWithSeed 4242u
    let legacyBase0 = Operation.beginRaid legacyOp0
    let legacyRaid0 =
        { legacyBase0 with
            SiteId = "farmstead"
            BaseEntrance = Some { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 4.5f; IsWoodland = true }
            QrfEntryAnchors = [ anchor1; anchor2 ]
            Patrol =
                legacyBase0.Patrol
                |> Map.map (fun _ m -> { m with Awareness = 1.0f; Posture = Engaging }) }

    let mutable curLegacy = legacyRaid0
    for _ in 1 .. 20 do
        if curLegacy.QrfWaveState = Dormant then
            curLegacy <- (Interop.Step curLegacy 0.25f Array.empty (SensorSnapshotDto(Array.empty))).State
    match curLegacy.QrfWaveState with
    | Countdown rem -> Assert.InRange(rem, 119.5f, 120.5f)
    | other -> Assert.Fail($"Expected legacy 120s Countdown, got {other}")

    let legacyOpHigh = { legacyOp0 with ParishAlert = 100 }
    let legacyBaseHigh = Operation.beginRaid legacyOpHigh
    let legacyRaid =
        { legacyBaseHigh with
            SiteId = "farmstead"
            BaseEntrance = Some { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 4.5f; IsWoodland = true }
            QrfEntryAnchors = [ anchor1; anchor2 ]
            QrfWaveState = Countdown 0.1f
            QrfRemainingSeconds = Some 0.1f }

    let mutable state = (Interop.Step legacyRaid 0.2f Array.empty (SensorSnapshotDto(Array.empty))).State

    let w1Members =
        state.Patrol
        |> Map.toList
        |> List.filter (fun (id, _) -> (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal))
        |> List.map snd
    Assert.InRange(w1Members.Length, 3, 4)

    for _ in [ 2; 3; 4 ] do
        let ready =
            { state with
                QrfWaveState = WaveActive(state.QrfWaveCount, 0.1f)
                QrfRemainingSeconds = Some 0.1f }
        state <- (Interop.Step ready 0.2f Array.empty (SensorSnapshotDto(Array.empty))).State
        let livingActive =
            state.Patrol
            |> Map.toSeq
            |> Seq.sumBy (fun (_, m) -> if m.Hp > 0 && m.Posture <> EscapedOffMap then 1 else 0)
        Assert.True(livingActive <= 14, $"Expected <= 14 legacy active enemies, got {livingActive}")

    let w2Members =
        state.Patrol
        |> Map.toList
        |> List.filter (fun (id, _) -> (ActorId.value id).StartsWith("patrol-qrf-w2-", StringComparison.Ordinal))
        |> List.map snd
    Assert.InRange(w2Members.Length, 1, 4)
    Assert.True(Vec3.distance (Vec3.flattenXZ w2Members.Head.Position) (Vec3.flattenXZ anchor2) <= 3.0f)

[<Fact>]
let ``Parish_gunshots_blasts_missed_checkins_and_fallbacks_stay_local_within_85m_leaving_distant_POIs_patrolling`` () =
    let op = Operation.createNewParishWithSeed 21u
    let farmPos = Vec3.create -56.0f 0.0f 6.0f
    let relayPos = Vec3.create 56.0f 0.0f -6.0f
    let garrisonPos = Vec3.create 0.0f 0.0f -80.0f
    let shooterPos = Vec3.create -46.0f 0.0f 10.0f

    let mkPatrolSpawn id pos =
        { Id = ActorId id
          SpawnPosition = pos
          Waypoints = [ pos ] }

    let mapDef : RaidMapDefinition =
        { SiteId = ParishIds.ParishSectorSiteId
          Bounds = ParishGenerator.ParishBounds
          BaseEntrance = { Center = Vec3.create 0.0f 0.0f 86.0f; Radius = 4.5f; IsWoodland = true }
          SquadSpawns =
            [ { Id = ActorId "soldier-1"; SpawnPosition = shooterPos }
              { Id = ActorId "soldier-4"; SpawnPosition = Vec3.create -48.0f 0.0f 10.0f } ]
          BivouacPatrolSpawns =
            [ mkPatrolSpawn "farmstead_poi:patrol-1" farmPos
              mkPatrolSpawn "farmstead_poi:patrol-2" (Vec3.create -36.0f 0.0f 6.0f)
              mkPatrolSpawn "farmstead_poi:patrol-3" (Vec3.create -50.0f 0.0f 8.0f)
              mkPatrolSpawn "farmstead_poi:patrol-4" (Vec3.create -48.0f 0.0f 8.0f)
              mkPatrolSpawn "roadside_relay_poi:patrol-1" relayPos
              mkPatrolSpawn "russian_garrison_poi:patrol-1" garrisonPos ]
          SweepPatrolSpawns = []
          ReinforcementSpawns = []
          CampfirePosition = None
          QrfEntryAnchors = [ Vec3.create 0.0f 0.0f -60.0f ]
          GarrisonQrfAnchor = Some(Vec3.create 0.0f 0.0f -60.0f)
          RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
          LootAnchors = Map.empty
          CommsRelayAnchor = None
          TacticalFixtures = Map.empty }

    let baseRaid =
        { Operation.beginRaidWithMap op mapDef with
            PatrolGoal = PatrolGoalKind.VillageSweep
            Soldiers =
                (Operation.beginRaidWithMap op mapDef).Soldiers
                |> Map.map (fun _ s ->
                    { s with
                        ActiveWeaponSlot = ActiveWeaponSlot.Primary
                        AmmoRounds = 30
                        Loadout = { s.Loadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556; ClaymoreMines = 1; DelayPe8Charges = 1 }
                        Grenades = 1 }) }

    let assertDistantCalm (label: string) (st: SimulationState) =
        for remoteId in [ "roadside_relay_poi:patrol-1"; "russian_garrison_poi:patrol-1" ] do
            let m = st.Patrol.[ActorId remoteId]
            Assert.True(m.Posture = Patrolling, $"{label}: expected {remoteId} to remain Patrolling, got {m.Posture}")
            Assert.Equal(0.0f, m.Awareness, 3)

    let emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

    // 1. Unsuppressed rifle shot at Farmstead
    let shotSightlines =
        [| { ObserverId = "soldier-4"
             TargetId = "farmstead_poi:patrol-1"
             HasLineOfSight = true
             TargetCover = CoverGrade.None
             Distance = Vec3.distance shooterPos farmPos } |]
    let afterShot =
        Interop.Step
            baseRaid
            0.25f
            [| PlayerCommandDto.Attack("soldier-4", "farmstead_poi:patrol-1") |]
            (SensorSnapshotDto(Array.empty, shotSightlines))
    Assert.True(afterShot.State.Patrol.[ActorId "farmstead_poi:patrol-2"].Posture <> Patrolling)
    assertDistantCalm "LoudShot" afterShot.State

    // 2a. Frag grenade detonation at Farmstead
    let afterThrow =
        Interop.Step
            baseRaid
            0.1f
            [| PlayerCommandDto.ThrowGrenade("soldier-1", farmPos) |]
            emptySensors
    let afterFrag = Interop.Step afterThrow.State 1.6f Array.empty emptySensors
    Assert.Contains(afterFrag.Events, fun e -> e.Kind = SimEventKind.GrenadeDetonated)
    Assert.Equal(Investigating, afterFrag.State.Patrol.[ActorId "farmstead_poi:patrol-2"].Posture)
    assertDistantCalm "FragBlast" afterFrag.State

    // 2b. Claymore detonation at Farmstead
    let armedMine : EmplacedClaymore =
        { Id = 77
          OwnerId = ActorId "soldier-1"
          Position = Vec3.create -54.0f 0.0f 6.0f
          Facing = Vec3.create -1.0f 0.0f 0.0f
          Mode = ClaymoreTriggerMode.Command
          ArmingRemainingSeconds = 0.0f }
    let withMine = { baseRaid with EmplacedClaymores = [ armedMine ]; NextClaymoreId = 78 }
    let afterClaymore =
        Interop.Step withMine 0.1f [| PlayerCommandDto.UseKitItem("soldier-1", "claymore:detonate") |] emptySensors
    Assert.Contains(afterClaymore.Events, fun e -> e.Kind = SimEventKind.ClaymoreDetonated)
    Assert.Equal(Investigating, afterClaymore.State.Patrol.[ActorId "farmstead_poi:patrol-2"].Posture)
    assertDistantCalm "ClaymoreBlast" afterClaymore.State

    // 2c. PE8 fixture blast at Farmstead
    let pe8Id = NodeId "farmstead_poi:fuel-pe8"
    let pe8Fixture =
        { Id = pe8Id
          Kind = TacticalFixtureKind.ExteriorPe8Target
          Position = farmPos
          Label = "Farm Fuel"
          State = DelayArmed 0.05f }
    let withPe8 = { baseRaid with TacticalFixtures = Map.add pe8Id pe8Fixture baseRaid.TacticalFixtures }
    let afterPe8 = Interop.Step withPe8 0.1f Array.empty emptySensors
    Assert.Contains(afterPe8.Events, fun e -> e.Kind = SimEventKind.FixtureDestroyed)
    Assert.Equal(Investigating, afterPe8.State.Patrol.[ActorId "farmstead_poi:patrol-2"].Posture)
    assertDistantCalm "Pe8Blast" afterPe8.State

    // 3. Local corpse discovery at Farmstead (without CheckInMissed timers)
    let corpseId = NodeId "corpse-farmstead_poi:patrol-1"
    let corpsePos = Vec3.create -42.0f 0.0f 6.0f
    let corpseNode = Logistics.createCorpseLootNodeForKill true false (ActorId "farmstead_poi:patrol-1") corpsePos
    Assert.Equal(None, corpseNode.CheckInRemainingSeconds)
    let withLocalCorpse =
        { baseRaid with
            Patrol =
                baseRaid.Patrol
                |> Map.change (ActorId "farmstead_poi:patrol-1") (Option.map (fun m -> { m with Hp = 0 }))
                |> Map.change (ActorId "farmstead_poi:patrol-2") (Option.map (fun m -> { m with Facing = Vec3.create -1.0f 0.0f 0.0f }))
            LootNodes = Map.add corpseId corpseNode baseRaid.LootNodes }
    let mutable corpseCur = withLocalCorpse
    let corpseEvents = ResizeArray<SimEventDto>()
    for _ in 1 .. 25 do
        let p2 = corpseCur.Patrol.[ActorId "farmstead_poi:patrol-2"]
        let dist = Vec3.distance (Vec3.flattenXZ p2.Position) (Vec3.flattenXZ corpsePos)
        let dir =
            let d = Vec3.flattenXZ (Vec3.sub corpsePos p2.Position)
            if Vec3.lengthSq d > 1e-6f then Vec3.normalize d else Vec3.zero
        let steers =
            match p2.MoveTarget with
            | Some _ -> [| { ActorId = "farmstead_poi:patrol-2"; Steer = dir } |]
            | None -> Array.empty
        let sight =
            [| { ObserverId = "farmstead_poi:patrol-2"
                 TargetId = NodeId.value corpseId
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = dist } |]
        let s = Interop.Step corpseCur 0.2f Array.empty (SensorSnapshotDto(steers, sight))
        corpseEvents.AddRange(s.Events)
        corpseCur <- s.State
    Assert.DoesNotContain(corpseEvents, fun e -> e.Kind = SimEventKind.CheckInMissed)
    Assert.Contains(corpseEvents, fun e -> e.Kind = SimEventKind.CorpseDiscovered && e.TargetId = NodeId.value corpseId)
    Assert.True(corpseCur.LootNodes.[corpseId].IsCorpseDiscovered)
    assertDistantCalm "LocalCorpseDiscovery" corpseCur

    // 4. 2-casualty fallback at Farmstead (including post-fallback regroup)
    let fallbackSetup =
        { baseRaid with
            Patrol =
                baseRaid.Patrol
                |> Map.change (ActorId "farmstead_poi:patrol-1") (Option.map (fun m -> { m with Hp = 0 }))
                |> Map.change (ActorId "farmstead_poi:patrol-2") (Option.map (fun m -> { m with Hp = 0 }))
                |> Map.change (ActorId "farmstead_poi:patrol-3") (Option.map (fun m -> { m with Awareness = 1.0f; Posture = Engaging })) }
    let afterFallback = Interop.Step fallbackSetup 0.25f Array.empty emptySensors
    Assert.Equal(FallingBack, afterFallback.State.Patrol.[ActorId "farmstead_poi:patrol-3"].Posture)
    Assert.Equal(FallingBack, afterFallback.State.Patrol.[ActorId "farmstead_poi:patrol-4"].Posture)
    assertDistantCalm "FallbackStart" afterFallback.State

    // Advance past FallbackMaxSeconds so Farmstead regroups; distant POIs must remain Patrolling with Awareness = 0
    let mutable regroupState = afterFallback.State
    for _ in 1 .. 35 do
        regroupState <- (Interop.Step regroupState 0.25f Array.empty emptySensors).State
    Assert.Equal(PatrolFallbackState.Regrouped, regroupState.PatrolFallbackState)
    assertDistantCalm "FallbackRegrouped" regroupState

[<Fact>]
let ``Parish_QRF_musters_in_25s_spawns_8_armoured_troops_up_to_20_cap_at_GarrisonQrfAnchor_and_scales_transit_by_distance`` () =
    let op = Operation.createNewParishWithSeed 31u
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
    let decoyAnchor1 = Vec3.create -60.0f 0.0f 10.0f
    let decoyAnchor2 = Vec3.create 60.0f 0.0f 10.0f
    let obCenter = Vec3.create 0.0f 0.0f 90.0f

    let mkParishQrfRaid (contactPos: Vec3) (withDegradedInfra: bool) : SimulationState =
        let fixtures =
            if withDegradedInfra then
                Map.ofList
                    [ NodeId "russian_garrison_poi:garrison-generator",
                      { Id = NodeId "russian_garrison_poi:garrison-generator"
                        Kind = TacticalFixtureKind.ExteriorPe8Target
                        Position = garrisonAnchor
                        Label = "Garrison Generator"
                        State = TacticalFixtureState.DestroyedBlast } ]
            else
                Map.empty
        let mapDef : RaidMapDefinition =
            { SiteId = ParishIds.ParishSectorSiteId
              Bounds = ParishGenerator.ParishBounds
              BaseEntrance = { Center = obCenter; Radius = 4.5f; IsWoodland = true }
              SquadSpawns =
                [ { Id = ActorId "soldier-1"; SpawnPosition = obCenter }
                  { Id = ActorId "soldier-2"; SpawnPosition = Vec3.create 2.0f 0.0f 90.0f } ]
              BivouacPatrolSpawns =
                [ { Id = ActorId "russian_garrison_poi:patrol-1"
                    SpawnPosition = Vec3.create 0.0f 0.0f -75.0f
                    Waypoints = [ Vec3.create 0.0f 0.0f -75.0f ] }
                  { Id = ActorId "farmstead_poi:patrol-1"
                    SpawnPosition = Vec3.create -50.0f 0.0f 55.0f
                    Waypoints = [ Vec3.create -50.0f 0.0f 55.0f ] } ]
              SweepPatrolSpawns = []
              ReinforcementSpawns = []
              CampfirePosition = None
              QrfEntryAnchors = [ decoyAnchor1; decoyAnchor2; garrisonAnchor ]
              GarrisonQrfAnchor = Some garrisonAnchor
              RetreatExits = [ Vec3.create 88.0f 0.0f 0.0f ]
              LootAnchors = Map.empty
              CommsRelayAnchor = None
              TacticalFixtures = fixtures }
        let baseRaid = Operation.beginRaidWithMap op mapDef
        { baseRaid with
            Soldiers = baseRaid.Soldiers |> Map.map (fun _ s -> { s with Hp = 500 })
            Patrol =
                baseRaid.Patrol
                |> Map.change (ActorId "russian_garrison_poi:patrol-1") (Option.map (fun m ->
                    { m with
                        Awareness = 1.0f
                        Posture = Engaging
                        KnownThreatPosition = Some contactPos
                        AlarmPhase = TransmittingRadio(contactPos, 0.2f) })) }

    let emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

    // 1. Base 25.0s muster countdown + 1.5x SabotageFixtures.qrfDurationScale (37.5s)
    let normalTrigger = Interop.Step (mkParishQrfRaid (Vec3.create 0.0f 0.0f -35.0f) false) 0.25f Array.empty emptySensors
    Assert.Contains(normalTrigger.Events, fun e -> e.Kind = SimEventKind.QrfTriggered)
    match normalTrigger.State.QrfWaveState with
    | Countdown rem -> Assert.InRange(rem, 24.5f, 25.5f)
    | other -> Assert.Fail($"Expected 25s Countdown on parish raid, got {other}")

    let degradedTrigger = Interop.Step (mkParishQrfRaid (Vec3.create 0.0f 0.0f -35.0f) true) 0.25f Array.empty emptySensors
    match degradedTrigger.State.QrfWaveState with
    | Countdown rem -> Assert.InRange(rem, 37.0f, 38.0f)
    | other -> Assert.Fail($"Expected 37.5s degraded Countdown on parish raid, got {other}")

    // 2. Wave 1 spawns 8 armoured QRF members at 8 distinct road-column offsets around GarrisonQrfAnchor
    let w1Ready =
        { normalTrigger.State with
            QrfWaveState = Countdown 0.1f
            QrfRemainingSeconds = Some 0.1f }
    let w1Step = Interop.Step w1Ready 0.2f Array.empty emptySensors
    let w1Members =
        w1Step.State.Patrol
        |> Map.toList
        |> List.filter (fun (id, _) -> (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal))
        |> List.map snd
    Assert.Equal(8, w1Members.Length)
    Assert.All(w1Members, fun m ->
        Assert.True(m.IsQrfMember)
        Assert.True(m.IsArmoured)
        Assert.True(Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ garrisonAnchor) <= 6.0f))
    let w1DistinctPositions = w1Members |> List.map (fun m -> m.Position) |> List.distinct
    Assert.Equal(8, w1DistinctPositions.Length)

    // 3. Wave 2 also spawns 8 armoured troops exclusively at GarrisonQrfAnchor (2 initial + 8 + 8 = 18 <= 20),
    //    and Wave 3 caps at ParishMaxLivingActiveEnemies = 20
    let w2Ready =
        { w1Step.State with
            QrfWaveState = WaveActive(1, 0.1f)
            QrfRemainingSeconds = Some 0.1f }
    let w2Step = Interop.Step w2Ready 0.2f Array.empty emptySensors
    let w2Members =
        w2Step.State.Patrol
        |> Map.toList
        |> List.filter (fun (id, _) -> (ActorId.value id).StartsWith("patrol-qrf-w2-", StringComparison.Ordinal))
        |> List.map snd
    Assert.Equal(8, w2Members.Length)
    Assert.All(w2Members, fun m ->
        Assert.True(m.IsArmoured)
        Assert.True(Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ garrisonAnchor) <= 6.0f))

    let w3Ready =
        { w2Step.State with
            QrfWaveState = WaveActive(2, 0.1f)
            QrfRemainingSeconds = Some 0.1f }
    let w3Step = Interop.Step w3Ready 0.2f Array.empty emptySensors
    let totalLiving =
        w3Step.State.Patrol
        |> Map.toSeq
        |> Seq.sumBy (fun (_, m) -> if m.Hp > 0 && m.Posture <> EscapedOffMap then 1 else 0)
    Assert.Equal(20, totalLiving)

    // 4. AC-4: Transit time scales proportionally with distance from GarrisonQrfAnchor
    let timeToReachContact (contactPos: Vec3) : float32 =
        let initial =
            { (Interop.Step (mkParishQrfRaid contactPos false) 0.1f Array.empty emptySensors).State with
                QrfWaveState = Countdown 0.1f
                QrfRemainingSeconds = Some 0.1f }
        let spawned = (Interop.Step initial 0.2f Array.empty emptySensors).State
        let w1Ids =
            spawned.Patrol
            |> Map.toList
            |> List.choose (fun (id, _) ->
                if (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal) then Some id else None)
        let mutable cur = spawned
        let mutable elapsed = 0.0f
        let mutable arrivedElapsed : float32 option = None
        let dt = 0.25f
        for _ in 1 .. 200 do
            if arrivedElapsed.IsNone then
                let steers =
                    cur.Patrol
                    |> Map.toArray
                    |> Array.choose (fun (id, m) ->
                        if m.IsQrfMember && m.Hp > 0 then
                            let target = m.MoveTarget |> Option.defaultValue contactPos
                            let delta = Vec3.flattenXZ (Vec3.sub target m.Position)
                            let dir = if Vec3.lengthSq delta > 1e-6f then Vec3.normalize delta else Vec3.zero
                            Some { ActorId = ActorId.value id; Steer = dir }
                        else
                            None)
                cur <- (Interop.Step cur dt Array.empty (SensorSnapshotDto(steers))).State
                elapsed <- elapsed + dt
                let allReachedContact =
                    w1Ids
                    |> List.forall (fun id ->
                        let m = cur.Patrol.[id]
                        Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ contactPos) <= 2.0f
                        || m.KnownThreatPosition.IsNone)
                if allReachedContact then
                    arrivedElapsed <- Some elapsed
        arrivedElapsed |> Option.defaultWith (fun () -> failwith $"QRF failed to reach contact {contactPos} within 50s")

    let nearTime = timeToReachContact (Vec3.create 0.0f 0.0f -35.0f)
    let southTime = timeToReachContact (Vec3.create -45.0f 0.0f 55.0f)
    Assert.True(nearTime < southTime / 3.0f, $"Expected nearTime ({nearTime:F2}s) < southTime/3 ({southTime / 3.0f:F2}s)")

    // 5. Incident holding: once Parish QRF reaches QrfDispatchOrigin unspotted, it holds there (MoveTarget = None)
    //    rather than marching toward BaseEntrance.Center (obCenter).
    let holdContact = Vec3.create 0.0f 0.0f -35.0f
    let holdTriggered = (Interop.Step (mkParishQrfRaid holdContact false) 0.25f Array.empty emptySensors).State
    Assert.Equal(Some holdContact, holdTriggered.QrfDispatchOrigin)
    let holdReady = { holdTriggered with QrfWaveState = Countdown 0.1f; QrfRemainingSeconds = Some 0.1f }
    let mutable holdCur = (Interop.Step holdReady 0.2f Array.empty emptySensors).State
    let holdW1Ids =
        holdCur.Patrol
        |> Map.toList
        |> List.choose (fun (id, _) ->
            if (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal) then Some id else None)
    for _ in 1 .. 60 do
        let steers =
            holdCur.Patrol
            |> Map.toArray
            |> Array.choose (fun (id, m) ->
                if m.IsQrfMember && m.Hp > 0 && m.MoveTarget.IsSome then
                    let delta = Vec3.flattenXZ (Vec3.sub m.MoveTarget.Value m.Position)
                    if Vec3.lengthSq delta > 1e-6f then Some { ActorId = ActorId.value id; Steer = Vec3.normalize delta } else None
                else
                    None)
        holdCur <- (Interop.Step holdCur 0.25f Array.empty (SensorSnapshotDto(steers))).State
    for id in holdW1Ids do
        let m = holdCur.Patrol.[id]
        Assert.Equal(None, m.MoveTarget)
        Assert.True(Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ holdContact) <= 1.5f)
        Assert.True(Vec3.distance (Vec3.flattenXZ m.Position) (Vec3.flattenXZ obCenter) > 80.0f)


