module StayBehind.Core.Tests.WeatherModifierTests

open StayBehind.Core
open Xunit

let private createWeatherScenario () : SimulationState =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.5f
            MaxSightRange = 20.0f
            WeaponRange = 22.0f
            WeaponCooldownSeconds = 0.5f
            WeaponDamage = 25
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create 0.0f 0.0f 0.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create 0.0f 0.0f -15.5f; Waypoints = Array.empty } |] }
    Interop.CreateSurvivalScenario config

let private makeSightline (observerId: string) (targetId: string) (distance: float32) : SightlineEntryDto =
    { ObserverId = observerId
      TargetId = targetId
      HasLineOfSight = true
      TargetCover = CoverGrade.None
      Distance = distance }

[<Fact>]
let ``Weather_scales_effective_sight_range_and_expands_snow_patrol_detection`` () =
    let initial = createWeatherScenario ()

    // Clear (1.0x -> 20.0m): patrol at 19.0m is spotted, engageable, and detects soldier
    let clearSensors19 =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline "soldier-1" "patrol-1" 19.0f
               makeSightline "patrol-1" "soldier-1" 19.0f |])
    let clearStep =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Clear)
               PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            clearSensors19
    let pClear = clearStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(WeatherCondition.Clear, clearStep.Snapshot.Weather)
    Assert.Equal(20.0f, clearStep.Snapshot.EffectiveSightRange, 3)
    Assert.True(pClear.IsSpotted)
    Assert.Equal(PatrolPostureKind.Engaging, pClear.Posture)
    Assert.Contains(clearStep.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1")

    // Rain (0.75x -> 15.0m): 14.5m is spotted/engageable; 15.5m is unspotted and out of weapon ceiling
    let rainInside =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Rain)
               PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 14.5f
                   makeSightline "patrol-1" "soldier-1" 14.5f |]))
    let pRainIn = rainInside.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(WeatherCondition.Rain, rainInside.Snapshot.Weather)
    Assert.Equal(15.0f, rainInside.Snapshot.EffectiveSightRange, 3)
    Assert.True(pRainIn.IsSpotted)
    Assert.Contains(rainInside.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1")

    let rainOutside =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Rain)
               PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 15.5f
                   makeSightline "patrol-1" "soldier-1" 15.5f |]))
    let pRainOut = rainOutside.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.False(pRainOut.IsSpotted)
    Assert.Equal(PatrolPostureKind.Patrolling, pRainOut.Posture)
    Assert.DoesNotContain(rainOutside.Events, fun e -> e.Kind = SimEventKind.ShotFired)

    // Fog (0.50x -> 10.0m): 9.5m spotted/engageable; 10.5m unspotted and out of ceiling
    let fogInside =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Fog)
               PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 9.5f
                   makeSightline "patrol-1" "soldier-1" 9.5f |]))
    let pFogIn = fogInside.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(WeatherCondition.Fog, fogInside.Snapshot.Weather)
    Assert.Equal(10.0f, fogInside.Snapshot.EffectiveSightRange, 3)
    Assert.True(pFogIn.IsSpotted)
    Assert.Contains(fogInside.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1")

    let fogOutside =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Fog)
               PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 10.5f
                   makeSightline "patrol-1" "soldier-1" 10.5f |]))
    let pFogOut = fogOutside.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.False(pFogOut.IsSpotted)
    Assert.Equal(PatrolPostureKind.Patrolling, pFogOut.Posture)
    Assert.DoesNotContain(fogOutside.Events, fun e -> e.Kind = SimEventKind.ShotFired)

    // Snow (0.80x -> 16.0m, patrol detection against squadmates * 1.20x -> 19.2m):
    // At 18.5m (> 16.0m, <= 19.2m): squad does NOT spot or shoot patrol, but patrol DOES detect soldier
    let snowTrackRange =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Snow)
               PlayerCommandDto.Attack("soldier-1", "patrol-1") |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 18.5f
                   makeSightline "patrol-1" "soldier-1" 18.5f |]))
    let pSnowTrack = snowTrackRange.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.Equal(WeatherCondition.Snow, snowTrackRange.Snapshot.Weather)
    Assert.Equal(16.0f, snowTrackRange.Snapshot.EffectiveSightRange, 3)
    Assert.False(pSnowTrack.IsSpotted)
    Assert.Equal(PatrolPostureKind.Engaging, pSnowTrack.Posture)
    Assert.DoesNotContain(snowTrackRange.Events, fun e -> e.Kind = SimEventKind.ShotFired && e.ActorId = "soldier-1")

    // Beyond 19.2m (e.g. 19.5m) under Snow, patrol does not detect soldier
    let snowBeyondTracks =
        Interop.Step
            initial
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Snow) |]
            (SensorSnapshotDto(
                Array.empty,
                [| makeSightline "soldier-1" "patrol-1" 19.5f
                   makeSightline "patrol-1" "soldier-1" 19.5f |]))
    let pSnowBeyond = snowBeyondTracks.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    Assert.False(pSnowBeyond.IsSpotted)
    Assert.Equal(PatrolPostureKind.Patrolling, pSnowBeyond.Posture)

