module StayBehind.Core.Tests.ExtractionVictoryTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Extract_order_is_rejected_until_bergens_are_cached_and_patrol_is_routed`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.5f
            StartCarryingBergens = true
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -2.0f 0.0f 6.0f }
                   { Id = "soldier-2"; Position = Vec3.create 2.0f 0.0f 6.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -10.0f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 2.0f 0.0f -10.0f; Waypoints = Array.empty } |] }

    let uncachedUnrouted = Interop.CreateSurvivalScenario config
    let moveOrder = PlayerCommandDto.Move("soldier-1", Vec3.create -2.0f 0.0f -20.0f)
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f -1.0f } |])

    let preStep = Interop.Step uncachedUnrouted 0.5f [| moveOrder |] sensors
    let s1PriorPos = (preStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")).Position

    // Case 1: BergenCache = Uncached and IsPatrolRouted = false -> Extract(actorId) and ExtractSquad() ignored
    let rejectedBothStep =
        Interop.Step
            preStep.State
            0.5f
            [| PlayerCommandDto.Extract("soldier-1")
               PlayerCommandDto.ExtractSquad() |]
            sensors

    let s1RejectedBoth = rejectedBothStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2RejectedBoth = rejectedBothStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.MoveTo, s1RejectedBoth.OrderKind)
    Assert.Equal(OrderKind.Hold, s2RejectedBoth.OrderKind)
    Assert.True(s1RejectedBoth.Position.Z < s1PriorPos.Z)
    Assert.Equal(MissionOutcomeKind.InProgress, rejectedBothStep.Snapshot.Outcome)

    // Case 2: BergenCache = CachedAt, IsPatrolRouted = false -> still rejected
    let cachedStep =
        Interop.Step
            rejectedBothStep.State
            0.5f
            [| PlayerCommandDto.CacheBergens("soldier-2") |]
            sensors
    Assert.True(cachedStep.Snapshot.HasBergenCache)
    Assert.False(cachedStep.Snapshot.IsPatrolRouted)

    let rejectedUnroutedStep =
        Interop.Step
            cachedStep.State
            0.5f
            [| PlayerCommandDto.Extract("soldier-1")
               PlayerCommandDto.ExtractSquad() |]
            sensors

    let s1RejectedUnrouted = rejectedUnroutedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2RejectedUnrouted = rejectedUnroutedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    Assert.Equal(OrderKind.MoveTo, s1RejectedUnrouted.OrderKind)
    Assert.Equal(OrderKind.Hold, s2RejectedUnrouted.OrderKind)
    Assert.Equal(MissionOutcomeKind.InProgress, rejectedUnroutedStep.Snapshot.Outcome)

    // Case 3: BergenCache = Uncached, IsPatrolRouted = true -> still rejected
    let uncachedRoutedState = { uncachedUnrouted with IsPatrolRouted = true }
    let rejectedUncachedStep =
        Interop.Step
            uncachedRoutedState
            0.5f
            [| PlayerCommandDto.Extract("soldier-1")
               PlayerCommandDto.ExtractSquad() |]
            (SensorSnapshotDto(Array.empty))

    for soldier in rejectedUncachedStep.Snapshot.Soldiers do
        Assert.Equal(OrderKind.Hold, soldier.OrderKind)
    Assert.Equal(MissionOutcomeKind.InProgress, rejectedUncachedStep.Snapshot.Outcome)

[<Fact>]
let ``Extract_steers_living_soldiers_toward_cached_bergens_once_patrol_is_routed`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let cachePos = Vec3.create 0.0f 0.0f 12.0f
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f }
                   { Id = "soldier-2"; Position = Vec3.create 6.0f 0.0f 0.0f }
                   { Id = "soldier-3"; Position = Vec3.create 8.0f 0.0f 4.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -12.0f; Waypoints = Array.empty } |] }

    let seeded = Interop.CreateSurvivalScenario config
    let state =
        { seeded with
            BergenCache = CachedAt cachePos
            IsPatrolRouted = true
            Soldiers =
                seeded.Soldiers
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0 })) }

    let coverSensors =
        SensorSnapshotDto(
            Array.empty,
            Array.empty,
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create 0.0f 0.0f -1.0f } |])

    // First step while holding: soldier-1 snaps to adjacent cover
    let holdStep = Interop.Step state 0.25f Array.empty coverSensors
    let s1Hold = holdStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.True(s1Hold.InCover)
    Assert.Equal(CoverGrade.Partial, s1Hold.CoverGrade)

    // Preview confirms Extract detaches from cover and sets OrderKind.Extract immediately
    let preview = Interop.PreviewCommands holdStep.State [| PlayerCommandDto.Extract("soldier-1") |]
    let s1Preview = preview.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(OrderKind.Extract, s1Preview.OrderKind)
    Assert.False(s1Preview.InCover)

    // Step with NavSteer toward cachePos: soldier-1 advances and remains detached from cover; downed soldier-3 stays Hold at 0 HP
    let extractSensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-2"; Steer = Vec3.normalize (Vec3.sub cachePos (Vec3.create 6.0f 0.0f 0.0f)) }
               { ActorId = "soldier-3"; Steer = Vec3.create -1.0f 0.0f 0.0f } |],
            Array.empty,
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create 0.0f 0.0f -1.0f } |])

    let dt = 1.0f
    let extractStep =
        Interop.Step
            holdStep.State
            dt
            [| PlayerCommandDto.ExtractSquad() |]
            extractSensors

    let s1After = extractStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let s2After = extractStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-2")
    let s3After = extractStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-3")

    Assert.Equal(OrderKind.Extract, s1After.OrderKind)
    Assert.False(s1After.InCover)
    Assert.Equal(CoverGrade.None, s1After.CoverGrade)
    Assert.Equal(4.0f, s1After.Position.Z, 4)

    Assert.Equal(OrderKind.Extract, s2After.OrderKind)
    Assert.True(Vec3.distance s2After.Position cachePos < Vec3.distance (Vec3.create 6.0f 0.0f 0.0f) cachePos)

    Assert.Equal(OrderKind.Hold, s3After.OrderKind)
    Assert.Equal(Vec3.create 8.0f 0.0f 4.0f, s3After.Position)
    Assert.Equal(MissionOutcomeKind.InProgress, extractStep.Snapshot.Outcome)

