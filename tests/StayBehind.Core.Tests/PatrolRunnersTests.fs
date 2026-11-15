module StayBehind.Core.Tests.PatrolRunnersTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private buildFullSightlines (snap: SimulationSnapshotDto) =
    [| for s in snap.Soldiers do
           if s.Hp > 0 then
               for p in snap.Patrol do
                   if p.Hp > 0 && p.Posture <> PatrolPostureKind.EscapedOffMap then
                       let d = Vec3.distance (Vec3.flattenXZ s.Position) (Vec3.flattenXZ p.Position)
                       yield { ObserverId = s.Id; TargetId = p.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d }
                       yield { ObserverId = p.Id; TargetId = s.Id; HasLineOfSight = true; TargetCover = p.CoverGrade; Distance = d } |]

let private downPatrolTarget (targetId: string) (shooterId: string) (state0: SimulationState) =
    let mutable state = state0
    let mutable ticks = 0
    while (Interop.ToSnapshot state).Patrol |> Array.exists (fun p -> p.Id = targetId && p.Hp > 0) && ticks < 40 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let sightlines = buildFullSightlines snap
        let step = Interop.Step state 0.6f [| PlayerCommandDto.Attack(shooterId, targetId) |] (SensorSnapshotDto(Array.empty, sightlines))
        state <- step.State
    state

