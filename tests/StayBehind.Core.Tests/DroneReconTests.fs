module StayBehind.Core.Tests.DroneReconTests

open StayBehind.Core
open Xunit

let private createDroneTestScenario () : SimulationState =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.5f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
                   { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create -3.0f 0.0f -14.5f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 12.0f 0.0f -14.5f; Waypoints = Array.empty } |] }
    Interop.CreateSurvivalScenario config

[<Fact>]
let ``PilotDrone_launches_quadcopter_locks_operator_kneeling_and_clamps_to_max_range`` () =
    let initial = createDroneTestScenario ()
    let initialSnap = Interop.ToSnapshot initial

    Assert.True(initialSnap.HasDrone)
    Assert.Equal("soldier-1", initialSnap.Drone.OperatorId)
    Assert.Equal(DroneFlightMode.Grounded, initialSnap.Drone.FlightMode)
    Assert.Equal(1.0f, initialSnap.Drone.Battery, 4)

    let s1Initial = initialSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(SoldierStance.Standing, s1Initial.Stance)
    Assert.Equal(s1Initial.Position, initialSnap.Drone.Position)

    // Issue PilotDrone beyond DefaultDroneMaxRange (28m) from (-6, 0, 6) along -Z (e.g. Z = -40 -> 46m away)
    let farTarget = Vec3.create -6.0f 0.0f -40.0f
    let sensorsWithSteerAndCover =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f -1.0f } |],
            Array.empty,
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create 0.0f 0.0f -1.0f } |])

    let tick1 =
        Interop.Step
            initial
            1.0f
            [| PlayerCommandDto.PilotDrone("soldier-1", farTarget)
               PlayerCommandDto.SetSprint("soldier-1", true) |]
            sensorsWithSteerAndCover

    let s1Tick1 = tick1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.PilotDrone, s1Tick1.OrderKind)
    Assert.Equal(SoldierStance.Kneeling, s1Tick1.Stance)
    Assert.False(s1Tick1.IsSprinting)
    Assert.Equal(s1Initial.Position, s1Tick1.Position)
    Assert.True(s1Tick1.InCover)

    Assert.Equal(DroneFlightMode.Piloted, tick1.Snapshot.Drone.FlightMode)
    Assert.True(tick1.Snapshot.Drone.Position.Z < s1Initial.Position.Z)
    Assert.True(tick1.Snapshot.Drone.Battery < 1.0f)
    Assert.True(tick1.Snapshot.Drone.Battery > 0.0f)

    // Step additional seconds so drone reaches clamped max range around operator
    let mutable state = tick1.State
    for _ in 1 .. 6 do
        let stepRes = Interop.Step state 1.0f Array.empty sensorsWithSteerAndCover
        state <- stepRes.State

    let finalSnap = Interop.ToSnapshot state
    let s1Final = finalSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(SoldierStance.Kneeling, s1Final.Stance)
    Assert.Equal(s1Initial.Position, s1Final.Position)

    // Re-issuing PilotDrone while already Kneeling keeps Kneeling stance and updates target
    let secondTarget = Vec3.create -6.0f 0.0f -35.0f
    let rePilot =
        Interop.Step
            state
            0.5f
            [| PlayerCommandDto.PilotDrone("soldier-1", secondTarget) |]
            sensorsWithSteerAndCover
    let s1RePilot = rePilot.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(SoldierStance.Kneeling, s1RePilot.Stance)

    let distFromOperator = Vec3.distance (Vec3.flattenXZ s1Final.Position) (Vec3.flattenXZ finalSnap.Drone.Position)
    Assert.True(distFromOperator <= Simulation.DefaultDroneMaxRange + 0.01f)
    Assert.True(distFromOperator >= Simulation.DefaultDroneMaxRange - 0.1f)

[<Fact>]
let ``PilotDrone_is_rejected_for_non_operator_or_downed_operator`` () =
    let initial = createDroneTestScenario ()
    let initialSnap = Interop.ToSnapshot initial
    let dest = Vec3.create 0.0f 0.0f -12.0f

    // Case 1: non-operator soldier-2 attempts PilotDrone -> ignored
    let nonOpStep =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.PilotDrone("soldier-2", dest) |]
            (SensorSnapshotDto(Array.empty))

    let s2 = nonOpStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.Hold, s2.OrderKind)
    Assert.Equal(SoldierStance.Standing, s2.Stance)
    Assert.Equal(DroneFlightMode.Grounded, nonOpStep.Snapshot.Drone.FlightMode)
    Assert.Equal(initialSnap.Drone.Position, nonOpStep.Snapshot.Drone.Position)

    // Case 2: downed operator (0 HP) attempts PilotDrone -> ignored
    let downedState =
        { initial with
            Soldiers =
                initial.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 0 })) }
    let downedStep =
        Interop.Step
            downedState
            0.5f
            [| PlayerCommandDto.PilotDrone("soldier-1", dest) |]
            (SensorSnapshotDto(Array.empty))

    let s1Downed = downedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Hold, s1Downed.OrderKind)
    Assert.Equal(DroneFlightMode.Grounded, downedStep.Snapshot.Drone.FlightMode)
    Assert.Equal(initialSnap.Drone.Position, downedStep.Snapshot.Drone.Position)

[<Fact>]
let ``Airborne_drone_sightline_spots_patrol_members_within_recon_radius`` () =
    let initial = createDroneTestScenario ()

    // Launch drone toward (-3, 0, -14.5)
    let launchStep =
        Interop.Step
            initial
            1.0f
            [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create -3.0f 0.0f -14.5f) |]
            (SensorSnapshotDto(Array.empty))

    Assert.Equal(DroneFlightMode.Piloted, launchStep.Snapshot.Drone.FlightMode)
    Assert.True(launchStep.Snapshot.Drone.Battery > 0.0f)

    // Ground soldiers have NO line of sight, patrol-1 is within DefaultDroneReconRadius of "drone",
    // patrol-2 is beyond DefaultDroneReconRadius of "drone".
    // Also verify patrol AI ignores "drone" even if a patrol->drone sightline entry is present.
    let sensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 20.0f }
               { ObserverId = "soldier-2"
                 TargetId = "patrol-1"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 20.0f }
               { ObserverId = Simulation.DroneObserverId
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = Simulation.DefaultDroneReconRadius - 1.0f }
               { ObserverId = Simulation.DroneObserverId
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = Simulation.DefaultDroneReconRadius + 2.0f }
               { ObserverId = "patrol-1"
                 TargetId = Simulation.DroneObserverId
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 5.0f } |])

    let reconStep = Interop.Step launchStep.State 0.25f Array.empty sensors

    let p1 = reconStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2 = reconStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")

    Assert.True(p1.IsSpotted)
    Assert.False(p2.IsSpotted)
    Assert.Equal(PatrolPostureKind.Patrolling, p1.Posture)

    let droneTargetedShots =
        reconStep.Events
        |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.TargetId = Simulation.DroneObserverId)
    Assert.Empty(droneTargetedShots)
