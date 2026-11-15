module StayBehind.Core.Tests.HideoutStoveChargerTests

open System
open StayBehind.Core
open Xunit

[<Fact>]
let ``Raid_weather_soaking_and_drone_charge_persist_while_ColdAndDark_emits_zero_compromise_and_keeps_wet_kit_and_flat_battery`` () =
    let fresh = Operation.createNew ()
    Assert.Equal(1.0f, fresh.DroneCharge, 4)

    let allLiving = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ]

    // 1. Rain raid: -0.45 Dryness, -0.20 Warmth; partial Drone.Battery persists on Victory
    let rainOp = { fresh with Weather = WeatherCondition.Rain }
    let rainRaid0 = Operation.beginRaid rainOp
    let rainRaidDone =
        { rainRaid0 with
            Weather = WeatherCondition.Rain
            Drone = rainRaid0.Drone |> Option.map (fun d -> { d with Battery = 0.42f })
            Outcome = Victory(allLiving, []) }

    let afterRain = Operation.resolveRaid rainOp rainRaidDone
    Assert.Equal(0.42f, afterRain.DroneCharge, 4)
    for id in allLiving do
        let ps = afterRain.Roster.[id]
        Assert.Equal(0.55f, ps.Readiness.Dryness, 4)
        Assert.Equal(0.80f, ps.Readiness.Warmth, 4)

    // 2. Snow raid: -0.25 Dryness, -0.35 Warmth (clamped to 0.0..1.0); beginRaid seeds Drone.Battery from DroneCharge (> 0.05) without consuming DroneBatteries
    let snowOp =
        { afterRain with
            Weather = WeatherCondition.Snow
            Supplies = { afterRain.Supplies with DroneBatteries = 2 } }
    let snowRaid0 = Operation.beginRaid snowOp
    Assert.Equal(0.42f, snowRaid0.Drone.Value.Battery, 4)
    let snowRaidDone =
        { snowRaid0 with
            Weather = WeatherCondition.Snow
            Drone = snowRaid0.Drone |> Option.map (fun d -> { d with Battery = 0.03f })
            Outcome = Victory(allLiving, []) }

    let afterSnow = Operation.resolveRaid snowOp snowRaidDone
    Assert.Equal(2, afterSnow.Supplies.DroneBatteries)
    Assert.Equal(0.03f, afterSnow.DroneCharge, 4)
    for id in allLiving do
        let ps = afterSnow.Roster.[id]
        Assert.Equal(0.30f, ps.Readiness.Dryness, 4)
        Assert.Equal(0.45f, ps.Readiness.Warmth, 4)

    // 3. Fog raid: -0.15 Dryness, 0.0 Warmth; RetreatedMapEdge and ScatteredByQrf force DroneCharge = 0.0
    let fogOp = { fresh with Weather = WeatherCondition.Fog }
    let fogRaid0 = Operation.beginRaid fogOp
    let fogRetreat =
        { fogRaid0 with
            Weather = WeatherCondition.Fog
            Drone = fogRaid0.Drone |> Option.map (fun d -> { d with Battery = 0.77f })
            Outcome = RetreatedMapEdge(allLiving, []) }
    let afterFogRetreat = Operation.resolveRaid fogOp fogRetreat
    Assert.Equal(0.0f, afterFogRetreat.DroneCharge, 4)
    Assert.Equal(0.85f, afterFogRetreat.Roster.[ActorId "soldier-1"].Readiness.Dryness, 4)
    Assert.Equal(1.00f, afterFogRetreat.Roster.[ActorId "soldier-1"].Readiness.Warmth, 4)

    let scatterRaid =
        { fogRaid0 with
            Drone = fogRaid0.Drone |> Option.map (fun d -> { d with Battery = 0.90f })
            Outcome = ScatteredByQrf(allLiving, []) }
    let afterScatter = Operation.resolveRaid fogOp scatterRaid
    Assert.Equal(0.0f, afterScatter.DroneCharge, 4)

    // 4. beginRaid auto-consumes 1 DroneBatteries to set Battery = 1.0 ONLY when DroneCharge <= 0.05 and DroneBatteries > 0
    let flatWithBatteryOp =
        { afterSnow with
            DroneCharge = 0.03f
            Supplies = { afterSnow.Supplies with DroneBatteries = 1 } }
    let rechargedRaid = Operation.beginRaid flatWithBatteryOp
    Assert.Equal(1.0f, rechargedRaid.Drone.Value.Battery, 4)
    let afterAutoConsume = Operation.resolveRaid flatWithBatteryOp { rechargedRaid with Outcome = Victory(allLiving, []) }
    Assert.Equal(0, afterAutoConsume.Supplies.DroneBatteries)

    let flatNoBatteryOp =
        { afterSnow with
            DroneCharge = 0.03f
            Supplies = { afterSnow.Supplies with DroneBatteries = 0 } }
    let stillFlatRaid = Operation.beginRaid flatNoBatteryOp
    Assert.Equal(0.03f, stillFlatRaid.Drone.Value.Battery, 4)

    // 5. Empty HideoutDayPlan & stepHideoutColdRest: 0 Fuel/Rations spent, +0 HideoutCompromise, ParishAlert -5 (floor 0),
    //    Hp/RevivedCap/Dryness/DroneCharge unchanged, mild overnight Food -0.20 (floor 0.25) & Warmth -0.15 (floor 0.25)
    let preRest =
        { afterSnow with
            ParishAlert = 12
            HideoutCompromise = 20
            Supplies = { afterSnow.Supplies with Fuel = 3; Rations = 2 }
            Roster =
                afterSnow.Roster
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Hp = 60
                        RevivedCap = 60
                        Readiness = { Food = 0.50f; Hydration = 0.80f; Warmth = 0.35f; Dryness = 0.30f } }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Hp = 25
                        RevivedCap = 25
                        Readiness = { Food = 0.30f; Hydration = 0.70f; Warmth = 0.28f; Dryness = 0.30f } })) }

    let afterEmptyPlan = Operation.stepHideoutDay HideoutDayPlan.Empty preRest
    let afterColdRest = Operation.stepHideoutColdRest preRest
    Assert.Equal(afterEmptyPlan, afterColdRest)

    Assert.Equal(preRest.Day + 1, afterEmptyPlan.Day)
    Assert.Equal(3, afterEmptyPlan.Supplies.Fuel)
    Assert.Equal(2, afterEmptyPlan.Supplies.Rations)
    Assert.Equal(20, afterEmptyPlan.HideoutCompromise)
    Assert.Equal(7, afterEmptyPlan.ParishAlert)
    Assert.Equal(0.03f, afterEmptyPlan.DroneCharge, 4)

    let s1 = afterEmptyPlan.Roster.[ActorId "soldier-1"]
    Assert.Equal(60, s1.Hp)
    Assert.Equal(60, s1.RevivedCap)
    Assert.Equal(0.30f, s1.Readiness.Dryness, 4)
    Assert.Equal(0.30f, s1.Readiness.Food, 4)
    Assert.Equal(0.25f, s1.Readiness.Warmth, 4)

    let s2 = afterEmptyPlan.Roster.[ActorId "soldier-2"]
    Assert.Equal(25, s2.Hp)
    Assert.Equal(25, s2.RevivedCap)
    Assert.Equal(0.30f, s2.Readiness.Dryness, 4)
    Assert.Equal(0.25f, s2.Readiness.Food, 4)
    Assert.Equal(0.25f, s2.Readiness.Warmth, 4)

    // ParishAlert floor at 0
    let lowAlertAfter = Operation.stepHideoutColdRest { preRest with ParishAlert = 3 }
    Assert.Equal(0, lowAlertAfter.ParishAlert)

