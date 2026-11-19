module StayBehind.Core.Tests.Slice1ScenarioTests

open StayBehind.Core
open Xunit

[<Fact>]
let ``DefaultSlice1Config_seeds_sunken_lane_squad_drone_operator_and_six_farmstead_patrol_routes`` () =
    let legacySurvival = Interop.DefaultSurvivalConfig()
    Assert.Equal(4, legacySurvival.Soldiers.Length)
    Assert.Equal(6.0f, legacySurvival.Soldiers.[0].Position.Z, 4)

    let config : Slice1ScenarioConfigDto = Interop.DefaultSlice1Config()
    let state = Interop.CreateSlice1Scenario config
    let snapshot = Interop.ToSnapshot state

    Assert.Equal(WeatherCondition.Clear, snapshot.Weather)
    Assert.Equal(Simulation.DefaultMaxSightRange, snapshot.EffectiveSightRange, 4)
    Assert.False(snapshot.HasBergenCache)
    Assert.Equal(2, snapshot.FirstAidKits)
    Assert.False(snapshot.IsPatrolRouted)
    Assert.Equal(MissionOutcomeKind.InProgress, snapshot.Outcome)

    // Four squadmates spawn in the southern sunken lane (Z >= 12m, flanked by banks at X = +/-6m)
    Assert.Equal(4, snapshot.Soldiers.Length)
    for soldier in snapshot.Soldiers do
        Assert.Equal(100, soldier.Hp)
        Assert.Equal(100, soldier.RevivedCap)
        Assert.True(soldier.CarryingBergen)
        Assert.Equal(1.0f, soldier.Food, 4)
        Assert.Equal(1.0f, soldier.Hydration, 4)
        Assert.Equal(1.0f, soldier.Warmth, 4)
        Assert.Equal(1.0f, soldier.Dryness, 4)
        Assert.Equal(100.0f, soldier.MaxStamina, 4)
        Assert.Equal(100.0f, soldier.Stamina, 4)
        Assert.Equal(1.0f, soldier.AccuracyMultiplier, 4)
        Assert.True(soldier.Position.Z >= 12.0f && soldier.Position.Z <= 22.0f)
        Assert.True(soldier.Position.X >= -5.5f && soldier.Position.X <= 5.5f)

    // soldier-1 is assigned as the Grounded 100%-battery drone operator
    Assert.True(snapshot.HasDrone)
    Assert.Equal("soldier-1", snapshot.Drone.OperatorId)
    Assert.Equal(DroneFlightMode.Grounded, snapshot.Drone.FlightMode)
    Assert.Equal(1.0f, snapshot.Drone.Battery, 4)

    // Six Russian patrol members spawn with two-hit HP (60), weaker weapons (10 dmg @ 1.15s cooldown), and farmstead waypoint loops
    Assert.Equal(35, config.WeaponDamage)
    Assert.Equal(10, config.PatrolWeaponDamage)
    Assert.Equal(0.55f, config.SoldierWeaponCooldownSeconds, 4)
    Assert.Equal(1.15f, config.WeaponCooldownSeconds, 4)
    Assert.Equal(60, config.PatrolHp)

    Assert.Equal(6, snapshot.Patrol.Length)
    for patrol in snapshot.Patrol do
        Assert.Equal(60, patrol.Hp)
        Assert.False(patrol.IsSpotted)
        Assert.Equal(PatrolPostureKind.Patrolling, patrol.Posture)
        Assert.True(patrol.HasWaypoint)

    Assert.Equal(6, config.Patrol.Length)
    for patrolCfg in config.Patrol do
        Assert.True(patrolCfg.Waypoints.Length >= 3)

