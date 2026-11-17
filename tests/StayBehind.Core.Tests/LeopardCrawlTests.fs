module StayBehind.Core.Tests.LeopardCrawlTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text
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

let private createCrawlScenario (startCarryingBergens: bool) (withDrone: bool) : SimulationState =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = startCarryingBergens
            DroneOperatorId = if withDrone then "soldier-1" else ""
            PatrolGoal = PatrolGoalKind.WaypointPatrol
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 4.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -24.0f; Waypoints = Array.empty } |] }
    Interop.CreateSlice1Scenario cfg

[<Fact>]
let ``Prone_stance_requires_cached_bergen_and_rejects_carrying_bergen_or_drone_piloting`` () =
    let carryingInitial = createCrawlScenario true true

    // While CarryingBergen = true, SetStance(Prone) is rejected and Stance remains unchanged
    let blockedBergenStep =
        Interop.Step
            carryingInitial
            0.1f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Prone) |]
            (SensorSnapshotDto(Array.empty))
    let s2Blocked = blockedBergenStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.True(s2Blocked.CarryingBergen)
    Assert.Equal(SoldierStance.Standing, s2Blocked.Stance)

    // Kneeling while CarryingBergen = true still works and cannot transition to Prone yet
    let kneelThenProneStep =
        Interop.Step
            blockedBergenStep.State
            0.1f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling)
               PlayerCommandDto.SetStance("soldier-2", SoldierStance.Prone) |]
            (SensorSnapshotDto(Array.empty))
    let s2KneelBlocked = kneelThenProneStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Kneeling, s2KneelBlocked.Stance)

    // Once OrderCacheBergens completes, CarryingBergen = false and SetStance(Prone) succeeds (and clears sprint)
    let cacheStep =
        Interop.Step
            kneelThenProneStep.State
            0.1f
            [| PlayerCommandDto.CacheBergens("soldier-2") |]
            (SensorSnapshotDto(Array.empty))

    let sprintBeforeProne =
        Interop.Step
            cacheStep.State
            0.1f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -10.0f)
               PlayerCommandDto.SetSprint("soldier-2", true) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2Sprinting = sprintBeforeProne.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.True(s2Sprinting.IsSprinting)

    let proneStep =
        Interop.Step
            sprintBeforeProne.State
            0.1f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Prone) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2Prone = proneStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.False(s2Prone.CarryingBergen)
    Assert.Equal(SoldierStance.Prone, s2Prone.Stance)
    Assert.False(s2Prone.IsSprinting)

    // Seeded without bergens also permits Prone, except while PilotDrone is active
    let noBergenInitial = createCrawlScenario false true
    let pilotStep =
        Interop.Step
            noBergenInitial
            0.1f
            [| PlayerCommandDto.PilotDrone("soldier-1", Vec3.create 0.0f 0.0f -8.0f)
               PlayerCommandDto.SetStance("soldier-1", SoldierStance.Prone) |]
            (SensorSnapshotDto(Array.empty))
    let s1Piloting = pilotStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.PilotDrone, s1Piloting.OrderKind)
    Assert.Equal(SoldierStance.Kneeling, s1Piloting.Stance)

    let ungroundedProneStep =
        Interop.Step
            pilotStep.State
            0.1f
            [| PlayerCommandDto.GroundDrone("soldier-1")
               PlayerCommandDto.SetStance("soldier-1", SoldierStance.Prone) |]
            (SensorSnapshotDto(Array.empty))
    let s1Prone = ungroundedProneStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(SoldierStance.Prone, s1Prone.Stance)