[<Fact>]
let ``CookHotMeal_DryKit_and_ChargeDrone_spend_fuel_and_rations_restore_stamina_accuracy_and_drone_and_raise_compromise`` () =
    let fresh = Operation.createNew ()
    let wetTiredOp =
        { fresh with
            Day = 2
            HideoutCompromise = 10
            ParishAlert = 12
            DroneCharge = 0.20f
            Supplies = { fresh.Supplies with Fuel = 4; Rations = 2 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with Readiness = { Food = 0.40f; Hydration = 0.50f; Warmth = 0.45f; Dryness = 0.30f } }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Hp = 0; IsDead = true; Readiness = { Food = 0.40f; Hydration = 0.50f; Warmth = 0.45f; Dryness = 0.30f } })) }

    // 1. All three enabled with sufficient supplies -> spends 3 Fuel, 1 Rations, +45 HideoutCompromise, restores stamina/accuracy/drone
    let fullPlan = { HideoutDayPlan.Empty with CookHotMeal = true; DryKit = true; ChargeDrone = true }
    let afterAll = Operation.stepHideoutDay fullPlan wetTiredOp
    Assert.Equal(3, afterAll.Day)
    Assert.Equal(1, afterAll.Supplies.Fuel)
    Assert.Equal(1, afterAll.Supplies.Rations)
    Assert.Equal(55, afterAll.HideoutCompromise)
    Assert.Equal(7, afterAll.ParishAlert)
    Assert.Equal(1.0f, afterAll.DroneCharge, 4)

    let s1All = afterAll.Roster.[ActorId "soldier-1"]
    Assert.Equal(1.0f, s1All.Readiness.Food, 4)
    Assert.Equal(1.0f, s1All.Readiness.Hydration, 4)
    Assert.Equal(1.0f, s1All.Readiness.Warmth, 4)
    Assert.Equal(1.0f, s1All.Readiness.Dryness, 4)
    Assert.Equal(100.0f, Readiness.maxStamina s1All.Readiness, 4)
    Assert.Equal(1.0f, Readiness.accuracyMultiplier s1All.Readiness, 4)

    // Dead soldier untouched
    let s4Dead = afterAll.Roster.[ActorId "soldier-4"]
    Assert.True(s4Dead.IsDead)
    Assert.Equal(0.40f, s4Dead.Readiness.Food, 4)

    // Next raid starts with restored stamina, accuracy, and 100% drone battery
    let nextRaid = Operation.beginRaid afterAll
    Assert.Equal(100.0f, nextRaid.Soldiers.[ActorId "soldier-1"].Stamina, 4)
    Assert.Equal(1.0f, nextRaid.Drone.Value.Battery, 4)

    // 2. CookHotMeal alone: spends 1 Fuel + 1 Rations, +15 compromise, Food=1.0, Hydration=1.0, Warmth = min 1.0 (Warmth + 0.35), Dryness unchanged
    let cookOnly = Operation.stepHideoutDay { HideoutDayPlan.Empty with CookHotMeal = true } wetTiredOp
    Assert.Equal(3, cookOnly.Supplies.Fuel)
    Assert.Equal(1, cookOnly.Supplies.Rations)
    Assert.Equal(25, cookOnly.HideoutCompromise)
    Assert.Equal(0.20f, cookOnly.DroneCharge, 4)
    let s1Cook = cookOnly.Roster.[ActorId "soldier-1"]
    Assert.Equal(1.0f, s1Cook.Readiness.Food, 4)
    Assert.Equal(1.0f, s1Cook.Readiness.Hydration, 4)
    Assert.Equal(0.80f, s1Cook.Readiness.Warmth, 4)
    Assert.Equal(0.30f, s1Cook.Readiness.Dryness, 4)

    // 3. DryKit alone: spends 1 Fuel, +12 compromise, Dryness=1.0, Warmth=1.0, Food chills -0.20 (floor 0.25)
    let dryOnly = Operation.stepHideoutDay { HideoutDayPlan.Empty with DryKit = true } wetTiredOp
    Assert.Equal(3, dryOnly.Supplies.Fuel)
    Assert.Equal(2, dryOnly.Supplies.Rations)
    Assert.Equal(22, dryOnly.HideoutCompromise)
    let s1Dry = dryOnly.Roster.[ActorId "soldier-1"]
    Assert.Equal(1.0f, s1Dry.Readiness.Dryness, 4)
    Assert.Equal(1.0f, s1Dry.Readiness.Warmth, 4)
    Assert.Equal(0.25f, s1Dry.Readiness.Food, 4)

    // 4. ChargeDrone alone: spends 1 Fuel, +18 compromise, DroneCharge=1.0, overnight chill/hunger still applies
    let chargeOnly = Operation.stepHideoutDay { HideoutDayPlan.Empty with ChargeDrone = true } wetTiredOp
    Assert.Equal(3, chargeOnly.Supplies.Fuel)
    Assert.Equal(2, chargeOnly.Supplies.Rations)
    Assert.Equal(28, chargeOnly.HideoutCompromise)
    Assert.Equal(1.0f, chargeOnly.DroneCharge, 4)
    let s1Charge = chargeOnly.Roster.[ActorId "soldier-1"]
    Assert.Equal(0.25f, s1Charge.Readiness.Food, 4)
    Assert.Equal(0.30f, s1Charge.Readiness.Warmth, 4)

    // 5. Unaffordable toggles ignored cleanly
    let zeroFuelOp = { wetTiredOp with Supplies = { wetTiredOp.Supplies with Fuel = 0; Rations = 2 } }
    let noFuelResult = Operation.stepHideoutDay fullPlan zeroFuelOp
    Assert.Equal(0, noFuelResult.Supplies.Fuel)
    Assert.Equal(2, noFuelResult.Supplies.Rations)
    Assert.Equal(10, noFuelResult.HideoutCompromise)
    Assert.Equal(0.20f, noFuelResult.DroneCharge, 4)

    // With Fuel=1 and Rations=0, CookHotMeal is skipped and DryKit consumes the 1 Fuel
    let noRationsOp = { wetTiredOp with Supplies = { wetTiredOp.Supplies with Fuel = 1; Rations = 0 } }
    let noRationsResult = Operation.stepHideoutDay { HideoutDayPlan.Empty with CookHotMeal = true; DryKit = true; ChargeDrone = false } noRationsOp
    Assert.Equal(0, noRationsResult.Supplies.Fuel)
    Assert.Equal(0, noRationsResult.Supplies.Rations)
    Assert.Equal(22, noRationsResult.HideoutCompromise)
    Assert.Equal(1.0f, noRationsResult.Roster.[ActorId "soldier-1"].Readiness.Dryness, 4)
    Assert.Equal(0.25f, noRationsResult.Roster.[ActorId "soldier-1"].Readiness.Food, 4)

    // With Fuel=2 and Rations=1, CookHotMeal + DryKit run and ChargeDrone is skipped cleanly
    let twoFuelOp = { wetTiredOp with Supplies = { wetTiredOp.Supplies with Fuel = 2; Rations = 1 } }
    let twoFuelResult = Operation.stepHideoutDay fullPlan twoFuelOp
    Assert.Equal(0, twoFuelResult.Supplies.Fuel)
    Assert.Equal(0, twoFuelResult.Supplies.Rations)
    Assert.Equal(37, twoFuelResult.HideoutCompromise)
    Assert.Equal(0.20f, twoFuelResult.DroneCharge, 4)

