module StayBehind.Core.Tests.MovementTracerTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Step_advances_only_moving_soldier_along_nav_steer`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    let destination = Vec3.create 10.0f 0.0f 6.0f
    let commands =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-1"
             Destination = destination
             TargetId = "" } |]

    let steer = Vec3.normalize (Vec3.create 1.0f 0.0f 0.0f)
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"
                 Steer = steer } |])

    let dt = 0.5f
    let result = Interop.Step initial dt commands sensors
    let soldiers = result.Snapshot.Soldiers

    let s1 = soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let expectedPos = Vec3.create (-6.0f + config.BaseMoveSpeed * dt) 0.0f 6.0f
    Assert.Equal(expectedPos.X, s1.Position.X, 4)
    Assert.Equal(expectedPos.Y, s1.Position.Y, 4)
    Assert.Equal(expectedPos.Z, s1.Position.Z, 4)
    Assert.Equal(OrderKind.MoveTo, s1.OrderKind)
    Assert.Empty(result.Events)

    for spawn in config.Spawns |> Array.filter (fun s -> s.Id <> "soldier-1") do
        let holding = soldiers |> Array.find (fun s -> s.Id = spawn.Id)
        Assert.Equal(spawn.Position, holding.Position)
        Assert.Equal(OrderKind.Hold, holding.OrderKind)

[<Fact>]
let ``Step_clamps_position_to_target_and_returns_to_Hold_on_arrival`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    // soldier-1 spawns at (-6, 0, 6); target is 1.0m east, while 0.5s * 4.5m/s = 2.25m step
    let destination = Vec3.create -5.0f 0.0f 6.0f
    let commands =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-1"
             Destination = destination
             TargetId = "" } |]

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"
                 Steer = Vec3.create 1.0f 0.0f 0.0f } |])

    let result = Interop.Step initial 0.5f commands sensors

    let s1 = result.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(destination, s1.Position)
    Assert.Equal(OrderKind.Hold, s1.OrderKind)

    let arrival = Assert.Single(result.Events)
    Assert.Equal(SimEventKind.SoldierArrived, arrival.Kind)
    Assert.Equal("soldier-1", arrival.ActorId)
    Assert.Equal(destination, arrival.Position)

[<Fact>]
let ``Step_does_not_snap_across_obstacle_when_nav_steer_diverges_from_target`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    // Target is 1.0m east, but NavSteer routes north around an obstacle
    let destination = Vec3.create -5.0f 0.0f 6.0f
    let commands =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-1"
             Destination = destination
             TargetId = "" } |]

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"
                 Steer = Vec3.create 0.0f 0.0f -1.0f } |])

    let dt = 0.5f
    let result = Interop.Step initial dt commands sensors
    let s1 = result.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")

    let expectedZ = 6.0f - config.BaseMoveSpeed * dt
    Assert.Equal(-6.0f, s1.Position.X, 4)
    Assert.Equal(expectedZ, s1.Position.Z, 4)
    Assert.Equal(OrderKind.MoveTo, s1.OrderKind)
    Assert.Empty(result.Events)
