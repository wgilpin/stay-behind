module StayBehind.Core.Tests.OperationLoopTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``CreateNewOperation_and_beginRaid_spawn_only_living_roster_with_persistent_hp_revivedCap_readiness_and_kits`` () =
    let fresh = Operation.createNew ()

    Assert.Equal(1, fresh.Day)
    Assert.Equal(7, fresh.MaxDays)
    Assert.Equal(2, fresh.FirstAidKits)
    Assert.Equal(OperationOutcome.OperationActive, fresh.Outcome)
    Assert.Equal(4, fresh.Roster.Count)

    for idNum in 1 .. 4 do
        let actorId = ActorId $"soldier-{idNum}"
        let soldier = Map.find actorId fresh.Roster
        Assert.Equal(100, soldier.Hp)
        Assert.Equal(100, soldier.RevivedCap)
        Assert.False(soldier.IsDead)
        Assert.Equal(1.0f, soldier.Readiness.Food, 4)
        Assert.Equal(1.0f, soldier.Readiness.Hydration, 4)
        Assert.Equal(1.0f, soldier.Readiness.Warmth, 4)
        Assert.Equal(1.0f, soldier.Readiness.Dryness, 4)

    let freshRaid = Operation.beginRaid fresh
    Assert.True(freshRaid.AllowOpenExtraction)
    Assert.Equal(2, freshRaid.FirstAidKits)
    Assert.Equal(fresh.Weather, freshRaid.Weather)
    Assert.Equal(4, freshRaid.Soldiers.Count)
    Assert.True(freshRaid.Drone.IsSome)
    Assert.Equal(ActorId "soldier-1", freshRaid.Drone.Value.OperatorId)

    let expectedSlots =
        [ ActorId "soldier-1", Vec3.create -4.8f 0.0f 19.5f
          ActorId "soldier-2", Vec3.create -1.6f 0.0f 20.0f
          ActorId "soldier-3", Vec3.create 1.6f 0.0f 20.0f
          ActorId "soldier-4", Vec3.create 4.8f 0.0f 19.5f ]
        |> Map.ofList

    for id, slotPos in Map.toList expectedSlots do
        let spawned = Map.find id freshRaid.Soldiers
        Assert.Equal(slotPos, spawned.Position)
        Assert.Equal(100, spawned.Hp)
        Assert.Equal(100, spawned.RevivedCap)
        Assert.True(spawned.CarryingBergen)

    // Custom persistent state: soldier-2 wounded, soldier-3 revived-capped, soldier-4 KIA, Rain weather, 1 kit
    let customReadiness : ReadinessState =
        { Food = 0.8f
          Hydration = 0.7f
          Warmth = 0.6f
          Dryness = 0.5f }

    let customized =
        { fresh with
            Day = 3
            Supplies = { fresh.Supplies with Meds = 1 }
            Weather = WeatherCondition.Rain
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with Hp = 65; Readiness = customReadiness }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with Hp = 25; RevivedCap = 25 }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Hp = 0; IsDead = true })) }

    let customRaid = Operation.beginRaid customized
    Assert.True(customRaid.AllowOpenExtraction)
    Assert.Equal(1, customRaid.FirstAidKits)
    Assert.Equal(WeatherCondition.Rain, customRaid.Weather)
    Assert.Equal(3, customRaid.Soldiers.Count)
    Assert.False(customRaid.Soldiers.ContainsKey(ActorId "soldier-4"))
    Assert.True(customRaid.Drone.IsSome)

    let s2 = Map.find (ActorId "soldier-2") customRaid.Soldiers
    Assert.Equal(Map.find (ActorId "soldier-2") expectedSlots, s2.Position)
    Assert.Equal(65, s2.Hp)
    Assert.Equal(100, s2.RevivedCap)
    Assert.Equal(customReadiness, s2.Readiness)
    Assert.Equal(Readiness.maxStamina customReadiness, s2.Stamina, 4)

    let s3 = Map.find (ActorId "soldier-3") customRaid.Soldiers
    Assert.Equal(Map.find (ActorId "soldier-3") expectedSlots, s3.Position)
    Assert.Equal(25, s3.Hp)
    Assert.Equal(25, s3.RevivedCap)

    // Edge case: if soldier-1 (drone operator) is KIA, beginRaid omits Drone cleanly
    let operatorDeadOp =
        { customized with
            Roster =
                customized.Roster
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }

    let noDroneRaid = Operation.beginRaid operatorDeadOp
    Assert.Equal(2, noDroneRaid.Soldiers.Count)
    Assert.False(noDroneRaid.Soldiers.ContainsKey(ActorId "soldier-1"))
    Assert.True(noDroneRaid.Drone.IsNone)