[<Fact>]
let ``Broken_campaign_patrol_breaks_cover_sprints_toward_PatrolRetreatExit_and_can_be_eliminated_for_corpse_loot`` () =
    let opRaid = Operation.beginRaid (Operation.createNew ())
    Assert.True(opRaid.EnablePatrolRunners)
    Assert.True((Interop.ToSnapshot opRaid).EnablePatrolRunners)

    let baseCfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac
    let retreatExit = Vec3.create 0.0f 0.0f -26.0f
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            EnablePatrolRunners = true
            AllowOpenExtraction = true
            TrackAmmo = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            PatrolRetreatExit = retreatExit
            Seed = 313u
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f -4.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create -4.0f 0.0f -10.0f; Waypoints = [| Vec3.create -4.0f 0.0f -10.0f |] }
                   { Id = "patrol-2"; Position = Vec3.create -2.0f 0.0f -10.0f; Waypoints = [| Vec3.create -2.0f 0.0f -10.0f |] }
                   { Id = "patrol-3"; Position = Vec3.create 0.0f 0.0f -10.0f; Waypoints = [| Vec3.create 0.0f 0.0f -10.0f |] }
                   { Id = "patrol-4"; Position = Vec3.create 2.0f 0.0f -10.0f; Waypoints = [| Vec3.create 2.0f 0.0f -10.0f |] }
                   { Id = "patrol-5"; Position = Vec3.create 4.0f 0.0f -10.0f; Waypoints = [| Vec3.create 4.0f 0.0f -10.0f |] }
                   { Id = "patrol-6"; Position = Vec3.create 0.0f 0.0f -12.0f; Waypoints = [| Vec3.create 0.0f 0.0f -12.0f |] } |] }

    let seeded = Interop.CreateSlice1Scenario cfg
    let alertedPatrol =
        seeded.Patrol
        |> Map.map (fun _ m ->
            { m with
                Awareness = 1.0f
                Posture = Engaging
                Stance = SoldierStance.Kneeling
                Cover = Some { Grade = CoverGrade.Partial; Normal = Vec3.create 0.0f 0.0f 1.0f } })
    let tankSoldiers =
        seeded.Soldiers |> Map.map (fun _ s -> { s with Hp = 1000 })

    let mutable state =
        { seeded with
            Patrol = alertedPatrol
            Soldiers = tankSoldiers
            PatrolFallbackState = PatrolFallbackState.Regrouped }

    // Down 4 of 6 patrol members (2 active remain, 4/6 = 66.7% < 70%) -> survivors still do not run off-map
    for pid in [ "patrol-1"; "patrol-2"; "patrol-3"; "patrol-4" ] do
        state <- downPatrolTarget pid "soldier-1" state

    let snapAt4 = Interop.ToSnapshot state
    let p6At4 = snapAt4.Patrol |> Array.find (fun p -> p.Id = "patrol-6")
    Assert.NotEqual(PatrolPostureKind.RunningOffMap, p6At4.Posture)

    // Down 5th patrol member (5/6 casualties, 1 active survivor left) -> patrol-6 breaks cover & enters RunningOffMap
    state <- downPatrolTarget "patrol-5" "soldier-1" state
    let snapAt5 = Interop.ToSnapshot state
    let p6Broken = snapAt5.Patrol |> Array.find (fun p -> p.Id = "patrol-6")
    Assert.Equal(PatrolPostureKind.RunningOffMap, p6Broken.Posture)
    Assert.Equal(CoverGrade.None, p6Broken.CoverGrade)
    Assert.Equal(SoldierStance.Standing, p6Broken.Stance)
    Assert.True(p6Broken.HasMoveTarget)
    Assert.Equal(retreatExit, p6Broken.MoveTarget)

    // Step with NavSteer toward PatrolRetreatExit while soldier holds fire:
    // runner holds fire despite open sightline and sprints at RunnerSpeedMultiplier (1.30x BaseMoveSpeed)
    let dt = 0.5f
    let dirToExit = Vec3.normalize (Vec3.flattenXZ (Vec3.sub retreatExit p6Broken.Position))
    let runSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-6"; Steer = dirToExit } |],
            buildFullSightlines snapAt5,
            [| { ActorId = "patrol-6"; Grade = CoverGrade.High; Normal = Vec3.create 0.0f 0.0f 1.0f } |])
    let runStep = Interop.Step state dt Array.empty runSensors
    state <- runStep.State

    let p6AfterRun = runStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-6")
    Assert.Equal(PatrolPostureKind.RunningOffMap, p6AfterRun.Posture)
    Assert.Equal(CoverGrade.None, p6AfterRun.CoverGrade)
    Assert.Equal(SoldierStance.Standing, p6AfterRun.Stance)
    Assert.Empty(runStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "patrol-6"))

    let movedDist = Vec3.distance (Vec3.flattenXZ p6Broken.Position) (Vec3.flattenXZ p6AfterRun.Position)
    let expectedDist = cfg.BaseMoveSpeed * Ai.RunnerSpeedMultiplier * dt
    Assert.InRange(movedDist, expectedDist - 0.05f, expectedDist + 0.05f)

    // AC-2: Squad autonomous fire (WeaponsFree) or OrderAttackTarget guns down fleeing runner before escape
    let mutable sawDowned = false
    let mutable sawEscaped = false
    let mutable downedPos = Vec3.zero
    let mutable ticks = 0
    while not sawDowned && ticks < 20 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let cmds =
            if ticks = 1 then
                [| PlayerCommandDto.SetSquadRoe(SquadRoe.WeaponsFree) |]
            else
                Array.empty
        let step = Interop.Step state 0.5f cmds (SensorSnapshotDto(Array.empty, buildFullSightlines snap))
        state <- step.State
        for ev in step.Events do
            if ev.Kind = SimEventKind.RunnerEscaped then
                sawEscaped <- true
            if ev.Kind = SimEventKind.ActorDowned && ev.ActorId = "patrol-6" then
                sawDowned <- true
                downedPos <- ev.Position

    Assert.True(sawDowned, "Expected squad fire to eliminate RunningOffMap runner before escape")
    Assert.False(sawEscaped, "Downed runner must NOT emit RunnerEscaped")
    let finalSnap = Interop.ToSnapshot state
    let p6Dead = finalSnap.Patrol |> Array.find (fun p -> p.Id = "patrol-6")
    Assert.Equal(0, p6Dead.Hp)
    Assert.Empty(finalSnap.EscapedRunnerIds)

    let corpseNode =
        finalSnap.LootNodes
        |> Array.tryFind (fun n -> n.Kind = LootNodeKind.Corpse && n.Id.Contains("patrol-6"))
    Assert.True(corpseNode.IsSome, "Eliminated runner must spawn a Corpse LootNode at its downed position")
    Assert.InRange(Vec3.distance (Vec3.flattenXZ corpseNode.Value.Position) (Vec3.flattenXZ downedPos), 0.0f, 0.05f)

