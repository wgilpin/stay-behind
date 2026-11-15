module StayBehind.Core.Tests.HideoutMedicalRadioTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

[<Fact>]
let ``Medical_rest_spends_meds_with_zero_signature_and_heals_25pct_revived_soldier_to_full_over_two_days`` () =
    let fresh = Operation.createNew ()
    for _, s in Map.toSeq fresh.Roster do
        Assert.Equal(0, s.MedicalRestDays)

    let op0 =
        { fresh with
            Day = 2
            HideoutCompromise = 15
            Supplies = { fresh.Supplies with Meds = 3 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 25; RevivedCap = 25 }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 70; RevivedCap = 100 }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }

    // 1. Untreated day leaves Meds/Compromise/RevivedCap/MedicalRestDays unchanged and grants passive overnight HP recovery capped at RevivedCap
    let afterUntreated = Operation.stepHideoutDay HideoutDayPlan.Empty op0
    Assert.Equal(3, afterUntreated.Supplies.Meds)
    Assert.Equal(15, afterUntreated.HideoutCompromise)
    Assert.Equal(25, afterUntreated.Roster.[ActorId "soldier-2"].Hp)
    Assert.Equal(25, afterUntreated.Roster.[ActorId "soldier-2"].RevivedCap)
    Assert.Equal(0, afterUntreated.Roster.[ActorId "soldier-2"].MedicalRestDays)
    Assert.Equal(100, afterUntreated.Roster.[ActorId "soldier-3"].Hp)
    Assert.Equal(100, afterUntreated.Roster.[ActorId "soldier-3"].RevivedCap)
    Assert.Equal(0, afterUntreated.Roster.[ActorId "soldier-3"].MedicalRestDays)
    Assert.True(afterUntreated.Roster.[ActorId "soldier-4"].IsDead)
    Assert.Equal(0, afterUntreated.Roster.[ActorId "soldier-4"].Hp)

    // 2. Day 1 of medical rest: assign full-health soldier-1, revived soldier-2, wounded soldier-3, dead soldier-4
    // Only soldier-2 and soldier-3 are eligible -> spends 2 Meds, +0 compromise
    let day1Plan =
        { HideoutDayPlan.Empty with
            TreatSoldierIds =
                [ ActorId "soldier-1"
                  ActorId "soldier-2"
                  ActorId "soldier-3"
                  ActorId "soldier-4" ] }

    let afterDay1 = Operation.stepHideoutDay day1Plan op0
    Assert.Equal(3, afterDay1.Day)
    Assert.Equal(1, afterDay1.Supplies.Meds)
    Assert.Equal(15, afterDay1.HideoutCompromise)

    let s1d1 = afterDay1.Roster.[ActorId "soldier-1"]
    Assert.Equal(100, s1d1.Hp)
    Assert.Equal(100, s1d1.RevivedCap)
    Assert.Equal(0, s1d1.MedicalRestDays)

    let s2d1 = afterDay1.Roster.[ActorId "soldier-2"]
    Assert.Equal(65, s2d1.Hp)
    Assert.Equal(65, s2d1.RevivedCap)
    Assert.Equal(1, s2d1.MedicalRestDays)

    let s3d1 = afterDay1.Roster.[ActorId "soldier-3"]
    Assert.Equal(100, s3d1.Hp)
    Assert.Equal(100, s3d1.RevivedCap)
    Assert.Equal(0, s3d1.MedicalRestDays)

    let s4d1 = afterDay1.Roster.[ActorId "soldier-4"]
    Assert.True(s4d1.IsDead)
    Assert.Equal(0, s4d1.Hp)

    // Mid-recovery raid starts soldier-2 at 65/65
    let raidAfterDay1 = Operation.beginRaid afterDay1
    Assert.Equal(65, raidAfterDay1.Soldiers.[ActorId "soldier-2"].Hp)
    Assert.Equal(65, raidAfterDay1.Soldiers.[ActorId "soldier-2"].RevivedCap)

    // 3. Day 2 of medical rest for soldier-2 -> lifts RevivedCap 65 -> 100, Hp 65 -> 100, resets MedicalRestDays = 0
    let day2Plan = { HideoutDayPlan.Empty with TreatSoldierIds = [ ActorId "soldier-2" ] }
    let afterDay2 = Operation.stepHideoutDay day2Plan afterDay1
    Assert.Equal(4, afterDay2.Day)
    Assert.Equal(0, afterDay2.Supplies.Meds)
    Assert.Equal(15, afterDay2.HideoutCompromise)

    let s2d2 = afterDay2.Roster.[ActorId "soldier-2"]
    Assert.Equal(100, s2d2.Hp)
    Assert.Equal(100, s2d2.RevivedCap)
    Assert.Equal(0, s2d2.MedicalRestDays)

    let raidAfterDay2 = Operation.beginRaid afterDay2
    Assert.Equal(100, raidAfterDay2.Soldiers.[ActorId "soldier-2"].Hp)
    Assert.Equal(100, raidAfterDay2.Soldiers.[ActorId "soldier-2"].RevivedCap)

    // 4. Heavy wound without revived cap (Hp = 10, RevivedCap = 100) heals +40 per day with MedicalRestDays tracking
    let heavyOp =
        { fresh with
            Day = 2
            Supplies = { fresh.Supplies with Meds = 1 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 10; RevivedCap = 100 }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 50; RevivedCap = 100 })) }

    // Only 1 Med available: treats first listed eligible soldier (soldier-2: +40, MedicalRestDays=1) and skips medical treatment for soldier-3 (passive overnight +30, MedicalRestDays=0)
    let heavyDay1 =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with TreatSoldierIds = [ ActorId "soldier-2"; ActorId "soldier-3" ] }
            heavyOp
    Assert.Equal(0, heavyDay1.Supplies.Meds)
    Assert.Equal(50, heavyDay1.Roster.[ActorId "soldier-2"].Hp)
    Assert.Equal(1, heavyDay1.Roster.[ActorId "soldier-2"].MedicalRestDays)
    Assert.Equal(80, heavyDay1.Roster.[ActorId "soldier-3"].Hp)
    Assert.Equal(0, heavyDay1.Roster.[ActorId "soldier-3"].MedicalRestDays)