[<Fact>]
let ``Slice1_scenario_completes_cache_drone_recon_weather_rout_and_extraction_loop`` () =
    let mutable state = Interop.CreateSlice1Scenario(Interop.DefaultSlice1Config())
    let initialSnap = Interop.ToSnapshot state
    let s1Initial = initialSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")

    // 1. Cache bergens in the southern sunken lane while adjacent to SunkenLaneBankWest cover
    let sunkenLaneCover =
        SensorSnapshotDto(
            Array.empty,
            Array.empty,
            [| { ActorId = "soldier-1"
                 Grade = CoverGrade.Partial
                 Normal = Vec3.create -1.0f 0.0f 0.0f } |])

    let cacheStep =
        Interop.Step
            state
            0.25f
            [| PlayerCommandDto.CacheBergens("soldier-1") |]
            sunkenLaneCover
    state <- cacheStep.State

    Assert.True(cacheStep.Snapshot.HasBergenCache)
    Assert.Equal(s1Initial.Position, cacheStep.Snapshot.BergenCachePosition)
    Assert.Contains(cacheStep.Events, fun e -> e.Kind = SimEventKind.BergensCached && e.ActorId = "soldier-1")
    for s in cacheStep.Snapshot.Soldiers do
        Assert.False(s.CarryingBergen)
    let s1Cached = cacheStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.True(s1Cached.InCover)

    // 2. Launch drone from soldier-1 to scout behind FarmShed (patrol-4)
    let reconTarget = Vec3.create -3.5f 0.0f -12.0f
    let launchStep =
        Interop.Step
            state
            0.5f
            [| PlayerCommandDto.PilotDrone("soldier-1", reconTarget) |]
            sunkenLaneCover
    state <- launchStep.State
    Assert.Equal(DroneFlightMode.Piloted, launchStep.Snapshot.Drone.FlightMode)

    for _ in 1 .. 6 do
        let flyStep = Interop.Step state 0.5f Array.empty sunkenLaneCover
        state <- flyStep.State

    let droneSightlines =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-4"
                 HasLineOfSight = false
                 TargetCover = CoverGrade.None
                 Distance = 29.0f }
               { ObserverId = Simulation.DroneObserverId
                 TargetId = "patrol-4"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 4.0f } |],
            sunkenLaneCover.AdjacentCover)

    let reconStep = Interop.Step state 0.25f Array.empty droneSightlines
    state <- reconStep.State
    let p4Recon = reconStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-4")
    Assert.True(p4Recon.IsSpotted)
    Assert.Equal(DroneFlightMode.Piloted, reconStep.Snapshot.Drone.FlightMode)
    Assert.True(reconStep.Snapshot.Drone.SignalQuality > 0.0f)

    // 3. Shift weather: Snow tightens sight range & drone max range; Rain forces drone Grounded; Clear restores range
    let snowStep =
        Interop.Step
            state
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Snow) |]
            droneSightlines
    state <- snowStep.State
    Assert.Equal(WeatherCondition.Snow, snowStep.Snapshot.Weather)
    Assert.Equal(Simulation.DefaultMaxSightRange * 0.80f, snowStep.Snapshot.EffectiveSightRange, 3)
    Assert.Equal(Simulation.DefaultDroneMaxRange * 0.65f, snowStep.Snapshot.Drone.MaxRange, 3)

    let rainStep =
        Interop.Step
            state
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Rain) |]
            droneSightlines
    state <- rainStep.State
    Assert.Equal(WeatherCondition.Rain, rainStep.Snapshot.Weather)
    Assert.Equal(DroneFlightMode.Grounded, rainStep.Snapshot.Drone.FlightMode)
    let s1Rain = rainStep.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(SoldierStance.Standing, s1Rain.Stance)

    let clearStep =
        Interop.Step
            state
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Clear) |]
            sunkenLaneCover
    state <- clearStep.State
    Assert.Equal(WeatherCondition.Clear, clearStep.Snapshot.Weather)
    Assert.Equal(Simulation.DefaultMaxSightRange, clearStep.Snapshot.EffectiveSightRange, 3)

    // 4. Conduct ground cover combat until all 6 patrol members are eliminated (100% wipe -> IsPatrolRouted = true)
    let targets = [| "patrol-1"; "patrol-2"; "patrol-3"; "patrol-4"; "patrol-5"; "patrol-6" |]
    let mutable routEventSeen = false
    let mutable checkedFourDown = false
    let mutable checkedFiveDown = false
    let mutable ticks = 0

    while not (Interop.ToSnapshot state).IsPatrolRouted && ticks < 120 do
        ticks <- ticks + 1
        let snap = Interop.ToSnapshot state
        let nextLivingTarget =
            targets
            |> Array.tryFind (fun pid ->
                snap.Patrol |> Array.exists (fun p -> p.Id = pid && p.Hp > 0))

        let commands =
            match nextLivingTarget with
            | Some pid ->
                [| PlayerCommandDto.Attack("soldier-1", pid)
                   PlayerCommandDto.Attack("soldier-2", pid)
                   PlayerCommandDto.Attack("soldier-3", pid)
                   PlayerCommandDto.Attack("soldier-4", pid) |]
            | None -> Array.empty

        let combatSightlines =
            [| for s in snap.Soldiers do
                   if s.Hp > 0 then
                       for pid in targets do
                           yield
                               { ObserverId = s.Id
                                 TargetId = pid
                                 HasLineOfSight = true
                                 TargetCover = CoverGrade.None
                                 Distance = 12.0f } |]

        let combatCover =
            [| for s in snap.Soldiers do
                   if s.Hp > 0 then
                       yield
                           { ActorId = s.Id
                             Grade = CoverGrade.Partial
                             Normal = Vec3.create 0.0f 0.0f -1.0f } |]

        let stepRes = Interop.Step state 0.5f commands (SensorSnapshotDto(Array.empty, combatSightlines, combatCover))
        state <- stepRes.State
        let downedSoFar = stepRes.Snapshot.Patrol |> Array.filter (fun p -> p.Hp <= 0) |> Array.length
        if downedSoFar = 4 then
            checkedFourDown <- true
            Assert.False(stepRes.Snapshot.IsPatrolRouted)
        elif downedSoFar = 5 then
            checkedFiveDown <- true
            Assert.False(stepRes.Snapshot.IsPatrolRouted)
        if stepRes.Events |> Array.exists (fun e -> e.Kind = SimEventKind.PatrolRouted) then
            routEventSeen <- true

    let routedSnap = Interop.ToSnapshot state
    Assert.True(checkedFourDown || checkedFiveDown)
    Assert.True(routedSnap.IsPatrolRouted)
    Assert.True(routEventSeen)
    let downedPatrolCount = routedSnap.Patrol |> Array.filter (fun p -> p.Hp <= 0) |> Array.length
    Assert.Equal(6, downedPatrolCount)

    // 5. Order squad Extract back to CachedAt and step until Victory
    let cachePos = routedSnap.BergenCachePosition
    let mutable extractIssued = false
    let mutable extractTicks = 0
    while (Interop.ToSnapshot state).Outcome = MissionOutcomeKind.InProgress && extractTicks < 40 do
        extractTicks <- extractTicks + 1
        let snap = Interop.ToSnapshot state
        let steers =
            [| for s in snap.Soldiers do
                   if s.Hp > 0 then
                       let dir = Vec3.normalize (Vec3.sub cachePos s.Position)
                       yield { ActorId = s.Id; Steer = dir } |]
        let cmds =
            if not extractIssued then
                extractIssued <- true
                [| PlayerCommandDto.ExtractSquad() |]
            else
                Array.empty
        let res = Interop.Step state 0.5f cmds (SensorSnapshotDto(steers))
        state <- res.State

    let finalSnap = Interop.ToSnapshot state
    Assert.Equal(MissionOutcomeKind.Victory, finalSnap.Outcome)
    let livingIds =
        finalSnap.Soldiers |> Array.filter (fun s -> s.Hp > 0) |> Array.map (fun s -> s.Id) |> Array.sort
    let downedIds =
        finalSnap.Soldiers |> Array.filter (fun s -> s.Hp <= 0) |> Array.map (fun s -> s.Id) |> Array.sort
    Assert.Equal<string[]>(livingIds, finalSnap.ExtractedSoldierIds |> Array.sort)
    Assert.Equal<string[]>(downedIds, finalSnap.LostSoldierIds |> Array.sort)
    Assert.Equal(4, finalSnap.ExtractedSoldierIds.Length + finalSnap.LostSoldierIds.Length)

