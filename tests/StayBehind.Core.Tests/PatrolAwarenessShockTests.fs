module StayBehind.Core.Tests.PatrolAwarenessShockTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then
            failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then
            dir.FullName
        else
            walk dir.Parent

    walk (DirectoryInfo(AppContext.BaseDirectory))

let private createBivouacTestScenario
    (soldiers: SoldierSpawnDto[])
    (patrol: PatrolAiSpawnDto[])
    (roe: SquadRoe)
    (seed: uint32)
    : SimulationState =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            DroneOperatorId = ""
            InitialRoe = roe
            PatrolGoal = PatrolGoalKind.Bivouac
            HasCampfire = true
            WaypointDwellSeconds = 2.5f
            WeaponDamage = 35
            PatrolWeaponDamage = 10
            PatrolHp = 60
            WeaponCooldownSeconds = 1.0f
            SoldierWeaponCooldownSeconds = 0.5f
            Seed = seed
            Soldiers = soldiers
            Patrol = patrol }
    Interop.CreateSlice1Scenario cfg

[<Fact>]
let ``Directional_vision_cones_detect_in_narrow_forward_arc_reduced_peripheral_and_1_5m_rear_proximity`` () =
    // Patrol at origin facing North (0, 0, -1) via waypoint (0, 0, -10)
    let patrolSpawn =
        [| { Id = "patrol-4"
             Position = Vec3.create 0.0f 0.0f 0.0f
             Waypoints = [| Vec3.create 0.0f 0.0f -10.0f; Vec3.create 0.0f 0.0f 0.0f |] } |]
    let facingNorth = Vec3.create 0.0f 0.0f -1.0f
    let origin = Vec3.create 0.0f 0.0f 0.0f

    // Pure cone classification checks across Forward (0-45 deg, cos >= 0.70), Peripheral (46-75 deg, 0.25 <= cos < 0.70 at 0.55x),
    // RearClose (<= 1.5m), and Blind (>= 76 deg at > 1.5m, including 90 deg abeam at 12m and directly behind at 2.0m).
    let band45, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 10.0f 0.0f -10.0f) 14.14f 28.0f
    let band46, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 7.193f 0.0f -6.947f) 10.0f 28.0f
    let band60In, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 10.392f 0.0f -6.0f) 12.0f 28.0f
    let band60Out, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 15.588f 0.0f -9.0f) 18.0f 28.0f
    let band75In, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 9.659f 0.0f -2.588f) 10.0f 28.0f
    let band76Blind, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 9.703f 0.0f -2.419f) 10.0f 28.0f
    let band90Abeam, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 12.0f 0.0f 0.0f) 12.0f 28.0f
    let bandRear2m, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 0.0f 0.0f 2.0f) 2.0f 28.0f
    let bandRearClose, _ = Ai.classifyVisionCone origin facingNorth (Vec3.create 0.0f 0.0f 1.5f) 1.5f 28.0f

    Assert.Equal(VisionConeBand.Forward, band45)
    Assert.Equal(VisionConeBand.Peripheral, band46)
    Assert.Equal(VisionConeBand.Peripheral, band60In)
    Assert.Equal(VisionConeBand.Blind, band60Out)
    Assert.Equal(VisionConeBand.Peripheral, band75In)
    Assert.Equal(VisionConeBand.Blind, band76Blind)
    Assert.Equal(VisionConeBand.Blind, band90Abeam)
    Assert.Equal(VisionConeBand.Blind, bandRear2m)
    Assert.Equal(VisionConeBand.RearClose, bandRearClose)
    Assert.Equal(0.0f, Ai.awarenessGainRatePerSecond VisionConeBand.Blind 12.0f SoldierStance.Standing, 4)

    // 1. Rear blind arc at > 1.5m (2.0m directly behind) AND 90 deg abeam at 12.0m: stays Awareness = 0.0, Patrolling
    for label, pos, dist in [ "rear-2m", Vec3.create 0.0f 0.0f 2.0f, 2.0f; "abeam-90deg-12m", Vec3.create 12.0f 0.0f 0.0f, 12.0f ] do
        let blindState0 =
            createBivouacTestScenario
                [| { Id = "soldier-1"; Position = pos } |]
                patrolSpawn
                SquadRoe.WeaponsHold
                101u
        let blindSensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "patrol-4"
                     TargetId = "soldier-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = dist } |])
        let mutable blindState = blindState0
        for _ in 1 .. 10 do
            let res = Interop.Step blindState 0.25f Array.empty blindSensors
            blindState <- res.State
            let p4 = res.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
            Assert.True(abs p4.Awareness < 1e-4f, $"{label}: expected Awareness = 0.0, got {p4.Awareness}")
            Assert.Equal(PatrolPostureKind.Patrolling, p4.Posture)

    // 2. Rear close-proximity at <= 1.5m (1.4m behind): detected!
    let rearCloseState0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 1.4f } |]
            patrolSpawn
            SquadRoe.WeaponsHold
            102u
    let rearCloseSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 1.4f } |])
    let rearCloseStep = Interop.Step rearCloseState0 0.5f Array.empty rearCloseSensors
    let p4Close = rearCloseStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    Assert.True(p4Close.Awareness > 0.0f, $"Expected close-proximity <= 1.5m detection, got Awareness={p4Close.Awareness}")

    // 3. Peripheral cone (0.25 <= cosAngle < 0.70, here 60 deg off-axis: cos = 0.50, sin = 0.866):
    // MaxSightRange = 28m -> 0.55x = 15.4m.
    // At 18.0m (> 15.4m): unseen (Awareness = 0.0)
    let periphOutState0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 15.588f 0.0f -9.0f } |]
            patrolSpawn
            SquadRoe.WeaponsHold
            103u
    let periphOutSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 18.0f } |])
    let periphOutStep = Interop.Step periphOutState0 0.5f Array.empty periphOutSensors
    let p4PeriphOut = periphOutStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    Assert.Equal(0.0f, p4PeriphOut.Awareness, 4)

    // At 12.0m in peripheral cone (60 deg) vs 12.0m in primary forward cone: peripheral builds awareness slower
    let periphInState0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 10.392f 0.0f -6.0f } |]
            patrolSpawn
            SquadRoe.WeaponsHold
            104u
    let periphInSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f } |])
    let periphInStep = Interop.Step periphInState0 0.2f Array.empty periphInSensors
    let p4PeriphIn = periphInStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")

    let forwardState0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f -12.0f } |]
            patrolSpawn
            SquadRoe.WeaponsHold
            105u
    let forwardSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 12.0f } |])
    let forwardStep = Interop.Step forwardState0 0.2f Array.empty forwardSensors
    let p4Forward = forwardStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")

    Assert.True(p4PeriphIn.Awareness > 0.0f, "Expected soldier inside peripheral 0.55x range to build awareness")
    Assert.True(
        p4Forward.Awareness > p4PeriphIn.Awareness,
        $"Expected forward awareness ({p4Forward.Awareness}) > peripheral awareness ({p4PeriphIn.Awareness}) at equal 12m range")

