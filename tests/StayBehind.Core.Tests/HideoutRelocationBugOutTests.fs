module StayBehind.Core.Tests.HideoutRelocationBugOutTests

open System
open System.IO
open System.Reflection
open System.Runtime.Loader
open System.Text.RegularExpressions
open StayBehind.Core
open Xunit

[<Fact>]
let ``RelocateHideout_spends_one_day_resets_compromise_to_zero_and_trims_supplies_to_squad_bergen_carry_limit`` () =
    Assert.Equal(16, Logistics.hideoutRelocationCarryLimit 4)
    Assert.Equal(12, Logistics.hideoutRelocationCarryLimit 3)
    Assert.Equal(0, Logistics.hideoutRelocationCarryLimit 0)

    let fresh = Operation.createNew ()
    Assert.False(fresh.WasForcedBugOut)

    // 3 living soldiers (soldier-1 & soldier-2 on Nato556, soldier-3 on Ru545; soldier-4 KIA)
    // Carry cap = 3 * 4 = 12 bulk units.
    // Personal ammo preserved: 2 * 60 = 120 Ammo556, 1 * 60 = 60 Ammo545.
    // Assigned Ru545 rifle (1 in soldier-3's hands) is NOT a bulk item and always survives;
    // spare Rifles545 = 2 - 1 = 1 bulk unit.
    // Surplus ammo: 75 Ammo556 -> 3 thirty-round packs (30+30+15); 45 Ammo545 -> 2 thirty-round packs.
    let loadedOp =
        { fresh with
            Day = 3
            HideoutCompromise = 80
            ParishAlert = 25
            WasForcedBugOut = true
            DroneCharge = 0.65f
            Supplies =
                { Rations = 4
                  Fuel = 4
                  Meds = 3
                  DroneBatteries = 2
                  Ammo556 = 195
                  Ammo545 = 105
                  Rifles545 = 2
                  DemolitionParts = 1
                  RelayCodes = 1 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with
                        Hp = 85
                        RevivedCap = 100
                        EquippedCalibre = RifleCalibre.Nato556
                        Readiness = { Food = 0.90f; Hydration = 0.80f; Warmth = 0.70f; Dryness = 0.60f } }))
                |> Map.change (ActorId "soldier-2") (Option.map (fun s ->
                    { s with
                        Hp = 25
                        RevivedCap = 25
                        EquippedCalibre = RifleCalibre.Nato556
                        Readiness = { Food = 0.30f; Hydration = 0.75f; Warmth = 0.30f; Dryness = 0.50f } }))
                |> Map.change (ActorId "soldier-3") (Option.map (fun s ->
                    { s with
                        Hp = 90
                        RevivedCap = 100
                        EquippedCalibre = RifleCalibre.Ru545
                        Readiness = { Food = 0.20f; Hydration = 0.60f; Warmth = 0.15f; Dryness = 0.40f } }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Hp = 0; IsDead = true })) }

    // Total non-personal bulk units before trim:
    // DemoParts(1) + RelayCodes(1) + Meds(3) + Batteries(2) + Fuel(4) + Rations(4) + spare Rifles545(1) + surplus packs = 16+ > 12.
    // Carry cap = 12 -> keeps:
    // DemoParts(1) + RelayCodes(1) + Meds(3) + Batteries(2) + Fuel(4) + Rations(1) = 12.
    // Surplus Rations(3), spare Rifles545(1), and surplus ammo packs are left behind,
    // while assigned Ru545 rifle (1) and personal ammo (120 5.56mm, 60 5.45mm) survive.
    let relocated = Interop.RelocateHideout loadedOp

    Assert.Equal(4, relocated.Day)
    Assert.Equal(OperationOutcome.OperationActive, relocated.Outcome)
    Assert.Equal(0, relocated.HideoutCompromise)
    Assert.False(relocated.WasForcedBugOut)
    Assert.Equal(0.65f, relocated.DroneCharge, 4)

    Assert.Equal(1, relocated.Supplies.DemolitionParts)
    Assert.Equal(1, relocated.Supplies.RelayCodes)
    Assert.Equal(3, relocated.Supplies.Meds)
    Assert.Equal(2, relocated.Supplies.DroneBatteries)
    Assert.Equal(4, relocated.Supplies.Fuel)
    Assert.Equal(1, relocated.Supplies.Rations)
    Assert.Equal(1, relocated.Supplies.Rifles545)
    Assert.Equal(120, relocated.Supplies.Ammo556)
    Assert.Equal(60, relocated.Supplies.Ammo545)

    // Soldier HP, RevivedCap, Calibre preserved; march fatigue: Food -0.15 (floor 0.25), Warmth -0.10 (floor 0.25)
    let s1 = relocated.Roster.[ActorId "soldier-1"]
    Assert.Equal(85, s1.Hp)
    Assert.Equal(100, s1.RevivedCap)
    Assert.Equal(RifleCalibre.Nato556, s1.EquippedCalibre)
    Assert.Equal(0.75f, s1.Readiness.Food, 4)
    Assert.Equal(0.60f, s1.Readiness.Warmth, 4)

    let s2 = relocated.Roster.[ActorId "soldier-2"]
    Assert.Equal(25, s2.Hp)
    Assert.Equal(25, s2.RevivedCap)
    Assert.Equal(0.25f, s2.Readiness.Food, 4)
    Assert.Equal(0.25f, s2.Readiness.Warmth, 4)

    // Already below 0.25 stays clamped without artificial boost
    let s3 = relocated.Roster.[ActorId "soldier-3"]
    Assert.Equal(RifleCalibre.Ru545, s3.EquippedCalibre)
    Assert.Equal(0.20f, s3.Readiness.Food, 4)
    Assert.Equal(0.15f, s3.Readiness.Warmth, 4)

    // When carry cap has room for spare Rifles545 and surplus 30-round ammo packs, priority preserves spare rifle then packs
    let smallStockOp =
        { fresh with
            Day = 2
            HideoutCompromise = 40
            Supplies =
                { Logistics.emptySupplyStock with
                    Meds = 2
                    Fuel = 1
                    Rations = 1
                    Rifles545 = 2 // 0 assigned + 2 spare -> 2 units
                    Ammo556 = 285 // 4*60=240 personal + 45 surplus (2 packs: 30 + 15)
                    Ammo545 = 30 } // 0*60=0 personal + 30 surplus (1 pack)
            // With 1 living soldier -> cap = 4: Meds(2) + Fuel(1) + Rations(1) = 4; or with 2 living soldiers -> cap = 8:
            // Meds(2) + Fuel(1) + Rations(1) + spare Rifles545(2) + 2 packs 5.56(45) = 8; 5.45 pack dropped.
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with Hp = 0; IsDead = true }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }
    // Wait: with 2 Nato556 soldiers, personal 5.56 = 120, surplus 5.56 = 285 - 120 = 165 (6 packs).
    // Let's test exact boundary with Ammo556 = 165 (120 personal + 45 surplus = 2 packs):
    let twoSoldierTrim =
        Operation.relocateHideout
            { smallStockOp with
                Supplies = { smallStockOp.Supplies with Ammo556 = 165 } }
    // 2 living soldiers -> cap = 8: Meds(2) + Fuel(1) + Rations(1) + spare Rifles545(2) + 2 surplus 5.56 packs(45) = 8; Ammo545(30) dropped
    Assert.Equal(2, twoSoldierTrim.Supplies.Meds)
    Assert.Equal(1, twoSoldierTrim.Supplies.Fuel)
    Assert.Equal(1, twoSoldierTrim.Supplies.Rations)
    Assert.Equal(2, twoSoldierTrim.Supplies.Rifles545)
    Assert.Equal(165, twoSoldierTrim.Supplies.Ammo556)
    Assert.Equal(0, twoSoldierTrim.Supplies.Ammo545)

    // Relocating on Day = MaxDays advances Day past MaxDays -> OperationDefeat
    let day7Op = { fresh with Day = fresh.MaxDays; HideoutCompromise = 50 }
    let day8Defeat = Operation.relocateHideout day7Op
    Assert.Equal(8, day8Defeat.Day)
    Assert.Equal(OperationOutcome.OperationDefeat, day8Defeat.Outcome)
    Assert.Equal(day8Defeat, Operation.relocateHideout day8Defeat)

