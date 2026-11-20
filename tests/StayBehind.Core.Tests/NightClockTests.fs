module StayBehind.Core.Tests.NightClockTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open StayBehind.Core
open Xunit

let private findRepoRoot () =
    let rec walk (dir: DirectoryInfo) =
        if isNull dir then failwith "Could not locate repository root containing StayBehind.sln"
        elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
        else walk dir.Parent
    walk (DirectoryInfo(AppContext.BaseDirectory))

let private withStayBehindAssembly (action: Assembly -> unit) =
    let repoRoot = findRepoRoot ()
    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let dllPath = Path.Combine(binDir, "StayBehind.dll")
    Assert.True(File.Exists(dllPath), $"Expected compiled StayBehind.dll at {dllPath}")
    let ctx = AssemblyLoadContext("StayBehindNightClockTest", isCollectible = true)
    ctx.add_Resolving(fun loadCtx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let dep = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(dep) then loadCtx.LoadFromAssemblyPath(dep) else null)
    try
        let asm = ctx.LoadFromAssemblyPath(dllPath)
        action asm
    finally
        ctx.Unload()

let private readMember<'T> (name: string) (instance: obj) : 'T =
    let t = instance.GetType()
    match t.GetProperty(name, BindingFlags.Public ||| BindingFlags.Instance) with
    | p when not (isNull p) -> p.GetValue(instance) :?> 'T
    | _ ->
        match t.GetField(name, BindingFlags.Public ||| BindingFlags.Instance) with
        | f when not (isNull f) -> f.GetValue(instance) :?> 'T
        | _ -> failwith $"Member '{name}' not found on {t.FullName}"

let private buildNightClockTestMapDef (op: OperationState) : RaidMapDefinition =
    let bp = op.Parish.Value.Blueprint
    { SiteId = ParishIds.ParishSectorSiteId
      Bounds = bp.Bounds
      BaseEntrance = { Center = bp.WoodlandOb.Origin; Radius = 4.5f; IsWoodland = true }
      SquadSpawns =
        [ { Id = ActorId "soldier-1"; SpawnPosition = bp.WoodlandOb.Origin }
          { Id = ActorId "soldier-2"; SpawnPosition = Vec3.add bp.WoodlandOb.Origin (Vec3.create 1.0f 0.0f 0.0f) }
          { Id = ActorId "soldier-3"; SpawnPosition = Vec3.add bp.WoodlandOb.Origin (Vec3.create 0.0f 0.0f 1.0f) }
          { Id = ActorId "soldier-4"; SpawnPosition = Vec3.add bp.WoodlandOb.Origin (Vec3.create -1.0f 0.0f 0.0f) } ]
      BivouacPatrolSpawns =
        [ { Id = ActorId "russian_garrison_poi:patrol-1"
            SpawnPosition = bp.RussianGarrison.Origin
            Waypoints = [ bp.RussianGarrison.Origin ] } ]
      SweepPatrolSpawns = []
      ReinforcementSpawns = []
      CampfirePosition = Some bp.RussianGarrison.Origin
      QrfEntryAnchors = [ bp.RussianGarrison.Origin ]
      GarrisonQrfAnchor = Some bp.RussianGarrison.Origin
      RetreatExits = [ Vec3.create 0.0f 0.0f -115.0f ]
      LootAnchors = Map.empty
      CommsRelayAnchor = None
      TacticalFixtures = Map.empty }

