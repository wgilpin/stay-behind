module StayBehind.Core.Tests.SoldierStanceTests

open StayBehind.Core
open Xunit

let private createStanceScenario (withDrone: bool) : SimulationState =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            DroneOperatorId = if withDrone then "soldier-1" else ""
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 4.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -24.0f; Waypoints = Array.empty } |] }
    Interop.CreateSlice1Scenario cfg

[<Fact>]
let ``Toggle_stance_transitions_between_Standing_and_Kneeling_while_respecting_movement_and_drone_lock`` () =
    let initial = createStanceScenario true

    // While moving, SetStance(Kneeling) halts movement into stationary Hold + Kneeling and clears sprint
    let movingStep =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -10.0f)
               PlayerCommandDto.SetSprint("soldier-2", true) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))

    let kneelStep =
        Interop.Step
            movingStep.State
            0.25f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling) |]
            (SensorSnapshotDto(Array.empty))
    let s2Kneel = kneelStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Kneeling, s2Kneel.Stance)
    Assert.Equal(OrderKind.Hold, s2Kneel.OrderKind)
    Assert.False(s2Kneel.IsSprinting)

    // Kneeling persists across idle ticks
    let idleStep = Interop.Step kneelStep.State 0.5f Array.empty (SensorSnapshotDto(Array.empty))
    let s2Idle = idleStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Kneeling, s2Idle.Stance)

    // Manual SetStance(Standing) restores Standing
    let standStep =
        Interop.Step
            idleStep.State
            0.25f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Standing) |]
            (SensorSnapshotDto(Array.empty))
    let s2Stand = standStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Standing, s2Stand.Stance)

    // MoveTo after kneeling automatically stands up
    let reKneelStep =
        Interop.Step
            standStep.State
            0.25f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling) |]
            (SensorSnapshotDto(Array.empty))
    let moveAgainStep =
        Interop.Step
            reKneelStep.State
            0.25f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -5.0f) |]
            (SensorSnapshotDto(Array.empty))
    let s2MoveAgain = moveAgainStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Standing, s2MoveAgain.Stance)

    // PilotDrone locks soldier-1 Kneeling; manual SetStance(Standing) is rejected until GroundDrone
    let pilotStep =
        Interop.Step
            moveAgainStep.State
            0.25f
            [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create 0.0f 0.0f -10.0f) |]
            (SensorSnapshotDto(Array.empty))
    let blockedStandStep =
        Interop.Step
            pilotStep.State
            0.25f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Standing) |]
            (SensorSnapshotDto(Array.empty))
    let s1Piloting = blockedStandStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.PilotDrone, s1Piloting.OrderKind)
    Assert.Equal(SoldierStance.Kneeling, s1Piloting.Stance)

    let groundStep =
        Interop.Step
            blockedStandStep.State
            0.25f
            [| PlayerCommandDto.GroundDrone("soldier-1") |]
            (SensorSnapshotDto(Array.empty))
    let manualStandStep =
        Interop.Step
            groundStep.State
            0.25f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Standing) |]
            (SensorSnapshotDto(Array.empty))
    let s1AfterGround = manualStandStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(SoldierStance.Standing, s1AfterGround.Stance)

[<Fact>]
let ``Kneeling_reduces_patrol_detection_range_by_thirty_percent`` () =
    let initial = createStanceScenario false

    // MaxSightRange = 28m, Kneeling = 0.70x -> 19.6m. At 24m unobstructed, patrol sees Standing soldier-2 but NOT Kneeling soldier-1.
    let kneelStep =
        Interop.Step
            initial
            0.1f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Kneeling) |]
            (SensorSnapshotDto(Array.empty))

    // Distance 24.0m is outside 22m WeaponRange so patrol-1 chooses Posture = Engaging only if it spots a target in detection range.
    let sightlines =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 24.0f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 24.0f } |])

    let standDetectStep = Interop.Step kneelStep.State 0.25f Array.empty sightlines
    let pStand = standDetectStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, pStand.Posture)

    // When soldier-2 also kneels at 24.0m, neither soldier is within 19.6m detection range -> patrol-1 stays Patrolling!
    let bothKneelStep =
        Interop.Step
            standDetectStep.State
            0.25f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling) |]
            sightlines
    let pBothKneel = bothKneelStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Patrolling, pBothKneel.Posture)
    Assert.Equal(0.70f, Ai.KneelingDetectionRangeMultiplier, 4)
