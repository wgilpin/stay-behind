module StayBehind.Core.Tests.FocusFireOrderTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``AttackTarget_prioritizes_focused_enemy_over_closer_spotted_threat`` () =
    let config : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.75f
          WeaponDamage = 25
          Seed = 101u
          Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 6.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -2.0f }
               { Id = "patrol-2"; Position = Vec3.create 0.0f 0.0f -9.0f } |] }

    let initial = Interop.CreateCombatScenario config
    let coverNormal = Vec3.create 0.0f 0.0f -1.0f

    let commands = [| PlayerCommandDto.Attack("soldier-1", "patrol-2") |]
    let sensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 15.0f } |],
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let result = Interop.Step initial 0.2f commands sensors
    let s1 = result.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")

    Assert.Equal(OrderKind.AttackTarget, s1.OrderKind)
    Assert.Equal("patrol-2", s1.AttackTargetId)
    Assert.Equal(Vec3.create 0.0f 0.0f 6.0f, s1.Position)
    Assert.True(s1.InCover)
    Assert.Equal(CoverGrade.Partial, s1.CoverGrade)
    Assert.Equal(coverNormal, s1.CoverNormal)

    let shots = result.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)
    let shot = Assert.Single(shots)
    Assert.Equal("soldier-1", shot.ActorId)
    Assert.Equal("patrol-2", shot.TargetId)

[<Fact>]
let ``AttackTarget_advances_along_NavSteer_until_in_range_and_LOS_then_stops_to_fire`` () =
    let config : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.75f
          WeaponDamage = 25
          Seed = 202u
          Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 10.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 4.0f 0.0f 2.0f }
               { Id = "patrol-2"; Position = Vec3.create 0.0f 0.0f -16.0f } |] }

    let initial = Interop.CreateCombatScenario config
    let coverNormal = Vec3.create 0.0f 0.0f -1.0f
    let steerNorth = Vec3.normalize (Vec3.create 0.0f 0.0f -1.0f)

    // Tick 1: patrol-2 is out of range (26m > 22m) and occluded; soldier-1 is initially in cover
    let tick1Sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = steerNorth } |],
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.9f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 26.0f } |],
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let dt = 0.5f
    let tick1 =
        Interop.Step
            initial
            dt
            [| PlayerCommandDto.Attack("soldier-1", "patrol-2") |]
            tick1Sensors

    let s1Tick1 = tick1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.AttackTarget, s1Tick1.OrderKind)
    Assert.Equal("patrol-2", s1Tick1.AttackTargetId)
    Assert.False(s1Tick1.InCover)
    Assert.Equal(CoverGrade.None, s1Tick1.CoverGrade)
    Assert.Equal(10.0f - config.BaseMoveSpeed * dt, s1Tick1.Position.Z, 4)
    Assert.Empty(tick1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Tick 2: now HasLineOfSight = true, but still beyond WeaponRange (23.75m > 22m) -> keeps advancing without firing
    let tick2Sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = steerNorth } |],
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 23.75f } |],
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let tick2 = Interop.Step tick1.State dt Array.empty tick2Sensors
    let s1Tick2 = tick2.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.AttackTarget, s1Tick2.OrderKind)
    Assert.False(s1Tick2.InCover)
    Assert.Equal(10.0f - config.BaseMoveSpeed * 1.0f, s1Tick2.Position.Z, 4)
    Assert.Empty(tick2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Tick 3: now within WeaponRange (21.5m <= 22m) and HasLineOfSight = true -> stops, snaps cover, and fires on patrol-2
    let tick3Sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = steerNorth } |],
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 7.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 21.5f } |],
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let tick3 = Interop.Step tick2.State dt Array.empty tick3Sensors
    let s1Tick3 = tick3.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.AttackTarget, s1Tick3.OrderKind)
    Assert.Equal(s1Tick2.Position, s1Tick3.Position)
    Assert.True(s1Tick3.InCover)
    Assert.Equal(CoverGrade.Partial, s1Tick3.CoverGrade)

    let shotsTick3 = tick3.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)
    let shot3 = Assert.Single(shotsTick3)
    Assert.Equal("soldier-1", shot3.ActorId)
    Assert.Equal("patrol-2", shot3.TargetId)