[<Fact>]
let ``Prone_persists_across_movement_at_leopard_crawl_speed_and_stands_on_sprint`` () =
    let initial = createCrawlScenario false false
    Assert.Equal(0.30f, Simulation.ProneMoveSpeedMultiplier, 4)

    // Compare MoveTo displacement in Standing vs Prone at full HP and at 50% HP
    let standMoveStep =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -10.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2Before = initial.Soldiers |> Map.find (ActorId "soldier-2")
    let s2StandAfter = standMoveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let standDisplacement = Vec3.distance s2Before.Position s2StandAfter.Position

    let proneMoveStep =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.SetStance("soldier-2", SoldierStance.Prone)
               PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -10.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2ProneAfter = proneMoveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let proneDisplacement = Vec3.distance s2Before.Position s2ProneAfter.Position

    Assert.Equal(SoldierStance.Prone, s2ProneAfter.Stance)
    Assert.Equal(OrderKind.MoveTo, s2ProneAfter.OrderKind)
    Assert.False(s2ProneAfter.IsSprinting)
    Assert.Equal(0.30f, proneDisplacement / standDisplacement, 3)

    // Combine ProneMoveSpeedMultiplier (0.30f) with HpRatio (0.50f)
    let halfHpInitial =
        let injuredS2 = { (initial.Soldiers |> Map.find (ActorId "soldier-2")) with Hp = 50; Stance = SoldierStance.Prone }
        { initial with Soldiers = Map.add (ActorId "soldier-2") injuredS2 initial.Soldiers }
    let halfHpStep =
        Interop.Step
            halfHpInitial
            0.5f
            [| PlayerCommandDto.Move("soldier-2", Vec3.create 4.0f 0.0f -10.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2HalfHp = halfHpStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let halfHpDisplacement = Vec3.distance s2Before.Position s2HalfHp.Position
    Assert.Equal(0.15f, halfHpDisplacement / standDisplacement, 3)

    // Prone persists across AttackTarget chase movement
    let attackStep =
        Interop.Step
            proneMoveStep.State
            0.25f
            [| PlayerCommandDto.Attack("soldier-2", "patrol-1") |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f -1.0f } |]))
    let s2Attack = attackStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.AttackTarget, s2Attack.OrderKind)
    Assert.Equal(SoldierStance.Prone, s2Attack.Stance)

    // Prone persists across ReviveAlly movement
    let withDownedAlly =
        let downedS1 = { (attackStep.State.Soldiers |> Map.find (ActorId "soldier-1")) with Hp = 0 }
        { attackStep.State with Soldiers = Map.add (ActorId "soldier-1") downedS1 attackStep.State.Soldiers }
    let reviveStep =
        Interop.Step
            withDownedAlly
            0.25f
            [| PlayerCommandDto.Revive("soldier-2", "soldier-1") |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create -1.0f 0.0f 0.0f } |]))
    let s2Revive = reviveStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.ReviveAlly, s2Revive.OrderKind)
    Assert.Equal(SoldierStance.Prone, s2Revive.Stance)

    // Extract stands Prone soldiers up and sprints toward the cache (ISS-8)
    let extractReadyState =
        let aliveS1 = { (reviveStep.State.Soldiers |> Map.find (ActorId "soldier-1")) with Hp = 100 }
        let routedPatrol = reviveStep.State.Patrol |> Map.map (fun _ p -> { p with Hp = 0 })
        { reviveStep.State with
            Soldiers = Map.add (ActorId "soldier-1") aliveS1 reviveStep.State.Soldiers
            Patrol = routedPatrol
            IsPatrolRouted = true
            BergenCache = CachedAt(Vec3.create 0.0f 0.0f 12.0f) }
    let extractStep =
        Interop.Step
            extractReadyState
            0.25f
            [| PlayerCommandDto.Extract("soldier-2") |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f } |]))
    let s2Extract = extractStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.Extract, s2Extract.OrderKind)
    Assert.Equal(SoldierStance.Standing, s2Extract.Stance)
    Assert.True(s2Extract.IsSprinting)

    // SetSprint(true) with positive stamina also stands a Prone soldier up during normal movement
    let sprintFromProneStep =
        Interop.Step
            reviveStep.State
            0.25f
            [| PlayerCommandDto.SetSprint("soldier-2", true) |]
            (SensorSnapshotDto([| { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f } |]))
    let s2Sprint = sprintFromProneStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(SoldierStance.Standing, s2Sprint.Stance)
    Assert.True(s2Sprint.IsSprinting)