[<Fact>]
let ``RadioListen_previews_next_day_weather_for_free_while_RadioTransmit_adds_RF_compromise_for_full_patrol_intel`` () =
    // Day 1 starts with initial insertion briefing (both Weather and Patrol intel confirmed)
    let day1 = Operation.createNew ()
    Assert.True(day1.HasRadioWeatherIntel)
    Assert.True(day1.HasRadioPatrolIntel)

    // 1. RadioOff / Cold & Dark adds +0 compromise and leaves Day 2 with HasRadioWeatherIntel = false, HasRadioPatrolIntel = false
    let day2Off = Operation.stepHideoutDay { HideoutDayPlan.Empty with RadioMode = RadioMode.RadioOff } day1
    Assert.Equal(2, day2Off.Day)
    Assert.Equal(0, day2Off.HideoutCompromise)
    Assert.False(day2Off.HasRadioWeatherIntel)
    Assert.False(day2Off.HasRadioPatrolIntel)

    // 2. RadioListen adds +0 compromise and sets HasRadioWeatherIntel = true, HasRadioPatrolIntel = false
    let day3Listen = Operation.stepHideoutDay { HideoutDayPlan.Empty with RadioMode = RadioMode.RadioListen } day2Off
    Assert.Equal(3, day3Listen.Day)
    Assert.Equal(0, day3Listen.HideoutCompromise)
    Assert.True(day3Listen.HasRadioWeatherIntel)
    Assert.False(day3Listen.HasRadioPatrolIntel)

    // 3. RadioTransmit adds +20 RF compromise (stacks with stove tasks) and sets both HasRadioWeatherIntel = true & HasRadioPatrolIntel = true
    let day4Transmit =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with RadioMode = RadioMode.RadioTransmit }
            { day3Listen with HideoutCompromise = 10 }
    Assert.Equal(4, day4Transmit.Day)
    Assert.Equal(30, day4Transmit.HideoutCompromise)
    Assert.True(day4Transmit.HasRadioWeatherIntel)
    Assert.True(day4Transmit.HasRadioPatrolIntel)

    // Stacking CookHotMeal (+15) + RadioTransmit (+20) = +35 compromise
    let day5Stacked =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with CookHotMeal = true; RadioMode = RadioMode.RadioTransmit }
            { day4Transmit with Supplies = { day4Transmit.Supplies with Fuel = 1; Rations = 1 } }
    Assert.Equal(65, day5Stacked.HideoutCompromise)
    Assert.True(day5Stacked.HasRadioWeatherIntel)
    Assert.True(day5Stacked.HasRadioPatrolIntel)

    // 4. Returning from a raid clears yesterday's radio intel for the new day
    let raid0 = Operation.beginRaid day5Stacked
    let allLiving = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ]
    let afterRaid = Operation.resolveRaid day5Stacked { raid0 with Outcome = Victory(allLiving, []) }
    Assert.Equal(6, afterRaid.Day)
    Assert.False(afterRaid.HasRadioWeatherIntel)
    Assert.False(afterRaid.HasRadioPatrolIntel)