[<Fact>]
let ``All_living_soldiers_reaching_cached_bergens_after_rout_triggers_Victory_and_records_unrevived_lost`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let cachePos = Vec3.create 0.0f 0.0f 12.0f
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.5f 0.0f 12.0f }
                   { Id = "soldier-2"; Position = Vec3.create 0.0f 0.0f 9.0f }
                   { Id = "soldier-3"; Position = Vec3.create 0.0f 0.0f 8.5f }
                   { Id = "soldier-4"; Position = Vec3.create 10.0f 0.0f -4.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -20.0f; Waypoints = Array.empty } |] }

    let seeded = Interop.CreateSurvivalScenario config
    let state =
        { seeded with
            BergenCache = CachedAt cachePos
            IsPatrolRouted = true
            Soldiers =
                seeded.Soldiers
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 80 }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 25; RevivedCap = 25 }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0 })) }

    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.zero }
               { ActorId = "soldier-2"; Steer = Vec3.create 0.0f 0.0f 1.0f }
               { ActorId = "soldier-3"; Steer = Vec3.create 0.0f 0.0f 1.0f } |])

    // Tick 1 (dt = 1.0s): soldier-2 moves 3.2m (80% speed -> Z=12.2, inside 1.75m),
    // but revived soldier-3 moves 1.0m (25% speed -> Z=9.5, 2.5m away > 1.75m). Still InProgress!
    let tick1 =
        Interop.Step state 1.0f [| PlayerCommandDto.ExtractSquad() |] sensors

    Assert.Equal(InProgress, tick1.State.Outcome)
    Assert.Equal(MissionOutcomeKind.InProgress, tick1.Snapshot.Outcome)
    Assert.Empty(tick1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadExtracted))

    // Tick 2 (dt = 1.0s): soldier-3 advances another 1.0m -> Z=10.5 (1.5m from cachePos <= 1.75m). Victory!
    let tick2 = Interop.Step tick1.State 1.0f Array.empty sensors

    let expectedExtracted = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ]
    let expectedLost = [ ActorId "soldier-4" ]

    Assert.Equal(Victory(expectedExtracted, expectedLost), tick2.State.Outcome)
    Assert.Equal(MissionOutcomeKind.Victory, tick2.Snapshot.Outcome)
    Assert.Equal<string[]>([| "soldier-1"; "soldier-2"; "soldier-3" |], tick2.Snapshot.ExtractedSoldierIds)
    Assert.Equal<string[]>([| "soldier-4" |], tick2.Snapshot.LostSoldierIds)

    let extractedEvents =
        tick2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadExtracted)
    Assert.Single(extractedEvents) |> ignore

    // Subsequent ticks after Victory hold final state steady and never emit duplicate SquadExtracted
    let postVictory =
        Interop.Step
            tick2.State
            1.0f
            [| PlayerCommandDto.Move("soldier-1", Vec3.create 20.0f 0.0f 20.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |]))

    Assert.Equal(Victory(expectedExtracted, expectedLost), postVictory.State.Outcome)
    Assert.Equal(tick2.State.ElapsedSeconds, postVictory.State.ElapsedSeconds)
    Assert.True((tick2.State.Soldiers = postVictory.State.Soldiers))
    Assert.Empty(postVictory.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadExtracted))
