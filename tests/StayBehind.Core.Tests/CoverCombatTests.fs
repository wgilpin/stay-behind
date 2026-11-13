module StayBehind.Core.Tests.CoverCombatTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Holding_soldier_snaps_to_adjacent_cover_and_fires_on_nearest_spotted_target_while_MoveTo_detaches`` () =
    let config : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.75f
          WeaponDamage = 25
          Seed = 42u
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create -4.0f 0.0f 2.0f }
               { Id = "soldier-2"; Position = Vec3.create 4.0f 0.0f 2.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create -4.0f 0.0f -10.0f }
               { Id = "patrol-2"; Position = Vec3.create -4.0f 0.0f -16.0f } |] }

    let initial = Interop.CreateCombatScenario config
    let coverNormal = Vec3.create 0.0f 0.0f -1.0f

    let moveSoldier2 =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-2"
             Destination = Vec3.create 4.0f 0.0f -6.0f
             TargetId = "" } |]

    let step1Sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-2"
                 Steer = Vec3.create 0.0f 0.0f -1.0f } |],
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 18.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 14.4f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 19.7f } |],
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal }
               { ActorId = "soldier-2"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let tick1 = Interop.Step initial 0.2f moveSoldier2 step1Sensors

    let s1Tick1 = tick1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Tick1 = tick1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")

    // AC-1: Holding soldier snaps to AdjacentCover; MoveTo soldier detaches
    Assert.True(s1Tick1.InCover)
    Assert.Equal(CoverGrade.Partial, s1Tick1.CoverGrade)
    Assert.Equal(coverNormal, s1Tick1.CoverNormal)
    Assert.Equal(OrderKind.Hold, s1Tick1.OrderKind)

    Assert.False(s2Tick1.InCover)
    Assert.Equal(CoverGrade.None, s2Tick1.CoverGrade)
    Assert.Equal(Vec3.zero, s2Tick1.CoverNormal)
    Assert.Equal(OrderKind.MoveTo, s2Tick1.OrderKind)

    // AC-2: Holding soldier fires at nearest spotted living target (patrol-1), MoveTo soldier does not fire
    let shotsTick1 =
        tick1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)

    let shot1 = Assert.Single(shotsTick1)
    Assert.Equal("soldier-1", shot1.ActorId)
    Assert.Equal("patrol-1", shot1.TargetId)
    Assert.Equal(config.WeaponCooldownSeconds, s1Tick1.WeaponCooldown, 4)
    Assert.Equal(0.0f, s2Tick1.WeaponCooldown, 4)

    // Cooldown gating: immediate next step (0.2s < 0.75s) must not fire again
    let tick2 = Interop.Step tick1.State 0.2f Array.empty step1Sensors
    let shotsTick2 = tick2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)
    Assert.Empty(shotsTick2)

    // Once cooldown expires (+0.6s -> 0.8s >= 0.75s), soldier-1 fires again
    let tick3 = Interop.Step tick2.State 0.6f Array.empty step1Sensors
    let shotsTick3 = tick3.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)
    let shot3 = Assert.Single(shotsTick3)
    Assert.Equal("soldier-1", shot3.ActorId)
    Assert.Equal("patrol-1", shot3.TargetId)

    // Issuing MoveSoldier to previously snapped soldier-1 immediately detaches cover
    let moveSoldier1 =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-1"
             Destination = Vec3.create -3.0f 0.0f 2.0f
             TargetId = "" } |]

    let previewDetached = Interop.PreviewCommands tick3.State moveSoldier1
    let s1Preview = previewDetached.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.MoveTo, s1Preview.OrderKind)
    Assert.False(s1Preview.InCover)
    Assert.Equal(CoverGrade.None, s1Preview.CoverGrade)

