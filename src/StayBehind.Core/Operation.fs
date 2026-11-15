namespace StayBehind.Core

open System

module Operation =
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

    let createNewWithSeed (seed: uint32) : OperationState =
        let roster =
            Simulation.FarmsteadSoldierSlots
            |> List.map (fun slot ->
                slot.Id,
                { Id = slot.Id
                  Hp = 100
                  RevivedCap = 100
                  IsDead = false
                  EquippedCalibre = RifleCalibre.Nato556
                  Readiness = Readiness.DefaultFullReadiness
                  PocketItem = None
                  MedicalRestDays = 0 })
            |> Map.ofList

        let sites =
            Map.ofList
                [ Farmstead,
                  { Site = Farmstead
                    Containers = Logistics.seedFarmsteadContainers seed }
                  RoadsideRelay,
                  { Site = RoadsideRelay
                    Containers = Logistics.seedRoadsideRelayContainers (seed + 101u) } ]

        { Day = 1
          MaxDays = DefaultMaxDays
          HideoutCompromise = 0
          ParishAlert = 0
          DroneCharge = 1.0f
          Supplies = Logistics.defaultStartingSupplyStock
          Weather = forecastWeather seed 1
          TargetSite = Farmstead
          Sites = sites
          Roster = roster
          Seed = seed
          HasRadioWeatherIntel = true
          HasRadioPatrolIntel = true
          WasForcedBugOut = false
          Outcome = OperationOutcome.OperationActive }

    let createNew () : OperationState =
        createNewWithSeed DeterministicRng.DefaultSeed

    type private AlertRaidProfile =
        { PatrolSpawns: PatrolSpawnConfig list
          PatrolHp: int
          PatrolDamage: int
          PatrolGoal: PatrolGoalKind
          CampfirePosition: Vec3 option
          QrfDurationSeconds: float32 }

    let private raidProfileForAlert (site: RaidSiteId) (parishAlert: int) : AlertRaidProfile =
        let bivouacSpawns, sweepSpawns, reinforcement7, reinforcement8, campfirePos =
            match site with
            | Farmstead ->
                Simulation.FarmsteadBivouacPatrolSpawns,
                Simulation.FarmsteadVillageSweepPatrolSpawns,
                Simulation.FarmsteadReinforcementPatrol7,
                Simulation.FarmsteadReinforcementPatrol8,
                Simulation.DefaultCampfirePosition
            | RoadsideRelay ->
                Simulation.RoadsideRelayBivouacPatrolSpawns,
                Simulation.RoadsideRelayVillageSweepPatrolSpawns,
                Simulation.RoadsideRelayReinforcementPatrol7,
                Simulation.RoadsideRelayReinforcementPatrol8,
                Simulation.RoadsideRelayCampfirePosition

        let clamped = Math.Clamp(parishAlert, 0, 100)
        if clamped >= 60 then
            { PatrolSpawns = sweepSpawns @ [ reinforcement7; reinforcement8 ]
              PatrolHp = 90
              PatrolDamage = 14
              PatrolGoal = PatrolGoalKind.VillageSweep
              CampfirePosition = None
              QrfDurationSeconds = 90.0f }
        elif clamped >= 40 then
            { PatrolSpawns = sweepSpawns @ [ reinforcement7 ]
              PatrolHp = 75
              PatrolDamage = 12
              PatrolGoal = PatrolGoalKind.VillageSweep
              CampfirePosition = None
              QrfDurationSeconds = 105.0f }
        elif clamped >= 25 then
            { PatrolSpawns = bivouacSpawns @ [ reinforcement7 ]
              PatrolHp = 75
              PatrolDamage = 12
              PatrolGoal = PatrolGoalKind.Bivouac
              CampfirePosition = Some campfirePos
              QrfDurationSeconds = 105.0f }
        else
            { PatrolSpawns = bivouacSpawns
              PatrolHp = 60
              PatrolDamage = 10
              PatrolGoal = PatrolGoalKind.Bivouac
              CampfirePosition = Some campfirePos
              QrfDurationSeconds = 120.0f }

    let expectedPatrolCount (op: OperationState) : int =
        (raidProfileForAlert op.TargetSite op.ParishAlert).PatrolSpawns.Length

    let expectedQrfSeconds (op: OperationState) : int =
        int (MathF.Round((raidProfileForAlert op.TargetSite op.ParishAlert).QrfDurationSeconds))

    let expectedPatrolGoal (op: OperationState) : PatrolGoalKind =
        (raidProfileForAlert op.TargetSite op.ParishAlert).PatrolGoal

    let expectedPatrolHp (op: OperationState) : int =
        (raidProfileForAlert op.TargetSite op.ParishAlert).PatrolHp

    let private soldierSlotsForSite (site: RaidSiteId) : SoldierSpawnConfig list =
        match site with
        | Farmstead -> Simulation.FarmsteadSoldierSlots
        | RoadsideRelay -> Simulation.RoadsideRelaySoldierSlots

    let private retreatExitForSite (site: RaidSiteId) : Vec3 =
        match site with
        | Farmstead -> Simulation.DefaultPatrolRetreatExit
        | RoadsideRelay -> Simulation.RoadsideRelayRetreatExit

    let private containersForSite (op: OperationState) (site: RaidSiteId) : Map<NodeId, LootNode> =
        match Map.tryFind site op.Sites with
        | Some siteIntel -> siteIntel.Containers
        | None ->
            match site with
            | Farmstead -> Logistics.seedFarmsteadContainers op.Seed
            | RoadsideRelay -> Logistics.seedRoadsideRelayContainers (op.Seed + 101u)

    let beginRaid (op: OperationState) : SimulationState =
        let profile = raidProfileForAlert op.TargetSite op.ParishAlert
        let livingSlots =
            soldierSlotsForSite op.TargetSite
            |> List.choose (fun slot ->
                match Map.tryFind slot.Id op.Roster with
                | Some ps when not ps.IsDead && ps.Hp > 0 -> Some(slot, ps)
                | _ -> None)

        let spawns = livingSlots |> List.map fst
        let droneOp =
            if livingSlots |> List.exists (fun (slot, _) -> slot.Id = DefaultDroneOperatorId) then
                Some DefaultDroneOperatorId
            else
                None

        let carriedInPocket =
            livingSlots
            |> List.choose (fun (_, ps) -> ps.PocketItem)
            |> Logistics.sumBundlesToStock

        let natoIds =
            livingSlots
            |> List.choose (fun (_, ps) -> if ps.EquippedCalibre = RifleCalibre.Nato556 then Some ps.Id else None)
        let ruIds =
            livingSlots
            |> List.choose (fun (_, ps) -> if ps.EquippedCalibre = RifleCalibre.Ru545 then Some ps.Id else None)

        let freeAmmo556 = max 0 (op.Supplies.Ammo556 - carriedInPocket.Ammo556)
        let freeAmmo545 = max 0 (op.Supplies.Ammo545 - carriedInPocket.Ammo545)

        let natoAllocs, allocated556 =
            Logistics.allocateAmmoEvenly freeAmmo556 natoIds.Length Logistics.StandardCombatLoadRounds
        let ruAllocs, allocated545 =
            Logistics.allocateAmmoEvenly freeAmmo545 ruIds.Length Logistics.StandardCombatLoadRounds

        let ammoBySoldier =
            (List.zip natoIds natoAllocs) @ (List.zip ruIds ruAllocs)
            |> Map.ofList

        let allocatedMeds = max 0 op.Supplies.Meds
        let freeBatteries = max 0 (op.Supplies.DroneBatteries - carriedInPocket.DroneBatteries)
        let clampedDroneCharge = Math.Clamp(op.DroneCharge, 0.0f, 1.0f)
        let seededDroneBattery, allocatedBatteries =
            if droneOp.IsSome && clampedDroneCharge <= 0.05f && freeBatteries > 0 then
                1.0f, 1
            else
                clampedDroneCharge, 0
        let startingCalibres =
            livingSlots
            |> List.map (fun (_, ps) -> ps.Id, ps.EquippedCalibre)
            |> Map.ofList

        let raidSeed = op.Seed + uint32 (max 1 op.Day)
        let baseState =
            Simulation.createScenario
                { BaseMoveSpeed = Simulation.DefaultBaseMoveSpeed
                  ArrivalRadius = Simulation.DefaultArrivalRadius
                  MaxSightRange = Simulation.DefaultMaxSightRange
                  WeaponRange = Combat.DefaultWeaponRange
                  WeaponCooldownSeconds = 1.15f
                  WeaponDamage = 35
                  Seed = raidSeed
                  StartCarryingBergens = true
                  SeedRaidLoot = false
                  FirstAidKits = allocatedMeds
                  DroneOperatorId = droneOp
                  Spawns = spawns
                  PatrolSpawns = profile.PatrolSpawns
                  PatrolRetreatExit = retreatExitForSite op.TargetSite
                  AllowOpenExtraction = true
                  EnablePatrolRunners = true
                  EnableQrfTimer = true
                  QrfTriggerDurationSeconds = profile.QrfDurationSeconds
                  TrackAmmo = true }

        let persistentSoldiers =
            livingSlots
            |> List.map (fun (_, ps) -> ps.Id, ps)
            |> Map.ofList

        let hydratedSoldiers =
            baseState.Soldiers
            |> Map.map (fun id soldier ->
                match Map.tryFind id persistentSoldiers with
                | Some ps ->
                    let cap = Math.Clamp(ps.RevivedCap, 1, 100)
                    let hp = Math.Clamp(ps.Hp, 1, cap)
                    let ammo = Map.tryFind id ammoBySoldier |> Option.defaultValue 0
                    { soldier with
                        Hp = hp
                        RevivedCap = cap
                        EquippedCalibre = ps.EquippedCalibre
                        AmmoRounds = ammo
                        Readiness = ps.Readiness
                        Stamina = Readiness.maxStamina ps.Readiness
                        PocketItem = ps.PocketItem }
                | None -> soldier)

        let tunedPatrol =
            Simulation.tunePatrolForGoal
                baseState.ArrivalRadius
                profile.PatrolGoal
                profile.CampfirePosition
                profile.PatrolHp
                baseState.Patrol

        let seededDrone =
            baseState.Drone
            |> Option.map (fun d -> { d with Battery = seededDroneBattery })

        { baseState with
            Weather = op.Weather
            Roe = SquadRoe.WeaponsTight
            SoldierWeaponCooldownSeconds = 0.55f
            PatrolWeaponDamage = profile.PatrolDamage
            PatrolGoal = profile.PatrolGoal
            CampfirePosition = profile.CampfirePosition
            WaypointDwellSeconds = Simulation.DefaultWaypointDwellSeconds
            TrackAmmo = true
            AllocatedAmmo556 = allocated556
            AllocatedAmmo545 = allocated545
            AllocatedMeds = allocatedMeds
            AllocatedDroneBatteries = allocatedBatteries
            LootedMedsIntoKits = 0
            CarriedInPocketSupplies = carriedInPocket
            StartingCalibres = startingCalibres
            Drone = seededDrone
            Soldiers = hydratedSoldiers
            Patrol = tunedPatrol
            LootNodes =
                let siteContainers = containersForSite op op.TargetSite
                match op.TargetSite with
                | RoadsideRelay ->
                    Map.add Logistics.CommsRelayNodeId (Logistics.createCommsRelayNode ()) siteContainers
                | Farmstead -> siteContainers
            RaidSite = op.TargetSite
            StagedDemolitionParts = max 0 op.Supplies.DemolitionParts
            StagedRelayCodes = max 0 (op.Supplies.RelayCodes - carriedInPocket.RelayCodes)
            IsRelayRigged = false }

    let private markSoldierDead (soldier: PersistentSoldier) : PersistentSoldier =
        { soldier with
            Hp = 0
            IsDead = true
            PocketItem = None
            MedicalRestDays = 0 }

    let private countLostRu545Rifles (op: OperationState) (raid: SimulationState) (lost: ActorId list) : int =
        lost
        |> List.distinct
        |> List.sumBy (fun id ->
            if Map.containsKey id raid.Soldiers then
                let calibreOpt =
                    Map.tryFind id raid.StartingCalibres
                    |> Option.orElseWith (fun () -> Map.tryFind id op.Roster |> Option.map (fun ps -> ps.EquippedCalibre))
                match calibreOpt with
                | Some RifleCalibre.Ru545 -> 1
                | _ -> 0
            else
                0)

    let private foldSuppliesAfterRaid
        (op: OperationState)
        (raid: SimulationState)
        (survivors: ActorId list)
        (lost: ActorId list)
        (isVictory: bool)
        : SupplyStock =
        let unallocatedAmmo556 = max 0 (op.Supplies.Ammo556 - raid.AllocatedAmmo556 - raid.CarriedInPocketSupplies.Ammo556)
        let unallocatedAmmo545 = max 0 (op.Supplies.Ammo545 - raid.AllocatedAmmo545 - raid.CarriedInPocketSupplies.Ammo545)
        let unallocatedMeds = max 0 (op.Supplies.Meds - raid.AllocatedMeds)
        let baseBatteries =
            max 0 (op.Supplies.DroneBatteries - raid.AllocatedDroneBatteries - raid.CarriedInPocketSupplies.DroneBatteries)
        let baseRelayCodes = max 0 (op.Supplies.RelayCodes - raid.CarriedInPocketSupplies.RelayCodes)

        let survivorSoldiers =
            survivors
            |> List.distinct
            |> List.choose (fun id ->
                match Map.tryFind id raid.Soldiers with
                | Some s when s.Hp > 0 -> Some s
                | _ -> None)

        let survivorAmmo556, survivorAmmo545 =
            survivorSoldiers
            |> List.fold
                (fun (a556, a545) s ->
                    let rounds = max 0 s.AmmoRounds
                    match s.EquippedCalibre with
                    | RifleCalibre.Nato556 -> a556 + rounds, a545
                    | RifleCalibre.Ru545 -> a556, a545 + rounds
                    | _ -> a556, a545)
                (0, 0)

        let recoveredBundles =
            if isVictory then
                let carriedAndPockets =
                    survivorSoldiers
                    |> List.collect (fun s -> s.CarriedBergenLoot @ Option.toList s.PocketItem)
                raid.CachedBergenLoot @ carriedAndPockets
            else
                survivorSoldiers
                |> List.collect (fun s -> Option.toList s.PocketItem)

        let recoveredStock = Logistics.sumBundlesToStock recoveredBundles
        let lostRu545 = countLostRu545Rifles op raid lost
        let revivesUsed = max 0 (raid.AllocatedMeds + raid.LootedMedsIntoKits - raid.FirstAidKits)

        let finalMeds =
            if isVictory then
                let netLootMeds = max 0 (recoveredStock.Meds - raid.CarriedInPocketSupplies.Meds)
                max 0 (unallocatedMeds + raid.AllocatedMeds + netLootMeds - revivesUsed)
            else
                let excessRevives = max 0 (revivesUsed - raid.AllocatedMeds)
                max 0 (unallocatedMeds + recoveredStock.Meds - excessRevives)

        { Rations = op.Supplies.Rations + recoveredStock.Rations
          Fuel = op.Supplies.Fuel + recoveredStock.Fuel
          Meds = finalMeds
          DroneBatteries = baseBatteries + recoveredStock.DroneBatteries
          Ammo556 = unallocatedAmmo556 + recoveredStock.Ammo556 + survivorAmmo556
          Ammo545 = unallocatedAmmo545 + recoveredStock.Ammo545 + survivorAmmo545
          Rifles545 = max 0 (op.Supplies.Rifles545 + recoveredStock.Rifles545 - lostRu545)
          DemolitionParts = op.Supplies.DemolitionParts + recoveredStock.DemolitionParts
          RelayCodes = baseRelayCodes + recoveredStock.RelayCodes }

    let private resolveRosterWithSurvivors
        (op: OperationState)
        (raid: SimulationState)
        (survivors: ActorId list)
        (lost: ActorId list)
        (isVictory: bool)
        : OperationState =
        let nextDay = op.Day + 1
        let survivorSet = Set.ofList survivors
        let lostSet = Set.ofList lost
        let nextRoster =
            op.Roster
            |> Map.map (fun id persistent ->
                if persistent.IsDead || Set.contains id lostSet then
                    markSoldierDead persistent
                elif Set.contains id survivorSet then
                    match Map.tryFind id raid.Soldiers with
                    | Some rs when rs.Hp > 0 ->
                        let cap = Math.Clamp(rs.RevivedCap, 1, 100)
                        let hp = Math.Clamp(rs.Hp, 1, cap)
                        let nextRestDays =
                            if hp = 100 && cap = 100 then 0
                            elif cap < persistent.RevivedCap then 0
                            else persistent.MedicalRestDays
                        { persistent with
                            Hp = hp
                            RevivedCap = cap
                            IsDead = false
                            EquippedCalibre = rs.EquippedCalibre
                            Readiness = Readiness.applyWeatherExposure raid.Weather rs.Readiness
                            PocketItem = rs.PocketItem
                            MedicalRestDays = nextRestDays }
                    | _ -> markSoldierDead persistent
                else
                    match Map.tryFind id raid.Soldiers with
                    | Some rs when rs.Hp <= 0 -> markSoldierDead persistent
                    | _ -> persistent)
        let allDead =
            nextRoster |> Map.forall (fun _ s -> s.IsDead || s.Hp <= 0)
        let hasLivingSurvivor =
            survivors
            |> List.exists (fun id ->
                match Map.tryFind id nextRoster with
                | Some s -> not s.IsDead && s.Hp > 0
                | None -> false)
        let wonOperation =
            isVictory && raid.IsRelayRigged && not allDead && hasLivingSurvivor
        let nextOutcome =
            if allDead then
                OperationOutcome.OperationDefeat
            elif wonOperation then
                OperationOutcome.OperationVictory
            elif nextDay > op.MaxDays then
                OperationOutcome.OperationDefeat
            else
                OperationOutcome.OperationActive
        let foldedSupplies = foldSuppliesAfterRaid op raid survivors lost isVictory
        let finalSupplies =
            if wonOperation then
                { foldedSupplies with
                    DemolitionParts = max 0 (foldedSupplies.DemolitionParts - 1)
                    RelayCodes = max 0 (foldedSupplies.RelayCodes - 1) }
            else
                foldedSupplies
        { op with
            Day = if wonOperation then op.Day else nextDay
            Supplies = finalSupplies
            Weather = forecastWeather op.Seed nextDay
            HasRadioWeatherIntel = false
            HasRadioPatrolIntel = false
            Roster = nextRoster
            Outcome = nextOutcome }

    let private computeAlertAndCompromise (op: OperationState) (raid: SimulationState) : int * int =
        let escapedCount = raid.EscapedRunnerIds |> List.distinct |> List.length
        let patrolCasualties =
            raid.Patrol
            |> Map.toSeq
            |> Seq.sumBy (fun (_, m) -> if m.Hp <= 0 then 1 else 0)
        let qrfTriggered = raid.QrfRemainingSeconds.IsSome
        let isScattered =
            match raid.Outcome with
            | ScatteredByQrf _ -> true
            | _ -> false
        let combatOrQrfOccurred = qrfTriggered || patrolCasualties > 0 || isScattered

        let baseAlertDelta, baseCompromiseDelta =
            if escapedCount > 0 then
                20 * escapedCount, 15 * escapedCount
            elif combatOrQrfOccurred then
                10 + 2 * patrolCasualties, 5
            else
                0, 0

        let scatterAlertBonus, scatterCompromiseBonus =
            if isScattered then 15, 20 else 0, 0

        let nextAlert = Math.Clamp(op.ParishAlert + baseAlertDelta + scatterAlertBonus, 0, 100)
        let nextCompromise = Math.Clamp(op.HideoutCompromise + baseCompromiseDelta + scatterCompromiseBonus, 0, 100)
        nextAlert, nextCompromise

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

    let private resolveForcedBugOutIfNeeded (op: OperationState) : OperationState =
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
                Supplies = bugOutSupplies
                Roster = bugOutRoster }

    let private persistSiteContainers (op: OperationState) (raid: SimulationState) : Map<RaidSiteId, SiteIntelState> =
        let raidSite = raid.RaidSite
        let updatedContainers =
            raid.LootNodes
            |> Map.filter (fun _ node -> node.Kind = LootNodeKind.Container)
        Map.add raidSite { Site = raidSite; Containers = updatedContainers } op.Sites

    let resolveRaid (op: OperationState) (raid: SimulationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            let nextSites = persistSiteContainers op raid
            match raid.Outcome with
            | InProgress -> op
            | Defeat ->
                let nextDay = op.Day + 1
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                let lostIds = raid.Soldiers |> Map.toList |> List.map fst
                let nextRoster =
                    op.Roster
                    |> Map.map (fun id persistent ->
                        if persistent.IsDead then
                            markSoldierDead persistent
                        else
                            match Map.tryFind id raid.Soldiers with
                            | Some _ -> markSoldierDead persistent
                            | None -> persistent)
                { op with
                    Day = nextDay
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    WasForcedBugOut = false
                    Sites = nextSites
                    Supplies = foldSuppliesAfterRaid op raid [] lostIds false
                    Weather = forecastWeather op.Seed nextDay
                    HasRadioWeatherIntel = false
                    HasRadioPatrolIntel = false
                    Roster = nextRoster
                    Outcome = OperationOutcome.OperationDefeat }
            | Victory(extracted, lost) ->
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                let nextDroneCharge =
                    match raid.Drone with
                    | Some d -> Math.Clamp(d.Battery, 0.0f, 1.0f)
                    | None -> Math.Clamp(op.DroneCharge, 0.0f, 1.0f)
                { resolveRosterWithSurvivors op raid extracted lost true with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = nextDroneCharge
                    Sites = nextSites }
                |> resolveForcedBugOutIfNeeded
            | RetreatedMapEdge(retreated, lost) ->
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                { resolveRosterWithSurvivors op raid retreated lost false with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    Sites = nextSites }
                |> resolveForcedBugOutIfNeeded
            | ScatteredByQrf(scattered, lost) ->
                let nextAlert, nextCompromise = computeAlertAndCompromise op raid
                { resolveRosterWithSurvivors op raid scattered lost false with
                    HideoutCompromise = nextCompromise
                    ParishAlert = nextAlert
                    DroneCharge = 0.0f
                    Sites = nextSites }
                |> resolveForcedBugOutIfNeeded

    type HideoutPlanEvaluation =
        { ExecutedCookHotMeal: bool
          ExecutedDryKit: bool
          ExecutedChargeDrone: bool
          ExecutedTreatSoldierIds: ActorId list
          FuelCost: int
          RationsCost: int
          MedsCost: int
          CompromiseDelta: int }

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
                        { op with
                            Roster = Map.add actorId { ps with EquippedCalibre = RifleCalibre.Ru545 } op.Roster }
                    else
                        op
                | RifleCalibre.Ru545 ->
                    { op with
                        Roster = Map.add actorId { ps with EquippedCalibre = RifleCalibre.Nato556 } op.Roster }
                | _ -> op
            | _ -> op

    let selectTargetSite (site: RaidSiteId) (op: OperationState) : OperationState =
        if op.Outcome <> OperationOutcome.OperationActive then
            op
        else
            { op with TargetSite = site }