[<Fact>]
let ``Slower_awareness_buildup_gives_prone_multi_second_concealment_and_dawn_scales_range_only`` () =
    let patrolSpawn =
        [| { Id = "patrol-1"
             Position = Vec3.create 0.0f 0.0f 0.0f
             Waypoints = [| Vec3.create 0.0f 0.0f -10.0f; Vec3.create 0.0f 0.0f 0.0f |] } |]

    // 1. Standing close-range contact (3.0m Forward) takes >= 0.35s (no 0.03s instant snap)
    let closeStand0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f -3.0f } |]
            patrolSpawn
            SquadRoe.WeaponsHold
            111u
    let closeSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 3.0f } |])
    let after025s = Interop.Step closeStand0 0.25f Array.empty closeSensors
    let p1After025 = after025s.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1After025.Awareness > 0.0f && p1After025.Awareness < 1.0f, $"Expected standing 3m at 0.25s < 1.0, got {p1After025.Awareness}")

    // 2. Prone soldier at 5.0m Forward (<= 7.0m prone range) takes >= 3.5s continuous LOS to reach Awareness = 1.0
    let prone0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f -5.0f } |]
            patrolSpawn
            SquadRoe.WeaponsHold
            112u
    let proneState0 =
        { prone0 with
            Soldiers =
                prone0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Stance = SoldierStance.Prone })) }
    let proneSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 5.0f } |])
    let mutable proneState = proneState0
    let mutable elapsed = 0.0f
    let mutable alertedAt : float32 option = None
    for _ in 1 .. 60 do
        if alertedAt.IsNone then
            let stepRes = Interop.Step proneState 0.25f Array.empty proneSensors
            elapsed <- elapsed + 0.25f
            proneState <- stepRes.State
            let p1 = stepRes.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
            if p1.Awareness >= 1.0f then
                alertedAt <- Some elapsed
    match alertedAt with
    | Some t -> Assert.True(t >= 3.5f, $"Expected prone 5m detection time >= 3.5s, got {t}s")
    | None -> Assert.Fail("Expected prone 5m continuous forward LOS to eventually alert within 15s")

    // 3. Dawn light scales detection range via effectiveSightRangeWithLight while leaving cone thresholds and gain rates identical at equal distance
    let nightSight = Weather.effectiveSightRangeWithLight WeatherCondition.Clear (NightClock.dawnLightLevel 0.0f) 28.0f
    let dawnSight = Weather.effectiveSightRangeWithLight WeatherCondition.Clear (NightClock.dawnLightLevel 510.0f) 28.0f
    Assert.True(dawnSight > nightSight)
    let origin = Vec3.create 0.0f 0.0f 0.0f
    let facingNorth = Vec3.create 0.0f 0.0f -1.0f
    let target12m = Vec3.create 0.0f 0.0f -12.0f
    let bandNight, _ = Ai.classifyVisionCone origin facingNorth target12m 12.0f nightSight
    let bandDawn, _ = Ai.classifyVisionCone origin facingNorth target12m 12.0f dawnSight
    Assert.Equal(bandNight, bandDawn)
    let rateNight = Ai.awarenessGainRatePerSecond bandNight 12.0f SoldierStance.Standing
    let rateDawn = Ai.awarenessGainRatePerSecond bandDawn 12.0f SoldierStance.Standing
    Assert.Equal(rateNight, rateDawn, 6)