[<Fact>]
let ``Survivor_crossing_PatrolRetreatExit_emits_RunnerEscaped_hides_without_corpse_and_marks_patrol_routed`` () =
    let baseCfg = Interop.CreateSlice1ConfigForGoal PatrolGoalKind.Bivouac
    let retreatExit = Vec3.create 0.0f 0.0f -26.0f
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            EnablePatrolRunners = true
            AllowOpenExtraction = true
            TrackAmmo = false
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            PatrolRetreatExit = retreatExit
            Seed = 414u
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 12.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create -2.0f 0.0f -18.0f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 0.0f 0.0f -22.5f; Waypoints = Array.empty } |] }

    let seeded = Interop.CreateSlice1Scenario cfg
    let preparedPatrol =
        seeded.Patrol
        |> Map.change (ActorId "patrol-1") (Option.map (fun m -> { m with Hp = 0 }))
        |> Map.change (ActorId "patrol-2") (Option.map (fun m ->
            { m with
                Awareness = 1.0f
                Posture = RunningOffMap
                MoveTarget = Some retreatExit }))

    let state0 = { seeded with Patrol = preparedPatrol }
    let mutable state = state0
    let mutable escapedEvents = 0
    let mutable routEvents = 0
    let mutable escapeEventPos = Vec3.zero
    let mutable ticks = 0

    while not (Interop.ToSnapshot state).IsPatrolRouted && ticks < 10 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let p2 = snap.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
        let steer = Vec3.normalize (Vec3.flattenXZ (Vec3.sub retreatExit p2.Position))
        let sensors =
            SensorSnapshotDto(
                [| { ActorId = "patrol-2"; Steer = steer } |],
                buildFullSightlines snap)
        let step = Interop.Step state 0.25f Array.empty sensors
        state <- step.State
        for ev in step.Events do
            if ev.Kind = SimEventKind.RunnerEscaped && ev.ActorId = "patrol-2" then
                escapedEvents <- escapedEvents + 1
                escapeEventPos <- ev.Position
            if ev.Kind = SimEventKind.PatrolRouted then
                routEvents <- routEvents + 1

    Assert.Equal(1, escapedEvents)
    Assert.Equal(1, routEvents)
    Assert.True(Vec3.distance (Vec3.flattenXZ escapeEventPos) (Vec3.flattenXZ retreatExit) <= Simulation.DefaultRunnerEscapeRadius)

    let snapEscaped = Interop.ToSnapshot state
    Assert.True(snapEscaped.IsPatrolRouted)
    Assert.Equal<string[]>([| "patrol-2" |], snapEscaped.EscapedRunnerIds)
    let p2Escaped = snapEscaped.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.True(p2Escaped.Hp > 0)
    Assert.Equal(PatrolPostureKind.EscapedOffMap, p2Escaped.Posture)
    Assert.False(p2Escaped.IsSpotted)
    Assert.False(p2Escaped.HasMoveTarget)
    Assert.Empty(snapEscaped.LootNodes |> Array.filter (fun n -> n.Kind = LootNodeKind.Corpse && n.Id.Contains("patrol-2")))

    // Escaped runner is excluded from squad targeting and sightline spotting, and events do not duplicate
    let fullSightlinesToEscaped =
        Map.ofList
            [ (ActorId "soldier-1", ActorId "patrol-2"),
              { HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f } ]
    Assert.True((Ai.tryGetEngageableTarget (ActorId "soldier-1") (ActorId "patrol-2") 22.0f 28.0f fullSightlinesToEscaped state.Patrol).IsNone)
    Assert.True((Ai.selectNearestSpottedPatrolTarget (ActorId "soldier-1") 22.0f 28.0f fullSightlinesToEscaped state.Patrol).IsNone)

    let postStep =
        Interop.Step
            state
            0.5f
            [| PlayerCommandDto.SetSquadRoe(SquadRoe.WeaponsFree)
               PlayerCommandDto.Attack("soldier-1", "patrol-2") |]
            (SensorSnapshotDto(
                Array.empty,
                [| { ObserverId = "soldier-1"; TargetId = "patrol-2"; HasLineOfSight = true; TargetCover = CoverGrade.None; Distance = 10.0f } |]))
    Assert.Empty(postStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.RunnerEscaped || e.Kind = SimEventKind.PatrolRouted || e.Kind = SimEventKind.ShotFired))
    Assert.Equal<string[]>([| "patrol-2" |], postStep.Snapshot.EscapedRunnerIds)
    let s1 = postStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Hold, s1.OrderKind)