[<Fact>]
let ``DefaultSlice1Config_keeps_patrol_routes_outside_sunken_lane_detection_and_sightlines`` () =
    let config = Interop.DefaultSlice1Config()
    let bergenDetectionLimit = config.MaxSightRange * Ai.BergenDetectionRangeMultiplier

    // Every initial patrol spawn and patrol waypoint must remain outside sunken-lane Bergen detection range.
    for patrol in config.Patrol do
        let points = Array.append [| patrol.Position |] patrol.Waypoints
        for pt in points do
            for soldier in config.Soldiers do
                let dist = Vec3.distance (Vec3.flattenXZ pt) (Vec3.flattenXZ soldier.Position)
                Assert.True(
                    dist > bergenDetectionLimit,
                    $"Patrol {patrol.Id} point ({pt.X}, {pt.Z}) is {dist:F2}m from {soldier.Id} (<= {bergenDetectionLimit:F2}m).")

    // Stepping 20s with squads idle in the sunken lane and unobstructed sightlines must produce zero detection or shots.
    let mutable state = Interop.CreateSlice1Scenario config
    for _ in 1 .. 40 do
        let snap = Interop.ToSnapshot state
        let steers =
            [| for p in snap.Patrol do
                   if p.HasWaypoint then
                       let dir = Vec3.normalize (Vec3.sub p.CurrentWaypoint p.Position)
                       yield { ActorId = p.Id; Steer = dir } |]
        let sightlines =
            [| for s in snap.Soldiers do
                   for p in snap.Patrol do
                       let dist = Vec3.distance s.Position p.Position
                       yield
                           { ObserverId = s.Id
                             TargetId = p.Id
                             HasLineOfSight = true
                             TargetCover = CoverGrade.None
                             Distance = dist }
                       yield
                           { ObserverId = p.Id
                             TargetId = s.Id
                             HasLineOfSight = true
                             TargetCover = CoverGrade.None
                             Distance = dist } |]
        let stepRes = Interop.Step state 0.5f Array.empty (SensorSnapshotDto(steers, sightlines, Array.empty))
        state <- stepRes.State
        Assert.DoesNotContain(stepRes.Events, fun e -> e.Kind = SimEventKind.ShotFired)

    let afterSnap = Interop.ToSnapshot state
    for p in afterSnap.Patrol do
        Assert.False(p.IsSpotted)
        Assert.Equal(PatrolPostureKind.Patrolling, p.Posture)
    for s in afterSnap.Soldiers do
        Assert.Equal(100, s.Hp)

