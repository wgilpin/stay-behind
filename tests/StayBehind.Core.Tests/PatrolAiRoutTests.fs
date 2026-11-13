module StayBehind.Core.Tests.PatrolAiRoutTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``Unrouted_patrol_walks_waypoints_then_engages_spotted_squad_with_cover_fire`` () =
    let wp1 = Vec3.create 4.5f 0.0f -12.0f
    let wp2 = Vec3.create 0.0f 0.0f -12.0f
    let config : PatrolAiScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 18.0f
          WeaponCooldownSeconds = 0.75f
          WeaponDamage = 25
          Seed = 505u
          PatrolRetreatExit = Vec3.create 0.0f 0.0f -26.0f
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 12.0f }
               { Id = "soldier-2"; Position = Vec3.create 2.0f 0.0f 14.0f } |]
          Patrol =
            [| { Id = "patrol-1"
                 Position = Vec3.create 0.0f 0.0f -12.0f
                 Waypoints = [| wp1; wp2 |] } |] }

    let initial = Interop.CreatePatrolAiScenario config

    // Tick 1 & 2 (dt = 0.5s each): zero spotted soldiers -> patrol-1 walks toward wp1 in Patrolling posture without firing
    let patrolWalkSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |],
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 24.0f } |])

    let tick1 = Interop.Step initial 0.5f Array.empty patrolWalkSensors
    let p1Tick1 = tick1.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Patrolling, p1Tick1.Posture)
    Assert.Equal(2.25f, p1Tick1.Position.X, 4)
    Assert.Equal(-12.0f, p1Tick1.Position.Z, 4)
    Assert.Equal(wp1, p1Tick1.CurrentWaypoint)
    Assert.Empty(tick1.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Tick 2 reaches wp1 (4.5, 0, -12) and advances CurrentWaypoint to wp2
    let tick2 = Interop.Step tick1.State 0.5f Array.empty patrolWalkSensors
    let p1Tick2 = tick2.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Patrolling, p1Tick2.Posture)
    Assert.Equal(wp1.X, p1Tick2.Position.X, 4)
    Assert.Equal(wp2, p1Tick2.CurrentWaypoint)
    Assert.Empty(tick2.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Tick 3: soldier-1 is spotted within MaxSightRange (24m <= 28m) but outside WeaponRange (24m > 18m)
    // -> patrol-1 enters Engaging posture and advances along NavSteer without firing
    let steerSouth = Vec3.create 0.0f 0.0f 1.0f
    let coverNormal = Vec3.create 0.0f 0.0f 1.0f
    let approachSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-1"; Steer = steerSouth } |],
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 24.0f } |],
            [| { ActorId = "patrol-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let tick3 = Interop.Step tick2.State 0.5f Array.empty approachSensors
    let p1Tick3 = tick3.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, p1Tick3.Posture)
    Assert.Equal(CoverGrade.None, p1Tick3.CoverGrade)
    Assert.True(p1Tick3.Position.Z > wp1.Z)
    Assert.Empty(tick3.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // Tick 4: now both soldier-1 (15m) and soldier-2 (19m) have LOS within WeaponRange (18m)
    // -> patrol-1 stops, snaps to AdjacentCover, and fires deterministically at nearest spotted soldier (soldier-1)
    let engageSensors =
        SensorSnapshotDto(
            [| { ActorId = "patrol-1"; Steer = steerSouth } |],
            [| { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 15.0f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 17.0f } |],
            [| { ActorId = "patrol-1"
                 Grade = CoverGrade.Partial
                 Normal = coverNormal } |])

    let tick4 = Interop.Step tick3.State 0.25f Array.empty engageSensors
    let p1Tick4 = tick4.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(PatrolPostureKind.Engaging, p1Tick4.Posture)
    Assert.Equal(p1Tick3.Position, p1Tick4.Position)
    Assert.Equal(CoverGrade.Partial, p1Tick4.CoverGrade)
    Assert.Equal(coverNormal, p1Tick4.CoverNormal)
    Assert.Equal(config.WeaponCooldownSeconds, p1Tick4.WeaponCooldown, 4)

    let shotsTick4 = tick4.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)
    let shot4 = Assert.Single(shotsTick4)
    Assert.Equal("patrol-1", shot4.ActorId)
    Assert.Equal("soldier-1", shot4.TargetId)

    // Cooldown gating: next 0.25s tick (< 0.75s) must not fire
    let tick5 = Interop.Step tick4.State 0.25f Array.empty engageSensors
    Assert.Empty(tick5.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired))

    // After cooldown expires (+0.6s -> 0.85s >= 0.75s), patrol-1 fires again
    let tick6 = Interop.Step tick5.State 0.6f Array.empty engageSensors
    let shotsTick6 = tick6.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired)
    let shot6 = Assert.Single(shotsTick6)
    Assert.Equal("patrol-1", shot6.ActorId)
    Assert.Equal("soldier-1", shot6.TargetId)