[<Fact>]
let ``Prone_reduces_open_ground_detection_to_quarter_range_and_grants_ranged_partial_cover_floor`` () =
    Assert.Equal(0.25f, Ai.ProneDetectionRangeMultiplier, 4)

    let initial = createCrawlScenario false false
    let s1 = initial.Soldiers |> Map.find (ActorId "soldier-1")
    let s1Prone = { s1 with Stance = SoldierStance.Prone }
    let s1Kneel = { s1 with Stance = SoldierStance.Kneeling }
    Assert.Equal(28.0f, Ai.effectiveSoldierDetectionRange WeatherCondition.Clear 28.0f s1, 4)
    Assert.Equal(19.6f, Ai.effectiveSoldierDetectionRange WeatherCondition.Clear 28.0f s1Kneel, 4)
    Assert.Equal(7.0f, Ai.effectiveSoldierDetectionRange WeatherCondition.Clear 28.0f s1Prone, 4)

    // At 10.0m (> 7.0m Prone range, <= 19.6m Kneeling range), patrol ignores Prone soldier-1, engages Kneeling soldier-2
    let proneS1Step =
        Interop.Step
            initial
            0.1f
            [| PlayerCommandDto.SetStance("soldier-1", SoldierStance.Prone)
               PlayerCommandDto.SetStance("soldier-2", SoldierStance.Kneeling) |]
            (SensorSnapshotDto(Array.empty))

    let onlyProneAt10mSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f } |])
    let ignoredProneStep = Interop.Step proneS1Step.State 0.25f Array.empty onlyProneAt10mSensors
    let pIgnored = ignoredProneStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Patrolling, pIgnored.Posture)

    // Kneeling soldier at 10.0m IS detected
    let kneelAt10mSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f } |])
    let detectedKneelStep = Interop.Step ignoredProneStep.State 0.25f Array.empty kneelAt10mSensors
    let pEngagingKneel = detectedKneelStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, pEngagingKneel.Posture)

    // At 6.5m (<= 7.0m), Prone soldier IS detected
    let proneAt65mSensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 6.5f } |])
    let detectedProneStep = Interop.Step ignoredProneStep.State 0.25f Array.empty proneAt65mSensors
    let pEngagingProne = detectedProneStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, pEngagingProne.Posture)

    // Combat cover floor checks: >= 4.0f grants Partial floor, preserves High, leaves < 4.0f unbuffed
    let shooterPos = Vec3.create 0.0f 0.0f 0.0f
    let targetPos = Vec3.create 0.0f 0.0f 10.0f
    Assert.Equal(
        CoverGrade.Partial,
        Combat.effectiveCoverGradeForStance shooterPos targetPos None CoverGrade.None SoldierStance.Prone 4.0f)
    Assert.Equal(
        CoverGrade.High,
        Combat.effectiveCoverGradeForStance shooterPos targetPos None CoverGrade.High SoldierStance.Prone 10.0f)
    Assert.Equal(
        CoverGrade.None,
        Combat.effectiveCoverGradeForStance shooterPos targetPos None CoverGrade.None SoldierStance.Prone 3.9f)
    Assert.Equal(
        CoverGrade.None,
        Combat.effectiveCoverGradeForStance shooterPos targetPos None CoverGrade.None SoldierStance.Kneeling 10.0f)

    // Verify incoming patrol shots through Interop.Step at 6.0m (>= 4.0m) vs 3.5m (< 4.0m)
    let countPatrolHits (stance: SoldierStance) (distance: float32) =
        let baseCfg = Interop.DefaultSlice1Config()
        let cfg : Slice1ScenarioConfigDto =
            { baseCfg with
                StartCarryingBergens = false
                DroneOperatorId = ""
                PatrolGoal = PatrolGoalKind.WaypointPatrol
                WeaponDamage = 1
                PatrolWeaponDamage = 1
                WeaponCooldownSeconds = 0.25f
                SoldierWeaponCooldownSeconds = 999.0f
                Seed = 2026u
                Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f distance } |]
                Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f 0.0f; Waypoints = Array.empty } |] }
        let mutable st = Interop.CreateSlice1Scenario cfg
        let sensors =
            SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "patrol-1"
                     TargetId = "soldier-1"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = distance } |])
        let setStanceCmd = [| PlayerCommandDto.SetStance("soldier-1", stance) |]
        let mutable hits = 0
        for i in 1..40 do
            let cmds = if i = 1 then setStanceCmd else Array.empty
            let res = Interop.Step st 0.3f cmds sensors
            st <- res.State
            for ev in res.Events do
                if ev.Kind = SimEventKind.ShotFired && ev.ActorId = "patrol-1" && ev.Hit then
                    hits <- hits + 1
        hits

    let standHitsAt6m = countPatrolHits SoldierStance.Standing 6.0f
    let proneHitsAt6m = countPatrolHits SoldierStance.Prone 6.0f
    Assert.True(proneHitsAt6m < standHitsAt6m, $"Expected prone hits at 6.0m ({proneHitsAt6m}) < standing hits ({standHitsAt6m})")

    let standHitsAt35m = countPatrolHits SoldierStance.Standing 3.5f
    let proneHitsAt35m = countPatrolHits SoldierStance.Prone 3.5f
    Assert.Equal(standHitsAt35m, proneHitsAt35m)

