module StayBehind.Core.Tests.ReadinessSprintTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Food_and_hydration_decay_reduces_MaxStamina_and_clamps_current_stamina`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -2.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 2.0f 0.0f 0.0f }
                   { Id = "soldier-3"; Position = Vec3.create 4.0f 0.0f 0.0f } |]
            Patrol = Array.empty }

    let seeded = Interop.CreateSurvivalScenario config
    let defaultSnapshot = Interop.ToSnapshot seeded
    let s1Default = defaultSnapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(1.0f, s1Default.Food, 4)
    Assert.Equal(1.0f, s1Default.Hydration, 4)
    Assert.Equal(1.0f, s1Default.Warmth, 4)
    Assert.Equal(1.0f, s1Default.Dryness, 4)
    Assert.Equal(100.0f, s1Default.MaxStamina, 4)
    Assert.Equal(100.0f, s1Default.Stamina, 4)
    Assert.Equal(1.0f, s1Default.AccuracyMultiplier, 4)
    Assert.False(s1Default.IsSprinting)

    let customSoldiers =
        seeded.Soldiers
        |> Map.map (fun (ActorId id) s ->
            match id with
            | "soldier-1" ->
                { s with
                    Readiness = { Food = 0.8f; Hydration = 0.8f; Warmth = 1.0f; Dryness = 1.0f }
                    Stamina = 80.0f }
            | "soldier-2" ->
                { s with
                    Readiness = { Food = 0.4f; Hydration = 0.2f; Warmth = 1.0f; Dryness = 1.0f }
                    Stamina = 90.0f }
            | "soldier-3" ->
                { s with
                    Readiness = { Food = 0.0f; Hydration = 0.0f; Warmth = 0.0f; Dryness = 0.0f }
                    Stamina = 25.0f }
            | _ -> s)

    let state0 = { seeded with Soldiers = customSoldiers }
    let sensors = SensorSnapshotDto(Array.empty)

    let step1 = Interop.Step state0 2.0f Array.empty sensors
    let s1Step1 = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Step1 = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3Step1 = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")

    Assert.True(s1Step1.Food < 0.8f && s1Step1.Food > 0.0f, $"Expected monotonic Food decay, got {s1Step1.Food}")
    Assert.True(s1Step1.Hydration < 0.8f && s1Step1.Hydration > 0.0f, $"Expected monotonic Hydration decay, got {s1Step1.Hydration}")
    Assert.Equal((s1Step1.Food + s1Step1.Hydration) * 50.0f, s1Step1.MaxStamina, 4)
    Assert.True(s1Step1.MaxStamina < 80.0f, $"Expected MaxStamina < 80.0f, got {s1Step1.MaxStamina}")
    Assert.True(s1Step1.Stamina <= s1Step1.MaxStamina && s1Step1.Stamina >= 0.0f)

    Assert.Equal((s2Step1.Food + s2Step1.Hydration) * 50.0f, s2Step1.MaxStamina, 4)
    Assert.True(s2Step1.MaxStamina < s1Step1.MaxStamina)
    Assert.True(s2Step1.Stamina <= s2Step1.MaxStamina, $"Expected Stamina clamped <= MaxStamina ({s2Step1.MaxStamina}), got {s2Step1.Stamina}")

    Assert.Equal(0.0f, s3Step1.Food, 4)
    Assert.Equal(0.0f, s3Step1.Hydration, 4)
    Assert.Equal(0.0f, s3Step1.MaxStamina, 4)
    Assert.Equal(0.0f, s3Step1.Stamina, 4)

    let mutable state = step1.State
    for _ in 1..10 do
        let res = Interop.Step state 2.0f Array.empty sensors
        state <- res.State

    let s1End = (Interop.ToSnapshot state).Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s3End = (Interop.ToSnapshot state).Soldiers |> Array.find (fun s -> s.Id = "soldier-3")
    Assert.True(s1End.Food < s1Step1.Food)
    Assert.True(s1End.Hydration < s1Step1.Hydration)
    Assert.True(s1End.MaxStamina < s1Step1.MaxStamina)
    Assert.Equal(100, s1End.Hp)
    Assert.Equal(100, s3End.Hp)

[<Fact>]
let ``Sprinting_boosts_move_speed_drains_stamina_to_zero_and_regenerates_when_stopped`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -2.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 2.0f 0.0f 0.0f } |]
            Patrol = Array.empty }

    let initial = Interop.CreateSurvivalScenario config
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f } |])

    let startCommands =
        [| PlayerCommandDto.Move("soldier-1", Vec3.create -2.0f 0.0f 100.0f)
           PlayerCommandDto.Move("soldier-2", Vec3.create 2.0f 0.0f 100.0f)
           PlayerCommandDto.SetSprint("soldier-1", true) |]

    let step1 = Interop.Step initial 1.0f startCommands sensors
    let s1Tick1 = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2Tick1 = step1.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")

    Assert.True(s1Tick1.IsSprinting, "Expected soldier-1 to be sprinting")
    Assert.False(s2Tick1.IsSprinting, "Expected soldier-2 not to be sprinting")
    Assert.True(
        s1Tick1.Position.Z > s2Tick1.Position.Z,
        $"Expected sprinting soldier Z ({s1Tick1.Position.Z}) > walking soldier Z ({s2Tick1.Position.Z})")
    Assert.Equal(4.0f, s2Tick1.Position.Z, 4)
    Assert.True(
        s1Tick1.Stamina < s1Tick1.MaxStamina,
        $"Expected sprint to drain stamina ({s1Tick1.Stamina}) below MaxStamina ({s1Tick1.MaxStamina})")

    // Continue stepping until soldier-1 exhausts stamina
    let mutable state = step1.State
    let mutable exhausted = false
    for _ in 1..20 do
        if not exhausted then
            let res = Interop.Step state 0.5f Array.empty sensors
            state <- res.State
            let s1 = res.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
            if s1.Stamina <= 0.0f then
                exhausted <- true
                Assert.Equal(0.0f, s1.Stamina, 4)
                Assert.False(s1.IsSprinting, "Expected sprint to auto-clear when stamina hits 0")

    Assert.True(exhausted, "Expected soldier-1 stamina to drain to 0 within 20 ticks")

    // Re-enabling sprint at 0 stamina must fail and walking must regenerate stamina up to MaxStamina
    let postExhaustStep =
        Interop.Step state 1.0f [| PlayerCommandDto.SetSprint("soldier-1", true) |] sensors
    let s1PostExhaust = postExhaustStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.False(s1PostExhaust.IsSprinting)
    Assert.True(s1PostExhaust.Stamina > 0.0f && s1PostExhaust.Stamina <= s1PostExhaust.MaxStamina)

    // Reaching MoveTo destination (Hold) clears IsSprinting and regenerates stamina up to decayed MaxStamina
    let nearDestCommands =
        [| PlayerCommandDto.Move("soldier-2", Vec3.create 2.0f 0.0f (s2Tick1.Position.Z + 1.0f))
           PlayerCommandDto.SetSprint("soldier-2", true) |]
    let arriveStep = Interop.Step step1.State 1.0f nearDestCommands sensors
    let s2Arrived = arriveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.Hold, s2Arrived.OrderKind)
    Assert.False(s2Arrived.IsSprinting)

    let mutable regenState = postExhaustStep.State
    for _ in 1..25 do
        let res = Interop.Step regenState 1.0f Array.empty (SensorSnapshotDto(Array.empty))
        regenState <- res.State

    let s1Regened = (Interop.ToSnapshot regenState).Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(s1Regened.MaxStamina, s1Regened.Stamina, 3)
    Assert.True(s1Regened.MaxStamina < 100.0f)