[<Fact>]
let ``Slice1_squad_fire_deals_more_damage_and_faster_cadence_than_patrol_against_lower_enemy_hp`` () =
    let baseCfg = Interop.DefaultSlice1Config()
    let cfg : Slice1ScenarioConfigDto =
        { baseCfg with
            StartCarryingBergens = false
            Soldiers = [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -6.0f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 0.0f 0.0f -8.0f; Waypoints = Array.empty }
                   { Id = "patrol-3"; Position = Vec3.create 2.0f 0.0f -9.0f; Waypoints = Array.empty }
                   { Id = "patrol-4"; Position = Vec3.create -2.0f 0.0f -10.0f; Waypoints = Array.empty } |] }
    let mutable state = Interop.CreateSlice1Scenario cfg

    let sensors =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = "soldier-1"
                 TargetId = "patrol-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 6.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-2"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-3"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 9.0f }
               { ObserverId = "soldier-1"
                 TargetId = "patrol-4"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f }
               { ObserverId = "patrol-1"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 6.0f }
               { ObserverId = "patrol-2"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 8.0f }
               { ObserverId = "patrol-3"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 9.0f }
               { ObserverId = "patrol-4"
                 TargetId = "soldier-1"
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = 10.0f } |],
            Array.empty)

    let mutable soldierDamageSeen = false
    let mutable patrolDamageSeen = false
    let mutable firstSoldierShotChecked = false
    let mutable ticks = 0
    while (not soldierDamageSeen || not patrolDamageSeen) && ticks < 60 do
        ticks <- ticks + 1
        let res = Interop.Step state 0.05f Array.empty sensors
        state <- res.State
        for ev in res.Events do
            if ev.Kind = SimEventKind.ActorDamaged then
                if ev.ActorId = "patrol-1" || ev.ActorId = "patrol-2" then
                    Assert.Equal(35, ev.Damage)
                    soldierDamageSeen <- true
                elif ev.ActorId = "soldier-1" then
                    Assert.Equal(10, ev.Damage)
                    patrolDamageSeen <- true

        let s1 = res.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
        if not firstSoldierShotChecked && (res.Events |> Array.exists (fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1")) then
            firstSoldierShotChecked <- true
            Assert.Equal(0.55f, s1.WeaponCooldown, 4)

    Assert.True(firstSoldierShotChecked)
    Assert.True(soldierDamageSeen)
    Assert.True(patrolDamageSeen)