[<Fact>]
let ``All_four_soldiers_downed_sets_Outcome_to_Defeat`` () =
    let config : PatrolAiScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.25f
          WeaponDamage = 100
          Seed = 606u
          PatrolRetreatExit = Vec3.create 0.0f 0.0f -26.0f
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f }
               { Id = "soldier-2"; Position = Vec3.create -2.0f 0.0f 6.0f }
               { Id = "soldier-3"; Position = Vec3.create 2.0f 0.0f 6.0f }
               { Id = "soldier-4"; Position = Vec3.create 6.0f 0.0f 6.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create -3.0f 0.0f -1.0f; Waypoints = Array.empty }
               { Id = "patrol-2"; Position = Vec3.create 3.0f 0.0f -1.0f; Waypoints = Array.empty } |] }

    let mutable state = Interop.CreatePatrolAiScenario config

    // Only patrol sightlines are open (e.g. patrol outranges or fires unopposed from ambush)
    let sensors =
        SensorSnapshotDto(
            Array.empty,
            [| for p in config.Patrol do
                   for s in config.Soldiers do
                       yield
                           { ObserverId = p.Id
                             TargetId = s.Id
                             HasLineOfSight = true
                             TargetCover = CoverGrade.None
                             Distance = Vec3.distance p.Position s.Position } |])

    let mutable defeatEvents = 0
    let mutable sawDefeatTick = false
    let mutable tick = 0

    while not sawDefeatTick && tick < 20 do
        tick <- tick + 1
        let res = Interop.Step state 0.5f Array.empty sensors
        state <- res.State

        for ev in res.Events do
            if ev.Kind = SimEventKind.SquadDefeated then
                defeatEvents <- defeatEvents + 1

        let allDown = res.Snapshot.Soldiers |> Array.forall (fun s -> s.Hp = 0)
        if allDown then
            sawDefeatTick <- true
            Assert.Equal(Defeat, res.State.Outcome)
            Assert.Equal(MissionOutcomeKind.Defeat, res.Snapshot.Outcome)
        else
            Assert.Equal(InProgress, res.State.Outcome)
            Assert.Equal(MissionOutcomeKind.InProgress, res.Snapshot.Outcome)

    Assert.True(sawDefeatTick, "Expected all four soldiers to reach 0 HP")
    Assert.Equal(1, defeatEvents)

    // Subsequent tick must keep Outcome = Defeat and must NOT emit SquadDefeated a second time
    let afterDefeat = Interop.Step state 0.5f Array.empty sensors
    Assert.Equal(Defeat, afterDefeat.State.Outcome)
    Assert.Equal(MissionOutcomeKind.Defeat, afterDefeat.Snapshot.Outcome)
    Assert.Empty(afterDefeat.Events |> Array.filter (fun e -> e.Kind = SimEventKind.SquadDefeated))