[<Fact>]
let ``ResolveRaid_advances_day_carries_over_wounds_and_25pct_revived_cap_and_marks_lost_soldiers_dead`` () =
    let opDay1 = Operation.createNew ()
    let raid0 = Operation.beginRaid opDay1

    // Simulate real raid combat damage:
    // - soldier-1: wounded to 60 HP (Readiness decayed via real Interop.Step)
    // - soldier-2: downed (0 HP) then revived by soldier-1 -> consumes 1 kit, RevivedCap = 25, Hp = 25
    // - soldier-3: downed (0 HP) and left unrevived -> lost on open extraction -> IsDead = true
    // - soldier-4: unharmed (100 HP)
    let damagedRaid =
        { raid0 with
            Soldiers =
                raid0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 60 }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Hp = 0
                        Position = Vec3.create -4.2f 0.0f 19.5f }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 })) }

    // Cache bergens, revive soldier-2 with soldier-1, then open-extract at cache
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-2"; Steer = Vec3.create -1.0f 0.0f 0.0f }
               { ActorId = "soldier-4"; Steer = Vec3.create -1.0f 0.0f 0.0f } |])

    let reviveAndCacheStep =
        Interop.Step
            damagedRaid
            0.25f
            [| PlayerCommandDto.CacheBergens("soldier-1")
               PlayerCommandDto.Revive("soldier-1", "soldier-2") |]
            sensors

    let s2AfterRevive = reviveAndCacheStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(25, s2AfterRevive.Hp)
    Assert.Equal(25, s2AfterRevive.RevivedCap)
    Assert.Equal(1, reviveAndCacheStep.Snapshot.FirstAidKits)

    let mutable finishedRaid = reviveAndCacheStep.State
    let mutable extractIssued = false
    let mutable ticks = 0
    while finishedRaid.Outcome = InProgress && ticks < 40 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot finishedRaid
        let cachePos = snap.BergenCachePosition
        let steers =
            [| for s in snap.Soldiers do
                   if s.Hp > 0 then
                       let dir = Vec3.normalize (Vec3.sub cachePos s.Position)
                       yield { ActorId = s.Id; Steer = dir } |]
        let cmds =
            if not extractIssued then
                extractIssued <- true
                [| PlayerCommandDto.ExtractSquad() |]
            else
                Array.empty
        let stepRes = Interop.Step finishedRaid 0.5f cmds (SensorSnapshotDto(steers))
        finishedRaid <- stepRes.State

    match finishedRaid.Outcome with
    | Victory(extracted, lost) ->
        Assert.Contains(ActorId "soldier-1", extracted)
        Assert.Contains(ActorId "soldier-2", extracted)
        Assert.Contains(ActorId "soldier-4", extracted)
        Assert.Equal<ActorId list>([ ActorId "soldier-3" ], lost)
    | other -> Assert.Fail($"Expected Victory outcome, got {other}")

    let opDay2 = Operation.resolveRaid opDay1 finishedRaid
    Assert.Equal(2, opDay2.Day)
    Assert.Equal(1, opDay2.FirstAidKits)
    Assert.Equal(OperationOutcome.OperationActive, opDay2.Outcome)

    let p1 = Map.find (ActorId "soldier-1") opDay2.Roster
    let p2 = Map.find (ActorId "soldier-2") opDay2.Roster
    let p3 = Map.find (ActorId "soldier-3") opDay2.Roster
    let p4 = Map.find (ActorId "soldier-4") opDay2.Roster

    Assert.Equal(60, p1.Hp)
    Assert.Equal(100, p1.RevivedCap)
    Assert.False(p1.IsDead)
    Assert.True(p1.Readiness.Food < 1.0f)

    Assert.Equal(25, p2.Hp)
    Assert.Equal(25, p2.RevivedCap)
    Assert.False(p2.IsDead)

    Assert.Equal(0, p3.Hp)
    Assert.True(p3.IsDead)

    Assert.Equal(100, p4.Hp)
    Assert.False(p4.IsDead)

    // Subsequent Operation.beginRaid excludes KIA soldier-3 and carries over Hp/RevivedCap/Readiness/FirstAidKits
    let raidDay2 = Operation.beginRaid opDay2
    Assert.Equal(3, raidDay2.Soldiers.Count)
    Assert.False(raidDay2.Soldiers.ContainsKey(ActorId "soldier-3"))
    Assert.Equal(1, raidDay2.FirstAidKits)
    Assert.Equal(60, (Map.find (ActorId "soldier-1") raidDay2.Soldiers).Hp)
    Assert.Equal(25, (Map.find (ActorId "soldier-2") raidDay2.Soldiers).Hp)
    Assert.Equal(25, (Map.find (ActorId "soldier-2") raidDay2.Soldiers).RevivedCap)
    Assert.Equal(p1.Readiness, (Map.find (ActorId "soldier-1") raidDay2.Soldiers).Readiness)

