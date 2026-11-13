module StayBehind.Core.Tests.SightlineFogTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``CreateScenario_seeds_patrol_members_unspotted_at_full_hp`` () =
    let config : PatrolScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f }
               { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 6.0f }
               { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 6.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create 9.5f 0.0f -10.0f }
               { Id = "patrol-2"; Position = Vec3.create 12.0f 0.0f -4.0f }
               { Id = "patrol-3"; Position = Vec3.create -13.0f 0.0f -6.0f }
               { Id = "patrol-4"; Position = Vec3.create -4.5f 0.0f -14.5f }
               { Id = "patrol-5"; Position = Vec3.create -3.0f 0.0f -15.0f }
               { Id = "patrol-6"; Position = Vec3.create -1.8f 0.0f -14.5f } |] }

    let state = Interop.CreatePatrolScenario config
    let snapshot = Interop.ToSnapshot state

    Assert.Equal(4, snapshot.Soldiers.Length)
    for expected in config.Soldiers do
        let actual = snapshot.Soldiers |> Array.find (fun s -> s.Id = expected.Id)
        Assert.Equal(expected.Position, actual.Position)
        Assert.Equal(100, actual.Hp)
        Assert.Equal(OrderKind.Hold, actual.OrderKind)

    Assert.Equal(6, snapshot.Patrol.Length)
    for expected in config.Patrol do
        let actual = snapshot.Patrol |> Array.find (fun p -> p.Id = expected.Id)
        Assert.Equal(expected.Position, actual.Position)
        Assert.Equal(100, actual.Hp)
        Assert.False(actual.IsSpotted)

[<Fact>]
let ``Patrol_member_is_spotted_iff_any_living_soldier_has_LOS_within_range`` () =
    let config : PatrolScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 20.0f
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create -4.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create 4.0f 0.0f 6.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create -4.0f 0.0f -6.0f }
               { Id = "patrol-2"; Position = Vec3.create 4.0f 0.0f -19.0f }
               { Id = "patrol-3"; Position = Vec3.create -3.0f 0.0f -13.0f } |] }

    let initial = Interop.CreatePatrolScenario config

    let tick1Sensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.Partial
                 Distance = 25.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-3"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 19.0f } |])

    let tick1 = Interop.Step initial 0.1f Array.empty tick1Sensors
    let p1Tick1 = tick1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2Tick1 = tick1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Tick1 = tick1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")

    Assert.True(p1Tick1.IsSpotted)
    Assert.False(p2Tick1.IsSpotted)
    Assert.False(p3Tick1.IsSpotted)

    let tick2Sensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-3"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 19.5f } |])

    let tick2 = Interop.Step tick1.State 0.1f Array.empty tick2Sensors
    let p1Tick2 = tick2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2Tick2 = tick2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Tick2 = tick2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")

    Assert.False(p1Tick2.IsSpotted)
    Assert.False(p2Tick2.IsSpotted)
    Assert.True(p3Tick2.IsSpotted)

[<Fact>]
let ``Downed_zero_hp_soldier_does_not_contribute_sightlines`` () =
    let config : PatrolScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create -4.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create 4.0f 0.0f 6.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create -4.0f 0.0f -6.0f } |] }

    let seeded = Interop.CreatePatrolScenario config
    let s1Id = ActorId "soldier-1"
    let downedSoldiers =
        seeded.Soldiers
        |> Map.change s1Id (Option.map (fun s -> { s with Hp = 0 }))
    let stateWithDowned = { seeded with Soldiers = downedSoldiers }

    let sensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 14.4f } |])

    let result = Interop.Step stateWithDowned 0.1f Array.empty sensors
    let patrol1 = result.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")

    Assert.False(patrol1.IsSpotted)