[<Fact>]
let ``Directional_cover_reduces_hit_rate_versus_flanked_or_exposed_fire`` () =
    let runBurst
        (seed: uint32)
        (shooterPos: Vec3)
        (targetPos: Vec3)
        (adjacentCover: AdjacentCoverEntryDto[])
        (sightlineTargetCover: CoverGrade)
        =
        let config : CombatScenarioConfigDto =
            { BaseMoveSpeed = 4.5f
              ArrivalRadius = 0.25f
              MaxSightRange = 28.0f
              WeaponRange = 22.0f
              WeaponCooldownSeconds = 0.5f
              WeaponDamage = 1
              Seed = seed
              Soldiers = [| { Id = "soldier-1"; Position = shooterPos } |]
              Patrol = [| { Id = "patrol-1"; Position = targetPos } |] }

        let distance = Vec3.distance shooterPos targetPos
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"
                     TargetId = "patrol-1"
                     HasLineOfSight = true
                     TargetCover = sightlineTargetCover
                     Distance = distance } |],
                adjacentCover)

        let mutable state = Interop.CreateCombatScenario config
        let mutable hits = 0
        let hitSequence = ResizeArray<bool>()

        for _ in 1..30 do
            let res = Interop.Step state 0.5f Array.empty sensors
            state <- res.State
            for ev in res.Events do
                if ev.Kind = SimEventKind.ShotFired then
                    hitSequence.Add(ev.Hit)
                    if ev.Hit then
                        hits <- hits + 1

        hits, hitSequence.ToArray()

    let targetPos = Vec3.create 0.0f 0.0f 0.0f
    // Cover sits on the +Z side of target (normal points from target toward cover wall at +Z)
    let wallCover =
        [| { ActorId = "patrol-1"
             Grade = CoverGrade.Partial
             Normal = Vec3.create 0.0f 0.0f 1.0f } |]

    let protectedHits, protectedSeq =
        runBurst 1337u (Vec3.create 0.0f 0.0f 10.0f) targetPos wallCover CoverGrade.None

    let repeatProtectedHits, repeatProtectedSeq =
        runBurst 1337u (Vec3.create 0.0f 0.0f 10.0f) targetPos wallCover CoverGrade.None

    let flankedHits, _ =
        runBurst 1337u (Vec3.create 0.0f 0.0f -10.0f) targetPos wallCover CoverGrade.None

    let exposedHits, _ =
        runBurst 1337u (Vec3.create 0.0f 0.0f 10.0f) targetPos Array.empty CoverGrade.None

    let sightlineCoverHits, _ =
        runBurst 1337u (Vec3.create 0.0f 0.0f 10.0f) targetPos Array.empty CoverGrade.Partial

    Assert.Equal(30, protectedSeq.Length)
    Assert.Equal(protectedHits, repeatProtectedHits)
    Assert.Equal<bool[]>(protectedSeq, repeatProtectedSeq)
    Assert.True(protectedHits < flankedHits, $"Expected protected hits ({protectedHits}) < flanked hits ({flankedHits})")
    Assert.True(protectedHits < exposedHits, $"Expected protected hits ({protectedHits}) < exposed hits ({exposedHits})")
    Assert.Equal(exposedHits, flankedHits)
    Assert.True(sightlineCoverHits < exposedHits, $"Expected sightline cover hits ({sightlineCoverHits}) < exposed hits ({exposedHits})")

[<Fact>]
let ``Lethal_damage_clamps_hp_to_zero_and_disables_movement_spotting_and_firing`` () =
    let config : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.5f
          WeaponDamage = 60
          Seed = 99u
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 4.0f }
               { Id = "soldier-2"; Position = Vec3.create 1.0f 0.0f 4.0f }
               { Id = "soldier-3"; Position = Vec3.create -10.0f 0.0f 4.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -4.0f }
               { Id = "patrol-2"; Position = Vec3.create -10.0f 0.0f -4.0f } |] }

    let seeded = Interop.CreateCombatScenario config
    // Mark soldier-3 as 0 HP downed (and previously holding cover/MoveTo attempt later)
    let downedSoldier3 =
        seeded.Soldiers
        |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 }))

    let mutable state = { seeded with Soldiers = downedSoldier3 }

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-3"
                 Steer = Vec3.create 0.0f 0.0f -1.0f } |],
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.06f }
               // Living soldiers cannot see patrol-2; only downed soldier-3 has LOS to patrol-2
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 12.8f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-2"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 13.6f }
               { ObserverId = "soldier-3"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.0f } |],
            [| { ActorId = "patrol-1"
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create 0.0f 0.0f -1.0f }
               { ActorId = "soldier-3"
                 Grade = CoverGrade.High
                 Normal = Vec3.create 0.0f 0.0f -1.0f } |])

    let mutable downedPatrolEvents = 0
    let mutable shotsAfterDownedAtPatrol1 = 0
    let mutable patrol1WasDowned = false

    let moveDownedSoldierCmd =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-3"
             Destination = Vec3.create -10.0f 0.0f -2.0f
             TargetId = "" } |]

    for _ in 1..12 do
        let result = Interop.Step state 0.5f moveDownedSoldierCmd sensors
        state <- result.State

        for ev in result.Events do
            if ev.Kind = SimEventKind.ActorDowned && ev.ActorId = "patrol-1" then
                downedPatrolEvents <- downedPatrolEvents + 1

            if patrol1WasDowned && ev.Kind = SimEventKind.ShotFired && ev.TargetId = "patrol-1" then
                shotsAfterDownedAtPatrol1 <- shotsAfterDownedAtPatrol1 + 1

            // Downed soldier-3 must never fire
            Assert.False(ev.Kind = SimEventKind.ShotFired && ev.ActorId = "soldier-3")

        let p1 = result.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
        let p2 = result.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
        let s3 = result.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")

        Assert.InRange(p1.Hp, 0, 100)
        // Downed soldier-3 cannot spot patrol-2, move, or snap to cover
        Assert.False(p2.IsSpotted)
        Assert.Equal(Vec3.create -10.0f 0.0f 4.0f, s3.Position)
        Assert.Equal(OrderKind.Hold, s3.OrderKind)
        Assert.False(s3.InCover)
        Assert.Equal(CoverGrade.None, s3.CoverGrade)

        if p1.Hp = 0 then
            patrol1WasDowned <- true
            Assert.Equal(CoverGrade.None, p1.CoverGrade)

    Assert.True(patrol1WasDowned, "Expected patrol-1 to reach 0 HP within 12 steps")
    Assert.Equal(1, downedPatrolEvents)
    Assert.Equal(0, shotsAfterDownedAtPatrol1)