[<Fact>]
let ``Parish_sortie_fold_keeps_same_day_advances_night_clock_and_allows_second_sortie_while_scrub_and_legacy_unchanged`` () =
    let op0 = Operation.createNewParishWithSeed 42u
    Assert.Equal(1, op0.Day)
    Assert.Equal(0.0f, op0.Parish.Value.NightMinutes, 3)

    let mapDef = buildNightClockTestMapDef op0
    let raid1 = Operation.beginRaidWithMap op0 mapDef
    Assert.Equal(0.0f, raid1.NightMinutes, 3)

    // Step 100 real seconds -> +30 in-game minutes (22:30)
    let blindSensors = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)
    let stepped = (Interop.Step raid1 100.0f Array.empty blindSensors).State
    Assert.Equal(30.0f, stepped.NightMinutes, 2)

    let livingIds = stepped.Soldiers |> Map.keys |> Seq.toList
    let extractedRaid1 =
        { stepped with
            HasSortieActivity = true
            Outcome = Victory(livingIds, []) }
    let op1 = Operation.resolveRaid op0 extractedRaid1

    Assert.Equal(OperationOutcome.OperationActive, op1.Outcome)
    Assert.Equal(1, op1.Day)
    Assert.Equal(60.0f, op1.Parish.Value.NightMinutes, 2)
    let op1Snap = Interop.ToOperationSnapshot op1
    Assert.Equal(60.0f, op1Snap.NightMinutes, 2)
    Assert.Equal("23:00", op1Snap.ClockText)

    // Second sortie on the same night starts at 23:00 (NightMinutes = 60.0f)
    let raid2 = Operation.beginRaidWithMap op1 mapDef
    Assert.Equal(60.0f, raid2.NightMinutes, 2)
    let raid2Snap = Interop.ToSnapshot raid2
    Assert.Equal("23:00", raid2Snap.ClockText)

    // Scrubbed untouched sortie leaves NightMinutes unchanged
    let scrubbedRaid =
        { raid2 with
            HasSortieActivity = false
            IsSortieScrubbed = true
            Outcome = Victory(livingIds, []) }
    let opAfterScrub = Operation.resolveRaid op1 scrubbedRaid
    Assert.Equal(1, opAfterScrub.Day)
    Assert.Equal(60.0f, opAfterScrub.Parish.Value.NightMinutes, 2)

    // Legacy non-Parish operation still increments Day from 1 -> 2
    let legacyOp0 = Operation.createNewWithSeed 42u
    Assert.True(legacyOp0.Parish.IsNone)
    let legacyRaid = Operation.beginRaid legacyOp0
    let legacyDone =
        { legacyRaid with
            HasSortieActivity = true
            Outcome = Victory(legacyRaid.Soldiers |> Map.keys |> Seq.toList, []) }
    let legacyOp1 = Operation.resolveRaid legacyOp0 legacyDone
    Assert.Equal(2, legacyOp1.Day)

[<Fact>]
let ``Hideout_lay_low_and_relocate_advance_day_and_reset_night_clock_to_2200`` () =
    let baseOp = Operation.createNewParishWithSeed 42u
    let lateNightOp =
        { baseOp with
            Parish = Some { baseOp.Parish.Value with NightMinutes = 330.0f } }

    let afterRest = Operation.stepHideoutDay HideoutDayPlan.Empty lateNightOp
    Assert.Equal(2, afterRest.Day)
    Assert.Equal(0.0f, afterRest.Parish.Value.NightMinutes, 3)

    let afterRelocate = Operation.relocateHideout lateNightOp
    Assert.Equal(2, afterRelocate.Day)
    Assert.Equal(0.0f, afterRelocate.Parish.Value.NightMinutes, 3)

[<Fact>]
let ``Simulation_step_advances_night_clock_and_ramps_dawn_light_between_0530_and_0630`` () =
    let baseOp = Operation.createNewParishWithSeed 42u
    let mapDef = buildNightClockTestMapDef baseOp
    let startAt0500 = { Operation.beginRaidWithMap baseOp mapDef with NightMinutes = 420.0f }
    let blindSensors = SensorSnapshotDto(Array.empty, Array.empty, Array.empty)

    // +100 real seconds -> +30 mins -> 05:30 (DawnLightLevel = 0.0f)
    let at0530 = Interop.Step startAt0500 100.0f Array.empty blindSensors
    Assert.Equal(450.0f, at0530.State.NightMinutes, 2)
    Assert.Equal(0.0f, at0530.Snapshot.DawnLightLevel, 3)
    Assert.Equal("05:30", NightClock.formatClock24h at0530.State.NightMinutes)
    Assert.Equal("05:30", at0530.Snapshot.ClockText)

    // +100 more real seconds (200s total) -> 06:00 (DawnLightLevel = 0.5f)
    let at0600 = Interop.Step at0530.State 100.0f Array.empty blindSensors
    Assert.Equal(480.0f, at0600.State.NightMinutes, 2)
    Assert.Equal(0.5f, at0600.Snapshot.DawnLightLevel, 3)
    Assert.Equal("06:00", NightClock.formatClock24h at0600.State.NightMinutes)
    Assert.Equal("06:00", at0600.Snapshot.ClockText)

    // +100 more real seconds (300s total) -> 06:30 (DawnLightLevel = 1.0f)
    let at0630 = Interop.Step at0600.State 100.0f Array.empty blindSensors
    Assert.Equal(510.0f, at0630.State.NightMinutes, 2)
    Assert.Equal(1.0f, at0630.Snapshot.DawnLightLevel, 3)
    Assert.Equal("06:30", NightClock.formatClock24h at0630.State.NightMinutes)
    Assert.Equal("06:30", at0630.Snapshot.ClockText)

    // Further stepping past 06:30 clamps DawnLightLevel at 1.0f
    let at0700Cap = Interop.Step at0630.State 200.0f Array.empty blindSensors
    Assert.Equal(1.0f, at0700Cap.Snapshot.DawnLightLevel, 3)
    Assert.Equal(NightClock.MaxNightMinutes, at0700Cap.State.NightMinutes, 2)

