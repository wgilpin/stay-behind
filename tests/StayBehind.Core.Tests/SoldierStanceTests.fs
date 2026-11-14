module StayBehind.Core.Tests.SoldierStanceTests

open StayBehind.Core
open Xunit

let private createStanceScenario (withDrone: bool) : SimulationState =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            DroneOperatorId = if withDrone then "soldier-1" else ""
            PatrolGoal = PatrolGoalKind.WaypointPatrol
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 4.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -24.0f; Waypoints = Array.empty } |] }
    Interop.CreateSlice1Scenario cfg

[<Fact>]
let ``Kneeling_persists_across_MoveTo_ReviveAlly_Extract_and_AttackTarget_at_crouch_walk_speed`` () =
    let initial = createStanceScenario true

    // Compare 1 tick of MoveTo while Standing vs Kneeling under identical Hp & CarryingBergen
    let standMoveStep =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -10.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2StandBefore = initial.Soldiers |> Map.find (ActorId "soldier-2")
    let s2StandAfter = standMoveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let standDisplacement = Vec3.distance s2StandBefore.Position s2StandAfter.Position

    let kneelThenMoveStep =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling)
               PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -10.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2KneelAfter = kneelThenMoveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let kneelDisplacement = Vec3.distance s2StandBefore.Position s2KneelAfter.Position

    Assert.Equal(SoldierStance.Kneeling, s2KneelAfter.Stance)
    Assert.Equal(OrderKind.MoveTo, s2KneelAfter.OrderKind)
    Assert.False(s2KneelAfter.IsSprinting)
    Assert.Equal(0.65f, kneelDisplacement / standDisplacement, 3)

    // Kneeling persists across idle ticks
    let idleStep = Interop.Step kneelThenMoveStep.State 0.25f Array.empty (SensorSnapshotDto(Array.empty))
    let s2Idle = idleStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Kneeling, s2Idle.Stance)

    // Kneeling persists across AttackTarget movement
    let attackStep =
        Interop.Step
            idleStep.State
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2Attack = attackStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.AttackTarget, s2Attack.OrderKind)
    Assert.Equal(SoldierStance.Kneeling, s2Attack.Stance)

    // Kneeling persists across ReviveAlly movement toward a downed ally
    let baseWithDownedAlly =
        let downedSoldier =
            { (attackStep.State.Soldiers |> Map.find (ActorId "soldier-1")) with Hp = 0 }
        { attackStep.State with
            Soldiers = Map.add (ActorId "soldier-1") downedSoldier attackStep.State.Soldiers }
    let reviveStep =
        Interop.Step
            baseWithDownedAlly
            0.25f
            [| PlayerCommandDto.Revive("soldier-2", "soldier-1") |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create -1.0f 0.0f 0.0f } |]))
    let s2Revive = reviveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.ReviveAlly, s2Revive.OrderKind)
    Assert.Equal(SoldierStance.Kneeling, s2Revive.Stance)

    // Kneeling persists across CacheBergens, whereas Extract and ExtractSquad stand up and sprint (ISS-8)
    let cacheAndExtractState =
        let aliveS1 =
            { (reviveStep.State.Soldiers |> Map.find (ActorId "soldier-1")) with Hp = 100 }
        let routedPatrol =
            reviveStep.State.Patrol
            |> Map.map (fun _ p -> { p with Hp = 0 })
        { reviveStep.State with
            Soldiers = Map.add (ActorId "soldier-1") aliveS1 reviveStep.State.Soldiers
            Patrol = routedPatrol }
    let cacheStep =
        Interop.Step
            cacheAndExtractState
            0.1f
            [| PlayerCommandDto.CacheBergens("soldier-2") |]
            (SensorSnapshotDto(Array.empty))
    let s2Cached = cacheStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Kneeling, s2Cached.Stance)

    let extractState = { cacheStep.State with BergenCache = CachedAt(Vec3.create 0.0f 0.0f 20.0f) }

    let extractStep =
        Interop.Step
            extractState
            0.25f
            [| PlayerCommandDto.Extract("soldier-2") |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f } |]))
    let s2Extract = extractStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.Extract, s2Extract.OrderKind)
    Assert.Equal(SoldierStance.Standing, s2Extract.Stance)
    Assert.True(s2Extract.IsSprinting)

    let extractSquadStep =
        Interop.Step
            extractState
            0.25f
            [| PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f } |]))
    let s2SquadExtract = extractSquadStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.Extract, s2SquadExtract.OrderKind)
    Assert.Equal(SoldierStance.Standing, s2SquadExtract.Stance)
    Assert.True(s2SquadExtract.IsSprinting)

[<Fact>]
let ``SetSprint_stands_kneeling_soldier_up_and_SetStance_Kneeling_clears_sprint_without_cancelling_MoveTo`` () =
    let initial = createStanceScenario true

    // While sprinting on a MoveTo order, SetStance(Kneeling) clears IsSprinting and preserves MoveTo
    let sprintingMoveStep =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -15.0f)
               PlayerCommandDto.SetSprint("soldier-2", true) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2Sprinting = sprintingMoveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.True(s2Sprinting.IsSprinting)
    Assert.Equal(SoldierStance.Standing, s2Sprinting.Stance)

    // PreviewCommands while paused immediately reflects SetStance(Kneeling) without losing MoveTo
    let previewWhilePaused =
        Interop.PreviewCommands
            sprintingMoveStep.State
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling) |]
    let s2Preview = previewWhilePaused.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Kneeling, s2Preview.Stance)
    Assert.Equal(OrderKind.MoveTo, s2Preview.OrderKind)
    Assert.False(s2Preview.IsSprinting)

    let kneelWhileMovingStep =
        Interop.Step
            sprintingMoveStep.State
            0.25f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2CrouchWalking = kneelWhileMovingStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Kneeling, s2CrouchWalking.Stance)
    Assert.Equal(OrderKind.MoveTo, s2CrouchWalking.OrderKind)
    Assert.False(s2CrouchWalking.IsSprinting)

    // Pressing sprint while crouch-walking stands the soldier up and engages sprint on the active MoveTo
    let sprintFromKneelStep =
        Interop.Step
            kneelWhileMovingStep.State
            0.25f
            [| PlayerCommandDto.SetSprint("soldier-2", true) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2StandSprint = sprintFromKneelStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Standing, s2StandSprint.Stance)
    Assert.Equal(OrderKind.MoveTo, s2StandSprint.OrderKind)
    Assert.True(s2StandSprint.IsSprinting)

    // PilotDrone still locks soldier-1 Kneeling; manual SetStance(Standing) is rejected until GroundDrone
    let pilotStep =
        Interop.Step
            sprintFromKneelStep.State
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
