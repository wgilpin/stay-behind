namespace StayBehind.Core

open System

module Weather =
    let ClearSightMultiplier = 1.0f
    let RainSightMultiplier = 0.75f
    let FogSightMultiplier = 0.50f
    let SnowSightMultiplier = 0.80f
    let SnowTrackDetectionMultiplier = 1.20f
    let SnowDroneRangeMultiplier = 0.65f
    let SnowDroneReconRadiusMultiplier = 0.70f
    let SnowDroneBatteryDrainMultiplier = 1.50f

    let sightMultiplier (weather: WeatherCondition) : float32 =
        match weather with
        | WeatherCondition.Rain -> RainSightMultiplier
        | WeatherCondition.Fog -> FogSightMultiplier
        | WeatherCondition.Snow -> SnowSightMultiplier
        | _ -> ClearSightMultiplier

    let effectiveSightRange (weather: WeatherCondition) (maxSightRange: float32) : float32 =
        MathF.Max(0.0f, maxSightRange) * sightMultiplier weather

    let effectiveSightRangeWithLight (weather: WeatherCondition) (dawnLightLevel: float32) (maxSightRange: float32) : float32 =
        effectiveSightRange weather maxSightRange * NightClock.sightMultiplierForLight dawnLightLevel

    let patrolDetectionMultiplier (weather: WeatherCondition) : float32 =
        match weather with
        | WeatherCondition.Snow -> SnowTrackDetectionMultiplier
        | _ -> 1.0f

    let canFlyDrone (weather: WeatherCondition) : bool =
        match weather with
        | WeatherCondition.Rain
        | WeatherCondition.Fog -> false
        | _ -> true

    let droneRangeMultiplier (weather: WeatherCondition) : float32 =
        match weather with
        | WeatherCondition.Snow -> SnowDroneRangeMultiplier
        | WeatherCondition.Rain
        | WeatherCondition.Fog -> 0.0f
        | _ -> 1.0f

    let droneMaxRange (weather: WeatherCondition) (baseMaxRange: float32) : float32 =
        MathF.Max(0.0f, baseMaxRange) * droneRangeMultiplier weather

    let droneReconRadiusMultiplier (weather: WeatherCondition) : float32 =
        match weather with
        | WeatherCondition.Snow -> SnowDroneReconRadiusMultiplier
        | WeatherCondition.Rain
        | WeatherCondition.Fog -> 0.0f
        | _ -> 1.0f

    let droneReconRadius (weather: WeatherCondition) (baseReconRadius: float32) : float32 =
        MathF.Max(0.0f, baseReconRadius) * droneReconRadiusMultiplier weather

    let droneBatteryDrainMultiplier (weather: WeatherCondition) : float32 =
        match weather with
        | WeatherCondition.Snow -> SnowDroneBatteryDrainMultiplier
        | WeatherCondition.Rain
        | WeatherCondition.Fog -> 0.0f
        | _ -> 1.0f

    let cycle (weather: WeatherCondition) : WeatherCondition =
        match weather with
        | WeatherCondition.Clear -> WeatherCondition.Rain
        | WeatherCondition.Rain -> WeatherCondition.Fog
        | WeatherCondition.Fog -> WeatherCondition.Snow
        | _ -> WeatherCondition.Clear