[<Fact>]
let ``Rising_dawn_scales_EffectiveSightRange_and_patrol_detection_range_while_night_preserves_baseline`` () =
    let baseSight = Simulation.DefaultMaxSightRange
    Assert.Equal(baseSight * 1.0f, Weather.effectiveSightRangeWithLight WeatherCondition.Clear 0.0f baseSight, 3)
    Assert.Equal(baseSight * 1.325f, Weather.effectiveSightRangeWithLight WeatherCondition.Clear 0.5f baseSight, 3)
    Assert.Equal(baseSight * 1.65f, Weather.effectiveSightRangeWithLight WeatherCondition.Clear 1.0f baseSight, 3)

    let baseOp = Operation.createNewParishWithSeed 42u
    let mapDef = buildNightClockTestMapDef baseOp
    let baseRaid = { Operation.beginRaidWithMap baseOp mapDef with Weather = WeatherCondition.Clear }

    let snapNight = Interop.ToSnapshot { baseRaid with NightMinutes = 0.0f }
    let snapMidDawn = Interop.ToSnapshot { baseRaid with NightMinutes = 480.0f }
    let snapDaylight = Interop.ToSnapshot { baseRaid with NightMinutes = 510.0f }

    Assert.Equal(0.0f, snapNight.DawnLightLevel, 3)
    Assert.Equal(0.5f, snapMidDawn.DawnLightLevel, 3)
    Assert.Equal(1.0f, snapDaylight.DawnLightLevel, 3)

    Assert.Equal(baseSight * 1.0f, snapNight.EffectiveSightRange, 3)
    Assert.Equal(baseSight * 1.325f, snapMidDawn.EffectiveSightRange, 3)
    Assert.Equal(baseSight * 1.65f, snapDaylight.EffectiveSightRange, 3)

    let standingNoBergen =
        { baseRaid.Soldiers.[ActorId "soldier-1"] with
            Stance = SoldierStance.Standing
            CarryingBergen = false }
    let detectNight = Ai.effectiveSoldierDetectionRange WeatherCondition.Clear snapNight.EffectiveSightRange standingNoBergen
    let detectMidDawn = Ai.effectiveSoldierDetectionRange WeatherCondition.Clear snapMidDawn.EffectiveSightRange standingNoBergen
    let detectDaylight = Ai.effectiveSoldierDetectionRange WeatherCondition.Clear snapDaylight.EffectiveSightRange standingNoBergen

    Assert.Equal(baseSight * 1.0f, detectNight, 3)
    Assert.Equal(baseSight * 1.325f, detectMidDawn, 3)
    Assert.Equal(baseSight * 1.65f, detectDaylight, 3)

    // Live Simulation.step patrol detection: at 1.25x baseSight, night stays blind while 06:30 daylight spots soldier
    let patrolId = ActorId "russian_garrison_poi:patrol-1"
    let soldierId = ActorId "soldier-1"
    let testDist = baseSight * 1.25f
    let patrolPos = Vec3.create 0.0f 0.0f 0.0f
    let soldierPos = Vec3.create 0.0f 0.0f testDist
    let sightlines =
        SensorSnapshotDto(
            Array.empty,
            [| { ObserverId = ActorId.value patrolId
                 TargetId = ActorId.value soldierId
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = testDist }
               { ObserverId = ActorId.value soldierId
                 TargetId = ActorId.value patrolId
                 HasLineOfSight = true
                 TargetCover = CoverGrade.None
                 Distance = testDist } |],
            Array.empty)
    let stagedRaid =
        { baseRaid with
            PatrolGoal = PatrolGoalKind.VillageSweep
            Soldiers =
                baseRaid.Soldiers
                |> Map.change soldierId (Option.map (fun s -> { s with Position = soldierPos; Stance = SoldierStance.Standing; CarryingBergen = false }))
            Patrol =
                baseRaid.Patrol
                |> Map.change patrolId (Option.map (fun p -> { p with Position = patrolPos; Facing = Vec3.create 0.0f 0.0f 1.0f; Awareness = 0.0f })) }

    let steppedNight = (Interop.Step { stagedRaid with NightMinutes = 0.0f } 0.5f Array.empty sightlines).State
    Assert.Equal(0.0f, steppedNight.Patrol.[patrolId].Awareness, 3)

    let steppedDawn = (Interop.Step { stagedRaid with NightMinutes = 510.0f } 0.5f Array.empty sightlines).State
    Assert.True(steppedDawn.Patrol.[patrolId].Awareness > 0.0f, "Expected patrol awareness to rise at 06:30 daylight")