[<Fact>]
let ``Reaching_100pct_HideoutCompromise_forces_midnight_bugout_losing_bulk_stores_draining_drone_and_leaving_squad_cold_and_exhausted`` () =
    let fresh = Operation.createNew ()

    // 1. StepHideoutDay pushes compromise >= 100 -> forced midnight bug-out
    // 3 living soldiers: soldier-1 (Nato556), soldier-2 (Nato556), soldier-3 (Ru545); soldier-4 KIA.
    // Fighting Order light budget = 3 (RelayCodes=1, Meds=2, Batteries=0); spare Rifles545 lost while assigned Ru545 survives.
    let preStepBugOut =
        { fresh with
            Day = 3
            HideoutCompromise = 70
            DroneCharge = 0.85f
            Supplies =
                { Rations = 4
                  Fuel = 3
                  Meds = 4
                  DroneBatteries = 2
                  Ammo556 = 150
                  Ammo545 = 90
                  Rifles545 = 3 // 1 assigned to soldier-3 + 2 unassigned spares
                  DemolitionParts = 1
                  RelayCodes = 1 }
            Roster =
                fresh.Roster
                |> Map.change (ActorId "soldier-3") (Option.map (fun s -> { s with EquippedCalibre = RifleCalibre.Ru545 }))
                |> Map.change (ActorId "soldier-4") (Option.map (fun s ->
                    { s with Hp = 0; IsDead = true; Readiness = { Food = 0.90f; Hydration = 0.90f; Warmth = 0.90f; Dryness = 0.90f } })) }

    // CookHotMeal (+15) + RadioTransmit (+20) => 70 + 35 = 105 >= 100
    let afterStepBugOut =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with CookHotMeal = true; RadioMode = RadioMode.RadioTransmit }
            preStepBugOut

    Assert.Equal(4, afterStepBugOut.Day)
    Assert.Equal(OperationOutcome.OperationActive, afterStepBugOut.Outcome)
    Assert.True(afterStepBugOut.WasForcedBugOut)
    Assert.Equal(15, afterStepBugOut.HideoutCompromise)
    Assert.Equal(0.0f, afterStepBugOut.DroneCharge, 4)

    Assert.Equal(0, afterStepBugOut.Supplies.Fuel)
    Assert.Equal(0, afterStepBugOut.Supplies.Rations)
    Assert.Equal(0, afterStepBugOut.Supplies.DemolitionParts)
    Assert.Equal(1, afterStepBugOut.Supplies.Rifles545) // assigned rifle survives; 2 unassigned spares lost
    Assert.Equal(60, afterStepBugOut.Supplies.Ammo556) // 2 Nato556 * 30
    Assert.Equal(30, afterStepBugOut.Supplies.Ammo545) // 1 Ru545 * 30
    Assert.Equal(1, afterStepBugOut.Supplies.RelayCodes)
    Assert.Equal(2, afterStepBugOut.Supplies.Meds)
    Assert.Equal(0, afterStepBugOut.Supplies.DroneBatteries) // 1 + 2 = 3 = 1 light item per living soldier

    for id in [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ] do
        let r = afterStepBugOut.Roster.[id].Readiness
        Assert.Equal(0.25f, r.Food, 4)
        Assert.Equal(0.35f, r.Hydration, 4)
        Assert.Equal(0.20f, r.Warmth, 4)
        Assert.Equal(0.25f, r.Dryness, 4)
        Assert.Equal(30.0f, Readiness.maxStamina r, 4)
        Assert.InRange(Readiness.accuracyMultiplier r, 0.61f, 0.62f)

    // Dead soldier untouched
    Assert.Equal(0.90f, afterStepBugOut.Roster.[ActorId "soldier-4"].Readiness.Food, 4)

    // Next normal day without bug-out clears WasForcedBugOut
    let afterQuietDay = Operation.stepHideoutDay HideoutDayPlan.Empty afterStepBugOut
    Assert.False(afterQuietDay.WasForcedBugOut)
    Assert.Equal(15, afterQuietDay.HideoutCompromise)

    // 2. ResolveRaid pushing compromise >= 100 (e.g., 85 + escaped runner +15 = 100) triggers forced bug-out
    let preRaidBugOut =
        { preStepBugOut with
            Day = 4
            HideoutCompromise = 85
            WasForcedBugOut = false
            Supplies =
                { preStepBugOut.Supplies with
                    Meds = 1
                    DroneBatteries = 2
                    RelayCodes = 0 } }
    let raid0 = Operation.beginRaid preRaidBugOut
    let livingIds = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3" ]
    let raidWithRunner =
        { raid0 with
            Drone = raid0.Drone |> Option.map (fun d -> { d with Battery = 0.72f })
            EscapedRunnerIds = [ ActorId "patrol-1" ]
            Soldiers =
                raid0.Soldiers
                |> Map.change (ActorId "soldier-1") (Option.map (fun s ->
                    { s with PocketItem = Some { Kind = SupplyKind.Batteries; Quantity = 1 } }))
            Outcome = Victory(livingIds, []) }

    let afterRaidBugOut = Operation.resolveRaid preRaidBugOut raidWithRunner
    Assert.Equal(5, afterRaidBugOut.Day)
    Assert.Equal(OperationOutcome.OperationActive, afterRaidBugOut.Outcome)
    Assert.True(afterRaidBugOut.WasForcedBugOut)
    Assert.Equal(15, afterRaidBugOut.HideoutCompromise)
    Assert.Equal(0.0f, afterRaidBugOut.DroneCharge, 4)
    Assert.Equal(0, afterRaidBugOut.Supplies.Fuel)
    Assert.Equal(0, afterRaidBugOut.Supplies.Rations)
    Assert.Equal(1, afterRaidBugOut.Supplies.Rifles545)
    Assert.Equal(60, afterRaidBugOut.Supplies.Ammo556)
    Assert.Equal(30, afterRaidBugOut.Supplies.Ammo545)
    Assert.True(afterRaidBugOut.Roster.[ActorId "soldier-1"].PocketItem.IsNone)
    Assert.Equal(0.20f, afterRaidBugOut.Roster.[ActorId "soldier-1"].Readiness.Warmth, 4)

    // Next quiet raid clears WasForcedBugOut
    let nextQuietRaid0 = Operation.beginRaid afterRaidBugOut
    let afterQuietRaid = Operation.resolveRaid afterRaidBugOut { nextQuietRaid0 with Outcome = Victory(livingIds, []) }
    Assert.False(afterQuietRaid.WasForcedBugOut)

    // 3. OperationDefeat takes precedence over forced bug-out on Day = MaxDays (stepHideoutDay and resolveRaid)
    let day7StepOp = { preStepBugOut with Day = preStepBugOut.MaxDays; HideoutCompromise = 90 }
    let day7StepDefeat =
        Operation.stepHideoutDay
            { HideoutDayPlan.Empty with RadioMode = RadioMode.RadioTransmit }
            day7StepOp
    Assert.Equal(OperationOutcome.OperationDefeat, day7StepDefeat.Outcome)
    Assert.False(day7StepDefeat.WasForcedBugOut)
    Assert.Equal(100, day7StepDefeat.HideoutCompromise)

    let day7RaidOp = { preRaidBugOut with Day = preRaidBugOut.MaxDays; HideoutCompromise = 90 }
    let day7Raid0 = Operation.beginRaid day7RaidOp
    let day7RaidDefeat =
        Operation.resolveRaid
            day7RaidOp
            { day7Raid0 with EscapedRunnerIds = [ ActorId "patrol-1" ]; Outcome = Victory(livingIds, []) }
    Assert.Equal(OperationOutcome.OperationDefeat, day7RaidDefeat.Outcome)
    Assert.False(day7RaidDefeat.WasForcedBugOut)
    Assert.Equal(100, day7RaidDefeat.HideoutCompromise)

