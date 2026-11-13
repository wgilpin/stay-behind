module StayBehind.Core.Tests.PauseQueueTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Step_with_non_positive_dt_leaves_elapsed_time_and_positions_frozen`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    let dest = Vec3.create 10.0f 0.0f 6.0f
    let setupStep =
        Interop.Step
            initial
            0.5f
            [| { Kind = PlayerCommandKind.MoveSoldier
                 ActorId = "soldier-1"
                 Destination = dest
                 TargetId = "" } |]
            (SensorSnapshotDto(
                [| { ActorId = "soldier-1"
                     Steer = Vec3.create 1.0f 0.0f 0.0f } |]))

    let pausedElapsed = setupStep.Snapshot.ElapsedSeconds
    let pausedPositions =
        setupStep.Snapshot.Soldiers
        |> Array.map (fun s -> s.Id, s.Position)
        |> Map.ofArray

    let sensorsWhileMoving =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"
                 Steer = Vec3.create 1.0f 0.0f 0.0f } |])

    let zeroDtStep = Interop.Step setupStep.State 0.0f Array.empty sensorsWhileMoving
    Assert.Equal(pausedElapsed, zeroDtStep.Snapshot.ElapsedSeconds)
    Assert.Empty(zeroDtStep.Events)
    for soldier in zeroDtStep.Snapshot.Soldiers do
        Assert.Equal(pausedPositions.[soldier.Id], soldier.Position)

    let negativeDtStep = Interop.Step zeroDtStep.State -0.25f Array.empty sensorsWhileMoving
    Assert.Equal(pausedElapsed, negativeDtStep.Snapshot.ElapsedSeconds)
    Assert.Empty(negativeDtStep.Events)
    for soldier in negativeDtStep.Snapshot.Soldiers do
        Assert.Equal(pausedPositions.[soldier.Id], soldier.Position)

[<Fact>]
let ``Queued_command_batch_dispatches_orders_across_squad_on_first_unpaused_step`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    let dest1 = Vec3.create -6.0f 0.0f -4.0f
    let dest2 = Vec3.create -2.0f 0.0f -4.0f
    let dest3 = Vec3.create 12.0f 0.0f 6.0f

    let queuedBatch =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-1"
             Destination = dest1
             TargetId = "" }
           { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-2"
             Destination = dest2
             TargetId = "" }
           { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-3"
             Destination = dest3
             TargetId = "" } |]

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"
                 Steer = Vec3.create 0.0f 0.0f -1.0f }
               { ActorId = "soldier-2"
                 Steer = Vec3.create 0.0f 0.0f -1.0f }
               { ActorId = "soldier-3"
                 Steer = Vec3.create 1.0f 0.0f 0.0f } |])

    let dt = 0.5f
    let unpausedStep = Interop.Step initial dt queuedBatch sensors
    let stepDist = config.BaseMoveSpeed * dt

    Assert.Equal(dt, unpausedStep.Snapshot.ElapsedSeconds, 4)

    let s1 = unpausedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2 = unpausedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3 = unpausedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    let s4 = unpausedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")

    Assert.Equal(OrderKind.MoveTo, s1.OrderKind)
    Assert.Equal(dest1, s1.MoveTarget)
    Assert.Equal(-6.0f, s1.Position.X, 4)
    Assert.Equal(6.0f - stepDist, s1.Position.Z, 4)

    Assert.Equal(OrderKind.MoveTo, s2.OrderKind)
    Assert.Equal(dest2, s2.MoveTarget)
    Assert.Equal(-2.0f, s2.Position.X, 4)
    Assert.Equal(6.0f - stepDist, s2.Position.Z, 4)

    Assert.Equal(OrderKind.MoveTo, s3.OrderKind)
    Assert.Equal(dest3, s3.MoveTarget)
    Assert.Equal(2.0f + stepDist, s3.Position.X, 4)
    Assert.Equal(6.0f, s3.Position.Z, 4)

    Assert.Equal(OrderKind.Hold, s4.OrderKind)
    Assert.Equal(config.Spawns.[3].Position, s4.Position)

[<Fact>]
let ``Queued_command_batch_applies_latest_destination_when_soldier_reordered_while_paused`` () =
    let config = Interop.DefaultConfig()
    let initial = Interop.CreateScenario config

    let destA = Vec3.create -2.0f 0.0f -8.0f
    let destB = Vec3.create 10.0f 0.0f 6.0f

    let queuedBatch =
        [| { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-2"
             Destination = destA
             TargetId = "" }
           { Kind = PlayerCommandKind.MoveSoldier
             ActorId = "soldier-2"
             Destination = destB
             TargetId = "" } |]

    let preview = Interop.PreviewCommands initial queuedBatch
    let s2Preview = preview.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.MoveTo, s2Preview.OrderKind)
    Assert.Equal(destB, s2Preview.MoveTarget)

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-2"
                 Steer = Vec3.create 1.0f 0.0f 0.0f } |])

    let dt = 0.5f
    let unpausedStep = Interop.Step initial dt queuedBatch sensors
    let s2 = unpausedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")

    Assert.Equal(OrderKind.MoveTo, s2.OrderKind)
    Assert.Equal(destB, s2.MoveTarget)
    Assert.Equal(-2.0f + config.BaseMoveSpeed * dt, s2.Position.X, 4)
    Assert.Equal(6.0f, s2.Position.Z, 4)