[<Fact>]
let ``WeatherAtmosphereController_resolves_full_moon_night_at_zero_light_and_brightens_through_dawn`` () =
    withStayBehindAssembly (fun asm ->
        let ctrlType = asm.GetType("StayBehind.Presentation.WeatherAtmosphereController", true)
        let resolveMethod = ctrlType.GetMethod("ResolveAtmosphereForLight", BindingFlags.Public ||| BindingFlags.Static)
        Assert.NotNull(resolveMethod)

        for weather in [ WeatherCondition.Clear; WeatherCondition.Rain; WeatherCondition.Fog; WeatherCondition.Snow ] do
            let nightPreset = resolveMethod.Invoke(null, [| box weather; box 0.0f |])
            let twilightPreset = resolveMethod.Invoke(null, [| box weather; box 0.5f |])
            let morningPreset = resolveMethod.Invoke(null, [| box weather; box 1.0f |])

            let nightLightEnergy = readMember<float32> "LightEnergy" nightPreset
            let twilightLightEnergy = readMember<float32> "LightEnergy" twilightPreset
            let morningLightEnergy = readMember<float32> "LightEnergy" morningPreset

            let nightAmbientEnergy = readMember<float32> "AmbientLightEnergy" nightPreset
            let twilightAmbientEnergy = readMember<float32> "AmbientLightEnergy" twilightPreset
            let morningAmbientEnergy = readMember<float32> "AmbientLightEnergy" morningPreset

            Assert.True(nightAmbientEnergy <= 0.36f, $"Expected nocturnal AmbientLightEnergy <= 0.36 for {weather}, got {nightAmbientEnergy}")
            Assert.True(nightLightEnergy >= nightAmbientEnergy * 1.5f, $"Expected clear moonlight-to-ambient contrast (>= 1.5x) for {weather}, got {nightLightEnergy} vs {nightAmbientEnergy}")
            Assert.True(nightLightEnergy < twilightLightEnergy && twilightLightEnergy < morningLightEnergy,
                $"Expected monotonic LightEnergy rise for {weather}: {nightLightEnergy} -> {twilightLightEnergy} -> {morningLightEnergy}")
            Assert.True(nightAmbientEnergy < twilightAmbientEnergy && twilightAmbientEnergy < morningAmbientEnergy,
                $"Expected monotonic AmbientLightEnergy rise for {weather}: {nightAmbientEnergy} -> {twilightAmbientEnergy} -> {morningAmbientEnergy}")

            let nightLightColor = readMember<obj> "LightColor" nightPreset
            let lightR = readMember<float32> "R" nightLightColor
            let lightB = readMember<float32> "B" nightLightColor
            Assert.True(lightB > lightR, $"Expected cool blue-dominant LightColor (B > R) for {weather} at night, got R={lightR}, B={lightB}")

            let nightAmbientColor = readMember<obj> "AmbientLightColor" nightPreset
            let ambR = readMember<float32> "R" nightAmbientColor
            let ambB = readMember<float32> "B" nightAmbientColor
            Assert.True(ambB > ambR, $"Expected cool blue-dominant AmbientLightColor (B > R) for {weather} at night, got R={ambR}, B={ambB}"))