[<Fact>]
let ``ResolveRaid_triggers_OperationDefeat_on_squad_wipe_or_exceeding_max_days`` () =
    let opDay1 = Operation.createNew ()

    // 1. Defeat (SquadWiped) raid immediately transitions OperationOutcome to OperationDefeat
    let wipedRaid =
        { Operation.beginRaid opDay1 with
            Outcome = Defeat
            Soldiers =
                (Operation.beginRaid opDay1).Soldiers
                |> Map.map (fun _ s -> { s with Hp = 0 }) }

    let afterWipe = Operation.resolveRaid opDay1 wipedRaid
    Assert.Equal(OperationOutcome.OperationDefeat, afterWipe.Outcome)
    for _, soldier in Map.toSeq afterWipe.Roster do
        Assert.True(soldier.IsDead)
        Assert.Equal(0, soldier.Hp)

    // 2. Victory where all remaining soldiers were lost (0 living soldiers left) -> OperationDefeat
    let opThreeDead =
        { opDay1 with
            Roster =
                opDay1.Roster
                |> Map.map (fun id s ->
                    if id = ActorId "soldier-4" then s else { s with Hp = 0; IsDead = true }) }
    let loneSurvivorLostRaid =
        { Operation.beginRaid opThreeDead with
            Outcome = Victory([], [ ActorId "soldier-4" ]) }
    let afterAllLost = Operation.resolveRaid opThreeDead loneSurvivorLostRaid
    Assert.Equal(OperationOutcome.OperationDefeat, afterAllLost.Outcome)
    Assert.True((Map.find (ActorId "soldier-4") afterAllLost.Roster).IsDead)

    // 3. Resolving a raid on Day 7 (advancing Day > MaxDays) -> OperationDefeat
    let opDay7 = { opDay1 with Day = 7 }
    let raidDay7 =
        { Operation.beginRaid opDay7 with
            Outcome = Victory([ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ], []) }
    let afterDay7Raid = Operation.resolveRaid opDay7 raidDay7
    Assert.True(afterDay7Raid.Day > afterDay7Raid.MaxDays)
    Assert.Equal(OperationOutcome.OperationDefeat, afterDay7Raid.Outcome)

    // 4. Resting past Day 7 via stepHideoutColdRest -> OperationDefeat
    let mutOp = ref opDay1
    for expectedDay in 2 .. 7 do
        mutOp.Value <- Operation.stepHideoutColdRest mutOp.Value
        Assert.Equal(expectedDay, mutOp.Value.Day)
        Assert.Equal(OperationOutcome.OperationActive, mutOp.Value.Outcome)

    let afterDay7Rest = Operation.stepHideoutColdRest mutOp.Value
    Assert.True(afterDay7Rest.Day > afterDay7Rest.MaxDays)
    Assert.Equal(OperationOutcome.OperationDefeat, afterDay7Rest.Outcome)