[<Fact>]
let ``Rain_and_Fog_reject_PilotDrone_and_force_airborne_drones_to_Grounded`` () =
    let initial = createWeatherScenario ()
    let target = Vec3.create 0.0f 0.0f -10.0f

    // Launch rejected in Rain
    let rainLaunch =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Rain)
               PlayerCommandDto.PilotDrone("soldier-1", target) |]
            (SensorSnapshotDto(Array.empty))
    let s1Rain = rainLaunch.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.Grounded, rainLaunch.Snapshot.Drone.FlightMode)
    Assert.Equal(OrderKind.Hold, s1Rain.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Rain.Stance)

    // Launch rejected in Fog
    let fogLaunch =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Fog)
               PlayerCommandDto.PilotDrone("soldier-1", target) |]
            (SensorSnapshotDto(Array.empty))
    let s1Fog = fogLaunch.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.Grounded, fogLaunch.Snapshot.Drone.FlightMode)
    Assert.Equal(OrderKind.Hold, s1Fog.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1Fog.Stance)

    // Launch in Clear, then SetWeather Rain grounds Piloted drone and resets operator to Hold & Standing
    let clearLaunch =
        Interop.Step
            initial
            0.5f
            [| PlayerCommandDto.PilotDrone("soldier-1", target) |]
            (SensorSnapshotDto(Array.empty))
    Assert.Equal(DroneFlightMode.Piloted, clearLaunch.Snapshot.Drone.FlightMode)

    let groundedByRain =
        Interop.Step
            clearLaunch.State
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Rain) |]
            (SensorSnapshotDto(Array.empty))
    let s1GroundedRain = groundedByRain.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.Grounded, groundedByRain.Snapshot.Drone.FlightMode)
    Assert.Equal(s1GroundedRain.Position, groundedByRain.Snapshot.Drone.Position)
    Assert.True(groundedByRain.Snapshot.Drone.Battery > 0.0f)
    Assert.Equal(OrderKind.Hold, s1GroundedRain.OrderKind)
    Assert.Equal(SoldierStance.Standing, s1GroundedRain.Stance)

    // HoverLocked drone in Clear is also grounded when SetWeather transitions to Fog
    let clearToHover =
        Interop.Step
            groundedByRain.State
            0.5f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Clear)
               PlayerCommandDto.PilotDrone("soldier-1", target) |]
            (SensorSnapshotDto(Array.empty))
    let hoverLocked =
        Interop.Step
            clearToHover.State
            0.25f
            [| PlayerCommandDto.Move("soldier-1", Vec3.create 2.0f 0.0f 0.0f) |]
            (SensorSnapshotDto([| { ActorId = "soldier-1"; Steer = Vec3.create 1.0f 0.0f 0.0f } |]))
    Assert.Equal(DroneFlightMode.HoverLocked, hoverLocked.Snapshot.Drone.FlightMode)

    let groundedByFog =
        Interop.Step
            hoverLocked.State
            0.25f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Fog) |]
            (SensorSnapshotDto(Array.empty))
    let s1GroundedFog = groundedByFog.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    Assert.Equal(DroneFlightMode.Grounded, groundedByFog.Snapshot.Drone.FlightMode)
    Assert.Equal(s1GroundedFog.Position, groundedByFog.Snapshot.Drone.Position)
    Assert.True(groundedByFog.Snapshot.Drone.Battery > 0.0f)