[<Fact>]
let ``Exceeding_fifty_percent_patrol_casualties_transitions_survivors_to_Routing_and_halts_patrol_fire`` () =
    let retreatExit = Vec3.create 0.0f 0.0f -26.0f
    let config : PatrolAiScenarioConfigDto =
        { BaseMoveSpeed = 4.5f
          ArrivalRadius = 0.25f
          MaxSightRange = 28.0f
          WeaponRange = 22.0f
          WeaponCooldownSeconds = 0.5f
          WeaponDamage = 100
          Seed = 707u
          PatrolRetreatExit = retreatExit
          Soldiers =
            [| { Id = "soldier-1"; Position = Vec3.create -1.0f 0.0f 6.0f } |]
          Patrol =
            [| { Id = "patrol-1"; Position = Vec3.create -1.0f 0.0f -4.0f; Waypoints = Array.empty }
               { Id = "patrol-2"; Position = Vec3.create 0.0f 0.0f -5.0f; Waypoints = Array.empty }
               { Id = "patrol-3"; Position = Vec3.create 1.0f 0.0f -6.0f; Waypoints = Array.empty }
               { Id = "patrol-4"; Position = Vec3.create 2.0f 0.0f -7.0f; Waypoints = Array.empty }
               { Id = "patrol-5"; Position = Vec3.create 3.0f 0.0f -8.0f; Waypoints = Array.empty }
               { Id = "patrol-6"; Position = Vec3.create 4.0f 0.0f -9.0f; Waypoints = Array.empty } |] }

    let seeded = Interop.CreatePatrolAiScenario config
    // Seed 3/6 (50%) already downed, with 3 living survivors (patrol-4..6)
    let threeDowned =
        seeded.Patrol
        |> Map.change (ActorId "patrol-1") (Option.map (fun p -> { p with Hp = 0 }))
        |> Map.change (ActorId "patrol-2") (Option.map (fun p -> { p with Hp = 0 }))
        |> Map.change (ActorId "patrol-3") (Option.map (fun p -> { p with Hp = 0 }))

    // Make soldier-1 resilient (high Hp via state update) and give soldier-1 partial cover while aiming at patrol-4
    let tankSoldier =
        seeded.Soldiers
        |> Map.change (ActorId "soldier-1") (Option.map (fun s -> { s with Hp = 1000 }))

    let mutable state = { seeded with Patrol = threeDowned; Soldiers = tankSoldier }

    let steerNorth = Vec3.create 0.0f 0.0f -1.0f
    // First test 50% (3/6 downed): patrol-4..6 have LOS to soldier-1, soldier-1 has LOS ONLY to patrol-4 (initially false so we observe 3/6 stays active!)
    let fiftyPercentSensors =
        SensorSnapshotDto(
            [| for p in config.Patrol -> { ActorId = p.Id; Steer = steerNorth } |],
            [| for p in config.Patrol do
                   yield
                       { ObserverId = p.Id
                         TargetId = "soldier-1"
                         HasLineOfSight = true
                         TargetCover = CoverGrade.None
                         Distance = Vec3.distance p.Position (Vec3.create -1.0f 0.0f 6.0f) } |])

    let tickAtFiftyPercent = Interop.Step state 0.5f Array.empty fiftyPercentSensors
    state <- tickAtFiftyPercent.State

    Assert.False(tickAtFiftyPercent.State.IsPatrolRouted)
    Assert.False(tickAtFiftyPercent.Snapshot.IsPatrolRouted)
    Assert.Empty(tickAtFiftyPercent.Events |> Array.filter (fun e -> e.Kind = SimEventKind.PatrolRouted))
    for p in tickAtFiftyPercent.Snapshot.Patrol do
        if p.Hp > 0 then
            Assert.Equal(PatrolPostureKind.Engaging, p.Posture)
    // Survivors at 50% casualties still return fire!
    Assert.NotEmpty(
        tickAtFiftyPercent.Events
        |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId.StartsWith("patrol-")))

    // Now soldier-1 has clear LOS to patrol-4 (with soldier-1 WeaponDamage=100, open sightline -> keep stepping until patrol-4 hits 0 HP)
    let combatSensors =
        SensorSnapshotDto(
            [| for p in config.Patrol -> { ActorId = p.Id; Steer = steerNorth } |],
            [| yield
                   { ObserverId = "soldier-1"
                     TargetId = "patrol-4"
                     HasLineOfSight = true
                     TargetCover = CoverGrade.None
                     Distance = Vec3.distance (Vec3.create -1.0f 0.0f 6.0f) (Vec3.create 2.0f 0.0f -7.0f) }
               for p in config.Patrol do
                   yield
                       { ObserverId = p.Id
                         TargetId = "soldier-1"
                         HasLineOfSight = true
                         TargetCover = CoverGrade.None
                         Distance = Vec3.distance p.Position (Vec3.create -1.0f 0.0f 6.0f) } |],
            [| { ActorId = "patrol-5"; Grade = CoverGrade.Partial; Normal = Vec3.create 0.0f 0.0f 1.0f } |])

    let mutable routEvents = 0
    let mutable sawRoutTick = false
    let mutable patrolShotsAfterRout = 0
    let mutable tick = 0

    while not sawRoutTick && tick < 20 do
        tick <- tick + 1
        let res = Interop.Step state 0.5f Array.empty combatSensors
        state <- res.State

        for ev in res.Events do
            if ev.Kind = SimEventKind.PatrolRouted then
                routEvents <- routEvents + 1

        let downedCount = res.Snapshot.Patrol |> Array.filter (fun p -> p.Hp = 0) |> Array.length
        if downedCount >= 4 then
            sawRoutTick <- true
            Assert.True(res.State.IsPatrolRouted)
            Assert.True(res.Snapshot.IsPatrolRouted)
            Assert.Equal(InProgress, res.State.Outcome)
            Assert.Equal(MissionOutcomeKind.InProgress, res.Snapshot.Outcome)

            // On the exact rout tick, surviving patrol members are Routing, have no cover, and did NOT fire
            for p in res.Snapshot.Patrol do
                if p.Hp > 0 then
                    Assert.Equal(PatrolPostureKind.Routing, p.Posture)
                    Assert.Equal(CoverGrade.None, p.CoverGrade)
            for ev in res.Events do
                if ev.Kind = SimEventKind.ShotFired && ev.ActorId.StartsWith("patrol-") then
                    patrolShotsAfterRout <- patrolShotsAfterRout + 1

    Assert.True(sawRoutTick, "Expected 4th patrol member to hit 0 HP")
    Assert.Equal(1, routEvents)
    Assert.Equal(0, patrolShotsAfterRout)

    // Subsequent ticks: PatrolRouted is NOT emitted again, patrol remains silent, and living survivors advance toward retreatExit
    let p5Before = state.Patrol.[ActorId "patrol-5"].Position
    let postRout = Interop.Step state 1.0f Array.empty combatSensors
    let p5After = postRout.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-5")

    Assert.True(postRout.Snapshot.IsPatrolRouted)
    Assert.Equal(PatrolPostureKind.Routing, p5After.Posture)
    Assert.True(p5After.Position.Z < p5Before.Z, $"Expected patrol-5 to retreat north from {p5Before.Z} to {p5After.Position.Z}")
    Assert.Empty(postRout.Events |> Array.filter (fun e -> e.Kind = SimEventKind.PatrolRouted))
    Assert.Empty(postRout.Events |> Array.filter (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId.StartsWith("patrol-")))