[<Fact>]
let ``HideoutScreen_wires_per_soldier_Treat_and_RadioMode_controls`` () =
    let repoRoot =
        let rec walk (dir: DirectoryInfo) =
            if isNull dir then failwith "Could not locate StayBehind.sln"
            elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
            else walk dir.Parent
        walk (DirectoryInfo(AppContext.BaseDirectory))

    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // Per-soldier TreatSoldierButton0..3 toggles with mouse_filter = 0 and toggle_mode = true
    for i in 0 .. 3 do
        let rx = Regex($"""\[node name="TreatSoldierButton{i}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = rx.Match(tscnText)
        Assert.True(m.Success, $"Expected TreatSoldierButton{i} Button in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 0", m.Value)
        Assert.Contains("toggle_mode = true", m.Value)

    // RadioRow and OFF / LISTEN / TRANSMIT buttons
    let radioRowRx = Regex("""\[node name="RadioRow" type="HBoxContainer"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    let radioRowMatch = radioRowRx.Match(tscnText)
    Assert.True(radioRowMatch.Success, "Expected RadioRow in HideoutScreen.tscn")
    Assert.Contains("mouse_filter = 2", radioRowMatch.Value)

    for btnName, expectedLabel in [ ("RadioOffButton", "OFF"); ("RadioListenButton", "LISTEN"); ("RadioTransmitButton", "TRANSMIT") ] do
        let rx = Regex($"""\[node name="{btnName}" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = rx.Match(tscnText)
        Assert.True(m.Success, $"Expected {btnName} in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 0", m.Value)
        Assert.Contains("toggle_mode = true", m.Value)
        Assert.Contains(expectedLabel, m.Value)

    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    let loadCtx = AssemblyLoadContext("StayBehindMedicalRadioUiTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        Assert.NotNull(controllerType.GetMethod("SetTreatSoldier", [| typeof<int>; typeof<bool> |]))
        Assert.NotNull(controllerType.GetMethod("SetRadioMode", [| typeof<RadioMode> |]))
        Assert.NotNull(sessionType.GetMethod("StepHideoutDay", [| typeof<HideoutDayPlan> |]))

        let baseOp = Operation.createNew ()
        let op1Med =
            { baseOp with
                Day = 2
                HideoutCompromise = 10
                ParishAlert = 45
                HasRadioWeatherIntel = false
                HasRadioPatrolIntel = false
                Supplies = { baseOp.Supplies with Meds = 1 }
                Roster =
                    baseOp.Roster
                    |> Map.change (ActorId "soldier-2") (Option.map (fun s -> { s with Hp = 25; RevivedCap = 25 }))
                    |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 70; RevivedCap = 100 }))
                    |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }

        let coord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box op1Med |])
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot")
        let stepMethod = coordType.GetMethod("StepHideoutDay", [| typeof<HideoutDayPlan> |])
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
        let buildPlanVmMethod = controllerType.GetMethod("BuildDayPlanViewModel", BindingFlags.Public ||| BindingFlags.Static)

        let snap0 = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.False(snap0.HasRadioWeatherIntel)
        Assert.False(snap0.HasRadioPatrolIntel)

        // With HasRadioWeatherIntel = false & HasRadioPatrolIntel = false -> unconfirmed strings
        let vm0 = buildVmMethod.Invoke(null, [| box snap0 |])
        Assert.Contains("UNCONFIRMED", vmType.GetProperty("WeatherText").GetValue(vm0) :?> string)
        Assert.Equal("PATROL: UNCONFIRMED [USE RADIO TRANSMIT]", vmType.GetProperty("SitePressureText").GetValue(vm0) :?> string)

        // With 1 Med: only living injured/revived soldiers (soldier-2, soldier-3) enabled
        let enabled0 = vmType.GetProperty("TreatButtonEnabled").GetValue(vm0) :?> bool[]
        Assert.Equal<bool[]>([| false; true; true; false |], enabled0)

        // Selecting soldier-2 allocates the 1 Med -> soldier-3 disables because 0 unallocated Meds remain
        let planOneMed = Interop.SetPlanTreatSoldier HideoutDayPlan.Empty "soldier-2" true
        let vmOneMed = buildPlanVmMethod.Invoke(null, [| box snap0; box planOneMed |])
        Assert.Equal<bool[]>([| false; true; false; false |], vmType.GetProperty("TreatButtonChecked").GetValue(vmOneMed) :?> bool[])
        Assert.Equal<bool[]>([| false; true; false; false |], vmType.GetProperty("TreatButtonEnabled").GetValue(vmOneMed) :?> bool[])
        let sigOneMed = vmType.GetProperty("SignaturePreviewText").GetValue(vmOneMed) :?> string
        Assert.Contains("1 MEDS", sigOneMed)
        Assert.Contains("+0%", sigOneMed)

        // Adding RadioTransmit previews +20% RF signature (total 30%)
        let planTreatAndTransmit = Interop.SetPlanRadioMode planOneMed RadioMode.RadioTransmit
        let vmTransmitPreview = buildPlanVmMethod.Invoke(null, [| box snap0; box planTreatAndTransmit |])
        let sigTransmit = vmType.GetProperty("SignaturePreviewText").GetValue(vmTransmitPreview) :?> string
        Assert.Contains("1 MEDS", sigTransmit)
        Assert.Contains("+20%", sigTransmit)
        Assert.Contains("30%", sigTransmit)
        Assert.Equal(RadioMode.RadioTransmit, vmType.GetProperty("SelectedRadioMode").GetValue(vmTransmitPreview) :?> RadioMode)

        // Commit via StepHideoutDay -> soldier-2 heals to 65/65, Meds = 0, Compromise = 30, both intel flags true
        let afterTransmitSnap = stepMethod.Invoke(coord, [| box planTreatAndTransmit |]) :?> OperationSnapshotDto
        Assert.Equal(0, afterTransmitSnap.Meds)
        Assert.Equal(30, afterTransmitSnap.HideoutCompromise)
        Assert.True(afterTransmitSnap.HasRadioWeatherIntel)
        Assert.True(afterTransmitSnap.HasRadioPatrolIntel)
        Assert.Equal(65, afterTransmitSnap.Roster.[1].Hp)
        Assert.Equal(65, afterTransmitSnap.Roster.[1].RevivedCap)
        Assert.Equal(1, afterTransmitSnap.Roster.[1].MedicalRestDays)

        // Now SitePressureText shows full count/goal/HP/QRF readout for ParishAlert = 40 (7, VillageSweep, 75 HP, 105s)
        let vmAfterTransmit = buildVmMethod.Invoke(null, [| box afterTransmitSnap |])
        Assert.DoesNotContain("UNCONFIRMED", vmType.GetProperty("WeatherText").GetValue(vmAfterTransmit) :?> string)
        let fullSitePressure = vmType.GetProperty("SitePressureText").GetValue(vmAfterTransmit) :?> string
        Assert.Contains("PATROL: 7", fullSitePressure)
        Assert.Contains("VILLAGE SWEEP", fullSitePressure)
        Assert.Contains("75 HP", fullSitePressure)
        Assert.Contains("QRF: ~105s", fullSitePressure)
        // soldier-2 still needs Day 2 healing, soldier-3 is 70/100, but Meds = 0 -> all Treat buttons disabled
        Assert.Equal<bool[]>([| false; false; false; false |], vmType.GetProperty("TreatButtonEnabled").GetValue(vmAfterTransmit) :?> bool[])

        // Step with RadioListen -> Weather confirmed, Patrol unconfirmed
        let afterListenSnap = stepMethod.Invoke(coord, [| box { HideoutDayPlan.Empty with RadioMode = RadioMode.RadioListen } |]) :?> OperationSnapshotDto
        Assert.True(afterListenSnap.HasRadioWeatherIntel)
        Assert.False(afterListenSnap.HasRadioPatrolIntel)
        let vmAfterListen = buildVmMethod.Invoke(null, [| box afterListenSnap |])
        Assert.DoesNotContain("UNCONFIRMED", vmType.GetProperty("WeatherText").GetValue(vmAfterListen) :?> string)
        Assert.Equal("PATROL: UNCONFIRMED [USE RADIO TRANSMIT]", vmType.GetProperty("SitePressureText").GetValue(vmAfterListen) :?> string)
    finally
        loadCtx.Unload()

[<Fact>]
let ``ISS_25_Untreated_soldiers_recover_HP_overnight_by_warmth_dryness_and_fed_state_capped_by_RevivedCap`` () =
    let fresh = Operation.createNew ()
    let wetColdReadiness : ReadinessState =
        { Food = 0.40f
          Hydration = 0.50f
          Warmth = 0.45f
          Dryness = 0.30f }
    let coldDryReadiness : ReadinessState =
        { Food = 0.40f
          Hydration = 0.80f
          Warmth = 0.40f
          Dryness = 0.90f }

    let baseOp =
        { fresh with
            Day = 2
            Supplies = { fresh.Supplies with Fuel = 3; Rations = 2; Meds = 2 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with Hp = 40; RevivedCap = 100; Readiness = wetColdReadiness }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with Hp = 25; RevivedCap = 25; Readiness = wetColdReadiness }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with Hp = 40; RevivedCap = 65; Readiness = coldDryReadiness }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Hp = 0; IsDead = true; Readiness = Readiness.DefaultFullReadiness })) }

    // 1. Cold & wet (Empty plan on wetColdReadiness -> Food=0.25, Warmth=0.30, Dryness=0.30) -> +10 HP;
    //    Cold & dry (soldier-3: Food=0.25, Warmth=0.25, Dryness=0.90) -> +20 HP;
    //    RevivedCap=25 (soldier-2) stays at 25; dead soldier-4 stays at 0.
    let coldDark = Operation.stepHideoutDay HideoutDayPlan.Empty baseOp
    Assert.Equal(50, coldDark.Roster.[ActorId "soldier-1"].Hp)
    Assert.Equal(25, coldDark.Roster.[ActorId "soldier-2"].Hp)
    Assert.Equal(60, coldDark.Roster.[ActorId "soldier-3"].Hp)
    Assert.Equal(65, coldDark.Roster.[ActorId "soldier-3"].RevivedCap)
    Assert.Equal(0, coldDark.Roster.[ActorId "soldier-4"].Hp)
    Assert.True(coldDark.Roster.[ActorId "soldier-4"].IsDead)

    // 2. CookHotMeal only -> soldier-1 is fed & warm (Food=1.0, Warmth=0.80) but still wet (Dryness=0.30) -> +20 HP;
    //    soldier-3 becomes fed, warm (0.40+0.35=0.75), & dry (0.90) -> +30 HP, capped at RevivedCap=65.
    let cookOnly = Operation.stepHideoutDay { HideoutDayPlan.Empty with CookHotMeal = true } baseOp
    Assert.Equal(60, cookOnly.Roster.[ActorId "soldier-1"].Hp)
    Assert.Equal(25, cookOnly.Roster.[ActorId "soldier-2"].Hp)
    Assert.Equal(65, cookOnly.Roster.[ActorId "soldier-3"].Hp)

    // 3. DryKit only -> soldier-1 is warm & dry (Warmth=1.0, Dryness=1.0) but unfed (Food=0.25) -> +20 HP.
    let dryOnly = Operation.stepHideoutDay { HideoutDayPlan.Empty with DryKit = true } baseOp
    Assert.Equal(60, dryOnly.Roster.[ActorId "soldier-1"].Hp)
    Assert.Equal(25, dryOnly.Roster.[ActorId "soldier-2"].Hp)
    Assert.Equal(60, dryOnly.Roster.[ActorId "soldier-3"].Hp)

    // 4. CookHotMeal + DryKit -> fed & dry (Food=1.0, Warmth=1.0, Dryness=1.0) -> +30 HP, capped at RevivedCap.
    let fedAndDry =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with CookHotMeal = true; DryKit = true }
            baseOp
    Assert.Equal(70, fedAndDry.Roster.[ActorId "soldier-1"].Hp)
    Assert.Equal(25, fedAndDry.Roster.[ActorId "soldier-2"].Hp)
    Assert.Equal(65, fedAndDry.Roster.[ActorId "soldier-3"].Hp)

    // 5. Passive recovery never lowers Hp if already >= RevivedCap, resets MedicalRestDays on reaching 100/100,
    //    and does not stack onto Med-treated soldiers (+40 only).
    let edgeOp =
        { fresh with
            Day = 3
            Supplies = { fresh.Supplies with Meds = 1 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with Hp = 80; RevivedCap = 100; MedicalRestDays = 1 }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with Hp = 10; RevivedCap = 100; MedicalRestDays = 0 }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with Hp = 60; RevivedCap = 50; MedicalRestDays = 0 })) }
    let afterEdge =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with TreatSoldierIds = [ ActorId "soldier-2" ] }
            edgeOp
    Assert.Equal(100, afterEdge.Roster.[ActorId "soldier-1"].Hp)
    Assert.Equal(0, afterEdge.Roster.[ActorId "soldier-1"].MedicalRestDays)
    Assert.Equal(50, afterEdge.Roster.[ActorId "soldier-2"].Hp)
    Assert.Equal(1, afterEdge.Roster.[ActorId "soldier-2"].MedicalRestDays)
    Assert.Equal(60, afterEdge.Roster.[ActorId "soldier-3"].Hp)


