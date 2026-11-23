module StayBehind.Core.Tests.GarrisonAttritionAndObCoreTests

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

let private emptySensors = SensorSnapshotDto(Array.empty, Array.empty)

let private buildTenSentryParishMapDef (fixtures: Map<NodeId, TacticalFixture>) : RaidMapDefinition =
    let obCenter = Vec3.create 0.0f 0.0f 90.0f
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f
    let sentries =
        [ 1 .. 10 ]
        |> List.map (fun i ->
            let x = float32 (i - 5) * 3.0f
            let pos = Vec3.create x 0.0f -50.0f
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
      LootAnchors = Map.empty
      CommsRelayAnchor = None
      TacticalFixtures = fixtures }

let private allLivingSoldierIds (raid: SimulationState) : ActorId list =
    raid.Soldiers
    |> Map.toList
    |> List.choose (fun (id, s) -> if s.Hp > 0 then Some id else None)

[<Fact>]
let ``Shared_28_troop_GarrisonReserve_caps_daily_sentries_and_QRF_waves_deducts_casualties_and_returns_survivors`` () =
    let op0 = Operation.createNewParishWithSeed 101u
    Assert.Equal(28, op0.Parish.Value.GarrisonReserve)

    let mapDef = buildTenSentryParishMapDef Map.empty
    let raid0 = Operation.beginRaidWithMap op0 mapDef
    Assert.Equal(10, raid0.Patrol.Count)
    Assert.Equal(18, raid0.RemainingGarrisonReserve)

    // Kill 4 sentries and trigger Wave-1 QRF (8 troopers: 18 -> 10)
    let killed4Sentries =
        [ 1 .. 4 ]
        |> List.fold
            (fun acc i ->
                Map.change (ActorId $"russian_garrison_poi:patrol-{i}") (Option.map (fun (m: PatrolMemberState) -> { m with Hp = 0 })) acc)
            raid0.Patrol
    let readyForWave1 =
        { raid0 with
            Patrol = killed4Sentries
            QrfWaveState = Countdown 0.1f
            QrfRemainingSeconds = Some 0.1f }
    let afterWave1 = (Interop.Step readyForWave1 0.2f Array.empty emptySensors).State
    Assert.Equal(10, afterWave1.RemainingGarrisonReserve)

    let w1Ids =
        afterWave1.Patrol
        |> Map.toList
        |> List.choose (fun (id, _) ->
            if (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal) then Some id else None)
    Assert.Equal(8, w1Ids.Length)

    // Kill 5 QRF troopers (6 sentries + 3 QRF survive = 9), then extract
    let patrolAfter5QrfKills =
        w1Ids
        |> List.take 5
        |> List.fold (fun acc id -> Map.change id (Option.map (fun (m: PatrolMemberState) -> { m with Hp = 0 })) acc) afterWave1.Patrol
    let extractedRaid =
        { afterWave1 with
            HasSortieActivity = true
            Patrol = patrolAfter5QrfKills
            Outcome = Victory(allLivingSoldierIds afterWave1, []) }

    let op1 = Operation.resolveRaid op0 extractedRaid
    Assert.Equal(OperationOutcome.OperationActive, op1.Outcome)
    Assert.Equal(19, op1.Parish.Value.GarrisonReserve)

    // When GarrisonReserve drops to 3, next sortie deploys only 3 sentries (RemainingGarrisonReserve = 0)
    // and QrfWave.spawnWave spawns 0 troopers.
    let opLow = { op1 with Parish = Some { op1.Parish.Value with GarrisonReserve = 3 } }
    let raidLow = Operation.beginRaidWithMap opLow mapDef
    Assert.Equal(3, raidLow.Patrol.Count)
    Assert.Equal(0, raidLow.RemainingGarrisonReserve)

    let patrolAfterZeroWave, _, spawnedZero, _ = QrfWave.spawnWave 1 raidLow raidLow.Patrol raidLow.Rng None
    Assert.Equal(0, spawnedZero)
    Assert.Equal(3, patrolAfterZeroWave.Count)

