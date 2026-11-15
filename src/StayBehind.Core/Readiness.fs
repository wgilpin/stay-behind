namespace StayBehind.Core

open System

module Readiness =
    let DefaultFullReadiness : ReadinessState =
        { Food = 1.0f
          Hydration = 1.0f
          Warmth = 1.0f
          Dryness = 1.0f }

    let ColdExhaustedBugOutReadiness : ReadinessState =
        { Food = 0.25f
          Hydration = 0.35f
          Warmth = 0.20f
          Dryness = 0.25f }

    let MaxStaminaCeiling = 100.0f
    let FoodDecayPerSecond = 0.002f
    let HydrationDecayPerSecond = 0.003f
    let SprintSpeedMultiplier = 1.5f
    let StaminaDrainPerSecond = 20.0f
    let StaminaRegenPerSecond = 12.0f
    let MinAccuracyMultiplier = 0.50f

    let clamp01 (v: float32) : float32 =
        Math.Clamp(v, 0.0f, 1.0f)

    let maxStamina (readiness: ReadinessState) : float32 =
        let food = clamp01 readiness.Food
        let hydration = clamp01 readiness.Hydration
        Math.Clamp((food + hydration) * 50.0f, 0.0f, MaxStaminaCeiling)

    let stepDecay (dt: float32) (readiness: ReadinessState) : ReadinessState =
        if dt <= 0.0f then
            { Food = clamp01 readiness.Food
              Hydration = clamp01 readiness.Hydration
              Warmth = clamp01 readiness.Warmth
              Dryness = clamp01 readiness.Dryness }
        else
            { Food = clamp01 (readiness.Food - FoodDecayPerSecond * dt)
              Hydration = clamp01 (readiness.Hydration - HydrationDecayPerSecond * dt)
              Warmth = clamp01 readiness.Warmth
              Dryness = clamp01 readiness.Dryness }

    let accuracyMultiplier (readiness: ReadinessState) : float32 =
        let warmth = clamp01 readiness.Warmth
        let dryness = clamp01 readiness.Dryness
        let factor = (warmth + dryness) * 0.5f
        MinAccuracyMultiplier + (1.0f - MinAccuracyMultiplier) * factor

    let consumeSprintStamina
        (dt: float32)
        (isSprinting: bool)
        (currentStamina: float32)
        : float32 * float32 * bool =
        let clamped = max 0.0f currentStamina
        if not isSprinting || clamped <= 0.0f || dt <= 0.0f then
            1.0f, clamped, false
        else
            let needed = StaminaDrainPerSecond * dt
            let used = min clamped needed
            let sprintFraction = if needed > 0.0f then used / needed else 0.0f
            let speedMult = 1.0f + (SprintSpeedMultiplier - 1.0f) * sprintFraction
            let nextStamina = max 0.0f (clamped - needed)
            speedMult, nextStamina, nextStamina > 0.0f

    let regenerateStamina (dt: float32) (maxStam: float32) (currentStamina: float32) : float32 =
        let safeMax = max 0.0f maxStam
        if dt <= 0.0f then
            Math.Clamp(currentStamina, 0.0f, safeMax)
        else
            Math.Clamp(currentStamina + StaminaRegenPerSecond * dt, 0.0f, safeMax)

    let applyWeatherExposure (weather: WeatherCondition) (readiness: ReadinessState) : ReadinessState =
        let drynessDelta, warmthDelta =
            match weather with
            | WeatherCondition.Rain -> -0.45f, -0.20f
            | WeatherCondition.Snow -> -0.25f, -0.35f
            | WeatherCondition.Fog -> -0.15f, 0.0f
            | _ -> 0.0f, 0.0f
        { Food = clamp01 readiness.Food
          Hydration = clamp01 readiness.Hydration
          Warmth = clamp01 (readiness.Warmth + warmthDelta)
          Dryness = clamp01 (readiness.Dryness + drynessDelta) }

    let applyColdAndDarkOvernight (readiness: ReadinessState) : ReadinessState =
        let foodFloor = min (clamp01 readiness.Food) 0.25f
        let warmthFloor = min (clamp01 readiness.Warmth) 0.25f
        { Food = clamp01 (max foodFloor (readiness.Food - 0.20f))
          Hydration = clamp01 readiness.Hydration
          Warmth = clamp01 (max warmthFloor (readiness.Warmth - 0.15f))
          Dryness = clamp01 readiness.Dryness }

    let applyRelocationMarchFatigue (readiness: ReadinessState) : ReadinessState =
        let foodFloor = min (clamp01 readiness.Food) 0.25f
        let warmthFloor = min (clamp01 readiness.Warmth) 0.25f
        { Food = clamp01 (max foodFloor (readiness.Food - 0.15f))
          Hydration = clamp01 readiness.Hydration
          Warmth = clamp01 (max warmthFloor (readiness.Warmth - 0.10f))
          Dryness = clamp01 readiness.Dryness }

    let OvernightRecoveryReadinessThreshold = 0.60f

    let overnightHpRecovery (readiness: ReadinessState) : int =
        let isFedAndWarm =
            clamp01 readiness.Food >= OvernightRecoveryReadinessThreshold
            && clamp01 readiness.Warmth >= OvernightRecoveryReadinessThreshold
        let isDry = clamp01 readiness.Dryness >= OvernightRecoveryReadinessThreshold
        match isFedAndWarm, isDry with
        | true, true -> 30
        | false, false -> 10
        | _ -> 20