[<Fact>]
let ``HideoutScreen_renders_Relocate_carry_cap_and_MidnightBugOut_banner`` () =
    let repoRoot =
        let rec walk (dir: DirectoryInfo) =
            if isNull dir then failwith "Could not locate StayBehind.sln"
            elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
            else walk dir.Parent
        walk (DirectoryInfo(AppContext.BaseDirectory))

    let tscnPath = Path.Combine(repoRoot, "src", "StayBehind", "Scenes", "Ui", "HideoutScreen.tscn")
    let tscnText = File.ReadAllText(tscnPath)

    // RelocateHideoutButton in HideoutScreen.tscn with mouse_filter = 0 and expected label
    let relocateBtnRx = Regex("""\[node name="RelocateHideoutButton" type="Button"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    let relocateBtnMatch = relocateBtnRx.Match(tscnText)
    Assert.True(relocateBtnMatch.Success, "Expected RelocateHideoutButton in HideoutScreen.tscn")
    Assert.Contains("mouse_filter = 0", relocateBtnMatch.Value)
    Assert.Contains("RELOCATE HIDEOUT [1 DAY]", relocateBtnMatch.Value)

    // RelocationStatusLabel with mouse_filter = 2
    let statusLabelRx = Regex("""\[node name="RelocationStatusLabel" type="Label"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    let statusLabelMatch = statusLabelRx.Match(tscnText)
    Assert.True(statusLabelMatch.Success, "Expected RelocationStatusLabel in HideoutScreen.tscn")
    Assert.Contains("mouse_filter = 2", statusLabelMatch.Value)

    // BugOutBanner hidden by default with mouse_filter = 2 and MIDNIGHT BUG-OUT — STORES LOST text
    let bannerRx = Regex("""\[node name="BugOutBanner" type="PanelContainer"[^\]]*\]([\s\S]*?)(?=\n\[node |\z)""")
    let bannerMatch = bannerRx.Match(tscnText)
    Assert.True(bannerMatch.Success, "Expected BugOutBanner PanelContainer in HideoutScreen.tscn")
    Assert.Contains("visible = false", bannerMatch.Value)
    Assert.Contains("mouse_filter = 2", bannerMatch.Value)
    Assert.Contains("MIDNIGHT BUG-OUT — STORES LOST", tscnText)

    // Backwards-compatible 18-arg OperationSnapshotDto overload still works
    let fresh = Operation.createNew ()
    let legacy18 =
        OperationSnapshotDto(
            1, 7, 2, WeatherCondition.Clear, "Farmstead", OperationOutcomeKind.Active,
            Array.empty, fresh.Supplies, 0, 0, 0, 6, 120, 1.0f, true, true, PatrolGoalKind.Bivouac, 60)
    Assert.False(legacy18.WasForcedBugOut)

    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    let loadCtx = AssemblyLoadContext("StayBehindRelocBugOutUiTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let sessionType = asm.GetType("StayBehind.CoreBridge.OperationSession", throwOnError = true)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        Assert.NotNull(sessionType.GetMethod("RelocateHideout", Type.EmptyTypes))
        Assert.NotNull(coordType.GetMethod("RelocateHideout", Type.EmptyTypes))
        Assert.NotNull(controllerType.GetMethod("RelocateHideout", Type.EmptyTypes))

        // Overflow scenario: 3 living soldiers (cap 12), 16 bulk units -> CARRY: 16 / 12 + OVERFLOW
        let overflowOp =
            { fresh with
                Day = 2
                HideoutCompromise = 82
                Supplies =
                    { Rations = 5
                      Fuel = 5
                      Meds = 4
                      DroneBatteries = 2
                      Ammo556 = 180
                      Ammo545 = 0
                      Rifles545 = 0
                      DemolitionParts = 0
                      RelayCodes = 0 }
                Roster =
                    fresh.Roster
                    |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with Hp = 0; IsDead = true })) }

        let coord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box overflowOp |])
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot")
        let relocateMethod = coordType.GetMethod("RelocateHideout", Type.EmptyTypes)
        let stepMethod = coordType.GetMethod("StepHideoutDay", [| typeof<HideoutDayPlan> |])
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)
        let buildPlanVmMethod = controllerType.GetMethod("BuildDayPlanViewModel", BindingFlags.Public ||| BindingFlags.Static)

        let snap0 = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(12, snap0.RelocationCarryCap)
        Assert.Equal(16, snap0.CurrentBulkSupplyUnits)
        Assert.False(snap0.WasForcedBugOut)

        let vm0 = buildVmMethod.Invoke(null, [| box snap0 |])
        let carryText0 = vmType.GetProperty("RelocationCarryText").GetValue(vm0) :?> string
        Assert.Contains("CARRY: 16 / 12", carryText0)
        Assert.Contains("OVERFLOW", carryText0)
        Assert.True(vmType.GetProperty("IsRelocationOverflow").GetValue(vm0) :?> bool)
        Assert.True(vmType.GetProperty("CanRelocate").GetValue(vm0) :?> bool)
        Assert.False(vmType.GetProperty("IsBugOutBannerVisible").GetValue(vm0) :?> bool)

        // Planning RadioTransmit (+20) from 82% -> 100% warns BUG-OUT! in SignaturePreviewLabel
        let warnPlan = { HideoutDayPlan.Empty with RadioMode = RadioMode.RadioTransmit }
        let warnVm = buildPlanVmMethod.Invoke(null, [| box snap0; box warnPlan |])
        let sigWarn = vmType.GetProperty("SignaturePreviewText").GetValue(warnVm) :?> string
        Assert.Contains("BUG-OUT!", sigWarn)
        Assert.True(vmType.GetProperty("WillTriggerBugOut").GetValue(warnVm) :?> bool)

        // Committing the >= 100% plan triggers bug-out banner
        let bugOutSnap = stepMethod.Invoke(coord, [| box warnPlan |]) :?> OperationSnapshotDto
        Assert.True(bugOutSnap.WasForcedBugOut)
        Assert.Equal(15, bugOutSnap.HideoutCompromise)
        let bugOutVm = buildVmMethod.Invoke(null, [| box bugOutSnap |])
        Assert.True(vmType.GetProperty("IsBugOutBannerVisible").GetValue(bugOutVm) :?> bool)
        Assert.Equal("MIDNIGHT BUG-OUT — STORES LOST", vmType.GetProperty("BugOutBannerText").GetValue(bugOutVm) :?> string)

        // Next day transition (RelocateHideout or StepHideoutDay) clears WasForcedBugOut and hides banner
        let afterRelocateSnap = relocateMethod.Invoke(coord, Array.empty) :?> OperationSnapshotDto
        Assert.False(afterRelocateSnap.WasForcedBugOut)
        Assert.Equal(0, afterRelocateSnap.HideoutCompromise)
        let afterRelocateVm = buildVmMethod.Invoke(null, [| box afterRelocateSnap |])
        Assert.False(vmType.GetProperty("IsBugOutBannerVisible").GetValue(afterRelocateVm) :?> bool)
    finally
        loadCtx.Unload()