[<Fact>]
let ``Comms_Fuel_and_GarrisonHQ_sabotage_apply_35s_delay_4_man_slow_waves_and_single_10_troop_collapse`` () =
    let op0 = Operation.createNewParishWithSeed 202u
    let garrisonAnchor = Vec3.create 0.0f 0.0f -60.0f

    let mkSabotageRaid (fixtures: Map<NodeId, TacticalFixture>) (isRelayRigged: bool) =
        let mapDef = buildTenSentryParishMapDef fixtures
        let baseRaid = Operation.beginRaidWithMap op0 mapDef
        { baseRaid with
            IsRelayRigged = isRelayRigged
            Soldiers = baseRaid.Soldiers |> Map.map (fun _ s -> { s with Hp = 500 })
            Patrol =
                baseRaid.Patrol
                |> Map.map (fun _ m ->
                    { m with
                        Awareness = 1.0f
                        Posture = Engaging
                        KnownThreatPosition = Some(Vec3.create 0.0f 0.0f -30.0f)
                        AlarmPhase = TransmittingRadio(m.Position, 0.2f) }) }

    let mkFixture (id: string) (kind: TacticalFixtureKind) (fstate: TacticalFixtureState) =
        NodeId id,
        { Id = NodeId id
          Kind = kind
          Position = Vec3.create 0.0f 0.0f -20.0f
          Label = id
          State = fstate }

    // 1. Comms sabotage adds +35.0s (25s -> 60s before qrfDurationScale) for mast, rack, or relay-comms
    let baselineStep = Interop.Step (mkSabotageRaid Map.empty false) 0.25f Array.empty emptySensors
    match baselineStep.State.QrfWaveState with
    | Countdown rem -> Assert.InRange(rem, 24.5f, 25.5f)
    | other -> Assert.Fail($"Expected 25s baseline Countdown, got {other}")

    let commsVariants =
        [ Map.ofList [ mkFixture "roadside_relay_poi:relay-mast-pe8" TacticalFixtureKind.ExteriorPe8Target (DelayArmed 45.0f) ], false
          Map.ofList [ mkFixture "roadside_relay_poi:relay-rack-thermite" TacticalFixtureKind.InteriorThermiteTarget (BurningThermite 5.0f) ], false
          Map.ofList [ mkFixture "roadside_relay_poi:relay-rack-thermite" TacticalFixtureKind.InteriorThermiteTarget DestroyedSilent ], false
          Map.ofList [ mkFixture "relay-comms" TacticalFixtureKind.ExteriorPe8Target DestroyedBlast ], false
          Map.empty, true ]
    for fixtures, riggedFlag in commsVariants do
        let stepRes = Interop.Step (mkSabotageRaid fixtures riggedFlag) 0.25f Array.empty emptySensors
        match stepRes.State.QrfWaveState with
        | Countdown rem -> Assert.InRange(rem, 59.5f, 60.5f)
        | other -> Assert.Fail($"Expected 60s Comms-sabotaged Countdown, got {other}")

    // Comms + generator wrecked stacks +35s then * 1.5f = 90s
    let stackedFixtures =
        Map.ofList
            [ mkFixture "roadside_relay_poi:relay-mast-pe8" TacticalFixtureKind.ExteriorPe8Target DestroyedBlast
              mkFixture "russian_garrison_poi:garrison-generator" TacticalFixtureKind.ExteriorPe8Target DestroyedBlast ]
    let stackedStep = Interop.Step (mkSabotageRaid stackedFixtures false) 0.25f Array.empty emptySensors
    match stackedStep.State.QrfWaveState with
    | Countdown rem -> Assert.InRange(rem, 89.5f, 90.5f)
    | other -> Assert.Fail($"Expected 90s stacked Countdown, got {other}")

    // 2. Fuel/Vehicles sabotage halves parish QRF wave size (8 -> 4) and scales QrfPursuer step distance by 0.7f
    let normalRaid = mkSabotageRaid Map.empty false
    let normalWaveReady = { normalRaid with QrfWaveState = Countdown 0.1f; QrfRemainingSeconds = Some 0.1f }
    let normalWaveStep = Interop.Step normalWaveReady 0.2f Array.empty emptySensors
    let normalQrfMember =
        normalWaveStep.State.Patrol
        |> Map.toSeq
        |> Seq.map snd
        |> Seq.find (fun m -> m.IsQrfMember)

    let fuelVariants =
        [ "russian_garrison_poi:garrison-fuel-depot", TacticalFixtureKind.InteriorThermiteTarget, DestroyedSilent
          "farmstead_poi:farm-vehicle", TacticalFixtureKind.ExteriorPe8Target, DestroyedBlast ]
    for fid, fkind, fstate in fuelVariants do
        let fuelFixtures = Map.ofList [ mkFixture fid fkind fstate ]
        let fuelRaid = mkSabotageRaid fuelFixtures false
        let fuelWaveReady = { fuelRaid with QrfWaveState = Countdown 0.1f; QrfRemainingSeconds = Some 0.1f }
        let fuelWaveStep = Interop.Step fuelWaveReady 0.2f Array.empty emptySensors
        let w1Fuel =
            fuelWaveStep.State.Patrol
            |> Map.toList
            |> List.filter (fun (id, _) -> (ActorId.value id).StartsWith("patrol-qrf-w1-", StringComparison.Ordinal))
            |> List.map snd
        Assert.Equal(4, w1Fuel.Length)

        let startPos = Vec3.create garrisonAnchor.X 0.0f -60.0f
        let targetPos = Vec3.create garrisonAnchor.X 0.0f 20.0f
        let pursuer =
            { normalQrfMember with
                Position = startPos
                KnownThreatPosition = Some targetPos
                MoveTarget = Some targetPos }
        let sensors = { NavSteer = Map.empty; Sightlines = Map.empty; AdjacentCover = Map.empty; NearbyCover = Map.empty }
        let normalStepped = (QrfPursuer.stepQrfPursuer normalWaveStep.State 1.0f sensors normalWaveStep.State.Soldiers pursuer None).Value
        let fuelStepped = (QrfPursuer.stepQrfPursuer fuelWaveStep.State 1.0f sensors fuelWaveStep.State.Soldiers pursuer None).Value
        let normalDist = Vec3.distance (Vec3.flattenXZ startPos) (Vec3.flattenXZ normalStepped.Position)
        let fuelDist = Vec3.distance (Vec3.flattenXZ startPos) (Vec3.flattenXZ fuelStepped.Position)
        Assert.InRange(fuelDist, normalDist * 0.69f, normalDist * 0.71f)

    // 3a. In-raid Garrison HQ destruction drops reserve by 10 once and persists IsGarrisonHqSabotaged
    let hqFixture = mkFixture "russian_garrison_poi:garrison-hq-dump" TacticalFixtureKind.ExteriorPe8Target (DelayArmed 0.05f)
    let hqMapDef = buildTenSentryParishMapDef (Map.ofList [ hqFixture ])
    let hqRaid0 = Operation.beginRaidWithMap op0 hqMapDef
    Assert.Equal(18, hqRaid0.RemainingGarrisonReserve)
    let hqBlasted = (Interop.Step hqRaid0 0.1f Array.empty emptySensors).State
    Assert.True(hqBlasted.IsGarrisonHqSabotaged)
    Assert.Equal(8, hqBlasted.RemainingGarrisonReserve)

    let hqExtracted = { hqBlasted with HasSortieActivity = true; Outcome = Victory(allLivingSoldierIds hqBlasted, []) }
    let opAfterInRaidHq = Operation.resolveRaid op0 hqExtracted
    Assert.True(opAfterInRaidHq.Parish.Value.IsGarrisonHqSabotaged)
    Assert.Equal(18, opAfterInRaidHq.Parish.Value.GarrisonReserve)

    // Subsequent sortie does NOT subtract another 10
    let hqRaid2 = Operation.beginRaidWithMap opAfterInRaidHq hqMapDef
    Assert.True(hqRaid2.IsGarrisonHqSabotaged)
    Assert.Equal(8, hqRaid2.RemainingGarrisonReserve)
    let opAfterSecondHqSortie =
        Operation.resolveRaid
            opAfterInRaidHq
            { hqRaid2 with HasSortieActivity = true; Outcome = Victory(allLivingSoldierIds hqRaid2, []) }
    Assert.Equal(18, opAfterSecondHqSortie.Parish.Value.GarrisonReserve)

    // 3b. Off-map DelayArmed PE8 on extraction also applies single -10 collapse (>= 0)
    let armedHqMapDef = buildTenSentryParishMapDef (Map.ofList [ mkFixture "russian_garrison_poi:garrison-hq-dump" TacticalFixtureKind.ExteriorPe8Target (DelayArmed 30.0f) ])
    let offMapRaid = Operation.beginRaidWithMap op0 armedHqMapDef
    let opAfterOffMapHq =
        Operation.resolveRaid
            op0
            { offMapRaid with HasSortieActivity = true; Outcome = Victory(allLivingSoldierIds offMapRaid, []) }
    Assert.True(opAfterOffMapHq.Parish.Value.IsGarrisonHqSabotaged)
    Assert.Equal(18, opAfterOffMapHq.Parish.Value.GarrisonReserve)

    // Clamping at >= 0 when remaining strength < 10
    let lowClampOp = { op0 with Parish = Some { op0.Parish.Value with GarrisonReserve = 4 } }
    let lowClampRaid = Operation.beginRaidWithMap lowClampOp armedHqMapDef
    let lowClampFolded =
        Operation.resolveRaid
            lowClampOp
            { lowClampRaid with HasSortieActivity = true; Outcome = Victory(allLivingSoldierIds lowClampRaid, []) }
    Assert.True(lowClampFolded.Parish.Value.IsGarrisonHqSabotaged)
    Assert.Equal(0, lowClampFolded.Parish.Value.GarrisonReserve)