[<Fact>]
let ``HideoutScreen_stove_charger_toggles_preview_costs_and_commit_StepHideoutDay`` () =
    let repoRoot =
        let rec walk (dir: System.IO.DirectoryInfo) =
            if isNull dir then failwith "Could not locate StayBehind.sln"
            elif System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
            else walk dir.Parent
        walk (System.IO.DirectoryInfo(AppContext.BaseDirectory))

    let tscnPath = System.IO.Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn")
    let tscnText = System.IO.File.ReadAllText(tscnPath)

    // Preserve Phase 01 nodes and check new stove/charger/preview/readiness nodes
    Assert.Contains("""[node name="RestDayButton" type="Button" """, tscnText)
    Assert.Contains("REST DAY (COLD & DARK)", tscnText)
    Assert.Contains("""[node name="CommitDayButton" type="Button" """, tscnText)
    Assert.Contains("EXECUTE DAY PLAN", tscnText)
    Assert.Contains("""[node name="SignaturePreviewLabel" type="Label" """, tscnText)
    Assert.Contains("""[node name="DroneChargeLabel" type="Label" """, tscnText)

    for toggleName in [ "CookHotMealToggle"; "DryKitToggle"; "ChargeDroneToggle" ] do
        let rx = System.Text.RegularExpressions.Regex($"""\[node name="{toggleName}" type="CheckBox"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = rx.Match(tscnText)
        Assert.True(m.Success, $"Expected {toggleName} CheckBox in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 0", m.Value)

    for i in 0 .. 3 do
        let rx = System.Text.RegularExpressions.Regex($"""\[node name="ReadinessLabel{i}" type="Label"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = rx.Match(tscnText)
        Assert.True(m.Success, $"Expected ReadinessLabel{i} Label in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 2", m.Value)

    for panelNode in [ "DayPlanPanel"; "DayPlanStack"; "DayPlanHeaderLabel"; "TaskToggleRow"; "SignaturePreviewLabel"; "DroneChargeLabel" ] do
        let rx = System.Text.RegularExpressions.Regex($"""\[node name="{panelNode}" type="[^"]+"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
        let m = rx.Match(tscnText)
        Assert.True(m.Success, $"Expected {panelNode} in HideoutScreen.tscn")
        Assert.Contains("mouse_filter = 2", m.Value)

    let binDir = System.IO.Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = System.IO.Path.Combine(binDir, "StayBehind.dll")
    let loadCtx = System.Runtime.Loader.AssemblyLoadContext("StayBehindStoveUiTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = System.IO.Path.Combine(binDir, name.Name + ".dll")
            if System.IO.File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        Assert.NotNull(sessionType.GetMethod("StepHideoutDay", [| typeof<HideoutDayPlan> |]))
        Assert.NotNull(coordType.GetMethod("StepHideoutDay", [| typeof<HideoutDayPlan> |]))
        Assert.NotNull(controllerType.GetMethod("ExecuteDayPlan", System.Reflection.BindingFlags.Public ||| System.Reflection.BindingFlags.Instance))

        let baseOp = Operation.createNew ()
        let wetOp =
            { baseOp with
                Day = 2
                HideoutCompromise = 10
                DroneCharge = 0.25f
                Supplies = { baseOp.Supplies with Fuel = 3; Rations = 1 }
                Roster =
                    baseOp.Roster
                    |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                        { s with Readiness = { Food = 0.60f; Hydration = 0.80f; Warmth = 0.40f; Dryness = 0.30f } })) }

        let coord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box wetOp |])
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot")
        let stepMethod = coordType.GetMethod("StepHideoutDay", [| typeof<HideoutDayPlan> |])
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", System.Reflection.BindingFlags.Public ||| System.Reflection.BindingFlags.Static)
        let buildPlanVmMethod = controllerType.GetMethod("BuildDayPlanViewModel", System.Reflection.BindingFlags.Public ||| System.Reflection.BindingFlags.Static)
        Assert.NotNull(buildPlanVmMethod)

        let snap0 = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(0.25f, snap0.DroneCharge, 4)

        let emptyVm = buildVmMethod.Invoke(null, [| box snap0 |])
        Assert.Equal("DRONE CHARGE: 25%", vmType.GetProperty("DroneChargeText").GetValue(emptyVm) :?> string)
        Assert.True(vmType.GetProperty("CanCookHotMeal").GetValue(emptyVm) :?> bool)
        Assert.True(vmType.GetProperty("CanDryKit").GetValue(emptyVm) :?> bool)
        Assert.True(vmType.GetProperty("CanChargeDrone").GetValue(emptyVm) :?> bool)

        let readinessRows0 = vmType.GetProperty("RosterReadinessRows").GetValue(emptyVm) :?> string[]
        Assert.Contains("STAM 70", readinessRows0.[0])
        Assert.Contains("ACC 68%", readinessRows0.[0])

        // Previewing all three toggles computes exact Fuel/Rations cost and +45% compromise
        let plan = { HideoutDayPlan.Empty with CookHotMeal = true; DryKit = true; ChargeDrone = true }
        let previewVm = buildPlanVmMethod.Invoke(null, [| box snap0; box plan |])
        let sigText = vmType.GetProperty("SignaturePreviewText").GetValue(previewVm) :?> string
        Assert.Contains("3 FUEL", sigText)
        Assert.Contains("1 RATIONS", sigText)
        Assert.Contains("+45%", sigText)
        Assert.Contains("55%", sigText)

        // Commit via StepHideoutDay
        let afterSnap = stepMethod.Invoke(coord, [| box plan |]) :?> OperationSnapshotDto
        Assert.Equal(3, afterSnap.Day)
        Assert.Equal(0, afterSnap.Fuel)
        Assert.Equal(0, afterSnap.Rations)
        Assert.Equal(55, afterSnap.HideoutCompromise)
        Assert.Equal(1.0f, afterSnap.DroneCharge, 4)

        // After spending all Fuel and Rations, unaffordable toggles disable cleanly
        let afterVm = buildVmMethod.Invoke(null, [| box afterSnap |])
        Assert.Equal("DRONE CHARGE: 100%", vmType.GetProperty("DroneChargeText").GetValue(afterVm) :?> string)
        Assert.False(vmType.GetProperty("CanCookHotMeal").GetValue(afterVm) :?> bool)
        Assert.False(vmType.GetProperty("CanDryKit").GetValue(afterVm) :?> bool)
        Assert.False(vmType.GetProperty("CanChargeDrone").GetValue(afterVm) :?> bool)
        let readinessRows1 = vmType.GetProperty("RosterReadinessRows").GetValue(afterVm) :?> string[]
        Assert.Contains("STAM 100", readinessRows1.[0])
        Assert.Contains("ACC 100%", readinessRows1.[0])
    finally
        loadCtx.Unload()