[<Fact>]
let ``Warmth_and_dryness_scale_soldier_hit_probability_without_hp_loss`` () =
    let warmDryReadiness : ReadinessState = { Food = 1.0f; Hydration = 1.0f; Warmth = 1.0f; Dryness = 1.0f }
    let coldWetReadiness : ReadinessState = { Food = 1.0f; Hydration = 1.0f; Warmth = 0.0f; Dryness = 0.0f }

    let warmMult = Readiness.accuracyMultiplier warmDryReadiness
    let coldMult = Readiness.accuracyMultiplier coldWetReadiness
    Assert.Equal(1.0f, warmMult, 4)
    Assert.True(coldMult < warmMult, $"Expected cold/wet accuracy multiplier ({coldMult}) < warm/dry ({warmMult})")

    let baseProb = Combat.hitProbability 10.0f 22.0f CoverGrade.None
    let warmProb = Combat.hitProbabilityWithAccuracy 10.0f 22.0f CoverGrade.None warmMult
    let coldProb = Combat.hitProbabilityWithAccuracy 10.0f 22.0f CoverGrade.None coldMult
    Assert.Equal(baseProb, warmProb, 4)
    Assert.True(coldProb < warmProb, $"Expected cold hit prob ({coldProb}) < warm hit prob ({warmProb})")

    let runBurst (warmth: float32) (dryness: float32) =
        let baseConfig = Interop.DefaultSurvivalConfig()
        let config : SurvivalScenarioConfigDto =
            { baseConfig with
                WeaponRange = 22.0f
                WeaponCooldownSeconds = 0.5f
                WeaponDamage = 1
                Seed = 2026u
                StartCarryingBergens = false
                Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 10.0f } |]
                Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f 0.0f; Waypoints = Array.empty } |] }

        let seeded = Interop.CreateSurvivalScenario config
        let mutable state =
            { seeded with
                Soldiers =
                    seeded.Soldiers
                    |> Map.map (fun _ s ->
                        { s with
                            Readiness =
                                { Food = 1.0f
                                  Hydration = 1.0f
                                  Warmth = warmth
                                  Dryness = dryness } }) }

        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"
                     TargetId = "patrol-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 10.0f } |],
                Array.empty)

        let mutable hits = 0
        let mutable shots = 0
        for _ in 1..40 do
            let res = Interop.Step state 0.5f Array.empty sensors
            state <- res.State
            for ev in res.Events do
                if ev.Kind = SimEventKind.ShotFired && ev.ActorId = "soldier-1" then
                    shots <- shots + 1
                    if ev.Hit then
                        hits <- hits + 1

        let soldierSnap = (Interop.ToSnapshot state).Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        shots, hits, soldierSnap

    let warmShots, warmHits, warmSnap = runBurst 1.0f 1.0f
    let coldShots, coldHits, coldSnap = runBurst 0.0f 0.0f

    Assert.Equal(40, warmShots)
    Assert.Equal(40, coldShots)
    Assert.Equal(1.0f, warmSnap.AccuracyMultiplier, 4)
    Assert.True(coldSnap.AccuracyMultiplier < warmSnap.AccuracyMultiplier)
    Assert.True(coldHits < warmHits, $"Expected cold/wet hits ({coldHits}) < warm/dry hits ({warmHits})")
    Assert.Equal(100, coldSnap.Hp)
    Assert.Equal(100, warmSnap.Hp)