[<Fact>]
let ``Phase01_core_and_sensor_files_respect_line_caps_and_zero_Godot_dependency`` () =
    let repoRoot = findRepoRoot ()
    let coreDir = Path.Combine(repoRoot, "src", "StayBehind.Core")
    let aiVisionPath = Path.Combine(coreDir, "AiVision.fs")
    let aiPath = Path.Combine(coreDir, "Ai.fs")
    let sightlinesPath = Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Sensors", "SpatialSensorService.Sightlines.cs")

    Assert.True(File.Exists(aiVisionPath), $"Expected AiVision.fs at {aiVisionPath}")
    Assert.True(File.ReadAllLines(aiVisionPath).Length < 400, "Expected AiVision.fs < 400 lines")
    Assert.True(File.ReadAllLines(aiPath).Length < 400, "Expected Ai.fs < 400 lines")
    Assert.True(File.ReadAllLines(sightlinesPath).Length < 600, "Expected SpatialSensorService.Sightlines.cs < 600 lines")

    for fsFile in Directory.GetFiles(coreDir, "*.fs", SearchOption.AllDirectories) do
        let text = File.ReadAllText(fsFile)
        Assert.DoesNotContain("Godot", text, StringComparison.OrdinalIgnoreCase)

    let fsprojText = File.ReadAllText(Path.Combine(coreDir, "StayBehind.Core.fsproj"))
    Assert.DoesNotContain("Godot", fsprojText, StringComparison.OrdinalIgnoreCase)

