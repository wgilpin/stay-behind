module StayBehind.Core.Tests.QuietBreachAndStashesTests

open System
open System.IO
open StayBehind.Core
open Xunit

let private findRepoRoot () : string =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private emptySensors : SensorSnapshotDto =
    SensorSnapshotDto(Array.empty, Array.empty, Array.empty, Array.empty)

let private makeSteerTo (fromPos: Vec3) (toPos: Vec3) (actorId: string) : NavSteerEntryDto =
    let dir = Vec3.normalize (Vec3.flattenXZ (Vec3.sub toPos fromPos))
    { ActorId = actorId; Steer = dir }

[<Fact>]
let ``Interact_gates_wire_and_door_breaches_on_BoltCutters_and_PryBar_and_completes_silently_without_QRF`` () =
    // Stable TacticalFixtureKind enum values & 16 PlayerCommandKind cases
    Assert.Equal(0, int TacticalFixtureKind.WireFenceBreach)
    Assert.Equal(1, int TacticalFixtureKind.LockedDoorBreach)
    Assert.Equal(2, int TacticalFixtureKind.ExteriorPe8Target)
    Assert.Equal(3, int TacticalFixtureKind.InteriorThermiteTarget)
    Assert.Equal(16, Enum.GetValues<PlayerCommandKind>().Length)

    let wirePos = Vec3.create -14.0f 0.0f -12.0f
    let doorPos = Vec3.create 8.5f 0.0f -13.2f

    // Backwards-compatible 14-arg RaidMapDefinitionDto constructor leaves TacticalFixtures empty
    let legacyMapDto =
        RaidMapDefinitionDto(
            SiteManifest.FarmsteadId,
            MapBounds.create -30.0f 30.0f -30.0f 30.0f,
            { Center = Vec3.create 0.0f 0.0f 24.0f; Radius = 4.5f; IsWoodland = true },
            [| { Id = "soldier-1"; Position = Vec3.create -14.0f 0.0f -8.5f }
               { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 20.0f }
               { Id = "soldier-3"; Position = Vec3.create 8.5f 0.0f -12.0f }
               { Id = "soldier-4"; Position = Vec3.create -13.5f 0.0f -11.5f } |],
            [| { Id = "patrol-1"
                 Position = Vec3.create 0.0f 0.0f -20.0f
                 Waypoints = [| Vec3.create 0.0f 0.0f -20.0f |] }
               { Id = "patrol-2"
                 Position = Vec3.create -11.0f 0.0f -12.0f
                 Waypoints = [| Vec3.create -11.0f 0.0f -12.0f |] } |],
            Array.empty,
            Array.empty,
            true,
            Vec3.create 0.0f 0.0f -19.0f,
            [| Vec3.create 0.0f 0.0f -26.0f |],
            [| Vec3.create 0.0f 0.0f -26.0f |],
            Array.empty,
            false,
            Vec3.zero)
    Assert.Empty(legacyMapDto.TacticalFixtures)

    // 15-arg RaidMapDefinitionDto hydrates TacticalFixtures into SimulationState & SimulationSnapshotDto
    let fixtureAnchors =
        [| { NodeId = "breach-farm-wire"
             Kind = TacticalFixtureKind.WireFenceBreach
             Position = wirePos
             Label = "West Flank Wire" }
           { NodeId = "breach-farm-barn-door"
             Kind = TacticalFixtureKind.LockedDoorBreach
             Position = doorPos
             Label = "Barn Door" } |]

    let breachMapDto =
        RaidMapDefinitionDto(
            legacyMapDto.SiteId,
            legacyMapDto.Bounds,
            legacyMapDto.BaseEntranceZone,
            legacyMapDto.SquadSpawns,
            legacyMapDto.BivouacPatrolSpawns,
            legacyMapDto.SweepPatrolSpawns,
            legacyMapDto.ReinforcementSpawns,
            legacyMapDto.HasCampfire,
            legacyMapDto.CampfirePosition,
            legacyMapDto.QrfEntryAnchors,
            legacyMapDto.RetreatExits,
            legacyMapDto.LootAnchors,
            legacyMapDto.HasCommsRelay,
            legacyMapDto.CommsRelayAnchor,
            fixtureAnchors)

    let op = Operation.createNew ()
    let raid0 = Interop.BeginRaidWithMap op breachMapDto
    Assert.True(raid0.EnableQrfTimer)
    Assert.Equal(QrfWaveState.Dormant, raid0.QrfWaveState)
    Assert.Equal(2, raid0.TacticalFixtures.Count)

    let snap0 = Interop.ToSnapshot raid0
    Assert.Equal(2, snap0.TacticalFixtures.Length)
    let wireSnap0 = snap0.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-wire")
    let doorSnap0 = snap0.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-barn-door")
    Assert.True(wireSnap0.IsLocked)
    Assert.False(wireSnap0.IsOpen)
    Assert.Equal(TacticalFixtureStateKind.Locked, wireSnap0.State)
    Assert.Equal(EntryToolKind.BoltCutters, wireSnap0.RequiredTool)
    Assert.True(doorSnap0.IsLocked)
    Assert.False(doorSnap0.IsOpen)
    Assert.Equal(EntryToolKind.PryBar, doorSnap0.RequiredTool)

    // Verify Day-1 entry tools: soldier-1 has BoltCutters, soldier-3 has PryBar, soldier-4 has EntryToolKind.None
    Assert.Equal(EntryToolKind.BoltCutters, raid0.Soldiers.[ActorId "soldier-1"].Loadout.EntryTool)
    Assert.Equal(EntryToolKind.PryBar, raid0.Soldiers.[ActorId "soldier-3"].Loadout.EntryTool)
    Assert.Equal(EntryToolKind.None, raid0.Soldiers.[ActorId "soldier-4"].Loadout.EntryTool)

    // 1. No-tool (soldier-4) and mismatched-tool orders (BoltCutters -> Door, PryBar -> Wire) are ignored
    let rejectedStep =
        Interop.Step
            raid0
            0.5f
            [| PlayerCommandDto.Interact("soldier-4", "breach-farm-wire")
               PlayerCommandDto.Interact("soldier-4", "breach-farm-barn-door")
               PlayerCommandDto.Interact("soldier-1", "breach-farm-barn-door")
               PlayerCommandDto.Interact("soldier-3", "breach-farm-wire") |]
            emptySensors

    for actorId in [ "soldier-1"; "soldier-3"; "soldier-4" ] do
        let s = rejectedStep.Snapshot.Soldiers |> Array.find (fun x -> x.Id = actorId)
        Assert.Equal(OrderKind.Hold, s.OrderKind)
        Assert.False(s.IsBreaching)
    Assert.All(rejectedStep.Snapshot.TacticalFixtures, fun f -> Assert.True(f.IsLocked))

    // 2. Matching-tool operator outside 2.2m (soldier-1 at 3.5m from wire) navigates within 2.2m first, then channels Breaching(2.0s)
    let moveInStep1 =
        Interop.Step
            raid0
            0.5f
            [| PlayerCommandDto.Interact("soldier-1", "breach-farm-wire") |]
            (SensorSnapshotDto([| makeSteerTo raid0.Soldiers.[ActorId "soldier-1"].Position wirePos "soldier-1" |], Array.empty))
    let s1Approaching = moveInStep1.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    Assert.Equal(OrderKind.Interact, s1Approaching.OrderKind)
    Assert.Equal("breach-farm-wire", s1Approaching.InteractTargetId)

    // Place soldier-1 within 2.2m of wire and soldier-3 within 2.2m of door
    let inRangeState =
        { raid0 with
            Roe = SquadRoe.WeaponsHold
            Soldiers =
                raid0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Position = Vec3.create -14.0f 0.0f -10.5f }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Position = Vec3.create 8.5f 0.0f -11.8f })) }

    let channelStart =
        Interop.Step
            inRangeState
            0.5f
            [| PlayerCommandDto.Interact("soldier-1", "breach-farm-wire")
               PlayerCommandDto.Interact("soldier-3", "breach-farm-barn-door") |]
            emptySensors

    let s1Mid = channelStart.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    let s3Mid = channelStart.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-3")
    Assert.True(s1Mid.IsBreaching)
    Assert.False(s1Mid.IsSearching)
    Assert.False(s1Mid.IsRigging)
    Assert.Equal("breach-farm-wire", s1Mid.ActiveInteractionNodeId)
    Assert.Equal(1.5f, s1Mid.InteractionRemainingSeconds, 2)
    Assert.Equal(2.0f, s1Mid.InteractionDurationSeconds, 2)
    Assert.True(s3Mid.IsBreaching)
    Assert.Equal("breach-farm-barn-door", s3Mid.ActiveInteractionNodeId)
    Assert.Equal(1.5f, s3Mid.InteractionRemainingSeconds, 2)

    // 3. Cancellation checks: Move, Stance change, Pinning, and Damage each abort Breaching leaving fixture Locked
    let cancelMove =
        Interop.Step
            channelStart.State
            0.5f
            [| PlayerCommandDto.Move("soldier-1", Vec3.create -14.0f 0.0f -5.0f) |]
            emptySensors
    let s1AfterMove = cancelMove.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    Assert.False(s1AfterMove.IsBreaching)
    Assert.True((cancelMove.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-wire")).IsLocked)

    let cancelStance =
        Interop.Step
            channelStart.State
            0.5f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Kneeling) |]
            emptySensors
    let s1AfterStance = cancelStance.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    Assert.False(s1AfterStance.IsBreaching)
    Assert.Equal(OrderKind.Hold, s1AfterStance.OrderKind)
    Assert.True((cancelStance.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-wire")).IsLocked)

    let pinnedMidState =
        { channelStart.State with
            Soldiers =
                channelStart.State.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Suppression = 0.95f })) }
    let cancelPinned = Interop.Step pinnedMidState 0.25f Array.empty emptySensors
    let s1AfterPin = cancelPinned.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    Assert.False(s1AfterPin.IsBreaching)
    Assert.Equal(OrderKind.Hold, s1AfterPin.OrderKind)
    Assert.True((cancelPinned.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-wire")).IsLocked)

    // Damage interruption from an engaging patrol member aborts Breaching
    let mutable tookDamage = false
    let mutable damagedResult = channelStart
    for seedAttempt in 1u .. 30u do
        if not tookDamage then
            let hostileState =
                { channelStart.State with
                    Rng = DeterministicRng.create seedAttempt
                    Patrol =
                        channelStart.State.Patrol
                        |> Map.change (ActorId "patrol-2") (Option.map (fun p ->
                            { p with
                                Position = Vec3.create -12.0f 0.0f -10.5f
                                Facing = Vec3.create -1.0f 0.0f 0.0f
                                Posture = PatrolPosture.Engaging
                                Awareness = 1.0f
                                WeaponCooldown = 0.0f })) }
            let sightToS1 =
                SensorSnapshotDto(
                    Array.empty,
                    [| { ObserverId = "patrol-2"
                         TargetId = "soldier-1"
                         HasLineOfSight = true
                         TargetCover = CoverGrade.None
                         Distance = 2.0f } |])
            let stepAttempt = Interop.Step hostileState 0.25f Array.empty sightToS1
            if stepAttempt.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "soldier-1" && e.Damage > 0) then
                tookDamage <- true
                damagedResult <- stepAttempt
    Assert.True(tookDamage, "Expected engaging patrol shot to damage soldier-1 during active breach")
    let s1AfterDmg = damagedResult.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    Assert.False(s1AfterDmg.IsBreaching)
    Assert.Equal(OrderKind.Hold, s1AfterDmg.OrderKind)
    Assert.True((damagedResult.Snapshot.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-wire")).IsLocked)

    // 4. Complete 2.0s Breaching (remaining 1.5s across 3 x 0.5s ticks): flips fixtures to Open, emits BreachOpened,
    // leaves nearby unalerted patrol at Awareness = 0.0 (Patrolling), and keeps QRF Dormant!
    let mutable curState = channelStart.State
    let mutable allEvents : SimEventDto[] = Array.empty
    for _ in 1 .. 3 do
        let step = Interop.Step curState 0.5f Array.empty emptySensors
        curState <- step.State
        allEvents <- Array.append allEvents step.Events

    let doneSnap = Interop.ToSnapshot curState
    let wireDone = doneSnap.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-wire")
    let doorDone = doneSnap.TacticalFixtures |> Array.find (fun f -> f.Id = "breach-farm-barn-door")
    Assert.True(wireDone.IsOpen)
    Assert.False(wireDone.IsLocked)
    Assert.Equal(TacticalFixtureStateKind.Open, wireDone.State)
    Assert.True(doorDone.IsOpen)
    Assert.False(doorDone.IsLocked)
    Assert.Equal(TacticalFixtureStateKind.Open, doorDone.State)

    let s1Done = doneSnap.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    let s3Done = doneSnap.Soldiers |> Array.find (fun x -> x.Id = "soldier-3")
    Assert.False(s1Done.IsBreaching)
    Assert.Equal(OrderKind.Hold, s1Done.OrderKind)
    Assert.False(s3Done.IsBreaching)
    Assert.Equal(OrderKind.Hold, s3Done.OrderKind)

    Assert.Contains(allEvents, fun e ->
        e.Kind = SimEventKind.BreachOpened
        && e.ActorId = "soldier-1"
        && e.TargetId = "breach-farm-wire"
        && Vec3.distance e.Position wirePos < 0.01f)
    Assert.Contains(allEvents, fun e ->
        e.Kind = SimEventKind.BreachOpened
        && e.ActorId = "soldier-3"
        && e.TargetId = "breach-farm-barn-door"
        && Vec3.distance e.Position doorPos < 0.01f)
    Assert.DoesNotContain(allEvents, fun e -> e.Kind = SimEventKind.QrfTriggered)

    // Nearby patrol-2 (3m from wire breach!) and patrol-1 remain completely unalerted (Awareness = 0.0, Patrolling) and QrfWaveState = Dormant
    Assert.All(doneSnap.Patrol, fun p ->
        Assert.Equal(0.0f, p.Awareness, 4)
        Assert.Equal(PatrolPostureKind.Patrolling, p.Posture))
    Assert.Equal(QrfWaveState.Dormant, curState.QrfWaveState)
    Assert.Equal(QrfPhaseKind.Dormant, doneSnap.QrfPhase)

    // Re-ordering Interact on an already-Open breach is ignored
    let reInteractOpen =
        Interop.Step
            curState
            0.5f
            [| PlayerCommandDto.Interact("soldier-1", "breach-farm-wire") |]
            emptySensors
    let s1Re = reInteractOpen.Snapshot.Soldiers |> Array.find (fun x -> x.Id = "soldier-1")
    Assert.Equal(OrderKind.Hold, s1Re.OrderKind)
    Assert.False(s1Re.IsBreaching)

[<Fact>]
let ``Covert_stash_bundles_seed_in_locked_containers_and_fold_into_ArmouryStock_under_750_lines`` () =
    let op0 = Operation.createNew ()

    // 1. AC-2a: Farmstead (loot-barn) and RoadsideRelay (loot-pharmacy-backroom) retain 4 containers,
    // preserve Rations/Meds at loot-barn[0..1], zero Rations/Fuel/RelayCodes on RoadsideRelay, and seed all 6 covert SupplyKinds
    let farmContainers = op0.Sites.[Farmstead].Containers
    let relayContainers = op0.Sites.[RoadsideRelay].Containers
    Assert.Equal(4, farmContainers.Count)
    Assert.Equal(4, relayContainers.Count)

    let barn = farmContainers.[NodeId "loot-barn"]
    Assert.Equal(SupplyKind.Rations, barn.Contents.[0].Kind)
    Assert.Equal(SupplyKind.Meds, barn.Contents.[1].Kind)

    let relayAllKinds =
        relayContainers
        |> Map.toSeq
        |> Seq.collect (fun (_, n) -> n.Contents |> List.map (fun b -> b.Kind))
        |> Set.ofSeq
    Assert.DoesNotContain(SupplyKind.Rations, relayAllKinds)
    Assert.DoesNotContain(SupplyKind.Fuel, relayAllKinds)
    Assert.DoesNotContain(SupplyKind.RelayCodes, relayAllKinds)

    let backroom = relayContainers.[NodeId "loot-pharmacy-backroom"]
    let lockedRoomKinds =
        (barn.Contents @ backroom.Contents)
        |> List.map (fun b -> b.Kind)
        |> Set.ofList

    let allSixCovertKinds =
        [ SupplyKind.Ammo22Lr
          SupplyKind.Ammo9mm
          SupplyKind.SmokeGrenades
          SupplyKind.ThermiteCharges
          SupplyKind.DelayPe8Charges
          SupplyKind.ClaymoreMines ]
    for kind in allSixCovertKinds do
        Assert.Contains(kind, lockedRoomKinds)

    // Light vs Heavy classification & SupplyStock invariance for covert bundles
    for lightKind in [ SupplyKind.Ammo22Lr; SupplyKind.Ammo9mm; SupplyKind.SmokeGrenades; SupplyKind.ThermiteCharges ] do
        Assert.True(Logistics.isLight lightKind, $"Expected {lightKind} to be Light")
    for heavyKind in [ SupplyKind.DelayPe8Charges; SupplyKind.ClaymoreMines ] do
        Assert.True(Logistics.isHeavy heavyKind, $"Expected {heavyKind} to be Heavy")

    let covertSampleBundles =
        allSixCovertKinds |> List.map (fun k -> { Kind = k; Quantity = 5 })
    Assert.Equal(Logistics.emptySupplyStock, Logistics.sumBundlesToStock covertSampleBundles)

    // 2. AC-2b: Full extraction on Farmstead (loot-barn) + RoadsideRelay (loot-pharmacy-backroom) credits all 6 covert kinds into Armoury
    let barnAmmo22Qty = barn.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.Ammo22Lr then b.Quantity else 0)
    let barnSmokeQty = barn.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.SmokeGrenades then b.Quantity else 0)
    let barnClaymoreQty = barn.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.ClaymoreMines then b.Quantity else 0)
    let barnRationsQty = barn.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.Rations then b.Quantity else 0)
    let barnMedsQty = barn.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.Meds then b.Quantity else 0)
    Assert.True(barnAmmo22Qty > 0 && barnSmokeQty > 0 && barnClaymoreQty > 0)

    let raidFarm0 = Operation.beginRaid op0
    let barnPos = raidFarm0.LootNodes.[NodeId "loot-barn"].Position
    let raidFarmAtBarn =
        { raidFarm0 with
            Patrol = Map.empty
            Soldiers =
                raidFarm0.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with Position = barnPos; CarryingBergen = true; CarriedBergenLoot = [] })) }
    let stepBarnLoot = Interop.Step raidFarmAtBarn 2.6f [| PlayerCommandDto.Interact("soldier-2", "loot-barn") |] emptySensors
    Assert.Empty(stepBarnLoot.State.LootNodes.[NodeId "loot-barn"].Contents)
    // soldier-2 carries Suppressed22Lr -> Ammo22Lr tops up directly into webbing (or bergen) cleanly
    Assert.True(stepBarnLoot.State.Soldiers.[ActorId "soldier-2"].Ammo22LrRounds > raidFarm0.Soldiers.[ActorId "soldier-2"].Ammo22LrRounds)

    let allFarmIds = stepBarnLoot.State.Soldiers |> Map.toList |> List.map fst
    let op1 = Operation.resolveRaid op0 { stepBarnLoot.State with Outcome = Victory(allFarmIds, []) }
    Assert.Equal(op0.Armoury.Ammo22Lr + barnAmmo22Qty, op1.Armoury.Ammo22Lr)
    Assert.Equal(op0.Armoury.SmokeGrenades + barnSmokeQty, op1.Armoury.SmokeGrenades)
    Assert.Equal(op0.Armoury.ClaymoreMines + barnClaymoreQty, op1.Armoury.ClaymoreMines)
    Assert.Equal(op0.Supplies.Rations + barnRationsQty, op1.Supplies.Rations)
    Assert.Equal(op0.Supplies.Meds + barnMedsQty, op1.Supplies.Meds)
    Assert.Equal(op0.Supplies.Fuel, op1.Supplies.Fuel)
    Assert.Equal(op0.Supplies.DemolitionParts, op1.Supplies.DemolitionParts)
    Assert.Equal(op0.Supplies.RelayCodes, op1.Supplies.RelayCodes)

    // Day 2: Switch to RoadsideRelay, loot loot-pharmacy-backroom, extract -> credits Ammo9mm, ThermiteCharges, DelayPe8Charges
    let backAmmo9Qty = backroom.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.Ammo9mm then b.Quantity else 0)
    let backThermiteQty = backroom.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.ThermiteCharges then b.Quantity else 0)
    let backPe8Qty = backroom.Contents |> List.sumBy (fun b -> if b.Kind = SupplyKind.DelayPe8Charges then b.Quantity else 0)
    Assert.True(backAmmo9Qty > 0 && backThermiteQty > 0 && backPe8Qty > 0)

    let op1Relay = Operation.selectTargetSite RoadsideRelay op1
    let raidRelay0 = Operation.beginRaid op1Relay
    let backPos = raidRelay0.LootNodes.[NodeId "loot-pharmacy-backroom"].Position
    let raidRelayAtBack =
        { raidRelay0 with
            Patrol = Map.empty
            Soldiers =
                raidRelay0.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with Position = backPos; CarryingBergen = true; CarriedBergenLoot = [] })) }
    let stepBackLoot = Interop.Step raidRelayAtBack 2.6f [| PlayerCommandDto.Interact("soldier-2", "loot-pharmacy-backroom") |] emptySensors
    Assert.Empty(stepBackLoot.State.LootNodes.[NodeId "loot-pharmacy-backroom"].Contents)

    let allRelayIds = stepBackLoot.State.Soldiers |> Map.toList |> List.map fst
    let op2 = Operation.resolveRaid op1Relay { stepBackLoot.State with Outcome = Victory(allRelayIds, []) }
    Assert.Equal(op1.Armoury.Ammo9mm + backAmmo9Qty, op2.Armoury.Ammo9mm)
    Assert.Equal(op1.Armoury.ThermiteCharges + backThermiteQty, op2.Armoury.ThermiteCharges)
    Assert.Equal(op1.Armoury.DelayPe8Charges + backPe8Qty, op2.Armoury.DelayPe8Charges)

    // 3. AC-2c: Fighting Order retreat with one Light covert pocket item credits Armoury once and never double-counts on next raid
    let freshOp = Operation.createNew ()
    let retreatRaid0 = Operation.beginRaid freshOp
    let stashPos = Vec3.create 0.0f 0.0f 10.0f
    let customStashNode : LootNode =
        { Id = NodeId "loot-covert-test"
          Kind = LootNodeKind.Container
          Position = stashPos
          Label = "Covert Cache"
          Contents =
            [ { Kind = SupplyKind.ClaymoreMines; Quantity = 1 }
              { Kind = SupplyKind.SmokeGrenades; Quantity = 2 }
              { Kind = SupplyKind.ThermiteCharges; Quantity = 1 } ]
          SearchDurationSeconds = 1.0f
          IsCorpseDiscovered = false
          CheckInRemainingSeconds = None }
    let fightingRaid =
        { retreatRaid0 with
            Patrol = Map.empty
            LootNodes = Map.add customStashNode.Id customStashNode retreatRaid0.LootNodes
            Soldiers =
                retreatRaid0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Position = stashPos
                        CarryingBergen = false
                        PocketItem = None
                        CarriedBergenLoot = [] }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        CarryingBergen = true
                        CarriedBergenLoot = [ { Kind = SupplyKind.DelayPe8Charges; Quantity = 1 } ] })) }

    let afterFightingLoot = Interop.Step fightingRaid 1.2f [| PlayerCommandDto.Interact("soldier-1", "loot-covert-test") |] emptySensors
    Assert.Equal(Some { Kind = SupplyKind.SmokeGrenades; Quantity = 2 }, afterFightingLoot.State.Soldiers.[ActorId "soldier-1"].PocketItem)
    Assert.Equal(2, afterFightingLoot.State.LootNodes.[customStashNode.Id].Contents.Length)

    // Map-edge retreat drops soldier-3's bergen PE8 but keeps soldier-1's Light covert PocketItem
    let readyRetreat =
        { afterFightingLoot.State with
            Soldiers =
                afterFightingLoot.State.Soldiers
                |> Map.map (fun _ s -> { s with Position = Simulation.DefaultMapEdgeRetreatTarget }) }
    let retreatedStep = Interop.Step readyRetreat 0.25f [| PlayerCommandDto.RetreatSquad() |] emptySensors
    Assert.Equal(MissionOutcomeKind.Retreated, retreatedStep.Snapshot.Outcome)

    let baselineRetreatIds = retreatRaid0.Soldiers |> Map.toList |> List.map fst
    let baselineRetreatOp = Operation.resolveRaid freshOp { retreatRaid0 with Outcome = RetreatedMapEdge(baselineRetreatIds, []) }

    let opAfterRetreat = Operation.resolveRaid freshOp retreatedStep.State
    Assert.Equal(freshOp.Armoury.SmokeGrenades + 2, opAfterRetreat.Armoury.SmokeGrenades)
    Assert.Equal(freshOp.Armoury.DelayPe8Charges, opAfterRetreat.Armoury.DelayPe8Charges)
    Assert.Equal(baselineRetreatOp.Supplies, opAfterRetreat.Supplies)

    // Subsequent raid does NOT double-count the recovered covert pocket item
    let followRaid = Operation.beginRaid opAfterRetreat
    let livingFollowIds = followRaid.Soldiers |> Map.toList |> List.map fst
    let opAfterFollow = Operation.resolveRaid opAfterRetreat { followRaid with Outcome = Victory(livingFollowIds, []) }
    Assert.Equal(freshOp.Armoury.SmokeGrenades + 2, opAfterFollow.Armoury.SmokeGrenades)

    // 4. AC-3: Acoustics.assignDefaultCampaignPatrolArmour guarantees flank-lookout slots are IsArmoured = false in Bivouac & VillageSweep
    let farmBivouac = Operation.beginRaid { op0 with TargetSite = Farmstead; ParishAlert = 0 }
    Assert.Equal(PatrolGoalKind.Bivouac, farmBivouac.PatrolGoal)
    Assert.False(farmBivouac.Patrol.[ActorId "patrol-4"].IsArmoured)
    Assert.True(farmBivouac.Patrol.[ActorId "patrol-5"].IsArmoured)
    Assert.True(farmBivouac.Patrol.[ActorId "patrol-6"].IsArmoured)

    let farmSweep = Operation.beginRaid { op0 with TargetSite = Farmstead; ParishAlert = 50 }
    Assert.Equal(PatrolGoalKind.VillageSweep, farmSweep.PatrolGoal)
    Assert.False(farmSweep.Patrol.[ActorId "patrol-4"].IsArmoured)
    Assert.True(farmSweep.Patrol.[ActorId "patrol-5"].IsArmoured)
    Assert.True(farmSweep.Patrol.[ActorId "patrol-7"].IsArmoured)

    let relayBivouac = Operation.beginRaid { op0 with TargetSite = RoadsideRelay; ParishAlert = 0 }
    Assert.Equal(PatrolGoalKind.Bivouac, relayBivouac.PatrolGoal)
    Assert.False(relayBivouac.Patrol.[ActorId "patrol-4"].IsArmoured)
    Assert.True(relayBivouac.Patrol.[ActorId "patrol-1"].IsArmoured)

    let relaySweep = Operation.beginRaid { op0 with TargetSite = RoadsideRelay; ParishAlert = 50 }
    Assert.Equal(PatrolGoalKind.VillageSweep, relaySweep.PatrolGoal)
    Assert.False(relaySweep.Patrol.[ActorId "patrol-4"].IsArmoured)
    Assert.True(relaySweep.Patrol.[ActorId "patrol-1"].IsArmoured)

    let templateMember = farmSweep.Patrol.[ActorId "patrol-1"]
    let poiSweepPatrol =
        [ "sweep-1", false
          "sweep-2", false
          "sweep-3", false
          "sweep-4", false
          "poi:sweep-5", false
          "sweep-6", false
          "west-lookout", false
          "patrol-qrf-w1-1", true ]
        |> List.map (fun (id, isQrf) ->
            ActorId id,
            { templateMember with
                Id = ActorId id
                IsCampfireWarmer = false
                IsQrfMember = isQrf })
        |> Map.ofList
        |> Acoustics.assignDefaultCampaignPatrolArmour

    Assert.False(poiSweepPatrol.[ActorId "sweep-4"].IsArmoured)
    Assert.False(poiSweepPatrol.[ActorId "poi:sweep-5"].IsArmoured)
    Assert.False(poiSweepPatrol.[ActorId "west-lookout"].IsArmoured)
    Assert.True(poiSweepPatrol.[ActorId "sweep-1"].IsArmoured)
    Assert.True(poiSweepPatrol.[ActorId "sweep-2"].IsArmoured)
    Assert.True(poiSweepPatrol.[ActorId "sweep-3"].IsArmoured)
    Assert.True(poiSweepPatrol.[ActorId "sweep-6"].IsArmoured)
    Assert.True(poiSweepPatrol.[ActorId "patrol-qrf-w1-1"].IsArmoured)

    // 5. AC-4: Every .fs file in src/StayBehind.Core stays < 750 lines with zero Godot references
    let coreDir = Path.Combine(findRepoRoot (), "src", "StayBehind.Core")
    Assert.True(File.Exists(Path.Combine(coreDir, "Sabotage.fs")))
    for fsFile in Directory.GetFiles(coreDir, "*.fs", SearchOption.AllDirectories) do
        let lines = File.ReadAllLines(fsFile)
        Assert.True(lines.Length < 750, $"Expected {Path.GetFileName(fsFile)} < 750 lines, found {lines.Length}")
        let raw = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", raw, StringComparison.OrdinalIgnoreCase)