[<Fact>]
let ``Multi_day_survival_vs_signature_relocation_and_bugout_roundtrip`` () =
    let repoRoot =
        let rec walk (dir: DirectoryInfo) =
            if isNull dir then failwith "Could not locate StayBehind.sln"
            elif File.Exists(Path.Combine(dir.FullName, "StayBehind.sln")) then dir.FullName
            else walk dir.Parent
        walk (DirectoryInfo(AppContext.BaseDirectory))

    let binDir = Path.Combine(repoRoot, "src", "StayBehind", ".godot", "mono", "temp", "bin", "Debug")
    let stayBehindDll = Path.Combine(binDir, "StayBehind.dll")
    let loadCtx = AssemblyLoadContext("StayBehindMultiDayBugOutRoundtripTest", isCollectible = true)
    loadCtx.add_Resolving(fun ctx name ->
        if String.Equals(name.Name, "StayBehind.Core", StringComparison.Ordinal) then null
        else
            let candidate = Path.Combine(binDir, name.Name + ".dll")
            if File.Exists(candidate) then ctx.LoadFromAssemblyPath(candidate) else null)
    try
        let asm = loadCtx.LoadFromAssemblyPath(stayBehindDll)
        let coordType = asm.GetType("StayBehind.CoreBridge.OperationSessionCoordinator", throwOnError = true)
        let hostType = asm.GetType("StayBehind.CoreBridge.SimulationHost", throwOnError = true)
        let controllerType = asm.GetType("StayBehind.Presentation.HideoutScreenController", throwOnError = true)
        let vmType = asm.GetType("StayBehind.Presentation.HideoutViewModel", throwOnError = true)

        let fresh = Operation.createNew ()
        let startOp =
            { fresh with
                Day = 1
                HideoutCompromise = 80
                DroneCharge = 0.50f
                Supplies =
                    { fresh.Supplies with
                        Fuel = 4
                        Rations = 3
                        Meds = 2
                        DroneBatteries = 0
                        Ammo556 = 180
                        Ammo545 = 60
                        Rifles545 = 1 }
                Roster =
                    fresh.Roster
                    |> Map.change (ActorId "soldier-4") (Option.map (fun s -> { s with EquippedCalibre = RifleCalibre.Ru545 })) }

        let coord = coordType.GetConstructor([| typeof<OperationState> |]).Invoke([| box startOp |])
        let relocateMethod = coordType.GetMethod("RelocateHideout", Type.EmptyTypes)
        let stepMethod = coordType.GetMethod("StepHideoutDay", [| typeof<HideoutDayPlan> |])
        let queueMethod = coordType.GetMethod("QueueRaid", Type.EmptyTypes)
        let currentSnapProp = coordType.GetProperty("CurrentSnapshot")
        let resolveBootMethod = hostType.GetMethod("ResolveBootScenario", BindingFlags.Public ||| BindingFlags.Static)
        let tryCompleteMethod = hostType.GetMethod("TryCompleteCampaignRaid", BindingFlags.Public ||| BindingFlags.Static)
        let buildVmMethod = controllerType.GetMethod("BuildViewModel", BindingFlags.Public ||| BindingFlags.Static)

        // 1. Relocate at 80% compromise -> resets HideoutCompromise to 0% while preserving carried supplies (within 16 cap)
        let afterRelocate = relocateMethod.Invoke(coord, Array.empty) :?> OperationSnapshotDto
        Assert.Equal(2, afterRelocate.Day)
        Assert.Equal(0, afterRelocate.HideoutCompromise)
        Assert.False(afterRelocate.WasForcedBugOut)
        Assert.Equal(4, afterRelocate.Fuel)
        Assert.Equal(3, afterRelocate.Rations)
        Assert.Equal(2, afterRelocate.Meds)
        Assert.Equal(180, afterRelocate.Ammo556)
        Assert.Equal(60, afterRelocate.Ammo545)
        Assert.Equal(1, afterRelocate.Rifles545)

        // 2. Day 2 stove + charger + radio transmit (+15 +18 +20 = +53% compromise)
        let day2Plan =
            { HideoutDayPlan.Empty with
                CookHotMeal = true
                ChargeDrone = true
                RadioMode = RadioMode.RadioTransmit }
        let afterDay2 = stepMethod.Invoke(coord, [| box day2Plan |]) :?> OperationSnapshotDto
        Assert.Equal(3, afterDay2.Day)
        Assert.Equal(53, afterDay2.HideoutCompromise)
        Assert.False(afterDay2.WasForcedBugOut)
        Assert.Equal(1.0f, afterDay2.DroneCharge, 4)

        // 3. Day 3 pushes compromise >= 100% (53 + 15 + 12 + 20 = 100%) -> forced midnight bug-out
        let day3Plan =
            { HideoutDayPlan.Empty with
                CookHotMeal = true
                DryKit = true
                RadioMode = RadioMode.RadioTransmit }
        let afterBugOut = stepMethod.Invoke(coord, [| box day3Plan |]) :?> OperationSnapshotDto
        Assert.Equal(4, afterBugOut.Day)
        Assert.Equal(OperationOutcomeKind.Active, afterBugOut.Outcome)
        Assert.True(afterBugOut.WasForcedBugOut)
        Assert.Equal(15, afterBugOut.HideoutCompromise)
        Assert.Equal(0.0f, afterBugOut.DroneCharge, 4)
        Assert.Equal(0, afterBugOut.Fuel)
        Assert.Equal(0, afterBugOut.Rations)
        Assert.Equal(2, afterBugOut.Meds)
        Assert.Equal(1, afterBugOut.Rifles545)
        Assert.Equal(90, afterBugOut.Ammo556)
        Assert.Equal(30, afterBugOut.Ammo545)

        let bugOutVm = buildVmMethod.Invoke(null, [| box afterBugOut |])
        Assert.True(vmType.GetProperty("IsBugOutBannerVisible").GetValue(bugOutVm) :?> bool)

        // 4. QueueRaid + BeginRaid spawns cold/exhausted squad and 0.0 Drone.Battery
        Assert.NotNull(queueMethod.Invoke(coord, Array.empty))
        let bootSelection = resolveBootMethod.Invoke(null, [| coord |])
        let bootType = bootSelection.GetType()
        let raidState = bootType.GetProperty("State").GetValue(bootSelection) :?> SimulationState
        let isCampaignRaid = bootType.GetProperty("IsCampaignRaid").GetValue(bootSelection) :?> bool
        Assert.True(isCampaignRaid)

        let raidSnap = Interop.ToSnapshot raidState
        Assert.True(raidSnap.HasDrone)
        Assert.Equal(0.0f, raidSnap.Drone.Battery, 4)
        for s in raidSnap.Soldiers do
            Assert.Equal(30.0f, s.MaxStamina, 4)
            Assert.InRange(s.AccuracyMultiplier, 0.61f, 0.62f)
            Assert.Equal(30, s.AmmoRounds)

        // 5. Completing raid advances to Day 5 and clears WasForcedBugOut
        let livingIds = [ ActorId "soldier-1"; ActorId "soldier-2"; ActorId "soldier-3"; ActorId "soldier-4" ]
        let completedRaid = { raidState with Outcome = Victory(livingIds, []) }
        Assert.True(tryCompleteMethod.Invoke(null, [| coord; box completedRaid; box isCampaignRaid |]) :?> bool)

        let postRaidSnap = currentSnapProp.GetValue(coord) :?> OperationSnapshotDto
        Assert.Equal(5, postRaidSnap.Day)
        Assert.False(postRaidSnap.WasForcedBugOut)
        let postRaidVm = buildVmMethod.Invoke(null, [| box postRaidSnap |])
        Assert.False(vmType.GetProperty("IsBugOutBannerVisible").GetValue(postRaidVm) :?> bool)
    finally
        loadCtx.Unload()



