module StayBehind.Core.Tests.DroneHoverBatteryTests

open StayBehind.Core
open Xunit

let private createHoverTestScenario (startCarryingBergens: bool) : SimulationState =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.5f
            MaxSightRange = 28.0f
            WeaponRange = 24.0f
            WeaponCooldownSeconds = 1.0f
            WeaponDamage = 100
            StartCarryingBergens = startCarryingBergens
            FirstAidKits = 2
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
                   { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create -6.0f 0.0f -6.0f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 12.0f 0.0f -14.5f; Waypoints = Array.empty } |] }
    Interop.CreateSurvivalScenario config

let private launchAndFlyTo (initial: SimulationState) (targetPos: Vec3) : SimulationState =
    let mutState = ref initial
    let first =
        Interop.Step
            !mutState
            0.5f
            [| PlayerCommandDto.PilotDrone("soldier-1", targetPos) |]
            (SensorSnapshotDto(Array.empty))
    mutState := first.State
    for _ in 1 .. 6 do
        let stepRes = Interop.Step !mutState 0.5f Array.empty (SensorSnapshotDto(Array.empty))
        mutState := stepRes.State
    !mutState

[<Fact>]
let ``Operator_ground_order_or_downing_transitions_Piloted_drone_to_HoverLocked_preserving_spotting`` () =
    let initial = createHoverTestScenario true
    let hoverPos = Vec3.create -6.0f 0.0f -4.0f
    let pilotedState = launchAndFlyTo initial hoverPos
    let pilotedSnap = Interop.ToSnapshot pilotedState
    Assert.Equal(DroneFlightMode.Piloted, pilotedSnap.Drone.FlightMode)
    Assert.Equal(hoverPos, pilotedSnap.Drone.Position)

    let droneReconSensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f } |],
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = Simulation.DroneObserverId
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 3.0f } |])

    // 1. MoveSoldier transitions Piloted -> HoverLocked, stands operator up, keeps spotting & drains battery
    let moveStep =
        Interop.Step
            pilotedState
            0.5f
            [| PlayerCommandDto.Move("soldier-1", Vec3.create -6.0f 0.0f 12.0f) |]
            droneReconSensors
    let s1Move = moveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let p1Move = moveStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(DroneFlightMode.HoverLocked, moveStep.Snapshot.Drone.FlightMode)
    Assert.Equal(hoverPos, moveStep.Snapshot.Drone.Position)
    Assert.Equal(SoldierStance.Standing, s1Move.Stance)
    Assert.Equal(OrderKind.MoveTo, s1Move.OrderKind)
    Assert.True(s1Move.Position.Z > 6.0f)
    Assert.True(p1Move.IsSpotted)

    let batteryBeforeHoverTick = moveStep.Snapshot.Drone.Battery
    let hoverTick = Interop.Step moveStep.State 1.0f Array.empty droneReconSensors
    let p1Hover = hoverTick.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(DroneFlightMode.HoverLocked, hoverTick.Snapshot.Drone.FlightMode)
    Assert.Equal(hoverPos, hoverTick.Snapshot.Drone.Position)
    Assert.True(hoverTick.Snapshot.Drone.Battery < batteryBeforeHoverTick)
    Assert.True(p1Hover.IsSpotted)

    // 2. AttackTarget transitions Piloted -> HoverLocked
    let rePilotForAttack =
        Interop.Step
            hoverTick.State
            0.25f
            [| PlayerCommandDto.PilotDrone("soldier-1", hoverPos) |]
            droneReconSensors
    Assert.Equal(DroneFlightMode.Piloted, rePilotForAttack.Snapshot.Drone.FlightMode)
    let attackStep =
        Interop.Step
            rePilotForAttack.State
            0.25f
            [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            droneReconSensors
    let s1Attack = attackStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.HoverLocked, attackStep.Snapshot.Drone.FlightMode)
    Assert.Equal(SoldierStance.Standing, s1Attack.Stance)
    Assert.Equal(OrderKind.AttackTarget, s1Attack.OrderKind)

    // 3. Revive transitions Piloted -> HoverLocked
    let withDownedAlly =
        { pilotedState with
            Soldiers =
                pilotedState.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 })) }
    let reviveStep =
        Interop.Step
            withDownedAlly
            0.25f
            [| PlayerCommandDto.Revive("soldier-1", "soldier-2") |]
            (SensorSnapshotDto([| { ActorId = "soldier-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |]))
    let s1Revive = reviveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.HoverLocked, reviveStep.Snapshot.Drone.FlightMode)
    Assert.Equal(SoldierStance.Standing, s1Revive.Stance)
    Assert.Equal(OrderKind.ReviveAlly, s1Revive.OrderKind)

    // 4. CacheBergens transitions Piloted -> HoverLocked
    let cacheStep =
        Interop.Step
            pilotedState
            0.25f
            [| PlayerCommandDto.CacheBergens("soldier-1") |]
            (SensorSnapshotDto(Array.empty))
    let s1Cache = cacheStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.HoverLocked, cacheStep.Snapshot.Drone.FlightMode)
    Assert.Equal(SoldierStance.Standing, s1Cache.Stance)
    Assert.Equal(OrderKind.Hold, s1Cache.OrderKind)
    Assert.True(cacheStep.Snapshot.HasBergenCache)

    // 5. Extract transitions Piloted -> HoverLocked
    let routedCachedPilotedState =
        { cacheStep.State with
            IsPatrolRouted = true }
    let rePilotedForExtract =
        Interop.Step
            routedCachedPilotedState
            0.25f
            [| PlayerCommandDto.PilotDrone("soldier-1", hoverPos) |]
            (SensorSnapshotDto(Array.empty))
    Assert.Equal(DroneFlightMode.Piloted, rePilotedForExtract.Snapshot.Drone.FlightMode)
    let extractStep =
        Interop.Step
            rePilotedForExtract.State
            0.25f
            [| PlayerCommandDto.Extract("soldier-1") |]
            (SensorSnapshotDto(Array.empty))
    let s1Extract = extractStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.HoverLocked, extractStep.Snapshot.Drone.FlightMode)
    Assert.Equal(SoldierStance.Standing, s1Extract.Stance)
    Assert.Equal(OrderKind.Extract, s1Extract.OrderKind)

    // 6. Operator dropping to 0 HP during a step transitions Piloted -> HoverLocked and preserves drone recon
    let lethalEnemySensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = Simulation.DroneObserverId
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 3.0f } |])
    let mutable downingState =
        { pilotedState with
            Soldiers =
                pilotedState.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 10 })) }
    let mutable downedObserved = false
    for _ in 1 .. 10 do
        if not downedObserved then
            let res = Interop.Step downingState 0.25f Array.empty lethalEnemySensors
            downingState <- res.State
            let s1 = res.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
            if s1.Hp <= 0 then
                downedObserved <- true
                Assert.Equal(DroneFlightMode.HoverLocked, res.Snapshot.Drone.FlightMode)
                Assert.Equal(hoverPos, res.Snapshot.Drone.Position)
                Assert.Equal(SoldierStance.Standing, s1.Stance)
                Assert.Equal(OrderKind.Hold, s1.OrderKind)
                let batBefore = res.Snapshot.Drone.Battery
                let afterDownTick = Interop.Step downingState 0.5f Array.empty lethalEnemySensors
                let p1After = afterDownTick.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
                Assert.Equal(DroneFlightMode.HoverLocked, afterDownTick.Snapshot.Drone.FlightMode)
                Assert.True(afterDownTick.Snapshot.Drone.Battery < batBefore)
                Assert.True(p1After.IsSpotted)

    Assert.True(downedObserved, "Expected patrol-1 to down soldier-1 while piloting")