[<Fact>]
let ``Zero_remaining_parish_troops_stays_active_with_intact_Headworks_while_vulnerable_Headworks_destruction_wins_parish`` () =
    let baseOp = Operation.createNewParishWithSeed 303u
    let mapDef = buildTenSentryParishMapDef Map.empty

    // 1. GarrisonReserve > 0 after fold -> OperationActive
    let opPartial = { baseOp with Parish = Some { baseOp.Parish.Value with GarrisonReserve = 12 } }
    let raidPartial = Operation.beginRaidWithMap opPartial mapDef
    let killed5 =
        raidPartial.Patrol
        |> Map.toList
        |> List.take 5
        |> List.fold (fun acc (id, _) -> Map.change id (Option.map (fun (m: PatrolMemberState) -> { m with Hp = 0 })) acc) raidPartial.Patrol
    let opAfterPartial =
        Operation.resolveRaid
            opPartial
            { raidPartial with HasSortieActivity = true; Patrol = killed5; Outcome = Victory(allLivingSoldierIds raidPartial, []) }
    Assert.Equal(7, opAfterPartial.Parish.Value.GarrisonReserve)
    Assert.Equal(OperationOutcome.OperationActive, opAfterPartial.Outcome)

    // 2. Eliminating all remaining enemies + extracting on Day 7 while Headworks is intact -> stays OperationActive
    let opLastDay = { baseOp with Day = 7; Parish = Some { baseOp.Parish.Value with GarrisonReserve = 4 } }
    let raidLast = Operation.beginRaidWithMap opLastDay mapDef
    let allKilled = raidLast.Patrol |> Map.map (fun _ m -> { m with Hp = 0 })
    let opZeroIntact =
        Operation.resolveRaid
            opLastDay
            { raidLast with HasSortieActivity = true; Patrol = allKilled; Outcome = Victory(allLivingSoldierIds raidLast, []) }
    Assert.Equal(0, opZeroIntact.Parish.Value.GarrisonReserve)
    Assert.Equal(OperationOutcome.OperationActive, opZeroIntact.Outcome)

    // 3. Off-map DelayArmed PE8 on vulnerable garrison-hq-dump collapsing <= 10 remnant to 0 -> OperationVictory
    let hqArmedFixture =
        NodeId "russian_garrison_poi:garrison-hq-dump",
        { Id = NodeId "russian_garrison_poi:garrison-hq-dump"
          Kind = TacticalFixtureKind.ExteriorPe8Target
          Position = Vec3.create 0.0f 0.0f -60.0f
          Label = "HQ Dump"
          State = DelayArmed 25.0f }
    let heavyCommsId = baseOp.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-comms"].WorldNodeId.Value
    let heavyFuelId = baseOp.Parish.Value.SabotageGraph.Nodes.[SabotageNodeId "sys-heavy-fuel"].WorldNodeId.Value
    let vulnerableGraph =
        SabotageGraph.applyRaidOutcome Set.empty (Set.ofList [ heavyCommsId; heavyFuelId ]) false baseOp.Parish.Value.SabotageGraph
    let opRemnant =
        { baseOp with
            Parish =
                Some
                    { baseOp.Parish.Value with
                        GarrisonReserve = 10
                        SabotageGraph = vulnerableGraph } }
    let raidRemnant = Operation.beginRaidWithMap opRemnant (buildTenSentryParishMapDef (Map.ofList [ hqArmedFixture ]))
    Assert.True(raidRemnant.ParishModifiers.IsHeadworksVulnerable)
    let opWonHqCollapse =
        Operation.resolveRaid
            opRemnant
            { raidRemnant with HasSortieActivity = true; Outcome = Victory(allLivingSoldierIds raidRemnant, []) }
    Assert.Equal(0, opWonHqCollapse.Parish.Value.GarrisonReserve)
    Assert.True(opWonHqCollapse.Parish.Value.IsGarrisonHqSabotaged)
    Assert.Equal(OperationOutcome.OperationVictory, opWonHqCollapse.Outcome)

    // 4. All squadmates KIA even when GarrisonReserve = 0 -> OperationDefeat (never OperationVictory)
    let wipeOp = { baseOp with Parish = Some { baseOp.Parish.Value with GarrisonReserve = 4 } }
    let wipeRaid = Operation.beginRaidWithMap wipeOp mapDef
    let wiped =
        { wipeRaid with
            HasSortieActivity = true
            Soldiers = wipeRaid.Soldiers |> Map.map (fun _ s -> { s with Hp = 0 })
            Patrol = wipeRaid.Patrol |> Map.map (fun _ m -> { m with Hp = 0 })
            Outcome = Defeat }
    let opWiped = Operation.resolveRaid wipeOp wiped
    Assert.Equal(0, opWiped.Parish.Value.GarrisonReserve)
    Assert.Equal(OperationOutcome.OperationDefeat, opWiped.Outcome)