[<Fact>]
let ``ActorPresenter_SpatialSensorService_and_TacticalHud_surface_RunningOffMap_and_hide_EscapedOffMap`` () =
    let repoRoot = findRepoRoot ()
    let gameDir = Path.Combine(repoRoot, "src", "StayBehind")

    let sensorText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Sensors", "SpatialSensorService.cs"))
    let presenterText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "ActorPresenter.cs"))
    let fogText = File.ReadAllText(Path.Combine(gameDir, "Scripts", "Presentation", "FogOfWarRenderer.cs"))

    Assert.Contains("PatrolPostureKind.RunningOffMap", sensorText)
    Assert.Contains("PatrolPostureKind.EscapedOffMap", sensorText)
    Assert.Contains("PatrolPostureKind.RunningOffMap", presenterText)
    Assert.Contains("PatrolPostureKind.EscapedOffMap", presenterText)
    Assert.Contains("PatrolPostureKind.EscapedOffMap", fogText)

    let binDir = Path.Combine(gameDir, ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(stayBehindDll), $"Expected compiled StayBehind.dll at {stayBehindDll}")

    let loadCtx = AssemblyLoadContext("StayBehindPatrolRunnersTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then
            null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)

    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let presenterType = asm.GetType("StayBehind.Presentation.ActorPresenter", throwOnError = true)
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", throwOnError = true)
        let sensorType = asm.GetType("StayBehind.Sensors.SpatialSensorService", throwOnError = true)

        let formatSuffix = presenterType.GetMethod("FormatPatrolStatusSuffix", BindingFlags.Public ||| BindingFlags.Static)
        let formatStatusText = hudType.GetMethod("FormatPatrolStatusText", BindingFlags.Public ||| BindingFlags.Static)
        let tryResolveNav = sensorType.GetMethod("TryResolvePatrolNavTarget", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(formatSuffix)
        Assert.NotNull(formatStatusText)
        Assert.NotNull(tryResolveNav)

        let baseSnap = Interop.ToSnapshot(Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config()))
        let exitPos = Vec3.create 0.0f 0.0f -26.0f
        let runnerMember =
            { baseSnap.Patrol.[0] with
                Posture = PatrolPostureKind.RunningOffMap
                HasMoveTarget = true
                MoveTarget = exitPos
                IsSpotted = true }
        let escapedMember =
            { baseSnap.Patrol.[1] with
                Posture = PatrolPostureKind.EscapedOffMap
                HasMoveTarget = false
                IsSpotted = false }

        Assert.Equal(" [RUNNER!]", formatSuffix.Invoke(null, [| box runnerMember |]) :?> string)

        let runningSnap =
            SimulationSnapshotDto(
                12.0f,
                baseSnap.Soldiers,
                [| runnerMember |],
                false,
                MissionOutcomeKind.InProgress,
                exitPos,
                false,
                Vec3.zero,
                2,
                Array.empty,
                Array.empty,
                baseSnap.Drone,
                baseSnap.Weather,
                baseSnap.EffectiveSightRange,
                baseSnap.Roe,
                PatrolGoalKind.Bivouac,
                baseSnap.HasCampfire,
                baseSnap.CampfirePosition,
                PatrolFallbackState.Regrouped,
                false,
                Array.empty,
                Array.empty,
                false,
                true,
                Array.empty)

        let navArgsRunning : obj[] = [| box runningSnap; box Array.empty<SightlineEntryDto>; box runnerMember; box 18.0f; box Vec3.zero |]
        Assert.True(tryResolveNav.Invoke(null, navArgsRunning) :?> bool)
        Assert.Equal(exitPos, navArgsRunning.[4] :?> Vec3)

        let navArgsEscaped : obj[] = [| box runningSnap; box Array.empty<SightlineEntryDto>; box escapedMember; box 18.0f; box Vec3.zero |]
        Assert.False(tryResolveNav.Invoke(null, navArgsEscaped) :?> bool)

        let runningHud = formatStatusText.Invoke(null, [| box runningSnap |]) :?> string
        Assert.Contains("[RUNNER FLEEING]", runningHud)
        Assert.DoesNotContain("[ESCAPED:", runningHud)

        let escapedAndRunningSnap =
            SimulationSnapshotDto(
                18.0f,
                baseSnap.Soldiers,
                [| runnerMember; escapedMember |],
                false,
                MissionOutcomeKind.InProgress,
                exitPos,
                false,
                Vec3.zero,
                2,
                Array.empty,
                Array.empty,
                baseSnap.Drone,
                baseSnap.Weather,
                baseSnap.EffectiveSightRange,
                baseSnap.Roe,
                PatrolGoalKind.Bivouac,
                baseSnap.HasCampfire,
                baseSnap.CampfirePosition,
                PatrolFallbackState.Regrouped,
                false,
                Array.empty,
                Array.empty,
                false,
                true,
                [| escapedMember.Id |])

        let mixedHud = formatStatusText.Invoke(null, [| box escapedAndRunningSnap |]) :?> string
        Assert.Contains("[RUNNER FLEEING]", mixedHud)
        Assert.Contains("[ESCAPED: 1]", mixedHud)

        let clearedWithEscapesSnap =
            SimulationSnapshotDto(
                24.0f,
                baseSnap.Soldiers,
                [| { runnerMember with Hp = 0 }; escapedMember |],
                true,
                MissionOutcomeKind.InProgress,
                exitPos,
                false,
                Vec3.zero,
                2,
                Array.empty,
                Array.empty,
                baseSnap.Drone,
                baseSnap.Weather,
                baseSnap.EffectiveSightRange,
                baseSnap.Roe,
                PatrolGoalKind.Bivouac,
                baseSnap.HasCampfire,
                baseSnap.CampfirePosition,
                PatrolFallbackState.Regrouped,
                false,
                Array.empty,
                Array.empty,
                false,
                true,
                [| escapedMember.Id |])

        let clearedHud = formatStatusText.Invoke(null, [| box clearedWithEscapesSnap |]) :?> string
        Assert.Contains("[CLEARED]", clearedHud)
        Assert.Contains("[ESCAPED: 1]", clearedHud)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Legacy_Slice1_scenarios_keep_EnablePatrolRunners_false_preserving_last_survivor_combat`` () =
    let patrolAiState = Interop.CreatePatrolAiScenario(Interop.DefaultPatrolAiConfig())
    let combatState = Interop.CreateCombatScenario(Interop.DefaultCombatConfig())
    let survivalState = Interop.CreateSurvivalScenario(Interop.DefaultSurvivalConfig())
    let slice1Cfg = Interop.DefaultSlice1Config()
    let slice1State = Interop.CreateSlice1Scenario slice1Cfg

    Assert.False(patrolAiState.EnablePatrolRunners)
    Assert.False(combatState.EnablePatrolRunners)
    Assert.False(survivalState.EnablePatrolRunners)
    Assert.False(slice1Cfg.EnablePatrolRunners)
    Assert.False(slice1State.EnablePatrolRunners)
    Assert.False((Interop.ToSnapshot slice1State).EnablePatrolRunners)

    let testCfg : Slice1ScenarioConfigDto =
        { slice1Cfg with
            DroneOperatorId = ""
            InitialRoe = SquadRoe.WeaponsHold
            Seed = 515u
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f -2.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create -2.0f 0.0f -8.0f; Waypoints = [| Vec3.create -2.0f 0.0f -8.0f |] }
                   { Id = "patrol-2"; Position = Vec3.create -1.0f 0.0f -8.0f; Waypoints = [| Vec3.create -1.0f 0.0f -8.0f |] }
                   { Id = "patrol-3"; Position = Vec3.create 0.0f 0.0f -8.0f; Waypoints = [| Vec3.create 0.0f 0.0f -8.0f |] }
                   { Id = "patrol-4"; Position = Vec3.create 1.0f 0.0f -8.0f; Waypoints = [| Vec3.create 1.0f 0.0f -8.0f |] }
                   { Id = "patrol-5"; Position = Vec3.create 2.0f 0.0f -8.0f; Waypoints = [| Vec3.create 2.0f 0.0f -8.0f |] }
                   { Id = "patrol-6"; Position = Vec3.create 3.0f 0.0f -8.0f; Waypoints = [| Vec3.create 3.0f 0.0f -8.0f |] } |] }

    let seeded = Interop.CreateSlice1Scenario testCfg
    let mutable state =
        { seeded with
            Soldiers = seeded.Soldiers |> Map.map (fun _ s -> { s with Hp = 1000 })
            PatrolFallbackState = PatrolFallbackState.Regrouped }

    for pid in [ "patrol-1"; "patrol-2"; "patrol-3"; "patrol-4"; "patrol-5" ] do
        state <- downPatrolTarget pid "soldier-1" state

    let snapAt5 = Interop.ToSnapshot state
    Assert.False(snapAt5.IsPatrolRouted)
    Assert.Empty(snapAt5.EscapedRunnerIds)
    let p6 = snapAt5.Patrol |> Array.find (fun p -> p.Id = "patrol-6")
    Assert.True(p6.Hp > 0)
    Assert.Equal(PatrolPostureKind.Engaging, p6.Posture)