[<Fact>]
let ``GroundDrone_lands_airborne_drone_and_SignalQuality_scales_with_range_and_battery`` () =
    let initial = createHoverTestScenario false
    let closePos = Vec3.create -6.0f 0.0f 4.0f
    let farPos = Vec3.create -6.0f 0.0f -20.0f

    let nearPiloted = launchAndFlyTo initial closePos
    let nearSnap = Interop.ToSnapshot nearPiloted
    Assert.Equal(DroneFlightMode.Piloted, nearSnap.Drone.FlightMode)
    Assert.True(nearSnap.Drone.SignalQuality > 0.0f && nearSnap.Drone.SignalQuality <= 1.0f)

    let farPiloted = launchAndFlyTo initial farPos
    let farSnap = Interop.ToSnapshot farPiloted
    Assert.Equal(DroneFlightMode.Piloted, farSnap.Drone.FlightMode)
    Assert.True(farSnap.Drone.SignalQuality > 0.0f && farSnap.Drone.SignalQuality < nearSnap.Drone.SignalQuality)

    // Lower battery reduces SignalQuality proportionally while airborne
    let lowBatteryState =
        { farPiloted with
            Drone = farPiloted.Drone |> Option.map (fun d -> { d with Battery = 0.25f }) }
    let lowBatterySnap = Interop.ToSnapshot lowBatteryState
    Assert.True(lowBatterySnap.Drone.SignalQuality > 0.0f && lowBatterySnap.Drone.SignalQuality < farSnap.Drone.SignalQuality)

    // Transition Piloted -> HoverLocked, then resume PilotDrone from HoverLocked
    let hoverStep =
        Interop.Step
            nearPiloted
            0.25f
            [| PlayerCommandDto.Move("soldier-1", Vec3.create -5.0f 0.0f 6.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |]))
    Assert.Equal(DroneFlightMode.HoverLocked, hoverStep.Snapshot.Drone.FlightMode)
    let hoverPos = hoverStep.Snapshot.Drone.Position

    let resumeStep =
        Interop.Step
            hoverStep.State
            0.25f
            [| PlayerCommandDto.PilotDrone("soldier-1", hoverPos) |]
            (SensorSnapshotDto(Array.empty))
    let s1Resume = resumeStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.Piloted, resumeStep.Snapshot.Drone.FlightMode)
    Assert.Equal(hoverPos, resumeStep.Snapshot.Drone.Position)
    Assert.Equal(SoldierStance.Kneeling, s1Resume.Stance)
    Assert.Equal(OrderKind.PilotDrone, s1Resume.OrderKind)

    // GroundDrone lands Piloted drone, returns operator to Hold & Standing, sets SignalQuality = 0, stops battery drain
    let groundStep =
        Interop.Step
            resumeStep.State
            0.25f
            [| PlayerCommandDto.GroundDrone("soldier-1") |]
            (SensorSnapshotDto(Array.empty))
    let s1Ground = groundStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.Grounded, groundStep.Snapshot.Drone.FlightMode)
    Assert.Equal(s1Ground.Position, groundStep.Snapshot.Drone.Position)
    Assert.Equal(OrderKind.Hold, s1Ground.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Ground.Stance)
    Assert.Equal(0.0f, groundStep.Snapshot.Drone.SignalQuality, 4)

    let batteryAtGround = groundStep.Snapshot.Drone.Battery
    let afterGroundWait = Interop.Step groundStep.State 2.0f Array.empty (SensorSnapshotDto(Array.empty))
    Assert.Equal(DroneFlightMode.Grounded, afterGroundWait.Snapshot.Drone.FlightMode)
    Assert.Equal(batteryAtGround, afterGroundWait.Snapshot.Drone.Battery, 5)