[<Fact>]
let ``Parish_100_percent_compromise_destroys_OB_killing_squad_overnight_or_preserving_escaped_roster_after_raid_under_450_lines`` () =
    let coreDir = Path.Combine(findRepoRoot (), "src", "StayBehind.Core")
    for fileName in [ "OperationHideout.fs"; "OperationHideoutLoadout.fs"; "ParishGarrison.fs" ] do
        let fullPath = Path.Combine(coreDir, fileName)
        Assert.True(File.Exists(fullPath), $"Expected {fileName} at {fullPath}")
        let lines = File.ReadAllLines(fullPath)
        Assert.True(lines.Length < 450, $"Expected {fileName} < 450 lines, found {lines.Length}")
        let text = File.ReadAllText(fullPath)
        Assert.DoesNotContain("Godot", text, StringComparison.OrdinalIgnoreCase)

    // 1. Overnight stepHideoutDay pushing HideoutCompromise >= 100 on parish operation -> OB destroyed, all KIA, OperationDefeat
    let parishOp0 = Operation.createNewParishWithSeed 404u
    let preOvernightOb =
        { parishOp0 with
            HideoutCompromise = 85
            Grenades = 5
            Supplies = { parishOp0.Supplies with Fuel = 4; Rations = 4; Ammo556 = 200 } }
    let afterOvernightOb =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with CookHotMeal = true; RadioMode = RadioMode.RadioTransmit }
            preOvernightOb
    Assert.Equal(OperationOutcome.OperationDefeat, afterOvernightOb.Outcome)
    Assert.True(afterOvernightOb.Parish.Value.IsObDestroyed)
    Assert.False(afterOvernightOb.WasForcedBugOut)
    Assert.Equal(Logistics.emptySupplyStock, afterOvernightOb.Supplies)
    Assert.Equal(Loadout.emptyArmouryStock, afterOvernightOb.Armoury)
    Assert.Equal(0, afterOvernightOb.Grenades)
    Assert.All(afterOvernightOb.Roster |> Map.toSeq |> Seq.map snd, fun ps ->
        Assert.True(ps.IsDead)
        Assert.Equal(0, ps.Hp))

    // 2. Post-raid resolveRaid pushing HideoutCompromise >= 100 with living survivors -> OB destroyed, stockpiles wiped,
    //    Outcome = OperationDefeat, BUT surviving Roster soldiers remain alive retaining SoldierLoadout & PocketItem
    let customLoadout =
        { PrimaryWeapon = PrimaryWeaponKind.Suppressed556
          HasSuppressed9mm = true
          HasFsDagger = true
          EntryTool = EntryToolKind.BoltCutters
          FragGrenades = 1
          SmokeGrenades = 1
          DelayPe8Charges = 1
          ThermiteCharges = 0
          ClaymoreMines = 0 }
    let keptPocket = Some { Kind = SupplyKind.Meds; Quantity = 1 }
    let s1Id = ActorId "soldier-1"
    let preRaidOb =
        { parishOp0 with
            HideoutCompromise = 70
            Grenades = 4
            Roster =
                parishOp0.Roster
                |> Map.change s1Id (Option.map (fun s ->
                    { s with Hp = 90; Loadout = customLoadout; PocketItem = keptPocket })) }
    let mapDef = buildTenSentryParishMapDef Map.empty
    let raidOb = Operation.beginRaidWithMap preRaidOb mapDef
    let hotExtractedRaid =
        { raidOb with
            HasSortieActivity = true
            BaseExposure = Some { AnySquadmateInEnemyLos = true; NearestEnemyDistance = 12.0f; CompromiseDelta = 35 }
            Outcome = Victory(allLivingSoldierIds raidOb, []) }
    let afterRaidOb = Operation.resolveRaid preRaidOb hotExtractedRaid
    Assert.Equal(OperationOutcome.OperationDefeat, afterRaidOb.Outcome)
    Assert.True(afterRaidOb.Parish.Value.IsObDestroyed)
    Assert.False(afterRaidOb.WasForcedBugOut)
    Assert.Equal(Logistics.emptySupplyStock, afterRaidOb.Supplies)
    Assert.Equal(Loadout.emptyArmouryStock, afterRaidOb.Armoury)
    Assert.Equal(0, afterRaidOb.Grenades)
    let escapedS1 = afterRaidOb.Roster.[s1Id]
    Assert.False(escapedS1.IsDead)
    Assert.True(escapedS1.Hp > 0)
    Assert.Equal(customLoadout, escapedS1.Loadout)
    Assert.Equal(keptPocket, escapedS1.PocketItem)

    // 2b. Retreat/Scatter pushing HideoutCompromise >= 100 also destroys OB while preserving living survivors
    let retreatRaidOb =
        { raidOb with
            HasSortieActivity = true
            BaseExposure = Some { AnySquadmateInEnemyLos = true; NearestEnemyDistance = 12.0f; CompromiseDelta = 35 }
            Outcome = RetreatedMapEdge(allLivingSoldierIds raidOb, []) }
    let afterRetreatOb = Operation.resolveRaid preRaidOb retreatRaidOb
    Assert.Equal(OperationOutcome.OperationDefeat, afterRetreatOb.Outcome)
    Assert.True(afterRetreatOb.Parish.Value.IsObDestroyed)
    Assert.Equal(Logistics.emptySupplyStock, afterRetreatOb.Supplies)
    Assert.Equal(Loadout.emptyArmouryStock, afterRetreatOb.Armoury)
    Assert.Equal(0, afterRetreatOb.Grenades)
    Assert.False(afterRetreatOb.Roster.[s1Id].IsDead)
    Assert.Equal(customLoadout, afterRetreatOb.Roster.[s1Id].Loadout)
    Assert.Equal(keptPocket, afterRetreatOb.Roster.[s1Id].PocketItem)

    // 3. Legacy Parish = None operation keeps Slice 2A/2B forced bug-out (Outcome = OperationActive)
    let legacyPre = { Operation.createNewWithSeed 404u with HideoutCompromise = 85 }
    let legacyAfter =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with CookHotMeal = true; RadioMode = RadioMode.RadioTransmit }
            legacyPre
    Assert.True(legacyAfter.Parish.IsNone)
    Assert.True(legacyAfter.WasForcedBugOut)
    Assert.Equal(15, legacyAfter.HideoutCompromise)
    Assert.Equal(OperationOutcome.OperationActive, legacyAfter.Outcome)

