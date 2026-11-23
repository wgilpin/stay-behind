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

    let markSoldierDead (soldier: PersistentSoldier) : PersistentSoldier =
        { soldier with
            Hp = 0
            IsDead = true
            PocketItem = None
            MedicalRestDays = 0
            Loadout = Loadout.emptyLoadout }

    let private destroyParishOb (killAllSoldiers: bool) (op: OperationState) (parish: ParishSectorState) : OperationState =
        let nextRoster =
            if killAllSoldiers then
                op.Roster |> Map.map (fun _ s -> markSoldierDead s)
            else
                op.Roster
        { op with
            HideoutCompromise = 100
            DroneCharge = 0.0f
            WasForcedBugOut = false
            Supplies = Logistics.emptySupplyStock
            Armoury = Loadout.emptyArmouryStock
            Grenades = 0
            Roster = nextRoster
            Outcome = OperationOutcome.OperationDefeat
            Parish = Some { parish with IsObDestroyed = true } }

    let resolveForcedBugOutIfNeeded (op: OperationState) : OperationState =
        match op.Parish with
        | Some parish ->
            if op.Outcome <> OperationOutcome.OperationVictory && op.HideoutCompromise >= 100 then
                destroyParishOb false op parish
            else
                { op with WasForcedBugOut = false }
        | None ->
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

    let resolveOvernightObOrBugOut (op: OperationState) : OperationState =
        match op.Parish with
        | Some parish ->
            if op.Outcome <> OperationOutcome.OperationVictory && op.HideoutCompromise >= 100 then
                destroyParishOb true op parish
            else
                { op with WasForcedBugOut = false }
        | None ->
            resolveForcedBugOutIfNeeded op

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
            let nextParish =
                op.Parish
                |> Option.map (fun p ->
                    { p with
                        NightMinutes = 0.0f
                        KilledPatrolIdsTonight = Set.empty
                        ClearedPoiIdsTonight = Set.empty
                        SabotageGraph = SabotageGraph.tickOperationalClock p.SabotageGraph })
            let allDead =
                nextRoster |> Map.forall (fun _ s -> s.IsDead || s.Hp <= 0)
            let clockExpired =
                match nextParish with
                | Some p ->
                    (nextDay > op.MaxDays || SabotageGraph.isClockExpired p.SabotageGraph)
                    && not (SabotageGraph.isCrownJewelPrepared p.SabotageGraph)
                | None ->
                    nextDay > op.MaxDays
            let nextOutcome =
                if allDead || clockExpired then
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
                Outcome = nextOutcome
                Parish = nextParish }
            |> resolveOvernightObOrBugOut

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
            let nextParish =
                op.Parish
                |> Option.map (fun p ->
                    { p with
                        NightMinutes = 0.0f
                        KilledPatrolIdsTonight = Set.empty
                        ClearedPoiIdsTonight = Set.empty
                        SabotageGraph = SabotageGraph.tickOperationalClock p.SabotageGraph })
            let livingCount, natoCount, ruCount = countRosterCalibreTotals nextRoster
            let clockExpired =
                match nextParish with
                | Some p ->
                    (nextDay > op.MaxDays || SabotageGraph.isClockExpired p.SabotageGraph)
                    && not (SabotageGraph.isCrownJewelPrepared p.SabotageGraph)
                | None ->
                    nextDay > op.MaxDays
            let nextOutcome =
                if livingCount <= 0 || clockExpired then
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
                Outcome = nextOutcome
                Parish = nextParish }
