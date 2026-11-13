module StayBehind.Core.Tests.BergenCachingTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Survival_scenario_seeds_soldiers_carrying_bergens_with_uncached_stash`` () =
    let config = Interop.DefaultSurvivalConfig()
    let initial = Interop.CreateSurvivalScenario config
    let snapshot = Interop.ToSnapshot initial

    Assert.Equal(Uncached, initial.BergenCache)
    Assert.False(snapshot.HasBergenCache)
    Assert.Equal(Vec3.zero, snapshot.BergenCachePosition)
    Assert.NotEmpty(snapshot.Soldiers)
    for soldier in snapshot.Soldiers do
        Assert.True(soldier.CarryingBergen, $"Expected {soldier.Id} to start with CarryingBergen = true")

[<Fact>]
let ``Carrying_bergen_reduces_move_speed_and_expands_patrol_detection_range`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let bergenConfig : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.0f
            MaxSightRange = 20.0f
            WeaponRange = 16.0f
            StartCarryingBergens = true
            Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 12.0f } |]
            Patrol = [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -11.0f; Waypoints = Array.empty } |] }

    let unencumberedConfig : SurvivalScenarioConfigDto =
        { bergenConfig with StartCarryingBergens = false }

    let bergenInitial = Interop.CreateSurvivalScenario bergenConfig
    let unencumberedInitial = Interop.CreateSurvivalScenario unencumberedConfig

    let dest = Vec3.create 0.0f 0.0f 20.0f
    let commands = [| PlayerCommandDto.Move("soldier-1", dest) |]
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 0.0f 0.0f 1.0f } |],
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 23.0f } |])

    let dt = 1.0f
    let bergenStep = Interop.Step bergenInitial dt commands sensors
    let unencumberedStep = Interop.Step unencumberedInitial dt commands sensors

    let bergenSoldier = bergenStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let unencumberedSoldier = unencumberedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")

    let bergenMoved = bergenSoldier.Position.Z - 12.0f
    let unencumberedMoved = unencumberedSoldier.Position.Z - 12.0f
    Assert.True(bergenMoved > 0.0f, $"Expected bergen soldier to move, moved {bergenMoved}")
    Assert.True(
        bergenMoved < unencumberedMoved,
        $"Expected pack-carrying soldier ({bergenMoved}) to move slower than unencumbered soldier ({unencumberedMoved})")
    Assert.Equal(bergenConfig.BaseMoveSpeed * 0.75f * dt, bergenMoved, 4)
    Assert.Equal(bergenConfig.BaseMoveSpeed * dt, unencumberedMoved, 4)

    let bergenPatrol = bergenStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let unencumberedPatrol = unencumberedStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, bergenPatrol.Posture)
    Assert.Equal(PatrolPostureKind.Patrolling, unencumberedPatrol.Posture)

[<Fact>]
let ``CacheBergens_establishes_CachedAt_and_clears_squad_bergen_penalties`` () =
    let config = Interop.DefaultSurvivalConfig()
    let initial = Interop.CreateSurvivalScenario config
    let s1Initial = initial.Soldiers.[ActorId "soldier-1"]
    let expectedCachePos = s1Initial.Position

    let cacheCommand = [| PlayerCommandDto.CacheBergens("soldier-1") |]
    let preview = Interop.PreviewCommands initial cacheCommand
    Assert.True(preview.HasBergenCache)
    Assert.Equal(expectedCachePos, preview.BergenCachePosition)
    for soldier in preview.Soldiers do
        Assert.False(soldier.CarryingBergen)

    let dest = Vec3.create (expectedCachePos.X + 10.0f) expectedCachePos.Y expectedCachePos.Z
    let stepCommands =
        [| PlayerCommandDto.CacheBergens("soldier-1")
           PlayerCommandDto.Move("soldier-1", dest) |]
    let sensors =
        SensorSnapshotDto(
            [| { ActorId = "soldier-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |])

    let dt = 0.5f
    let cachedStep = Interop.Step initial dt stepCommands sensors

    Assert.Equal(CachedAt expectedCachePos, cachedStep.State.BergenCache)
    Assert.True(cachedStep.Snapshot.HasBergenCache)
    Assert.Equal(expectedCachePos, cachedStep.Snapshot.BergenCachePosition)
    for soldier in cachedStep.Snapshot.Soldiers do
        Assert.False(soldier.CarryingBergen, $"Expected {soldier.Id} CarryingBergen = false after caching")

    let cachedEvents =
        cachedStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.BergensCached)
    let ev = Assert.Single(cachedEvents)
    Assert.Equal("soldier-1", ev.ActorId)
    Assert.Equal(expectedCachePos, ev.Position)

    let s1After = cachedStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(expectedCachePos.X + config.BaseMoveSpeed * dt, s1After.Position.X, 4)

    // Subsequent CacheBergens commands must be ignored and keep original cache position
    let repeatStep =
        Interop.Step cachedStep.State 0.5f [| PlayerCommandDto.CacheBergens("soldier-2") |] (SensorSnapshotDto(Array.empty))
    Assert.Equal(CachedAt expectedCachePos, repeatStep.State.BergenCache)
    Assert.Equal(expectedCachePos, repeatStep.Snapshot.BergenCachePosition)
    Assert.Empty(repeatStep.Events |> Array.filter (fun e -> e.Kind = SimEventKind.BergensCached))
