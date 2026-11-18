module StayBehind.Core.Tests.WoundsAndRevivalTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Soldier_move_speed_scales_linearly_with_hp_ratio`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 0.0f }
                   { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 0.0f }
                   { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 0.0f } |]
            Patrol = Array.empty }

    let seeded = Interop.CreateSurvivalScenario config
    let woundedSoldiers =
        seeded.Soldiers
        |> Map.map (fun (ActorId id) s ->
            match id with
            | "soldier-1" -> { s with Hp = 100 }
            | "soldier-2" -> { s with Hp = 50 }
            | "soldier-3" -> { s with Hp = 25 }
            | "soldier-4" -> { s with Hp = 0 }
            | _ -> s)
    let state = { seeded with Soldiers = woundedSoldiers }

    let initialSnapshot = Interop.ToSnapshot state
    let s1Init = initialSnapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Init = initialSnapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3Init = initialSnapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    let s4Init = initialSnapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")

    Assert.Equal(1.0f, s1Init.HpRatio, 4)
    Assert.Equal(0.5f, s2Init.HpRatio, 4)
    Assert.Equal(0.25f, s3Init.HpRatio, 4)
    Assert.Equal(0.0f, s4Init.HpRatio, 4)
    Assert.Equal(100, s1Init.RevivedCap)
    Assert.Equal(100, s2Init.RevivedCap)
    Assert.Equal(100, s3Init.RevivedCap)

    let commands =
        [| PlayerCommandDto.Move("soldier-1", Vec3.create -6.0f 0.0f 20.0f)
           PlayerCommandDto.Move("soldier-2", Vec3.create -2.0f 0.0f 20.0f)
           PlayerCommandDto.Move("soldier-3", Vec3.create 2.0f 0.0f 20.0f)
           PlayerCommandDto.Move("soldier-4", Vec3.create 6.0f 0.0f 20.0f) |]

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-3"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-4"; Steer = Vec3.create 0.0f 0.0f 1.0f } |])

    let dt = 1.0f
    let step = Interop.Step state dt commands sensors

    let s1After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    let s4After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")

    Assert.Equal(4.0f, s1After.Position.Z, 4)
    Assert.Equal(2.0f, s2After.Position.Z, 4)
    Assert.Equal(1.0f, s3After.Position.Z, 4)
    Assert.Equal(0.0f, s4After.Position.Z, 4)
    Assert.Equal(OrderKind.Hold, s4After.OrderKind)

[<Fact>]
let ``ReviveAlly_navigates_to_downed_teammate_consumes_kit_and_caps_hp_at_twenty_five`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            FirstAidKits = 2
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 5.0f 0.0f 0.0f } |]
            Patrol = Array.empty }

    let seeded = Interop.CreateSurvivalScenario config
    let state =
        { seeded with
            Soldiers =
                seeded.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 })) }

    Assert.Equal(2, (Interop.ToSnapshot state).FirstAidKits)

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |])

    let step1 =
        Interop.Step
            state
            0.5f
            [| PlayerCommandDto.Revive("soldier-1", "soldier-2") |]
            sensors

    let s1Mid = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Mid = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(2.0f, s1Mid.Position.X, 4)
    Assert.Equal(OrderKind.ReviveAlly, s1Mid.OrderKind)
    Assert.Equal("soldier-2", s1Mid.ReviveTargetId)
    Assert.Equal(0, s2Mid.Hp)
    Assert.Equal(2, step1.Snapshot.FirstAidKits)
    Assert.Empty(step1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.AllyRevived))

    let step2 = Interop.Step step1.State 0.5f Array.empty sensors

    let s1After = step2.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2After = step2.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.True(s1After.Position.X >= 3.5f, $"Expected rescuer near casualty, X={s1After.Position.X}")
    Assert.Equal(OrderKind.Hold, s1After.OrderKind)
    Assert.Equal(25, s2After.Hp)
    Assert.Equal(25, s2After.RevivedCap)
    Assert.Equal(0.25f, s2After.HpRatio, 4)
    Assert.Equal(OrderKind.Hold, s2After.OrderKind)
    Assert.Equal(1, step2.Snapshot.FirstAidKits)

    let reviveEvents =
        step2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.AllyRevived)
    let ev = Assert.Single(reviveEvents)
    Assert.Equal("soldier-1", ev.ActorId)
    Assert.Equal("soldier-2", ev.TargetId)
    Assert.Equal(25, ev.RemainingHp)

    let limpStep =
        Interop.Step
            step2.State
            1.0f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 5.0f 0.0f 10.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f } |]))
    let s2Limped = limpStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(1.0f, s2Limped.Position.Z, 4)