[<Fact>]
let ``Cleared_and_killed_POI_sentries_do_not_respawn_same_night_and_reset_overnight`` () =
    let mkSpawn id pos = { Id = ActorId id; SpawnPosition = pos; Waypoints = [ pos ] }
    let bivouacSpawns =
        [ mkSpawn "farmstead_poi:patrol-1" (Vec3.create -20.0f 0.0f 0.0f)
          mkSpawn "farmstead_poi:patrol-2" (Vec3.create -18.0f 0.0f 0.0f)
          mkSpawn "farmstead_poi:patrol-3" (Vec3.create -16.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:patrol-1" (Vec3.create 20.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:patrol-2" (Vec3.create 22.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:patrol-3" (Vec3.create 24.0f 0.0f 0.0f) ]
    let sweepSpawns =
        [ mkSpawn "farmstead_poi:sweep-1" (Vec3.create -20.0f 0.0f 0.0f)
          mkSpawn "farmstead_poi:sweep-2" (Vec3.create -18.0f 0.0f 0.0f)
          mkSpawn "farmstead_poi:sweep-3" (Vec3.create -16.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:sweep-1" (Vec3.create 20.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:sweep-2" (Vec3.create 22.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:sweep-3" (Vec3.create 24.0f 0.0f 0.0f) ]
    let mapDef =
        { buildTenSentryParishMapDef Map.empty with
            BivouacPatrolSpawns = bivouacSpawns
            SweepPatrolSpawns = sweepSpawns }

    let op0 = Operation.createNewParishWithSeed 505u
    let raid1 = Operation.beginRaidWithMap op0 mapDef
    Assert.Equal(6, raid1.Patrol.Count)
    Assert.Equal(22, raid1.RemainingGarrisonReserve)

    // Kill all 3 at farmstead_poi + 1 at roadside_relay_poi, then extract back to base
    let killIds =
        [ ActorId "farmstead_poi:patrol-1"
          ActorId "farmstead_poi:patrol-2"
          ActorId "farmstead_poi:patrol-3"
          ActorId "roadside_relay_poi:patrol-1" ]
    let patrolAfterKills =
        killIds
        |> List.fold (fun acc id -> Map.change id (Option.map (fun (m: PatrolMemberState) -> { m with Hp = 0 })) acc) raid1.Patrol
    let raid1Done =
        { raid1 with
            HasSortieActivity = true
            Patrol = patrolAfterKills
            Outcome = Victory(allLivingSoldierIds raid1, []) }
    let op1 = Operation.resolveRaid op0 raid1Done
    Assert.Equal(1, op1.Day)
    Assert.Equal(24, op1.Parish.Value.GarrisonReserve)

    // Re-deploy on the SAME night: farmstead_poi stays empty (0), roadside_relay_poi has only patrol-2 & patrol-3
    let raid2 = Operation.beginRaidWithMap op1 mapDef
    let raid2Ids = raid2.Patrol |> Map.keys |> Seq.map ActorId.value |> Set.ofSeq
    Assert.Equal(2, raid2.Patrol.Count)
    Assert.Equal(22, raid2.RemainingGarrisonReserve)
    Assert.False(raid2Ids |> Set.exists (fun id -> id.StartsWith("farmstead_poi:", StringComparison.Ordinal)))
    Assert.Equal<Set<string>>(Set.ofList [ "roadside_relay_poi:patrol-2"; "roadside_relay_poi:patrol-3" ], raid2Ids)

    // Even if ParishAlert crosses into VillageSweep (sweep-1..3 IDs) on the same night, cleared POIs stay clear and partial kills stay skipped
    let op1Sweep = { op1 with ParishAlert = 50 }
    let raid2Sweep = Operation.beginRaidWithMap op1Sweep mapDef
    let sweepIds = raid2Sweep.Patrol |> Map.keys |> Seq.map ActorId.value |> Set.ofSeq
    Assert.Equal(2, raid2Sweep.Patrol.Count)
    Assert.False(sweepIds |> Set.exists (fun id -> id.StartsWith("farmstead_poi:", StringComparison.Ordinal)))

    // Untouched scrub preserves tonight's cleared/killed state
    let scrubRaid =
        { raid2 with
            HasSortieActivity = false
            IsSortieScrubbed = true
            Outcome = Victory(allLivingSoldierIds raid2, []) }
    let opAfterScrub = Operation.resolveRaid op1 scrubRaid
    let raid3AfterScrub = Operation.beginRaidWithMap opAfterScrub mapDef
    Assert.Equal(2, raid3AfterScrub.Patrol.Count)

    // Advancing to the next night (stepHideoutDay) resets tonight's cleared/killed tracking
    // (all 6 base sentries return, plus 6 Phase-02 buddy pairs for the 2 hardened POIs = 12)
    let opNextNight = Operation.stepHideoutDay HideoutDayPlan.Empty op1
    Assert.Equal(2, opNextNight.Day)
    Assert.True(Set.isEmpty opNextNight.Parish.Value.KilledPatrolIdsTonight)
    Assert.True(Set.isEmpty opNextNight.Parish.Value.ClearedPoiIdsTonight)
    let raidNextNight = Operation.beginRaidWithMap opNextNight mapDef
    let nextNightIds = raidNextNight.Patrol |> Map.keys |> Seq.map ActorId.value |> Set.ofSeq
    for baseSpawn in bivouacSpawns do
        Assert.Contains(ActorId.value baseSpawn.Id, nextNightIds)
    Assert.Equal(12, raidNextNight.Patrol.Count)

[<Fact>]
let ``ISS_25_Alerted_POI_respawns_same_night_when_QRF_alarm_sounded_while_silent_POI_stays_clear`` () =
    let mkSpawn id pos = { Id = ActorId id; SpawnPosition = pos; Waypoints = [ pos ] }
    let bivouacSpawns =
        [ mkSpawn "farmstead_poi:patrol-1" (Vec3.create -20.0f 0.0f 0.0f)
          mkSpawn "farmstead_poi:patrol-2" (Vec3.create -18.0f 0.0f 0.0f)
          mkSpawn "farmstead_poi:patrol-3" (Vec3.create -16.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:patrol-1" (Vec3.create 20.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:patrol-2" (Vec3.create 22.0f 0.0f 0.0f)
          mkSpawn "roadside_relay_poi:patrol-3" (Vec3.create 24.0f 0.0f 0.0f) ]
    let mapDef =
        { buildTenSentryParishMapDef Map.empty with
            BivouacPatrolSpawns = bivouacSpawns
            SweepPatrolSpawns = bivouacSpawns }

    let op0 = Operation.createNewParishWithSeed 606u
    // Sortie 1: silently clear farmstead_poi (QrfWaveState = Dormant, QrfWaveCount = 0)
    let raid1 = Operation.beginRaidWithMap op0 mapDef
    let raid1SilentDone =
        { raid1 with
            HasSortieActivity = true
            Patrol =
                [ "farmstead_poi:patrol-1"; "farmstead_poi:patrol-2"; "farmstead_poi:patrol-3" ]
                |> List.fold (fun acc id -> Map.change (ActorId id) (Option.map (fun (m: PatrolMemberState) -> { m with Hp = 0 })) acc) raid1.Patrol
            Outcome = Victory(allLivingSoldierIds raid1, []) }
    let op1 = Operation.resolveRaid op0 raid1SilentDone

    // Sortie 2 (same night): farmstead_poi stays empty (3 roadside_relay_poi sentries deploy);
    // now kill roadside_relay_poi sentries AFTER the QRF alarm is sounded (Countdown + QrfDispatchOrigin at roadside_relay_poi)
    let raid2 = Operation.beginRaidWithMap op1 mapDef
    Assert.Equal(3, raid2.Patrol.Count)
    let raid2AlertedDone =
        { raid2 with
            HasSortieActivity = true
            QrfWaveState = Countdown 15.0f
            QrfRemainingSeconds = Some 15.0f
            QrfDispatchOrigin = Some(Vec3.create 20.0f 0.0f 0.0f)
            Patrol =
                [ "roadside_relay_poi:patrol-1"; "roadside_relay_poi:patrol-2"; "roadside_relay_poi:patrol-3" ]
                |> List.fold (fun acc id -> Map.change (ActorId id) (Option.map (fun (m: PatrolMemberState) -> { m with Hp = 0 })) acc) raid2.Patrol
            Outcome = Victory(allLivingSoldierIds raid2, []) }
    let op2 = Operation.resolveRaid op1 raid2AlertedDone

    // Sortie 3 (same night): silently cleared farmstead_poi STILL has 0 sentries,
    // while QRF-alerted roadside_relay_poi respawns its 3 sentries from GarrisonReserve!
    let raid3 = Operation.beginRaidWithMap op2 mapDef
    let raid3Ids = raid3.Patrol |> Map.keys |> Seq.map ActorId.value |> Set.ofSeq
    Assert.Equal(3, raid3.Patrol.Count)
    Assert.False(raid3Ids |> Set.exists (fun id -> id.StartsWith("farmstead_poi:", StringComparison.Ordinal)))
    Assert.True(raid3Ids |> Set.exists (fun id -> id.StartsWith("roadside_relay_poi:", StringComparison.Ordinal)))
