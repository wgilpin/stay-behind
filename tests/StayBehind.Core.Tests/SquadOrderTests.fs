module StayBehind.Core.Tests.SquadOrderTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``MoveSoldier_routes_multiple_selected_soldiers_independently`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    let dest1 = Vec3.create -6.0f 0.0f -6.0f
    let dest3 = Vec3.create 10.0f 0.0f 6.0f

    let step1Commands =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-1"
             Destination = dest1
             TargetId = "" } |]

    let step1Sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"
                 Steer = Vec3.normalize (Vec3.create 0.0f 0.0f -1.0f) } |])

    let dt = 0.5f
    let afterStep1 = Interop.Step initial dt step1Commands step1Sensors

    let step2Commands =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-3"
             Destination = dest3
             TargetId = "" } |]

    let step2Sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"
                 Steer = Vec3.normalize (Vec3.create 0.0f 0.0f -1.0f) }
               { ActorId = "soldier-3"
                 Steer = Vec3.normalize (Vec3.create 1.0f 0.0f 0.0f) } |])

    let afterStep2 = Interop.Step afterStep1.State dt step2Commands step2Sensors
    let soldiers = afterStep2.Snapshot.Soldiers

    let s1 = soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2 = soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3 = soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    let s4 = soldiers |> Array.find (fun s -> s.Id = "soldier-4")

    Assert.Equal(OrderKind.MoveTo, s1.OrderKind)
    Assert.Equal(dest1, s1.MoveTarget)
    Assert.Equal(-6.0f, s1.Position.X, 4)
    Assert.Equal(6.0f - config.BaseMoveSpeed * 1.0f, s1.Position.Z, 4)

    Assert.Equal(OrderKind.MoveTo, s3.OrderKind)
    Assert.Equal(dest3, s3.MoveTarget)
    Assert.Equal(2.0f + config.BaseMoveSpeed * dt, s3.Position.X, 4)
    Assert.Equal(6.0f, s3.Position.Z, 4)

    Assert.Equal(OrderKind.Hold, s2.OrderKind)
    Assert.Equal(config.Spawns.[1].Position, s2.Position)
    Assert.Equal(OrderKind.Hold, s4.OrderKind)
    Assert.Equal(config.Spawns.[3].Position, s4.Position)

[<Fact>]
let ``MoveSoldier_replaces_in_flight_destination_for_same_soldier`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    let destA = Vec3.create -2.0f 0.0f -8.0f
    let destB = Vec3.create 8.0f 0.0f 6.0f

    let step1 =
        Interop.Step
            initial
            0.5f
            [| { Kind = PlayerCommandKind.MoveSoldier
                 ActorId = "soldier-2"
                 Destination = destA
                 TargetId = "" } |]
            (SensorSnapshotDto(
                [| { ActorId = "soldier-2"
                     Steer = Vec3.create 0.0f 0.0f -1.0f } |]))

    let s2Mid = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.MoveTo, s2Mid.OrderKind)
    Assert.Equal(destA, s2Mid.MoveTarget)

    let overrideCmd =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-2"
             Destination = destB
             TargetId = "" } |]

    // Preview immediately reflects updated destination B before next movement step
    let preview = Interop.PreviewCommands step1.State overrideCmd
    let s2Preview = preview.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.MoveTo, s2Preview.OrderKind)
    Assert.Equal(destB, s2Preview.MoveTarget)

    // Stepping with steer toward B advances soldier-2 from its mid-flight position toward B
    let step2 =
        Interop.Step
            step1.State
            0.5f
            overrideCmd
            (SensorSnapshotDto(
                [| { ActorId = "soldier-2"
                     Steer = Vec3.normalize (Vec3.create 1.0f 0.0f 0.0f) } |]))

    let s2After = step2.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.MoveTo, s2After.OrderKind)
    Assert.Equal(destB, s2After.MoveTarget)
    Assert.Equal(s2Mid.Position.X + config.BaseMoveSpeed * 0.5f, s2After.Position.X, 4)
    Assert.Equal(s2Mid.Position.Z, s2After.Position.Z, 4)

    for spawn in config.Spawns |> Array.filter (fun s -> s.Id <> "soldier-2") do
        let other = step2.Snapshot.Soldiers |> Array.find (fun s -> s.Id = spawn.Id)
        Assert.Equal(spawn.Position, other.Position)
        Assert.Equal(OrderKind.Hold, other.OrderKind)

[<Fact>]
let ``MoveSoldier_ignores_unknown_actor_and_holds_when_target_is_within_arrival_radius`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config
    let s1Origin = config.Spawns.[0].Position
    let nearTarget = Vec3.create (s1Origin.X + config.ArrivalRadius * 0.5f) s1Origin.Y s1Origin.Z

    let commands =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-1"
             Destination = nearTarget
             TargetId = "" }
           { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "unknown-actor-99"
             Destination = Vec3.create 5.0f 0.0f 5.0f
             TargetId = "" } |]

    // PreviewCommands (dt = 0) must keep soldier-1 in Hold at origin P, not MoveTo
    let preview = Interop.PreviewCommands initial commands
    let s1Preview = preview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Hold, s1Preview.OrderKind)
    Assert.Equal(s1Origin, s1Preview.Position)

    // Stepping with dt > 0 also keeps soldier-1 in Hold at origin P with no state corruption or arrival event
    let result = Interop.Step initial 0.5f commands (SensorSnapshotDto(Array.empty))
    let s1 = result.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Hold, s1.OrderKind)
    Assert.Equal(s1Origin, s1.Position)
    Assert.Empty(result.Events)

    Assert.Equal(4, result.Snapshot.Soldiers.Length)
    for spawn in config.Spawns do
        let actual = result.Snapshot.Soldiers |> Array.find (fun s -> s.Id = spawn.Id)
        Assert.Equal(spawn.Position, actual.Position)
        Assert.Equal(OrderKind.Hold, actual.OrderKind)
