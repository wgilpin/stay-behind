namespace StayBehind.Core

open System

/// Pure 24-hour night clock (22:00 start), dawn ramp (05:30-06:30), and sightline scaling.
module NightClock =
    let StartHour = 22
    let MinutesPerRealSecond = 0.30f
    let ObTurnaroundMinutes = 30.0f
    let DawnStartMinutes = 450.0f
    let DaylightFullMinutes = 510.0f
    let MaxNightMinutes = 540.0f
    let MaxDawnSightMultiplier = 1.65f

    let clampNightMinutes (nightMinutes: float32) : float32 =
        if Single.IsNaN nightMinutes || Single.IsInfinity nightMinutes then
            0.0f
        else
            Math.Clamp(nightMinutes, 0.0f, MaxNightMinutes)

    let advanceMinutes (deltaSeconds: float32) (nightMinutes: float32) : float32 =
        let current = clampNightMinutes nightMinutes
        if deltaSeconds <= 0.0f || Single.IsNaN deltaSeconds || Single.IsInfinity deltaSeconds then
            current
        else
            clampNightMinutes (current + deltaSeconds * MinutesPerRealSecond)

    let addTurnaround (nightMinutes: float32) : float32 =
        clampNightMinutes (clampNightMinutes nightMinutes + ObTurnaroundMinutes)

    let dawnLightLevel (nightMinutes: float32) : float32 =
        let clamped = clampNightMinutes nightMinutes
        if clamped <= DawnStartMinutes then
            0.0f
        elif clamped >= DaylightFullMinutes then
            1.0f
        else
            (clamped - DawnStartMinutes) / (DaylightFullMinutes - DawnStartMinutes)

    let sightMultiplierForLight (dawnLight: float32) : float32 =
        let clamped =
            if Single.IsNaN dawnLight || Single.IsInfinity dawnLight then
                0.0f
            else
                Math.Clamp(dawnLight, 0.0f, 1.0f)
        1.0f + (MaxDawnSightMultiplier - 1.0f) * clamped

    let formatClock24h (nightMinutes: float32) : string =
        let totalMins = int (MathF.Floor(clampNightMinutes nightMinutes + 1e-4f))
        let clockMinutes = (StartHour * 60 + totalMins) % (24 * 60)
        sprintf "%02d:%02d" (clockMinutes / 60) (clockMinutes % 60)

    let formatPhaseTag (dawnLight: float32) : string =
        let clamped =
            if Single.IsNaN dawnLight || Single.IsInfinity dawnLight then
                0.0f
            else
                Math.Clamp(dawnLight, 0.0f, 1.0f)
        if clamped <= 1e-4f then
            ""
        elif clamped >= 1.0f - 1e-4f then
            "DAYLIGHT"
        else
            "DAWN"

    let formatClockWithLight (clockText: string) (dawnLight: float32) : string =
        let safeClock = if String.IsNullOrWhiteSpace clockText then "22:00" else clockText.Trim()
        let tag = formatPhaseTag dawnLight
        if String.IsNullOrEmpty tag then safeClock else $"{safeClock} {tag}"
