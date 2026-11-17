namespace StayBehind.Core

open System

type HideoutPlanEvaluation =
    { ExecutedCookHotMeal: bool
      ExecutedDryKit: bool
      ExecutedChargeDrone: bool
      ExecutedTreatSoldierIds: ActorId list
      FuelCost: int
      RationsCost: int
      MedsCost: int
      CompromiseDelta: int }

module OperationHideout =
    let DefaultMaxDays = 7
    let DefaultDroneOperatorId = ActorId "soldier-1"

    let forecastWeather (seed: uint32) (day: int) : WeatherCondition =
        if day <= 1 then
            WeatherCondition.Clear
        else
            let rng = DeterministicRng.create (seed + uint32 (day * 7919))
            let roll, _ = DeterministicRng.nextUInt32 rng
            match int (roll % 4u) with
            | 1 -> WeatherCondition.Rain
            | 2 -> WeatherCondition.Fog
            | 3 -> WeatherCondition.Snow
            | _ -> WeatherCondition.Clear

    let countRosterCalibreTotals (roster: Map<ActorId, PersistentSoldier>) : int * int * int =
        roster
        |> Map.fold
            (fun (total, nato, ru) _ ps ->
                if not ps.IsDead && ps.Hp > 0 then
                    match ps.EquippedCalibre with
                    | RifleCalibre.Ru545 -> total + 1, nato, ru + 1
                    | _ -> total + 1, nato + 1, ru
                else
                    total, nato, ru)
            (0, 0, 0)

    let resolveForcedBugOutIfNeeded (op: OperationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive || op.HideoutCompromise < 100 then
            { op with WasForcedBugOut = false }
        else
            let bugOutRoster =
                op.Roster
                |> Map.map (fun _ s ->
                    if s.IsDead || s.Hp <= 0 then
                        s
                    else
                        { s with
                            Readiness = Readiness.ColdExhaustedBugOutReadiness
                            PocketItem = None })
            let livingCount, natoCount, ruCount = countRosterCalibreTotals bugOutRoster
            let bugOutSupplies =
                Logistics.trimStockForForcedBugOutWithCounts livingCount natoCount ruCount op.Supplies
            { op with
                HideoutCompromise = 15
                DroneCharge = 0.0f
                WasForcedBugOut = true
                Grenades = Logistics.trimGrenadesForForcedBugOut livingCount op.Grenades
                Supplies = bugOutSupplies
                Roster = bugOutRoster }

    let private evaluateMedicalAssignments
        (meds: int)
        (rosterEligibility: Map<ActorId, bool>)
        (treatSoldierIds: ActorId list)
        : ActorId list * int =
        let mutable remainingMeds = max 0 meds
        let mutable medsCost = 0
        let executed =
            treatSoldierIds
            |> List.distinct
            |> List.filter (fun id ->
                let eligible = Map.tryFind id rosterEligibility |> Option.defaultValue false
                if eligible && remainingMeds >= 1 then
                    remainingMeds <- remainingMeds - 1
                    medsCost <- medsCost + 1
                    true
                else
                    false)
        executed, medsCost

    let evaluatePlanWithEligibility
        (fuel: int)
        (rations: int)
        (meds: int)
        (rosterEligibility: Map<ActorId, bool>)
        (plan: HideoutDayPlan)
        : HideoutPlanEvaluation =
        let mutable remainingFuel = max 0 fuel
        let mutable remainingRations = max 0 rations
        let mutable fuelCost = 0
        let mutable rationsCost = 0
        let mutable compromiseDelta = 0

        let didCook =
            if plan.CookHotMeal && remainingFuel >= 1 && remainingRations >= 1 then
                remainingFuel <- remainingFuel - 1
                remainingRations <- remainingRations - 1
                fuelCost <- fuelCost + 1
                rationsCost <- rationsCost + 1
                compromiseDelta <- compromiseDelta + 15
                true
            else
                false

        let didDry =
            if plan.DryKit && remainingFuel >= 1 then
                remainingFuel <- remainingFuel - 1
                fuelCost <- fuelCost + 1
                compromiseDelta <- compromiseDelta + 12
                true
            else
                false

        let didCharge =
            if plan.ChargeDrone && remainingFuel >= 1 then
                remainingFuel <- remainingFuel - 1
                fuelCost <- fuelCost + 1
                compromiseDelta <- compromiseDelta + 18
                true
            else
                false

        let treatedIds, medsCost = evaluateMedicalAssignments meds rosterEligibility plan.TreatSoldierIds
        let radioCompromise =
            match plan.RadioMode with
            | RadioMode.RadioTransmit -> 20
            | _ -> 0
        compromiseDelta <- compromiseDelta + radioCompromise

        { ExecutedCookHotMeal = didCook
          ExecutedDryKit = didDry
          ExecutedChargeDrone = didCharge
          ExecutedTreatSoldierIds = treatedIds
          FuelCost = fuelCost
          RationsCost = rationsCost
          MedsCost = medsCost
          CompromiseDelta = compromiseDelta }

    let evaluatePlanSupplies (fuel: int) (rations: int) (plan: HideoutDayPlan) : HideoutPlanEvaluation =
        evaluatePlanWithEligibility fuel rations 0 Map.empty plan

    let isSoldierEligibleForMedicalRest (s: PersistentSoldier) : bool =
        not s.IsDead && s.Hp > 0 && (s.Hp < 100 || s.RevivedCap < 100)

    let evaluateHideoutPlan (plan: HideoutDayPlan) (op: OperationState) : HideoutPlanEvaluation =
        let eligibility = op.Roster |> Map.map (fun _ s -> isSoldierEligibleForMedicalRest s)
        evaluatePlanWithEligibility op.Supplies.Fuel op.Supplies.Rations op.Supplies.Meds eligibility plan

    let stepHideoutDay (plan: HideoutDayPlan) (op: OperationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            let eval = evaluateHideoutPlan plan op
            let treatedSet = Set.ofList eval.ExecutedTreatSoldierIds
            let nextDay = op.Day + 1
            let nextSupplies =
                { op.Supplies with
                    Fuel = max 0 (op.Supplies.Fuel - eval.FuelCost)
                    Rations = max 0 (op.Supplies.Rations - eval.RationsCost)
                    Meds = max 0 (op.Supplies.Meds - eval.MedsCost) }
            let nextDroneCharge =
                if eval.ExecutedChargeDrone then
                    1.0f
                else
                    Math.Clamp(op.DroneCharge, 0.0f, 1.0f)
            let nextRoster =
                op.Roster
                |> Map.map (fun id s ->
                    if s.IsDead || s.Hp <= 0 then
                        s
                    else
                        let r = s.Readiness
                        let afterOvernight = Readiness.applyColdAndDarkOvernight r
                        let nextFood = if eval.ExecutedCookHotMeal then 1.0f else afterOvernight.Food
                        let nextHydration = if eval.ExecutedCookHotMeal then 1.0f else afterOvernight.Hydration
                        let nextDryness = if eval.ExecutedDryKit then 1.0f else afterOvernight.Dryness
                        let nextWarmth =
                            if eval.ExecutedDryKit then
                                1.0f
                            elif eval.ExecutedCookHotMeal then
                                min 1.0f (Readiness.clamp01 r.Warmth + 0.35f)
                            else
                                afterOvernight.Warmth
                        let nextReadiness =
                            { Food = nextFood
                              Hydration = nextHydration
                              Warmth = nextWarmth
                              Dryness = nextDryness }
                        let nextHp, nextCap, nextRestDays =
                            if Set.contains id treatedSet then
                                let liftedCap = if s.RevivedCap < 65 then 65 else 100
                                let healedHp = min liftedCap (s.Hp + 40)
                                let restDays =
                                    if healedHp = 100 && liftedCap = 100 then 0 else s.MedicalRestDays + 1
                                healedHp, liftedCap, restDays
                            else
                                let passiveRecovery = Readiness.overnightHpRecovery nextReadiness
                                let recoveredHp = max s.Hp (min s.RevivedCap (s.Hp + passiveRecovery))
                                let restDays =
                                    if recoveredHp >= 100 && s.RevivedCap >= 100 then 0 else s.MedicalRestDays
                                recoveredHp, s.RevivedCap, restDays
                        { s with
                            Hp = nextHp
                            RevivedCap = nextCap
                            MedicalRestDays = nextRestDays
                            Readiness = nextReadiness })
            let allDead =
                nextRoster |> Map.forall (fun _ s -> s.IsDead || s.Hp <= 0)
            let nextOutcome =
                if allDead || nextDay > op.MaxDays then
                    OperationOutcome.OperationDefeat
                else
                    OperationOutcome.OperationActive
            let nextHasWeatherIntel, nextHasPatrolIntel =
                match plan.RadioMode with
                | RadioMode.RadioListen -> true, false
                | RadioMode.RadioTransmit -> true, true
                | _ -> false, false
            { op with
                Day = nextDay
                HideoutCompromise = Math.Clamp(op.HideoutCompromise + eval.CompromiseDelta, 0, 100)
                ParishAlert = Math.Clamp(op.ParishAlert - 5, 0, 100)
                DroneCharge = nextDroneCharge
                Supplies = nextSupplies
                Weather = forecastWeather op.Seed nextDay
                HasRadioWeatherIntel = nextHasWeatherIntel
                HasRadioPatrolIntel = nextHasPatrolIntel
                Roster = nextRoster
                Outcome = nextOutcome }
            |> resolveForcedBugOutIfNeeded

    let stepHideoutColdRest (op: OperationState) : OperationState =
        stepHideoutDay HideoutDayPlan.Empty op

    let relocationCarryLimit (op: OperationState) : int =
        let livingCount, _, _ = countRosterCalibreTotals op.Roster
        Logistics.hideoutRelocationCarryLimit livingCount

    let currentBulkSupplyUnits (op: OperationState) : int =
        let _, natoCount, ruCount = countRosterCalibreTotals op.Roster
        Logistics.countBulkSupplyUnitsForCounts natoCount ruCount op.Supplies

    let relocateHideout (op: OperationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            let nextDay = op.Day + 1
            let nextRoster =
                op.Roster
                |> Map.map (fun _ s ->
                    if s.IsDead || s.Hp <= 0 then
                        s
                    else
                        { s with
                            Readiness = Readiness.applyRelocationMarchFatigue s.Readiness
                            PocketItem = None })
            let livingCount, natoCount, ruCount = countRosterCalibreTotals nextRoster
            let nextOutcome =
                if livingCount <= 0 || nextDay > op.MaxDays then
                    OperationOutcome.OperationDefeat
                else
                    OperationOutcome.OperationActive
            let trimmedSupplies =
                Logistics.trimStockForRelocationWithCounts livingCount natoCount ruCount op.Supplies
            { op with
                Day = nextDay
                HideoutCompromise = 0
                ParishAlert = Math.Clamp(op.ParishAlert - 5, 0, 100)
                WasForcedBugOut = false
                Grenades = Logistics.trimGrenadesForRelocation livingCount op.Grenades
                Supplies = trimmedSupplies
                Weather = forecastWeather op.Seed nextDay
                HasRadioWeatherIntel = false
                HasRadioPatrolIntel = false
                Roster = nextRoster
                Outcome = nextOutcome }

    let availableRifles545 (op: OperationState) : int =
        let assigned =
            op.Roster
            |> Map.toSeq
            |> Seq.sumBy (fun (_, ps) ->
                if not ps.IsDead && ps.Hp > 0 && ps.EquippedCalibre = RifleCalibre.Ru545 then 1 else 0)
        max 0 (op.Supplies.Rifles545 - assigned)

    let toggleSoldierCalibre (actorId: ActorId) (op: OperationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            match Map.tryFind actorId op.Roster with
            | Some ps when not ps.IsDead && ps.Hp > 0 ->
                match ps.EquippedCalibre with
                | RifleCalibre.Nato556 ->
                    if availableRifles545 op > 0 then
                        let nextArmoury = Loadout.returnPrimaryToArmoury ps.Loadout.PrimaryWeapon op.Armoury
                        let nextLoadout = { ps.Loadout with PrimaryWeapon = PrimaryWeaponKind.Ru545 }
                        { op with
                            Armoury = nextArmoury
                            Roster =
                                Map.add
                                    actorId
                                    { ps with
                                        EquippedCalibre = RifleCalibre.Ru545
                                        Loadout = nextLoadout }
                                    op.Roster }
                    else
                        op
                | RifleCalibre.Ru545 ->
                    let nextLoadout = { ps.Loadout with PrimaryWeapon = PrimaryWeaponKind.Unsuppressed556 }
                    { op with
                        Roster =
                            Map.add
                                actorId
                                { ps with
                                    EquippedCalibre = RifleCalibre.Nato556
                                    Loadout = nextLoadout }
                                op.Roster }
                | _ -> op
            | _ -> op

    let private tryEditLivingSoldier
        (actorId: ActorId)
        (op: OperationState)
        (edit: PersistentSoldier -> OperationState -> OperationState)
        : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            match Map.tryFind actorId op.Roster with
            | Some ps when not ps.IsDead && ps.Hp > 0 -> edit ps op
            | _ -> op

    let availableFragGrenades (op: OperationState) : int =
        let assigned =
            op.Roster
            |> Map.toSeq
            |> Seq.sumBy (fun (_, ps) ->
                if not ps.IsDead && ps.Hp > 0 then max 0 ps.Loadout.FragGrenades else 0)
        max 0 (op.Grenades - assigned)

    let private canEquipPrimaryWeapon (current: PrimaryWeaponKind) (target: PrimaryWeaponKind) (op: OperationState) : bool =
        if current = target then
            true
        else
            match target with
            | PrimaryWeaponKind.Unsuppressed556 -> true
            | PrimaryWeaponKind.Suppressed556 -> op.Armoury.Suppressed556Rifles > 0
            | PrimaryWeaponKind.Suppressed22Lr -> op.Armoury.Varmint22LrRifles > 0
            | PrimaryWeaponKind.Ru545 -> availableRifles545 op > 0
            | _ -> false

    let assignSoldierPrimaryWeapon (actorId: ActorId) (weapon: PrimaryWeaponKind) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.PrimaryWeapon = weapon || not (canEquipPrimaryWeapon ps.Loadout.PrimaryWeapon weapon state) then
                state
            else
                let nextArmoury =
                    state.Armoury
                    |> Loadout.returnPrimaryToArmoury ps.Loadout.PrimaryWeapon
                    |> Loadout.checkoutPrimaryFromArmoury weapon
                let nextCalibre =
                    if weapon = PrimaryWeaponKind.Ru545 then
                        RifleCalibre.Ru545
                    else
                        RifleCalibre.Nato556
                let nextLoadout = { ps.Loadout with PrimaryWeapon = weapon }
                { state with
                    Armoury = nextArmoury
                    Roster =
                        Map.add
                            actorId
                            { ps with
                                EquippedCalibre = nextCalibre
                                Loadout = nextLoadout }
                            state.Roster })

    let private primaryWeaponCycleOrder =
        [| PrimaryWeaponKind.Unsuppressed556
           PrimaryWeaponKind.Suppressed556
           PrimaryWeaponKind.Suppressed22Lr
           PrimaryWeaponKind.Ru545 |]

    let cycleSoldierPrimaryWeapon (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            let idx =
                primaryWeaponCycleOrder
                |> Array.tryFindIndex (fun w -> w = ps.Loadout.PrimaryWeapon)
                |> Option.defaultValue 0
            let nextWeapon =
                seq { 1 .. primaryWeaponCycleOrder.Length - 1 }
                |> Seq.map (fun offset -> primaryWeaponCycleOrder.[(idx + offset) % primaryWeaponCycleOrder.Length])
                |> Seq.tryFind (fun candidate -> canEquipPrimaryWeapon ps.Loadout.PrimaryWeapon candidate state)
            match nextWeapon with
            | Some weapon -> assignSoldierPrimaryWeapon actorId weapon state
            | None -> state)

    let assignSoldierSidearm (actorId: ActorId) (equip: bool) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.HasSuppressed9mm = equip then
                state
            elif equip then
                if state.Armoury.Suppressed9mmPistols <= 0 then
                    state
                else
                    { state with
                        Armoury = { state.Armoury with Suppressed9mmPistols = state.Armoury.Suppressed9mmPistols - 1 }
                        Roster =
                            Map.add actorId { ps with Loadout = { ps.Loadout with HasSuppressed9mm = true } } state.Roster }
            else
                { state with
                    Armoury = { state.Armoury with Suppressed9mmPistols = state.Armoury.Suppressed9mmPistols + 1 }
                    Roster =
                        Map.add actorId { ps with Loadout = { ps.Loadout with HasSuppressed9mm = false } } state.Roster })

    let toggleSoldierSidearm (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            assignSoldierSidearm actorId (not ps.Loadout.HasSuppressed9mm) state)

    let assignSoldierDagger (actorId: ActorId) (equip: bool) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.HasFsDagger = equip then
                state
            elif equip then
                if state.Armoury.FsDaggers <= 0 then
                    state
                else
                    { state with
                        Armoury = { state.Armoury with FsDaggers = state.Armoury.FsDaggers - 1 }
                        Roster =
                            Map.add actorId { ps with Loadout = { ps.Loadout with HasFsDagger = true } } state.Roster }
            else
                { state with
                    Armoury = { state.Armoury with FsDaggers = state.Armoury.FsDaggers + 1 }
                    Roster =
                        Map.add actorId { ps with Loadout = { ps.Loadout with HasFsDagger = false } } state.Roster })

    let toggleSoldierDagger (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            assignSoldierDagger actorId (not ps.Loadout.HasFsDagger) state)

    let private canEquipEntryTool (current: EntryToolKind) (target: EntryToolKind) (op: OperationState) : bool =
        if current = target then
            true
        else
            match target with
            | EntryToolKind.None -> true
            | EntryToolKind.BoltCutters -> op.Armoury.BoltCutters > 0
            | EntryToolKind.PryBar -> op.Armoury.PryBars > 0
            | _ -> false

    let assignSoldierEntryTool (actorId: ActorId) (tool: EntryToolKind) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            if ps.Loadout.EntryTool = tool || not (canEquipEntryTool ps.Loadout.EntryTool tool state) then
                state
            else
                let nextArmoury =
                    state.Armoury
                    |> Loadout.returnEntryToolToArmoury ps.Loadout.EntryTool
                    |> Loadout.checkoutEntryToolFromArmoury tool
                { state with
                    Armoury = nextArmoury
                    Roster =
                        Map.add actorId { ps with Loadout = { ps.Loadout with EntryTool = tool } } state.Roster })

    let private entryToolCycleOrder =
        [| EntryToolKind.None
           EntryToolKind.BoltCutters
           EntryToolKind.PryBar |]

    let cycleSoldierEntryTool (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            let idx =
                entryToolCycleOrder
                |> Array.tryFindIndex (fun t -> t = ps.Loadout.EntryTool)
                |> Option.defaultValue 0
            let nextTool =
                seq { 1 .. entryToolCycleOrder.Length - 1 }
                |> Seq.map (fun offset -> entryToolCycleOrder.[(idx + offset) % entryToolCycleOrder.Length])
                |> Seq.tryFind (fun candidate -> canEquipEntryTool ps.Loadout.EntryTool candidate state)
            match nextTool with
            | Some tool -> assignSoldierEntryTool actorId tool state
            | None -> state)

    let adjustSoldierOrdnance (actorId: ActorId) (kind: LoadoutOrdnanceKind) (delta: int) (op: OperationState) : OperationState =
        if delta = 0 then
            op
        else
            tryEditLivingSoldier actorId op (fun ps state ->
                if kind = LoadoutOrdnanceKind.FragGrenade then
                    let held = max 0 ps.Loadout.FragGrenades
                    let nextCount =
                        if delta > 0 then
                            let capRemaining = max 0 (Logistics.MaxGrenadesPerSoldier - held)
                            let addAmt = min delta (min capRemaining (availableFragGrenades state))
                            held + addAmt
                        else
                            max 0 (held + delta)
                    if nextCount = held then
                        state
                    else
                        { state with
                            Roster =
                                Map.add actorId { ps with Loadout = { ps.Loadout with FragGrenades = nextCount } } state.Roster }
                elif not (Enum.IsDefined(typeof<LoadoutOrdnanceKind>, kind)) then
                    state
                else
                    let held = Loadout.ordnanceCountForKind kind ps.Loadout
                    if delta > 0 then
                        let capRemaining = max 0 (Loadout.MaxOrdnancePerSoldier - Loadout.covertOrdnanceCount ps.Loadout)
                        let pool = Loadout.armouryOrdnanceCount kind state.Armoury
                        let addAmt = min delta (min capRemaining pool)
                        if addAmt <= 0 then
                            state
                        else
                            let nextLoadout = Loadout.setOrdnanceCountForKind kind (held + addAmt) ps.Loadout
                            let nextArmoury = Loadout.adjustArmouryOrdnance kind -addAmt state.Armoury
                            { state with
                                Armoury = nextArmoury
                                Roster = Map.add actorId { ps with Loadout = nextLoadout } state.Roster }
                    else
                        let subAmt = min (-delta) held
                        if subAmt <= 0 then
                            state
                        else
                            let nextLoadout = Loadout.setOrdnanceCountForKind kind (held - subAmt) ps.Loadout
                            let nextArmoury = Loadout.adjustArmouryOrdnance kind subAmt state.Armoury
                            { state with
                                Armoury = nextArmoury
                                Roster = Map.add actorId { ps with Loadout = nextLoadout } state.Roster })

    let private covertOrdnanceCycleOrder : LoadoutOrdnanceKind option[] =
        [| None
           Some LoadoutOrdnanceKind.SmokeGrenade
           Some LoadoutOrdnanceKind.DelayPe8
           Some LoadoutOrdnanceKind.Thermite
           Some LoadoutOrdnanceKind.Claymore |]

    let cycleSoldierOrdnance (actorId: ActorId) (op: OperationState) : OperationState =
        tryEditLivingSoldier actorId op (fun ps state ->
            let currentIdx =
                if ps.Loadout.ClaymoreMines > 0 then 4
                elif ps.Loadout.ThermiteCharges > 0 then 3
                elif ps.Loadout.DelayPe8Charges > 0 then 2
                elif ps.Loadout.SmokeGrenades > 0 then 1
                else 0
            let returnedArmoury = Loadout.returnCovertOrdnanceToArmoury ps.Loadout state.Armoury
            let clearedLoadout = Loadout.clearCovertOrdnance ps.Loadout
            let nextChoice =
                seq { 1 .. covertOrdnanceCycleOrder.Length - 1 }
                |> Seq.map (fun offset -> covertOrdnanceCycleOrder.[(currentIdx + offset) % covertOrdnanceCycleOrder.Length])
                |> Seq.tryFind (function
                    | None -> true
                    | Some kind -> Loadout.armouryOrdnanceCount kind returnedArmoury > 0)
                |> Option.defaultValue None
            let finalLoadout, finalArmoury =
                match nextChoice with
                | None -> clearedLoadout, returnedArmoury
                | Some kind ->
                    Loadout.setOrdnanceCountForKind kind 1 clearedLoadout,
                    Loadout.adjustArmouryOrdnance kind -1 returnedArmoury
            if finalLoadout = ps.Loadout && finalArmoury = state.Armoury then
                state
            else
                { state with
                    Armoury = finalArmoury
                    Roster = Map.add actorId { ps with Loadout = finalLoadout } state.Roster })