[<Fact>]
let ``Gradual_awareness_accumulates_under_exposure_decays_when_hidden_and_alerts_at_threshold`` () =
    // patrol-1 faces South (0,0,1) toward soldier-1 at 18m; patrol-2 is nearby (4m east) facing North (away);
    // patrol-3 is far (20m east) facing North (outside MateAlertRadius).
    let state0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
            [| { Id = "patrol-1"
                 Position = Vec3.create 0.0f 0.0f -18.0f
                 Waypoints = [| Vec3.create 0.0f 0.0f -10.0f; Vec3.create 0.0f 0.0f -18.0f |] }
               { Id = "patrol-2"
                 Position = Vec3.create 4.0f 0.0f -18.0f
                 Waypoints = [| Vec3.create 4.0f 0.0f -26.0f; Vec3.create 4.0f 0.0f -18.0f |] }
               { Id = "patrol-3"
                 Position = Vec3.create 20.0f 0.0f -18.0f
                 Waypoints = [| Vec3.create 20.0f 0.0f -26.0f; Vec3.create 20.0f 0.0f -18.0f |] } |]
            SquadRoe.WeaponsHold
            202u

    let exposedSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 18.0f }
               { ObserverId = "patrol-2"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 18.4f }
               { ObserverId = "patrol-3"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 26.9f } |])

    let hiddenSensors = SensorSnapshotDto(Array.empty, Array.empty)

    // Partial exposure (2 x 0.25s = 0.50s at 18m): awareness rises > 0.0 but < 1.0, no Engaging, no gunfire
    let mut1 = Interop.Step state0 0.25f Array.empty exposedSensors
    let mut2 = Interop.Step mut1.State 0.25f Array.empty exposedSensors
    let p1Partial = mut2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Partial.Awareness > 0.0f && p1Partial.Awareness < 1.0f, $"Expected partial awareness in (0,1), got {p1Partial.Awareness}")
    Assert.Equal(PatrolPostureKind.Patrolling, p1Partial.Posture)
    Assert.Empty(mut2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Break LOS behind cover: awareness decays smoothly back to 0.0 without false engagement
    let mutable decayState = mut2.State
    let decayStep1 = Interop.Step decayState 0.25f Array.empty hiddenSensors
    decayState <- decayStep1.State
    let p1Decaying = decayStep1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Decaying.Awareness < p1Partial.Awareness, "Expected awareness to decay once LOS broke")
    Assert.Equal(PatrolPostureKind.Patrolling, p1Decaying.Posture)

    for _ in 1 .. 10 do
        let res = Interop.Step decayState 0.25f Array.empty hiddenSensors
        decayState <- res.State
        Assert.Empty(res.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    let p1Decayed = (Interop.ToSnapshot decayState).Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(0.0f, p1Decayed.Awareness, 4)

    // Continuous exposure until Awareness >= 1.0: patrol-1 transitions to Engaging, sets KnownThreatPosition, alerts nearby patrol-2 (not distant patrol-3)
    let mutable alertState = decayState
    let mutable alertTicks = 0
    while ((Interop.ToSnapshot alertState).Patrol |> Array.find (fun p -> p.Id = "patrol-1")).Awareness < 1.0f && alertTicks < 20 do
        alertTicks <- alertTicks + 1
        let res = Interop.Step alertState 0.25f Array.empty exposedSensors
        alertState <- res.State

    let alertSnap = Interop.ToSnapshot alertState
    let p1Alert = alertSnap.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2Mate = alertSnap.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    let p3Far = alertSnap.Patrol |> Array.find (fun p -> p.Id = "patrol-3")

    Assert.Equal(1.0f, p1Alert.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Engaging, p1Alert.Posture)
    Assert.True(p1Alert.HasKnownThreat)
    Assert.Equal(0.0f, Vec3.distance p1Alert.KnownThreatPosition (Vec3.create 0.0f 0.0f 0.0f), 4)

    Assert.Equal(1.0f, p2Mate.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Engaging, p2Mate.Posture)
    Assert.True(p2Mate.HasKnownThreat)
    let p2ExpectedFacing = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p2Mate.KnownThreatPosition p2Mate.Position))
    Assert.True(Vec3.dot (Vec3.normalize (Vec3.flattenXZ p2Mate.Facing)) p2ExpectedFacing > 0.95f)

    Assert.Equal(0.0f, p3Far.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Patrolling, p3Far.Posture)