[<Fact>]
let ``Prone_sightline_height_animation_library_and_hotkey_wiring_are_configured`` () =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}; build StayBehind.sln first.")

    // 1. AC-5: Procedural Mixamo-schema binary FBX 7.4 prone.fbx & crawl.fbx + humanoid_locomotion.tres + scene AnimationTrees
    let charsDir = Path.Combine(repoRoot, "src", "StayBehind", "Assets", "Characters")
    for fbxName in [ "prone.fbx"; "crawl.fbx" ] do
        let fbxPath = Path.Combine(charsDir, fbxName)
        Assert.True(File.Exists(fbxPath), $"Missing procedural FBX clip: {fbxPath}")
        let bytes = File.ReadAllBytes(fbxPath)
        Assert.True(bytes.Length > 256, $"{fbxName} appears too small")
        let magic = Encoding.ASCII.GetString(bytes, 0, 20)
        Assert.Equal("Kaydara FBX Binary  ", magic)
        let version = BitConverter.ToUInt32(bytes, 23)
        Assert.Equal(7400u, version)
        let asciiText = Encoding.ASCII.GetString(bytes)
        Assert.Contains("mixamorig:Hips", asciiText)
        Assert.Contains("AnimStack", asciiText)
        Assert.Contains("AnimLayer", asciiText)
        Assert.Contains("AnimCurveNode", asciiText)
        Assert.True(File.Exists(fbxPath + ".import"), $"Missing .fbx.import file for {fbxName}")

    let animLibText = File.ReadAllText(Path.Combine(charsDir, "humanoid_locomotion.tres"))
    Assert.Contains("&\"prone\"", animLibText)
    Assert.Contains("&\"crawl\"", animLibText)
    Assert.Contains("Model/GeneralSkeleton:Hips", animLibText)

    let provenanceText = File.ReadAllText(Path.Combine(charsDir, "PROVENANCE.md"))
    Assert.Contains("prone.fbx", provenanceText)
    Assert.Contains("crawl.fbx", provenanceText)

    let soldierTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "SoldierActor.tscn"))
    let patrolTscn = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Actors", "PatrolActor.tscn"))
    for label, tscnText in [ "SoldierActor.tscn", soldierTscn; "PatrolActor.tscn", patrolTscn ] do
        Assert.True(tscnText.Contains("states/prone/node ="), $"{label} missing AnimationTree state 'prone'")
        Assert.True(tscnText.Contains("states/crawl/node ="), $"{label} missing AnimationTree state 'crawl'")
        Assert.True(tscnText.Contains("crawl_speed_scale"), $"{label} missing crawl_speed_scale AnimationNodeTimeScale")

    // 2. AC-4 & AC-5: FogOfWarRenderer, project.godot, CommandController, TacticalHud source wiring
    let fogText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "FogOfWarRenderer.cs"))
    Assert.Contains("SoldierStance.Standing", fogText)
    Assert.DoesNotContain("bool kneeling = s.Stance == SoldierStance.Kneeling;", fogText)

    let projectGodotText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "project.godot"))
    Assert.Contains("toggle_prone=", projectGodotText)

    let cmdText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Input", "CommandController.cs"))
    Assert.Contains("toggle_prone", cmdText)
    Assert.Contains("CtrlPressed", cmdText)
    Assert.Contains("MetaPressed", cmdText)
    Assert.Contains("AltPressed", cmdText)

    let presenterText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.cs")) + File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "ActorPresenter.RigBindingsAndHealthBars.cs"))
    Assert.Contains("parameters/crawl/crawl_speed_scale/scale", presenterText)
    Assert.Contains(" [PRONE]", presenterText)

    let hudText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scripts", "Presentation", "TacticalHud.cs"))
    Assert.Contains(" [PRONE]", hudText)
    Assert.Contains("STANCE: PRONE", hudText)

    let hudTscnText = File.ReadAllText(Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "TacticalHud.tscn"))
    Assert.Contains("X Prone", hudTscnText)

    // 3. AC-4 & AC-5: Reflection checks on SpatialSensorService, ActorPresenter, and CommandController
    let loadCtx = AssemblyLoadContext("StayBehindLeopardCrawlTest", isCollectible = true)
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
        let controllerType = asm.GetType("StayBehind.PlayerInput.CommandController", throwOnError = true)

        let eyeHeightMethod = sensorType.GetMethod("GetSightlineEyeHeight", BindingFlags.Public ||| BindingFlags.Static)
        let losMaskMethod = sensorType.GetMethod("GetSightlineCollisionMask", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(eyeHeightMethod)
        Assert.NotNull(losMaskMethod)

        let proneEyeHeight = eyeHeightMethod.Invoke(null, [| box SoldierStance.Prone |]) :?> float32
        let proneMask = losMaskMethod.Invoke(null, [| box SoldierStance.Prone |]) :?> uint32
        Assert.Equal(0.30f, proneEyeHeight, 4)
        Assert.Equal(1u ||| 4u ||| 16u, proneMask)

        let moveScaleMethod = presenterType.GetMethod("ComputeMoveSpeedScale", BindingFlags.Public ||| BindingFlags.Static)
        let animStateMethod = presenterType.GetMethod("ResolveTargetAnimState", BindingFlags.Public ||| BindingFlags.Static)
        let rigOffsetYMethod = presenterType.GetMethod("ComputeRigOffsetY", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(moveScaleMethod)
        Assert.NotNull(animStateMethod)
        Assert.NotNull(rigOffsetYMethod)

        Assert.Equal(0.30f, moveScaleMethod.Invoke(null, [| box 1.0f; box false; box SoldierStance.Prone |]) :?> float32, 4)
        Assert.Equal(0.30f, moveScaleMethod.Invoke(null, [| box 1.0f; box true; box SoldierStance.Prone |]) :?> float32, 4)
        Assert.Equal("prone", animStateMethod.Invoke(null, [| box false; box false; box false; box false; box SoldierStance.Prone |]) :?> string)
        Assert.Equal("prone", animStateMethod.Invoke(null, [| box false; box true; box false; box false; box SoldierStance.Prone |]) :?> string)
        Assert.Equal("crawl", animStateMethod.Invoke(null, [| box false; box false; box true; box false; box SoldierStance.Prone |]) :?> string)
        Assert.Equal("downed", animStateMethod.Invoke(null, [| box true; box false; box true; box false; box SoldierStance.Prone |]) :?> string)
        Assert.Equal(0.0f, rigOffsetYMethod.Invoke(null, [| box SoldierStance.Prone; box "prone" |]) :?> float32, 4)
        Assert.Equal(0.0f, rigOffsetYMethod.Invoke(null, [| box SoldierStance.Prone; box "crawl" |]) :?> float32, 4)

        let nextCycleMethod = controllerType.GetMethod("NextStanceForCycle", BindingFlags.Public ||| BindingFlags.Static)
        let tryProneMethod = controllerType.GetMethod("TryResolveToggleProne", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(nextCycleMethod)
        Assert.NotNull(tryProneMethod)

        let cycle (stance: SoldierStance) (carryingBergen: bool) =
            nextCycleMethod.Invoke(null, [| box stance; box carryingBergen |]) :?> SoldierStance

        Assert.Equal(SoldierStance.Kneeling, cycle SoldierStance.Standing false)
        Assert.Equal(SoldierStance.Prone, cycle SoldierStance.Kneeling false)
        Assert.Equal(SoldierStance.Standing, cycle SoldierStance.Prone false)
        Assert.Equal(SoldierStance.Kneeling, cycle SoldierStance.Standing true)
        Assert.Equal(SoldierStance.Standing, cycle SoldierStance.Kneeling true)

        let invokeTryProne (stance: SoldierStance) (carryingBergen: bool) =
            let args : obj[] = [| box stance; box carryingBergen; box SoldierStance.Standing |]
            let ok = tryProneMethod.Invoke(null, args) :?> bool
            ok, args.[2] :?> SoldierStance

        Assert.Equal((false, SoldierStance.Standing), invokeTryProne SoldierStance.Standing true)
        Assert.Equal((false, SoldierStance.Kneeling), invokeTryProne SoldierStance.Kneeling true)
        Assert.Equal((true, SoldierStance.Prone), invokeTryProne SoldierStance.Standing false)
        Assert.Equal((true, SoldierStance.Prone), invokeTryProne SoldierStance.Kneeling false)
        Assert.Equal((true, SoldierStance.Standing), invokeTryProne SoldierStance.Prone false)
    finally
        loadCtx.Unload()