[<Fact>]
let ``Battery_depletion_forces_drone_Grounded_and_releases_piloted_operator_to_Hold`` () =
    let initial = createHoverTestScenario false
    let hoverPos = Vec3.create -6.0f 0.0f -4.0f
    let pilotedState = launchAndFlyTo initial hoverPos

    let almostEmptyPiloted =
        { pilotedState with
            Drone = pilotedState.Drone |> Option.map (fun d -> { d with Battery = 0.01f }) }

    let droneOnlySensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 12.0f }
               { ObserverId = Simulation.DroneObserverId
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 3.0f } |])

    // Draining battery past 0 clamps to 0.0f, grounds drone, releases operator, clears spotting & signal
    let depletedStep = Interop.Step almostEmptyPiloted 1.0f Array.empty droneOnlySensors
    let s1Depleted = depletedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let p1Depleted = depletedStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")

    Assert.Equal(0.0f, depletedStep.Snapshot.Drone.Battery, 5)
    Assert.Equal(DroneFlightMode.Grounded, depletedStep.Snapshot.Drone.FlightMode)
    Assert.Equal(0.0f, depletedStep.Snapshot.Drone.SignalQuality, 5)
    Assert.Equal(OrderKind.Hold, s1Depleted.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Depleted.Stance)
    Assert.False(p1Depleted.IsSpotted)

    // Re-launch at 0.0f battery must be rejected
    let relaunchStep =
        Interop.Step
            depletedStep.State
            0.5f
            [| PlayerCommandDto.PilotDrone("soldier-1", hoverPos) |]
            droneOnlySensors
    let s1Relaunch = relaunchStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.Grounded, relaunchStep.Snapshot.Drone.FlightMode)
    Assert.Equal(0.0f, relaunchStep.Snapshot.Drone.Battery, 5)
    Assert.Equal(OrderKind.Hold, s1Relaunch.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Relaunch.Stance)

    // Also verify HoverLocked battery depletion forces Grounded
    let hoverLockedAlmostEmpty =
        { pilotedState with
            Soldiers =
                pilotedState.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        ActiveOrder = Hold
                        Stance = SoldierStance.Standing }))
            Drone =
                pilotedState.Drone
                |> Option.map (fun d ->
                    { d with
                        FlightMode = DroneFlightMode.HoverLocked
                        Battery = 0.01f }) }
    let hoverDepleted = Interop.Step hoverLockedAlmostEmpty 1.0f Array.empty droneOnlySensors
    let p1HoverDepleted = hoverDepleted.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(DroneFlightMode.Grounded, hoverDepleted.Snapshot.Drone.FlightMode)
    Assert.Equal(0.0f, hoverDepleted.Snapshot.Drone.Battery, 5)
    Assert.Equal(0.0f, hoverDepleted.Snapshot.Drone.SignalQuality, 5)
    Assert.False(p1HoverDepleted.IsSpotted)