[<Fact>]
let ``Ambush_gunfire_triggers_RNG_staggered_contact_shock_and_turns_patrol_toward_rough_gunshot_origin`` () =
    let runAmbush (seed: uint32) =
        let baseCfg = Interop.DefaultSlice1Config()
        let cfg : Slice1ScenarioConfigDto =
            { baseCfg with
                StartCarryingBergens = false
                DroneOperatorId = ""
                InitialRoe = SquadRoe.WeaponsHold
                PatrolGoal = PatrolGoalKind.Bivouac
                HasCampfire = true
                WeaponDamage = 20
                PatrolWeaponDamage = 5
                PatrolHp = 100
                WeaponCooldownSeconds = 0.4f
                SoldierWeaponCooldownSeconds = 10.0f
                Seed = seed
                Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
                Patrol =
                    [| { Id = "patrol-1"
                         Position = Vec3.create -4.0f 0.0f -12.0f
                         Waypoints = [| Vec3.create -4.0f 0.0f -20.0f; Vec3.create -4.0f 0.0f -12.0f |] }
                       { Id = "patrol-2"
                         Position = Vec3.create 0.0f 0.0f -12.0f
                         Waypoints = [| Vec3.create 0.0f 0.0f -20.0f; Vec3.create 0.0f 0.0f -12.0f |] }
                       { Id = "patrol-3"
                         Position = Vec3.create 4.0f 0.0f -12.0f
                         Waypoints = [| Vec3.create 4.0f 0.0f -20.0f; Vec3.create 4.0f 0.0f -12.0f |] } |] }
        let state0 = Interop.CreateSlice1Scenario cfg
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"
                     TargetId = "patrol-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 12.6f }
                   { ObserverId = "patrol-1"
                     TargetId = "soldier-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 12.6f }
                   { ObserverId = "patrol-2"
                     TargetId = "soldier-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 12.0f }
                   { ObserverId = "patrol-3"
                     TargetId = "soldier-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = 12.6f } |])
        let ambushStep =
            Interop.Step
                state0
                0.1f
                [| PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
                sensors
        ambushStep, sensors

    // Find a deterministic seed where soldier-1's opening shot hits patrol-1 so we verify hit flinch as well
    let hitSeed =
        seq { 1u .. 50u }
        |> Seq.find (fun s ->
            let stepRes, _ = runAmbush s
            stepRes.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ActorDamaged && e.ActorId = "patrol-1"))

    let ambush1, sensors = runAmbush hitSeed
    let ambush1Repeat, _ = runAmbush hitSeed

    Assert.Contains(ambush1.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1")
    Assert.DoesNotContain(ambush1.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId.StartsWith("patrol-"))

    let shooterPos = Vec3.create 0.0f 0.0f 0.0f
    for p in ambush1.Snapshot.Patrol do
        Assert.Equal(1.0f, p.Awareness, 4)
        Assert.Equal(PatrolPostureKind.Engaging, p.Posture)
        Assert.Equal(SoldierStance.Kneeling, p.Stance)
        Assert.True(p.HasKnownThreat)
        Assert.True(p.ShockRemainingSeconds >= 0.6f, $"Expected {p.Id} shock >= 0.6s, got {p.ShockRemainingSeconds}")
        let jitterDist = Vec3.distance shooterPos p.KnownThreatPosition
        Assert.True(jitterDist >= 1.4f && jitterDist <= 4.6f, $"Expected rough gunshot origin near shooter, got {jitterDist}m")
        let expectedFacing = Vec3.normalize (Vec3.flattenXZ (Vec3.sub p.KnownThreatPosition p.Position))
        let dot = Vec3.dot (Vec3.normalize (Vec3.flattenXZ p.Facing)) expectedFacing
        Assert.True(dot > 0.99f, $"Expected {p.Id} Facing turned toward KnownThreatPosition (dot={dot})")

    let p1Shock = (ambush1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")).ShockRemainingSeconds
    let p2Shock = (ambush1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")).ShockRemainingSeconds
    let p3Shock = (ambush1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-3")).ShockRemainingSeconds

    // Hit target receives extra flinch (> 1.05s) and shock timers are staggered across members
    Assert.True(p1Shock >= 1.05f, $"Expected hit patrol-1 shock >= 1.05s, got {p1Shock}")
    Assert.True(abs (p2Shock - p3Shock) > 0.01f, $"Expected staggered RNG shock between patrol-2 ({p2Shock}) and patrol-3 ({p3Shock})")

    // Same seed is 100% deterministic
    for i in 0 .. ambush1.Snapshot.Patrol.Length - 1 do
        Assert.Equal(ambush1.Snapshot.Patrol.[i].ShockRemainingSeconds, ambush1Repeat.Snapshot.Patrol.[i].ShockRemainingSeconds, 5)
        Assert.Equal(ambush1.Snapshot.Patrol.[i].KnownThreatPosition, ambush1Repeat.Snapshot.Patrol.[i].KnownThreatPosition)

    // Step until all 3 patrol members recover individually and return fire only after their own shock hits 0
    let mutable state = ambush1.State
    let firstShotTick = System.Collections.Generic.Dictionary<string, int>()
    let mutable tick = 0
    while firstShotTick.Count < 3 && tick < 40 do
        tick <- tick + 1
        let stepRes = Interop.Step state 0.1f Array.empty sensors
        state <- stepRes.State
        for ev in stepRes.Events do
            if ev.Kind = SimEventKind.ShotFired && ev.ActorId.StartsWith("patrol-") then
                let shooter = stepRes.Snapshot.Patrol |> Array.find (fun p -> p.Id = ev.ActorId)
                Assert.Equal(0.0f, shooter.ShockRemainingSeconds, 4)
                if not (firstShotTick.ContainsKey(ev.ActorId)) then
                    firstShotTick.[ev.ActorId] <- tick
        for p in stepRes.Snapshot.Patrol do
            if p.ShockRemainingSeconds > 0.0f then
                Assert.DoesNotContain(stepRes.Events, fun ev -> ev.Kind = SimEventKind.ShotFired && ev.ActorId = p.Id)

    Assert.Equal(3, firstShotTick.Count)
    Assert.True(
        firstShotTick.["patrol-1"] > Math.Min(firstShotTick.["patrol-2"], firstShotTick.["patrol-3"])
        || firstShotTick.["patrol-2"] <> firstShotTick.["patrol-3"],
        "Expected staggered return fire recovery times across patrol members")

[<Fact>]
let ``SpatialSensorService_and_ActorPresenter_sync_patrol_facing_and_awareness_state`` () =
    // 1. WeaponsTight holds fire while patrol Awareness < 1.0 and Posture = Patrolling (rear blind arc AND partial forward exposure)
    let state0 =
        createBivouacTestScenario
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
            [| { Id = "patrol-1"
                 Position = Vec3.create 0.0f 0.0f -16.0f
                 Waypoints = [| Vec3.create 0.0f 0.0f -24.0f; Vec3.create 0.0f 0.0f -16.0f |] } |]
            SquadRoe.WeaponsTight
            303u

    // Rear blind arc: soldier-1 has clear LOS to patrol-1, patrol-1 has LOS back, but patrol-1 faces North away from soldier-1
    let mutualSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 16.0f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 16.0f } |])

    let rearTick = Interop.Step state0 0.25f Array.empty mutualSensors
    let p1Rear = rearTick.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(0.0f, p1Rear.Awareness, 4)
    Assert.Equal(PatrolPostureKind.Patrolling, p1Rear.Posture)
    Assert.Empty(rearTick.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Partial forward exposure (Awareness > 0.0 and < 1.0): WeaponsTight STILL holds fire!
    let facingSouthPatrol =
        state0.Patrol
        |> Map.change (ActorId "patrol-1") (Option.map (fun p ->
            { p with
                Facing = Vec3.create 0.0f 0.0f 1.0f
                Waypoints = [ Vec3.create 0.0f 0.0f -8.0f; Vec3.create 0.0f 0.0f -16.0f ] }))
    let forwardState0 = { state0 with Patrol = facingSouthPatrol }
    let partialTick = Interop.Step forwardState0 0.25f Array.empty mutualSensors
    let p1Partial = partialTick.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.True(p1Partial.Awareness > 0.0f && p1Partial.Awareness < 1.0f)
    Assert.Equal(PatrolPostureKind.Patrolling, p1Partial.Posture)
    Assert.Empty(partialTick.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Once patrol-1 reaches Awareness = 1.0 (Engaging), WeaponsTight returns fire
    let mutable alertedState = partialTick.State
    let mutable squadFired = false
    let mutable ticks = 0
    while not squadFired && ticks < 20 do
        ticks <- ticks + 1
        let res = Interop.Step alertedState 0.25f Array.empty mutualSensors
        alertedState <- res.State
        if res.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1") then
            squadFired <- true
    Assert.True(squadFired, "Expected WeaponsTight soldier to return fire once patrol reached Awareness = 1.0")

    // Legacy WaypointPatrol remains cone-free and immediately compromised when patrol has sightline
    let legacyCfg : PatrolAiScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.75f
          WeaponDamage = 25
          Seed = 304u
          PatrolRetreatExit = Vec3.create 0.0f 0.0f -26.0f
          Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
          Patrol =
            [| { Id = "patrol-1"
                 Position = Vec3.create 0.0f 0.0f -16.0f
                 Waypoints = [| Vec3.create 0.0f 0.0f -24.0f |] } |] }
    let legacyState = { Interop.CreatePatrolAiScenario legacyCfg with Roe = SquadRoe.WeaponsTight }
    let legacyStep = Interop.Step legacyState 0.25f Array.empty mutualSensors
    Assert.Contains(legacyStep.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1")

    // 2. SpatialSensorService & ActorPresenter C# shell parity via compiled StayBehind.dll
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")
    let sensorText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Sensors", "SpatialSensorService.cs"))
    let presenterText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "ActorPresenter.cs")) + File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "ActorPresenter.RigBindingsAndHealthBars.cs"))

    Assert.Contains("IsPatrolDetectingSoldier", sensorText)
    Assert.Contains("patrol.Awareness", sensorText)
    Assert.Contains("patrol.ShockRemainingSeconds", sensorText)
    Assert.Contains("FormatPatrolStatusSuffix", presenterText)
    Assert.Contains("patrol.ShockRemainingSeconds", presenterText)
    Assert.Contains("patrol.KnownThreatPosition", presenterText)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindAwarenessShockTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)

        let detectMethod = sensorType.GetMethod("IsPatrolDetectingSoldier", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(detectMethod)

        let bivouacSnap = Interop.ToSnapshot state0
        let dummyPatrol =
            { bivouacSnap.Patrol.[0] with
                Position = Vec3.create 0.0f 0.0f 0.0f
                Facing = Vec3.create 0.0f 0.0f -1.0f }
        let sFront = { bivouacSnap.Soldiers.[0] with Position = Vec3.create 0.0f 0.0f -12.0f }
        let sPeriphIn = { bivouacSnap.Soldiers.[0] with Position = Vec3.create 10.392f 0.0f -6.0f }
        let sPeriphOut = { bivouacSnap.Soldiers.[0] with Position = Vec3.create 15.588f 0.0f -9.0f }
        let sAbeam = { bivouacSnap.Soldiers.[0] with Position = Vec3.create 12.0f 0.0f 0.0f }
        let sRearTwoMeters = { bivouacSnap.Soldiers.[0] with Position = Vec3.create 0.0f 0.0f 2.0f }
        let sRearClose = { bivouacSnap.Soldiers.[0] with Position = Vec3.create 0.0f 0.0f 1.4f }

        Assert.True(detectMethod.Invoke(null, [| box bivouacSnap; box dummyPatrol; box sFront; box 12.0f; box 28.0f |]) :?> bool)
        Assert.True(detectMethod.Invoke(null, [| box bivouacSnap; box dummyPatrol; box sPeriphIn; box 12.0f; box 28.0f |]) :?> bool)
        Assert.False(detectMethod.Invoke(null, [| box bivouacSnap; box dummyPatrol; box sPeriphOut; box 18.0f; box 28.0f |]) :?> bool)
        Assert.False(detectMethod.Invoke(null, [| box bivouacSnap; box dummyPatrol; box sAbeam; box 12.0f; box 28.0f |]) :?> bool)
        Assert.False(detectMethod.Invoke(null, [| box bivouacSnap; box dummyPatrol; box sRearTwoMeters; box 2.0f; box 28.0f |]) :?> bool)
        Assert.True(detectMethod.Invoke(null, [| box bivouacSnap; box dummyPatrol; box sRearClose; box 1.4f; box 28.0f |]) :?> bool)

        let formatSuffix = presenterType.GetMethod("FormatPatrolStatusSuffix", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatSuffix)
        let shockedPatrol = { dummyPatrol with Posture = PatrolPostureKind.Engaging; ShockRemainingSeconds = 0.8f }
        let alertedPatrol = { dummyPatrol with Posture = PatrolPostureKind.Patrolling; Awareness = 0.5f }
        let routingPatrol = { dummyPatrol with Posture = PatrolPostureKind.Routing }
        Assert.Equal(" [SHOCKED]", formatSuffix.Invoke(null, [| box shockedPatrol |]) :?> string)
        Assert.Equal(" [50%]", formatSuffix.Invoke(null, [| box alertedPatrol |]) :?> string)
        Assert.Equal(" [ROUTING]", formatSuffix.Invoke(null, [| box routingPatrol |]) :?> string)

        let resolveAnim = presenterType.GetMethod("ResolveTargetAnimState", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveAnim)
        Assert.Equal("cover", resolveAnim.Invoke(null, [| box false; box false; box false; box false; box SoldierStance.Kneeling |]) :?> string)
    finally
        loadCtx.Unload()