[<Fact>]
let ``Snow_limits_drone_range_and_recon_radius_and_accelerates_battery_drain`` () =
    let baseConfig = Interop.DefaultSurvivalConfig()
    let config : SurvivalScenarioConfigDto =
        { baseConfig with
            BaseMoveSpeed = 4.5f
            MaxSightRange = 28.0f
            StartCarryingBergens = false
            Soldiers =
                [| { Id = "soldier-1"; Position = Vec3.create -6.0f 0.0f 6.0f } |]
            Patrol =
                [| { Id = "patrol-1"; Position = Vec3.create -6.0f 0.0f -8.0f; Waypoints = Array.empty }
                   { Id = "patrol-2"; Position = Vec3.create 12.0f 0.0f -8.0f; Waypoints = Array.empty } |] }
    let initial = Interop.CreateSurvivalScenario config
    let farTarget = Vec3.create -6.0f 0.0f -40.0f

    // Baseline 2.0s airborne drain under Clear
    let clearFlight =
        Interop.Step
            initial
            2.0f
            [| PlayerCommandDto.PilotDrone("soldier-1", farTarget) |]
            (SensorSnapshotDto(Array.empty))
    let clearDrain = 1.0f - clearFlight.Snapshot.Drone.Battery

    // Under Snow: launch succeeds with 0.65x MaxRange, 0.70x ReconRadius, and 1.50x battery drain
    let snowFlight =
        Interop.Step
            initial
            2.0f
            [| PlayerCommandDto.SetWeather(WeatherCondition.Snow)
               PlayerCommandDto.PilotDrone("soldier-1", farTarget) |]
            (SensorSnapshotDto(Array.empty))
    let s1Snow = snowFlight.Snapshot.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let snowDrain = 1.0f - snowFlight.Snapshot.Drone.Battery

    Assert.Equal(DroneFlightMode.Piloted, snowFlight.Snapshot.Drone.FlightMode)
    Assert.Equal(OrderKind.PilotDrone, s1Snow.OrderKind)
    Assert.Equal(SoldierStance.Kneeling, s1Snow.Stance)
    Assert.Equal(Simulation.DefaultDroneMaxRange * 0.65f, snowFlight.Snapshot.Drone.MaxRange, 3)
    Assert.Equal(Simulation.DefaultDroneReconRadius * 0.70f, snowFlight.Snapshot.Drone.ReconRadius, 3)
    Assert.Equal(clearDrain * 1.50f, snowDrain, 4)

    // Step additional ticks so drone reaches its Snow max link range
    let mutable state = snowFlight.State
    for _ in 1 .. 4 do
        let stepRes = Interop.Step state 1.0f Array.empty (SensorSnapshotDto(Array.empty))
        state <- stepRes.State

    let rangedSnap = Interop.ToSnapshot state
    let opSnow = rangedSnap.Soldiers |> Array.find (fun s -> s.Id = "soldier-1")
    let expectedMaxRange = Simulation.DefaultDroneMaxRange * 0.65f
    let distFromOp = Vec3.distance (Vec3.flattenXZ opSnow.Position) (Vec3.flattenXZ rangedSnap.Drone.Position)
    Assert.True(distFromOp <= expectedMaxRange + 0.01f)
    Assert.True(distFromOp >= expectedMaxRange - 0.1f)

    // Recon radius scaled to 0.70x (9.8m): 9.5m is spotted, 11.0m (< 14.0m Clear radius) is NOT spotted
    let reconSensors =
        SensorSnapshotDto(
            Array.empty,
            [| makeSightline Simulation.DroneObserverId "patrol-1" 9.5f
               makeSightline Simulation.DroneObserverId "patrol-2" 11.0f |])
    let reconStep = Interop.Step state 0.25f Array.empty reconSensors
    let p1 = reconStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-1")
    let p2 = reconStep.Snapshot.Patrol |> Array.find (fun p -> p.Id = "patrol-2")
    Assert.True(p1.IsSpotted)
    Assert.False(p2.IsSpotted)