[<Fact>]
let ``AttackTarget_returns_to_Hold_when_target_reaches_zero_hp_and_ignores_downed_actors`` () =
    let config : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.5f
          WeaponDamage = 60
          Seed = 303u
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 4.0f }
               { Id = "soldier-2"; Position = Vec3.create 1.0f 0.0f 4.0f }
               { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 4.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -2.0f } |] }

    let seeded = Interop.CreateCombatScenario config
    let downedSoldiers =
        seeded.Soldiers
        |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 }))
    let mutable state = { seeded with Soldiers = downedSoldiers }

    let sensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 6.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 6.08f }
               { ObserverId = "soldier-3"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 6.32f } |])

    // Issue focus fire to living soldier-1 & soldier-2, plus downed soldier-3 (must be ignored)
    let initialCommands =
        [| PlayerCommandDto.Attack("soldier-1", "patrol-1")
           PlayerCommandDto.Attack("soldier-2", "patrol-1")
           PlayerCommandDto.Attack("soldier-3", "patrol-1") |]

    let mutable patrolDowned = false
    let mutable shotsAfterDowned = 0
    let mutable tick = 0

    while not patrolDowned && tick < 12 do
        tick <- tick + 1
        let cmds = if tick = 1 then initialCommands else Array.empty
        let res = Interop.Step state 0.5f cmds sensors
        state <- res.State

        for ev in res.Events do
            Assert.False(ev.Kind = SimEventKind.ShotFired && ev.ActorId = "soldier-3")
            if patrolDowned && ev.Kind = SimEventKind.ShotFired && ev.TargetId = "patrol-1" then
                shotsAfterDowned <- shotsAfterDowned + 1

        let p1 = res.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
        let s3 = res.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
        Assert.Equal(OrderKind.Hold, s3.OrderKind)
        Assert.Equal("", s3.AttackTargetId)

        if p1.Hp = 0 then
            patrolDowned <- true
            // Immediately on the killing tick, both soldier-1 and soldier-2 return to Hold
            let s1 = res.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
            let s2 = res.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
            Assert.Equal(OrderKind.Hold, s1.OrderKind)
            Assert.Equal("", s1.AttackTargetId)
            Assert.Equal(OrderKind.Hold, s2.OrderKind)
            Assert.Equal("", s2.AttackTargetId)

    Assert.True(patrolDowned, "Expected patrol-1 to reach 0 HP")

    // Further commands targeting downed patrol-1 or unknown patrol-999 must be ignored
    let postDownCmds =
        [| PlayerCommandDto.Attack("soldier-1", "patrol-1")
           PlayerCommandDto.Attack("soldier-2", "patrol-999") |]

    let afterDown = Interop.Step state 0.5f postDownCmds sensors
    let s1After = afterDown.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2After = afterDown.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.Hold, s1After.OrderKind)
    Assert.Equal("", s1After.AttackTargetId)
    Assert.Equal(OrderKind.Hold, s2After.OrderKind)
    Assert.Equal("", s2After.AttackTargetId)

    for ev in afterDown.Events do
        if ev.Kind = SimEventKind.ShotFired && ev.TargetId = "patrol-1" then
            shotsAfterDowned <- shotsAfterDowned + 1

    Assert.Equal(0, shotsAfterDowned)

[<Fact>]
let ``Queued_AttackTarget_while_paused_previews_and_dispatches_on_unpause`` () =
    let config : CombatScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.75f
          WeaponDamage = 25
          Seed = 404u
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create -12.0f 0.0f 12.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -2.0f }
               { Id = "patrol-2"; Position = Vec3.create 0.0f 0.0f -10.0f } |] }

    let initial = Interop.CreateCombatScenario config
    let pausedQueue =
        [| PlayerCommandDto.Attack("soldier-1", "patrol-1")
           PlayerCommandDto.Attack("soldier-1", "patrol-2")
           PlayerCommandDto.Attack("soldier-2", "patrol-2") |]

    let preview = Interop.PreviewCommands initial pausedQueue
    let s1Preview = preview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Preview = preview.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")

    Assert.Equal(0.0f, preview.ElapsedSeconds)
    Assert.Equal(OrderKind.AttackTarget, s1Preview.OrderKind)
    Assert.Equal("patrol-2", s1Preview.AttackTargetId)
    Assert.Equal(OrderKind.AttackTarget, s2Preview.OrderKind)
    Assert.Equal("patrol-2", s2Preview.AttackTargetId)

    let steerTowardP2 = Vec3.normalize (Vec3.create 12.0f 0.0f -22.0f)
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-2"; Steer = steerTowardP2 } |],
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 16.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-2"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 25.06f } |])

    let dt = 0.5f
    let unpaused = Interop.Step initial dt pausedQueue sensors
    let s1After = unpaused.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2After = unpaused.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")

    Assert.Equal(dt, unpaused.Snapshot.ElapsedSeconds, 4)
    Assert.Equal(OrderKind.AttackTarget, s1After.OrderKind)
    Assert.Equal("patrol-2", s1After.AttackTargetId)
    Assert.Equal(Vec3.create 0.0f 0.0f 6.0f, s1After.Position)

    let shots = unpaused.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)
    let shot = Assert.Single(shots)
    Assert.Equal("soldier-1", shot.ActorId)
    Assert.Equal("patrol-2", shot.TargetId)

    Assert.Equal(OrderKind.AttackTarget, s2After.OrderKind)
    Assert.Equal("patrol-2", s2After.AttackTargetId)
    Assert.True(Vec3.distance (Vec3.create -12.0f 0.0f 12.0f) s2After.Position > 2.0f)