[<Fact>]
let ``ReviveAlly_is_rejected_without_kits_or_on_invalid_targets_and_enforces_RevivedCap`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let zeroKitConfig : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            FirstAidKits = 0
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 0.5f 0.0f 0.0f }
                   { Id = "soldier-3"; Position = Vec3.create 1.0f 0.0f 0.0f } |]
            Patrol = Array.empty }

    let seededZero = Interop.CreateSurvivalScenario zeroKitConfig
    let zeroKitState =
        { seededZero with
            Soldiers =
                seededZero.Soldiers
                |> Map.map (fun (ActorId id) s ->
                    match id with
                    | "soldier-2" -> { s with Hp = 0 }
                    | "soldier-3" -> { s with Hp = 50 }
                    | _ -> s) }

    let zeroKitStep =
        Interop.Step
            zeroKitState
            0.5f
            [| PlayerCommandDto.Revive("soldier-1", "soldier-2") |]
            (SensorSnapshotDto(Array.empty))

    let s1Zero = zeroKitStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Zero = zeroKitStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(0, zeroKitStep.Snapshot.FirstAidKits)
    Assert.Equal(0, s2Zero.Hp)
    Assert.Equal(OrderKind.Hold, s1Zero.OrderKind)
    Assert.Empty(zeroKitStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.AllyRevived))

    let withKitConfig : SurvivalScenarioConfigDto = { zeroKitConfig with FirstAidKits = 2 }
    let seededWithKit = Interop.CreateSurvivalScenario withKitConfig
    let invalidTargetState =
        { seededWithKit with
            Soldiers =
                seededWithKit.Soldiers
                |> Map.map (fun (ActorId id) s ->
                    match id with
                    | "soldier-2" -> { s with Hp = 0 }
                    | "soldier-3" -> { s with Hp = 50 }
                    | _ -> s) }

    let invalidStep =
        Interop.Step
            invalidTargetState
            0.5f
            [| PlayerCommandDto.Revive("soldier-1", "soldier-3")
               PlayerCommandDto.Revive("soldier-1", "soldier-1")
               PlayerCommandDto.Revive("soldier-2", "soldier-2")
               PlayerCommandDto.Revive("soldier-2", "soldier-3") |]
            (SensorSnapshotDto(Array.empty))

    let s1Invalid = invalidStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Invalid = invalidStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3Invalid = invalidStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    Assert.Equal(2, invalidStep.Snapshot.FirstAidKits)
    Assert.Equal(50, s3Invalid.Hp)
    Assert.Equal(0, s2Invalid.Hp)
    Assert.Equal(OrderKind.Hold, s1Invalid.OrderKind)
    Assert.Equal(OrderKind.Hold, s2Invalid.OrderKind)
    Assert.Empty(invalidStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.AllyRevived))

    // RevivedCap = 25 ceiling on healing and subsequent revivals
    Assert.Equal(25, Combat.applyHealing 25 25 75)
    Assert.Equal(25, Combat.applyHealing 10 25 50)

    let reviveStep =
        Interop.Step
            invalidTargetState
            0.5f
            [| PlayerCommandDto.Revive("soldier-1", "soldier-2") |]
            (SensorSnapshotDto(Array.empty))
    let s2Revived = reviveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(25, s2Revived.Hp)
    Assert.Equal(25, s2Revived.RevivedCap)
    Assert.Equal(1, reviveStep.Snapshot.FirstAidKits)

    let downedAgainState =
        { reviveStep.State with
            Soldiers =
                reviveStep.State.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 0 })) }
    let secondReviveStep =
        Interop.Step
            downedAgainState
            0.5f
            [| PlayerCommandDto.Revive("soldier-1", "soldier-2") |]
            (SensorSnapshotDto(Array.empty))
    let s2Second = secondReviveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(25, s2Second.Hp)
    Assert.Equal(25, s2Second.RevivedCap)
    Assert.Equal(0, secondReviveStep.Snapshot.FirstAidKits)

[<Fact>]
let ``ISS_13_injured_soldier_move_speed_floors_at_twenty_five_percent_of_max_speed`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 0.0f }
                   { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 0.0f }
                   { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 0.0f } |]
            Patrol = Array.empty }

    let seeded = Interop.CreateSurvivalScenario config
    let woundedSoldiers =
        seeded.Soldiers
        |> Map.map (fun (ActorId id) s ->
            match id with
            | "soldier-1" -> { s with Hp = 100 }
            | "soldier-2" -> { s with Hp = 10 }
            | "soldier-3" -> { s with Hp = 1 }
            | "soldier-4" -> { s with Hp = 0 }
            | _ -> s)
    let state = { seeded with Soldiers = woundedSoldiers }

    let initialSnapshot = Interop.ToSnapshot state
    let s2Init = initialSnapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3Init = initialSnapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    Assert.Equal(0.10f, s2Init.HpRatio, 4)
    Assert.Equal(0.01f, s3Init.HpRatio, 4)

    let commands =
        [| PlayerCommandDto.Move("soldier-1", Vec3.create -6.0f 0.0f 20.0f)
           PlayerCommandDto.Move("soldier-2", Vec3.create -2.0f 0.0f 20.0f)
           PlayerCommandDto.Move("soldier-3", Vec3.create 2.0f 0.0f 20.0f)
           PlayerCommandDto.Move("soldier-4", Vec3.create 6.0f 0.0f 20.0f) |]

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-3"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-4"; Steer = Vec3.create 0.0f 0.0f 1.0f } |])

    let step = Interop.Step state 1.0f commands sensors
    let s1After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    let s4After = step.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-4")

    Assert.Equal(4.0f, s1After.Position.Z, 4)
    Assert.Equal(1.0f, s2After.Position.Z, 4)
    Assert.Equal(1.0f, s3After.Position.Z, 4)
    Assert.Equal(0.0f, s4After.Position.Z, 4)
    Assert.Equal(OrderKind.Hold, s4After.OrderKind)