[<Fact>]
let ``TacticalHud_and_HideoutScreenController_format_live_24h_clock_and_dawn_tags`` () =
    withStayBehindAssembly (fun asm ->
        let hudType = asm.GetType("StayBehind.Presentation.TacticalHud", true)
        let hideoutType = asm.GetType("StayBehind.Presentation.HideoutScreenController", true)

        let formatWeatherClock = hudType.GetMethod("FormatWeatherAndClockStatus", BindingFlags.Public ||| BindingFlags.Static)
        let formatParishClock = hideoutType.GetMethod("FormatParishClockText", BindingFlags.Public ||| BindingFlags.Static)
        let formatParishTarget = hideoutType.GetMethod("FormatParishTargetSiteText", BindingFlags.Public ||| BindingFlags.Static)
        let formatParishStatus = hideoutType.GetMethod("FormatParishStatusText", BindingFlags.Public ||| BindingFlags.Static)
        let buildVm = hideoutType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)

        Assert.NotNull(formatWeatherClock)
        Assert.NotNull(formatParishClock)
        Assert.NotNull(formatParishTarget)
        Assert.NotNull(formatParishStatus)
        Assert.NotNull(buildVm)

        let mkSimSnap (nightMins: float32) (dawnLight: float32) (clockText: string) (sight: float32) =
            SimulationSnapshotDto(
                10.0f, Array.empty, Array.empty, false, MissionOutcomeKind.InProgress, Vec3.zero,
                false, Vec3.zero, 2, Array.empty, Array.empty, DroneSnapshotDto.Empty,
                WeatherCondition.Clear, sight, SquadRoe.WeaponsTight, PatrolGoalKind.Bivouac,
                false, Vec3.zero, PatrolFallbackState.NotTriggered, false, Array.empty, Array.empty,
                true, true, Array.empty, true, false, 0.0f, false, false, false,
                ParishGenerator.ParishBounds, true, { Center = Vec3.zero; Radius = 4.5f; IsWoodland = true },
                false, false, BaseExposureSummary.Empty, QrfPhaseKind.Dormant, 0, false,
                Array.empty, false, 0.0f, Array.empty, Array.empty, Array.empty,
                false, false, false, SortieExtractionTier.WithdrawnToHideout, Array.empty,
                20, ParishIds.ParishSectorSiteId, nightMins, dawnLight, clockText)

        let mkOpSnap (nightMins: float32) (dawnLight: float32) (clockText: string) =
            OperationSnapshotDto(
                1, 14, 2, WeatherCondition.Clear, "Parish Sector", OperationOutcomeKind.Active, Array.empty,
                Logistics.defaultStartingSupplyStock, 0, 0, 0, 6, 25, 1.0f, true, true,
                PatrolGoalKind.Bivouac, 60, 16, 4, false, RaidSiteKind.Farmstead, Array.empty,
                ParishIds.ParishSectorSiteId, "", 4, Loadout.emptyArmouryStock, true,
                Array.empty, Array.empty, Array.empty, ParishStatusSnapshotDto.Empty,
                nightMins, dawnLight, clockText)

        let cases =
            [ 15.0f, 0.0f, "22:15", 28.0f, "22:15", "LOS: 28m"
              470.0f, 0.33f, "05:50", 34.0f, "05:50 DAWN", "LOS: 34m"
              520.0f, 1.0f, "06:40", 46.2f, "06:40 DAYLIGHT", "LOS: 46.2m" ]

        for nightMins, dawnLight, clockText, sight, expectedClockTag, expectedLos in cases do
            let simSnap = mkSimSnap nightMins dawnLight clockText sight
            let hudText = formatWeatherClock.Invoke(null, [| box simSnap |]) :?> string
            Assert.Contains("WEATHER: CLEAR", hudText)
            Assert.Contains(expectedClockTag, hudText)
            Assert.Contains(expectedLos, hudText)
            if dawnLight = 0.0f then
                Assert.DoesNotContain("DAWN", hudText)
                Assert.DoesNotContain("DAYLIGHT", hudText)
            elif dawnLight < 1.0f then
                Assert.DoesNotContain("DAYLIGHT", hudText)

            let opSnap = mkOpSnap nightMins dawnLight clockText
            let parishClock = formatParishClock.Invoke(null, [| box opSnap |]) :?> string
            let parishTarget = formatParishTarget.Invoke(null, [| box opSnap |]) :?> string
            let parishStatus = formatParishStatus.Invoke(null, [| box opSnap |]) :?> string
            let vm = buildVm.Invoke(null, [| box opSnap |])
            let vmTarget = readMember<string> "TargetSiteText" vm
            let vmStatus = readMember<string> "DemolitionStatusText" vm

            Assert.Equal(expectedClockTag, parishClock)
            Assert.Contains(expectedClockTag, parishTarget)
            Assert.Contains(expectedClockTag, parishStatus)
            Assert.Contains(expectedClockTag, vmTarget)
            Assert.Contains(expectedClockTag, vmStatus))
